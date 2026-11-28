using AgenticUiDemo.Contracts;
using AgenticUiDemo.Web.Components;
using AgenticUiDemo.Web.Components.Agent;
using AgenticUiDemo.Web.State;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace AgenticUiDemo.ComponentTests;

public class SupportAgentPanelTests : BunitContext
{
    private sealed class RecordingClient : IChatClient
    {
        public List<string> Received { get; } = [];

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "Okay")));

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            Received.Add(messages.Last(m => m.Role == ChatRole.User).Text);
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, "Okay");
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }

    private readonly RecordingClient _client = new();
    private readonly SupportToolSurface _surface = new();
    private readonly FakeSupportRequestsClient _requests;

    public SupportAgentPanelTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _requests = FakeSupportRequestsClient.Register(this);
        Services.AddSingleton<ToastService>();
    }

    private IRenderedComponent<SupportAgentPanel> RenderPanel(SupportRequestState? state = null, Action? onCreateAnother = null, Action? onClearChat = null) =>
        Render<SupportAgentPanel>(p => p
            .Add(c => c.Agent, new UIAgent<SupportRequestState>(_client, _ => { }, new SupportRequestState()))
            .Add(c => c.Surface, _surface)
            .Add(c => c.State, state ?? new SupportRequestState())
            .Add(c => c.OnCreateAnother, () => onCreateAnother?.Invoke())
            .Add(c => c.OnClearChat, () => onClearChat?.Invoke()));

    [Fact]
    [Trait("Feature", "F46")]
    public void ClearChat_EmptyConversation_IsDisabled()
    {
        var cut = RenderPanel();

        Assert.True(cut.Find("[data-testid=clear-chat]").HasAttribute("disabled"));
    }

    [Fact]
    [Trait("Feature", "F46")]
    public void ClearChat_ClickedAfterMessage_RaisesOnClearChat()
    {
        var cleared = 0;
        var cut = RenderPanel(onClearChat: () => cleared++);
        cut.Find("[data-testid=sample-prompts] button").Click();
        cut.WaitForAssertion(() => Assert.False(cut.Find("[data-testid=clear-chat]").HasAttribute("disabled")));

        cut.Find("[data-testid=clear-chat]").Click();

        cut.WaitForAssertion(() => Assert.Equal(1, cleared));
    }

    private static SupportRequestState Submitted() => new() { Status = SupportRequestStatus.Submitted, TicketId = "SUP-1043" };

    [Theory]
    [Trait("Feature", "F39")]
    [InlineData(SupportRequestStatus.Draft, "Ready", "ready")]
    [InlineData(SupportRequestStatus.Submitting, "Working", "working")]
    [InlineData(SupportRequestStatus.AwaitingApproval, "Ready for approval", "approval")]
    public void Render_WorkflowStatus_DrivesStatusLine(SupportRequestStatus status, string expected, string state)
    {
        var cut = RenderPanel(new SupportRequestState { Status = status });

        var line = cut.Find("[data-testid=agent-status]");
        Assert.Equal(expected, line.TextContent);
        Assert.Equal(state, line.GetAttribute("data-state"));
    }

    [Fact]
    [Trait("Feature", "F39")]
    public void Render_UnansweredMissingInformationCard_ShowsYourInputNeeded()
    {
        var cut = RenderPanel();
        var tracker = cut.FindComponent<CascadingValue<DraftApprovalTracker>>().Instance.Value;
        cut.InvokeAsync(() => tracker.OpenQuestion("card-1"));

        cut.WaitForAssertion(() => Assert.Equal("Your input needed", cut.Find("[data-testid=agent-status]").TextContent));
        Assert.Equal("input", cut.Find("[data-testid=agent-status]").GetAttribute("data-state"));

        cut.InvokeAsync(() => tracker.CloseQuestion("card-1"));

        cut.WaitForAssertion(() => Assert.Equal("Ready", cut.Find("[data-testid=agent-status]").TextContent));
    }

    [Fact]
    [Trait("Feature", "F46")]
    public void Render_Initial_ShowsLabelAndStatusOnSameRowBeforeHeading()
    {
        var cut = RenderPanel();

        var row = cut.Find(".agent-header-row");
        Assert.Equal("SERVICE DESK AI", row.QuerySelector(".agent-label")!.TextContent);
        Assert.NotNull(row.QuerySelector("[data-testid=agent-status] .status-dot"));
        Assert.Contains("agent-header-row", cut.Find("header").FirstElementChild!.ClassList);
    }

    [Fact]
    [Trait("Feature", "F46")]
    public void Render_Initial_ComposerFollowsTranscriptInsidePanel()
    {
        var cut = RenderPanel();

        Assert.Equal("Describe the issue...", cut.Find("textarea").GetAttribute("placeholder"));
        Assert.NotNull(cut.Find(".assistant").QuerySelector("textarea"));
    }

    [Fact]
    [Trait("Feature", "F39")]
    public void ShowNotification_Notified_RoutesToToastNotCard()
    {
        var toasts = Services.GetRequiredService<ToastService>();
        var cut = RenderPanel();

        _surface.Notify(new SupportNotification(NotificationVariant.Information, "Heads up"));

        var toast = Assert.Single(toasts.Toasts);
        Assert.Equal("Heads up", toast.Message);
        Assert.Empty(cut.FindAll("[data-testid=notification]"));
    }

    [Fact]
    [Trait("Feature", "F39")]
    public void ToastHost_ToastShown_AutoDismissesWithoutOkButton()
    {
        var toasts = Services.GetRequiredService<ToastService>();
        var cut = Render<ToastHost>();

        toasts.Show(NotificationVariant.Success, "✓ SUP-1043 created successfully");

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-testid=toast]")));
        Assert.Equal("polite", cut.Find("[data-testid=toast-host]").GetAttribute("aria-live"));
        Assert.Empty(cut.FindAll("button"));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-testid=toast]")), TimeSpan.FromSeconds(8));
    }
}
