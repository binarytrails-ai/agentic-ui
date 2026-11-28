using AgenticUiDemo.Contracts;
using AgenticUiDemo.Web.Components;
using AgenticUiDemo.Web.Components.Agent;
using AgenticUiDemo.Web.State;
using Bunit;
using Microsoft.AspNetCore.Components.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace AgenticUiDemo.ComponentTests;

public class RequestDraftCardTests : BunitContext
{
    private const string CallId = "call-1";

    private sealed class ScriptedClient(Func<int, IReadOnlyList<ChatMessage>, IEnumerable<AIContent>> script) : IChatClient
    {
        private int _call;

        public Task? ResultGate { get; init; }

        public List<IReadOnlyList<ChatMessage>> Requests { get; } = [];

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var list = messages.ToList();
            Requests.Add(list);
            await Task.Yield();
            if (_call > 0 && ResultGate is not null)
            {
                await ResultGate.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
            }

            yield return new ChatResponseUpdate(ChatRole.Assistant, script(_call++, list).ToList());
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }

    private static Dictionary<string, object?> Args(string title = "Payroll down", string severity = "High", string? justification = null) => new()
    {
        ["request"] = new Dictionary<string, object?>
        {
            ["title"] = title,
            ["affectedService"] = "Payroll",
            ["category"] = "ServiceUnavailable",
            ["severity"] = severity,
            ["affectedScope"] = "Team",
            ["location"] = "Melbourne",
            ["description"] = "Cannot run payroll.",
            ["criticalJustification"] = justification,
        },
    };

    private static ToolApprovalRequestContent Approval(string callId, Dictionary<string, object?> args) =>
        new($"ficc_{callId}", new FunctionCallContent(callId, "submit_support_request", args));

    private readonly FakeSupportRequestsClient _requests;
    private readonly SupportToolSurface _surface = new();
    private readonly List<(string Field, string? Value)> _answers = [];
    private readonly List<(SupportRequestStatus Status, string? TicketId)> _workflow = [];

    public RequestDraftCardTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _requests = FakeSupportRequestsClient.Register(this);
        Services.AddSingleton<ToastService>();
    }

    private IRenderedComponent<SupportAgentPanel> RenderPanel(ScriptedClient client) =>
        Render<SupportAgentPanel>(p => p
            .Add(c => c.Agent, new UIAgent<SupportRequestState>(client, o => o.StateMapper = ctx => SupportAgentFactory.CaptureToolResults(ctx, _surface), new SupportRequestState()))
            .Add(c => c.Surface, _surface)
            .Add(c => c.State, new SupportRequestState())
            .Add(c => c.OnAnswered, a => _answers.Add(a))
            .Add(c => c.OnWorkflowChanged, w => _workflow.Add(w)));

    private static void Send(IRenderedComponent<SupportAgentPanel> cut, string text)
    {
        cut.Find("textarea").Input(text);
        cut.Find("textarea").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Enter" });
    }

    private const string TicketJson = "{\"ticketId\":\"SUP-1\",\"status\":\"Created\"}";

    private static IReadOnlyList<ToolApprovalResponseContent> Responses(ScriptedClient client) =>
        client.Requests.SelectMany(r => r).SelectMany(m => m.Contents).OfType<ToolApprovalResponseContent>().ToList();

    private static async Task<IRenderedComponent<SupportAgentPanel>> RenderPendingAsync(RequestDraftCardTests t, ScriptedClient client)
    {
        var cut = t.RenderPanel(client);
        Send(cut, "hi");
        cut.WaitForElement("[data-testid=request-draft-card][data-state=pending]");
        await Task.CompletedTask;
        return cut;
    }

    [Fact]
    [Trait("Feature", "F47")]
    public void Approve_ThenSubmitted_ShowsTicketIdViewRequestAndListRowWithoutHttpFromWeb()
    {
        var client = new ScriptedClient((n, _) => n == 0 ? [Approval(CallId, Args())] : [new FunctionResultContent(CallId, TicketJson)]);
        var cut = RenderPanel(client);
        Send(cut, "hi");
        cut.WaitForElement("[data-testid=approve-button]").Click();

        cut.WaitForElement("[data-testid=request-draft-card][data-state=submitted]");
        Assert.Equal("SUP-1", cut.Find("[data-testid=draft-ticket-id]").TextContent);
        Assert.Equal("View request", cut.Find("[data-testid=view-request-button]").TextContent.Trim());
        Assert.Contains(_workflow, w => w.Status == SupportRequestStatus.Submitted && w.TicketId == "SUP-1");
    }

    [Fact]
    [Trait("Feature", "F41")]
    public void Approve_Clicked_ShowsSubmittingBusyStateAndBlocksSecondApproval()
    {
        var gate = new TaskCompletionSource();
        var client = new ScriptedClient((n, _) => n == 0 ? [Approval(CallId, Args())] : [new FunctionResultContent(CallId, TicketJson)]) { ResultGate = gate.Task };
        var cut = RenderPanel(client);
        Send(cut, "hi");
        cut.WaitForElement("[data-testid=approve-button]").Click();

        cut.WaitForElement("[data-testid=request-draft-card][data-state=submitting]");
        var card = cut.Find("[data-testid=request-draft-card]");
        Assert.Equal("true", card.GetAttribute("aria-busy"));
        Assert.Contains("Submitting request…", card.TextContent);
        Assert.NotNull(cut.Find(".spinner"));
        Assert.True(cut.Find("[data-testid=approve-button]").HasAttribute("disabled"));
        Assert.True(cut.Find("[data-testid=draft-edit]").HasAttribute("disabled"));
        cut.Find("[data-testid=approve-button]").Click();
        gate.SetResult();
        cut.WaitForState(() => cut.Markup.Contains("Request submitted"));
        Assert.NotEmpty(Responses(client));
        Assert.True(Responses(client)[0].Approved);
    }

    [Fact]
    [Trait("Feature", "F41")]
    public void Approve_ResultWithTicket_ShowsSubmittedStateAndReportsWorkflow()
    {
        var client = new ScriptedClient((n, _) => n == 0 ? [Approval(CallId, Args())] : [new FunctionResultContent(CallId, TicketJson)]);
        var cut = RenderPanel(client);
        Send(cut, "hi");
        cut.WaitForElement("[data-testid=approve-button]").Click();
        cut.WaitForElement("[data-testid=request-draft-card][data-state=submitted]");

        var card = cut.Find("[data-testid=request-draft-card]");
        Assert.Contains("✓ Request submitted", card.TextContent);
        Assert.Equal("SUP-1", cut.Find("[data-testid=draft-ticket-id]").TextContent);
        Assert.Equal("Payroll down", cut.Find("[data-testid=draft-title]").TextContent);
        Assert.Contains("Your request has been created and is ready for the support team.", card.TextContent);
        Assert.Equal("View request", cut.Find("[data-testid=view-request-button]").TextContent.Trim());
        Assert.Contains((SupportRequestStatus.Submitted, "SUP-1"), _workflow);
        Assert.Contains("Request submitted. Ticket SUP-1.", cut.Find("[data-testid=draft-status]").TextContent);
        Assert.Equal("polite", cut.Find("[data-testid=draft-status]").GetAttribute("aria-live"));
    }

    [Fact]
    [Trait("Feature", "F41")]
    public void Approve_ResultWithoutTicket_ShowsSafeFailureAndKeepsDraft()
    {
        var client = new ScriptedClient((n, _) => n == 0 ? [Approval(CallId, Args())] : [new FunctionResultContent(CallId, "Nothing was submitted.")]);
        var cut = RenderPanel(client);
        Send(cut, "hi");
        cut.WaitForElement("[data-testid=approve-button]").Click();
        cut.WaitForElement("[data-testid=request-draft-card][data-state=failed]");

        Assert.Contains("No ticket was created", cut.Find("[data-testid=draft-failed]").TextContent);
        Assert.Equal("Payroll down", cut.Find("[data-testid=draft-title]").TextContent);
        Assert.Contains((SupportRequestStatus.Failed, (string?)null), _workflow);
    }

    [Fact]
    [Trait("Feature", "F41")]
    public async Task Edit_Clicked_ShowsInPlaceFormAndCancelRestoresDraft()
    {
        var cut = await RenderPendingAsync(this, new ScriptedClient((_, _) => [Approval(CallId, Args())]));

        cut.Find("[data-testid=draft-edit]").Click();

        Assert.NotNull(cut.Find("[data-testid=request-fields]"));
        Assert.Empty(cut.FindAll("dialog"));
        Assert.Equal("Save", cut.Find("[data-testid=draft-save-edit]").TextContent.Trim());
        cut.Find("[data-testid=draft-cancel-edit]").Click();
        Assert.Equal("pending", cut.Find("[data-testid=request-draft-card]").GetAttribute("data-state"));
    }

    [Fact]
    [Trait("Feature", "F41")]
    public void SaveEdit_Changed_RecordsEditsRejectsApprovalAndSupersedesCard()
    {
        var client = new ScriptedClient((n, _) => n switch
        {
            0 => [Approval(CallId, Args())],
            1 => [Approval("call-2", Args(severity: "Critical", justification: "Month-end blocked"))],
            _ => [],
        });
        var cut = RenderPanel(client);
        Send(cut, "hi");
        OpenEdit(cut);
        cut.Find("#field-title").Change("Payroll is down for everyone");
        cut.Find("[data-testid=draft-save-edit]").Click();

        cut.WaitForState(() => cut.FindAll("[data-testid=request-draft-card]").Count == 2);
        Assert.Contains(("title", "Payroll is down for everyone"), _answers);
        var response = Assert.Single(Responses(client));
        Assert.False(response.Approved);
        Assert.Equal("The user edited the request.", response.Reason);
        var cards = cut.FindAll("[data-testid=request-draft-card]");
        Assert.Equal("superseded", cards[0].GetAttribute("data-state"));
        Assert.Contains("Replaced by an updated draft", cards[0].TextContent);
        Assert.Empty(cards[0].QuerySelectorAll("button"));
    }

    [Fact]
    [Trait("Feature", "F41")]
    public void ChangedFields_DraftsDiffer_ListsOnlyDifferences()
    {
        var first = RequestDraft.TryRead(Args())!;
        var second = RequestDraft.TryRead(Args(severity: "Critical", justification: "x"))!;

        Assert.Equal([SupportFieldNames.Severity, SupportFieldNames.CriticalJustification], RequestDraft.ChangedFields(first, second));
        Assert.Empty(RequestDraft.ChangedFields(first, first));
        Assert.Empty(RequestDraft.ChangedFields(null, second));
    }

    [Fact]
    [Trait("Feature", "F41")]
    public async Task SendMessage_WhileApprovalPending_RejectsWithSupersededReasonAndNextRunSucceeds()
    {
        var client = new ScriptedClient((n, _) => n switch
        {
            0 => [Approval(CallId, Args())],
            1 => [new TextContent("Nothing was submitted.")],
            _ => [new TextContent("Okay")],
        });
        var cut = await RenderPendingAsync(this, client);

        await cut.InvokeAsync(() => cut.Instance.SubmitAsync());

        cut.WaitForState(() => client.Requests.Count == 3);
        var response = Responses(client)[0];
        Assert.False(response.Approved);
        Assert.Equal("Superseded by a new user message.", response.Reason);
        Assert.Equal(SupportAgentPanel.SubmitIntent, client.Requests[2].Last(m => m.Role == ChatRole.User).Text);
        Assert.Equal("superseded", cut.Find("[data-testid=request-draft-card]").GetAttribute("data-state"));
        Assert.Empty(cut.FindAll(".sc-ai-turn .field-error"));
    }

    [Theory]
    [Trait("Feature", "F41")]
    [InlineData("""{"ticketId":"SUP-1042","status":"Created","message":"ok"}""", "SUP-1042")]
    [InlineData("""[{"type":"text","text":"{\"ticketId\":\"SUP-7\"}"}]""", "SUP-7")]
    [InlineData("Nothing was submitted.", null)]
    [InlineData("""{"ticketId":"","status":"ValidationFailed"}""", null)]
    public void TryGetTicketId_ToolResult_ReturnsTicketOnlyWhenPresent(string json, string? expected)
    {
        object result = json.StartsWith('{') || json.StartsWith('[')
            ? System.Text.Json.JsonDocument.Parse(json).RootElement.Clone()
            : json;

        Assert.Equal(expected, SubmissionResult.TryGetTicketId(result));
    }

    private static void OpenEdit(IRenderedComponent<SupportAgentPanel> cut) =>
        cut.WaitForAssertion(() =>
        {
            cut.Find("[data-testid=draft-edit]:not([disabled])").Click();
            Assert.NotEmpty(cut.FindAll("[data-testid=request-fields]"));
        });
}
