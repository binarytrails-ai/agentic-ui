using AgenticUiDemo.AgentServer.Agent;
using AgenticUiDemo.Contracts;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace AgenticUiDemo.UnitTests;

public class SubmissionFlowTests
{
    private const string Dynamics = "Dynamics 365. It was working yesterday, but today I'm getting an access denied message.";
    private const string Answers = "Impact: Some work is blocked · Affected: Just me";

    private static readonly SupportRequestDraft ValidDraft = new(
        "Payroll application unavailable", SupportService.Payroll, SupportCategory.ServiceUnavailable, SupportSeverity.High,
        AffectedScope.Office, "Melbourne", "Users receive HTTP 503.");

    [Fact]
    [Trait("Feature", "F12")]
    public async Task SubmitAsync_InvalidDraft_DoesNotCallCreateTool()
    {
        var create = new CountingCreateTool();

        var result = await SupportSubmission.SubmitAsync(create.Function, new SupportRequestDraft(Title: "Only a title"), TestContext.Current.CancellationToken);

        Assert.Equal(SupportSubmission.InvalidMessage, result);
        Assert.Equal(0, create.Calls);
    }

    [Fact]
    [Trait("Feature", "F12")]
    public void IdempotencyKey_SameContentDifferentWhitespace_IsStable()
    {
        var padded = ValidDraft with { Title = "  Payroll application unavailable ", Location = " Melbourne " };

        Assert.Equal(SupportSubmission.IdempotencyKey(ValidDraft), SupportSubmission.IdempotencyKey(padded));
    }

    [Fact]
    [Trait("Feature", "F12")]
    public async Task GetResponseAsync_SubmitCallWithInvalidDraft_IsRewrittenToValidationNotApproval()
    {
        var inner = new FixedChatClient(new FunctionCallContent(
            "c1", SupportAgent.SubmitToolName, new Dictionary<string, object?> { ["request"] = new SupportRequestDraft(Title: "x") }));
        var guard = new SubmissionGuardChatClient(inner);

        var response = await guard.GetResponseAsync("submit", cancellationToken: TestContext.Current.CancellationToken);

        var call = Assert.Single(response.Messages.SelectMany(m => m.Contents).OfType<FunctionCallContent>());
        Assert.Equal(SupportAgent.ValidationToolName, call.Name);
    }

    [Fact]
    [Trait("Feature", "F12")]
    public async Task RunAsync_ValidRequest_PausesForApprovalWithoutCallingCreate()
    {
        var create = new CountingCreateTool();

        var (_, request) = await StartAsync(create);

        Assert.Equal(SupportAgent.SubmitToolName, ((FunctionCallContent)request.ToolCall).Name);
        Assert.Equal(0, create.Calls);
    }

    [Fact]
    [Trait("Feature", "F12")]
    public async Task RunAsync_Approved_CallsCreateOnceAndReportsTicket()
    {
        var create = new CountingCreateTool();
        var (agent, request) = await StartAsync(create);

        var response = await agent.RunAsync(Resume(request, approved: true), cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(1, create.Calls);
        var result = Assert.Single(response.Messages.SelectMany(m => m.Contents).OfType<FunctionResultContent>());
        Assert.Contains("SUP-1", result.Result?.ToString());
    }

    [Fact]
    [Trait("Feature", "F47")]
    public async Task RunAsync_Approved_RepliesWithoutTextBecauseTheCardIsTheResponse()
    {
        var (agent, request) = await StartAsync(new CountingCreateTool());

        var response = await agent.RunAsync(Resume(request, approved: true), cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(string.IsNullOrWhiteSpace(response.Text));
    }

    [Fact]
    [Trait("Feature", "F12")]
    public async Task RunAsync_Denied_NeverCallsCreateAndRepliesNothingSubmitted()
    {
        var create = new CountingCreateTool();
        var (agent, request) = await StartAsync(create);

        var response = await agent.RunAsync(Resume(request, approved: false), cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(0, create.Calls);
        Assert.Contains(SupportSubmission.DeniedMessage, response.Text);
    }

    [Theory]
    [Trait("Feature", "F42")]
    [InlineData(SupportSubmission.EditedRejectionReason)]
    [InlineData(SupportSubmission.SupersededRejectionReason)]
    public async Task RunAsync_RejectedForEditOrSupersede_ReValidatesAndReProposesWithoutCreate(string reason)
    {
        var create = new CountingCreateTool();
        var (agent, request) = await StartAsync(create);

        var response = await agent.RunAsync(Resume(request, approved: false, reason), cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(0, create.Calls);
        Assert.DoesNotContain(SupportSubmission.DeniedMessage, response.Text);
        Assert.Single(response.Messages.SelectMany(m => m.Contents).OfType<ToolApprovalRequestContent>());
    }

    [Fact]
    [Trait("Feature", "F42")]
    public async Task RunAsync_RejectedWithOtherReason_RepliesNothingSubmitted()
    {
        var create = new CountingCreateTool();
        var (agent, request) = await StartAsync(create);

        var response = await agent.RunAsync(Resume(request, approved: false, "Not now."), cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(0, create.Calls);
        Assert.Contains(SupportSubmission.DeniedMessage, response.Text);
        Assert.Empty(response.Messages.SelectMany(m => m.Contents).OfType<ToolApprovalRequestContent>());
    }

    [Theory]
    [Trait("Feature", "F42")]
    [InlineData("The user edited the request.", true)]
    [InlineData("Superseded by a new user message.", true)]
    [InlineData("Not now.", false)]
    [InlineData(null, false)]
    public void IsReproposeRejection_Reason_MatchesOnlyEditOrSupersede(string? text, bool expected)
    {
        Assert.Equal(expected, SupportSubmission.IsReproposeRejection(text));
    }

    private static List<ChatMessage> Conversation() =>
        [new(ChatRole.User, Dynamics), new(ChatRole.User, Answers), new(ChatRole.User, "Submit it.")];

    private static async Task<(AIAgent Agent, ToolApprovalRequestContent Request)> StartAsync(CountingCreateTool create)
    {
        var agent = SupportAgent.Create(new ScriptedSupportChatClient(), [SupportSubmission.CreateApprovalRequiredTool(create.Function)]);
        var run = await agent.RunAsync(Conversation(), cancellationToken: TestContext.Current.CancellationToken);
        return (agent, run.Messages.SelectMany(m => m.Contents).OfType<ToolApprovalRequestContent>().Single());
    }

    // Mirrors how the AG-UI server rebuilds the pair from a resume payload.
    private static List<ChatMessage> Resume(ToolApprovalRequestContent request, bool approved, string? reason = null)
    {
        var call = (FunctionCallContent)request.ToolCall;
        var messages = Conversation();
        messages.Add(new ChatMessage(ChatRole.Assistant, [new ToolApprovalRequestContent(request.RequestId, call)]));
        messages.Add(new ChatMessage(ChatRole.User, [new ToolApprovalResponseContent(request.RequestId, approved, call) { Reason = reason }]));
        return messages;
    }

    private sealed class CountingCreateTool
    {
        public CountingCreateTool() =>
            Function = AIFunctionFactory.Create(
                (object input) =>
                {
                    Calls++;
                    return "Support request SUP-1 created.";
                },
                "create_support_request");

        public int Calls { get; private set; }

        public AIFunction Function { get; }
    }

    private sealed class FixedChatClient(params AIContent[] contents) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, contents)));

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
