using System.Diagnostics;
using AgenticUiDemo.AgentServer.Agent;
using AgenticUiDemo.AgentServer.Mcp;
using AgenticUiDemo.Contracts;
using AgenticUiDemo.SupportDeskService;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgenticUiDemo.UnitTests;

[Collection("SupportTelemetry")]
public class ObservabilityTests
{
    private const string Dynamics = "Dynamics 365. It was working yesterday, but today I'm getting an access denied message.";
    private const string Answers = "Impact: Some work is blocked · Affected: Just me";
    private const string Email = "alex.private@example.com";

    [Fact]
    [Trait("Feature", "F21")]
    public async Task RunAsync_ApprovalRequestedThenAccepted_EmitsEventsWithoutPii()
    {
        using var capture = new SpanCapture();
        var (agent, request) = await StartAsync();

        await agent.RunAsync(Resume(request, approved: true), cancellationToken: TestContext.Current.CancellationToken);

        Assert.Contains(capture.Spans, s => s.OperationName == SupportTelemetry.ApprovalRequested);
        Assert.Contains(capture.Spans, s => s.OperationName == SupportTelemetry.ApprovalAccepted);
        Assert.DoesNotContain(capture.Spans, s => s.OperationName == SupportTelemetry.ApprovalDenied);
        capture.AssertNoPii();
    }

    [Fact]
    [Trait("Feature", "F21")]
    public async Task RunAsync_ApprovalDenied_EmitsDeniedEventOnly()
    {
        using var capture = new SpanCapture();
        var (agent, request) = await StartAsync();

        await agent.RunAsync(Resume(request, approved: false), cancellationToken: TestContext.Current.CancellationToken);

        Assert.Contains(capture.Spans, s => s.OperationName == SupportTelemetry.ApprovalDenied);
        Assert.DoesNotContain(capture.Spans, s => s.OperationName == SupportTelemetry.ApprovalAccepted);
        capture.AssertNoPii();
    }

    [Fact]
    [Trait("Feature", "F21")]
    public void CreateSupportRequest_NewTicketThenDuplicate_EmitsTicketCreatedOnceWithoutPii()
    {
        using var capture = new SpanCapture();
        var tools = new SupportRequestTools(new SupportTicketService(new InMemorySupportTicketStore(), NullLogger<SupportTicketService>.Instance));
        var input = new CreateSupportRequestInput(
            "Payroll unavailable", "Payroll", "ServiceUnavailable", "High", "Office", "Melbourne",
            "Users receive HTTP 503.", null, "key-1");

        var first = tools.CreateSupportRequest(input);
        tools.CreateSupportRequest(input);

        // The listener is process-wide, so ignore tickets created by tests running in parallel.
        var created = Assert.Single(capture.Spans, s => s.OperationName == SupportTelemetry.TicketCreated
            && Equals(s.GetTagItem(SupportTelemetry.TicketIdTag), first.TicketId));
        Assert.Equal(first.TicketId, created.GetTagItem(SupportTelemetry.TicketIdTag));
        capture.AssertNoPii();
    }

    [Fact]
    [Trait("Feature", "F21")]
    public async Task InvokeAsync_CreateTool_EmitsStartedAndCompletedEvents()
    {
        using var capture = new SpanCapture();
        var inner = AIFunctionFactory.Create((object input) => "created", McpSupportClient.CreateToolName);
        var guarded = new McpSupportClient.GuardedMcpFunction(
            inner, _ => Task.FromResult<AIFunction>(inner), TimeSpan.FromSeconds(5), NullLogger.Instance);

        // The listener is process-wide and other tests invoke the create tool in parallel,
        // so scope the assertions to spans parented under this test's own trace.
        using var root = new Activity("test-root").Start();
        await guarded.InvokeAsync(new AIFunctionArguments { ["input"] = Email }, TestContext.Current.CancellationToken);
        root.Stop();

        var ours = capture.Spans.Where(s => s.TraceId == root.TraceId).ToList();
        Assert.Contains(ours, s => s.OperationName == SupportTelemetry.McpCreateStarted);
        var completed = Assert.Single(ours, s => s.OperationName == SupportTelemetry.McpCreateCompleted);
        Assert.Equal("succeeded", completed.GetTagItem(SupportTelemetry.OutcomeTag));
        capture.AssertNoPii();
    }

    private static List<ChatMessage> Conversation() =>
        [new(ChatRole.User, Dynamics), new(ChatRole.User, Answers), new(ChatRole.User, "Submit it.")];

    private static async Task<(AIAgent Agent, ToolApprovalRequestContent Request)> StartAsync()
    {
        var create = AIFunctionFactory.Create((object input) => "Support request SUP-1 created.", McpSupportClient.CreateToolName);
        var agent = new ApprovalTelemetryAgent(
            SupportAgent.Create(new ScriptedSupportChatClient(), [SupportSubmission.CreateApprovalRequiredTool(create)]));
        var run = await agent.RunAsync(Conversation(), cancellationToken: TestContext.Current.CancellationToken);
        return (agent, run.Messages.SelectMany(m => m.Contents).OfType<ToolApprovalRequestContent>().Single());
    }

    private static List<ChatMessage> Resume(ToolApprovalRequestContent request, bool approved)
    {
        var call = (FunctionCallContent)request.ToolCall;
        var messages = Conversation();
        messages.Add(new ChatMessage(ChatRole.Assistant, [new ToolApprovalRequestContent(request.RequestId, call)]));
        messages.Add(new ChatMessage(ChatRole.User, [new ToolApprovalResponseContent(request.RequestId, approved, call)]));
        return messages;
    }

    private sealed class SpanCapture : IDisposable
    {
        private readonly ActivityListener listener;
        private readonly List<Activity> spans = [];

        public SpanCapture()
        {
            listener = new ActivityListener
            {
                ShouldListenTo = source => source.Name == SupportTelemetry.SourceName,
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
                ActivityStopped = activity =>
                {
                    lock (spans)
                    {
                        spans.Add(activity);
                    }
                },
            };
            ActivitySource.AddActivityListener(listener);
        }

        public IReadOnlyList<Activity> Spans
        {
            get
            {
                lock (spans)
                {
                    return spans.ToList();
                }
            }
        }

        public void AssertNoPii()
        {
            foreach (var span in Spans)
            {
                foreach (var tag in span.TagObjects)
                {
                    Assert.Contains(tag.Key, SupportTelemetry.AllowedTagKeys);
                    Assert.DoesNotContain("@", tag.Value?.ToString() ?? string.Empty);
                }
            }
        }

        public void Dispose() => listener.Dispose();
    }
}
