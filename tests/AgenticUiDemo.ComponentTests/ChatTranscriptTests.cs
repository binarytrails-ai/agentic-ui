using AgenticUiDemo.Contracts;
using AgenticUiDemo.Web.Components;
using AgenticUiDemo.Web.Components.Agent;
using AgenticUiDemo.Web.State;
using Bunit;
using Microsoft.AspNetCore.Components.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace AgenticUiDemo.ComponentTests;

public class ChatTranscriptTests : BunitContext
{
    private sealed class EchoClient : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "Hello from assistant")));

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, "Hello from assistant");
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }

    public ChatTranscriptTests()
    {
        Services.AddSingleton<ToastService>();
        FakeSupportRequestsClient.Register(this);
    }

    private IRenderedComponent<SupportAgentPanel> RenderAssistant() =>
        Render<SupportAgentPanel>(p => p
            .Add(c => c.Agent, new UIAgent<SupportRequestState>(new EchoClient(), _ => { }, new SupportRequestState()))
            .Add(c => c.Surface, new SupportToolSurface())
            .Add(c => c.State, new SupportRequestState()));

    private static void Send(IRenderedComponent<SupportAgentPanel> cut, string text)
    {
        cut.Find("textarea").Input(text);
        cut.Find("button.sc-ai-input__send").Click();
        cut.WaitForState(() => cut.FindAll("[data-testid=chat-message-assistant]").Count > 0);
    }

    [Fact]
    [Trait("Feature", "F27")]
    public void Send_UserMessage_AppearsInTranscriptAsUserMessage()
    {
        var cut = RenderAssistant();

        Send(cut, "My payroll is down");

        var user = cut.Find("[data-testid=chat-message-user]");
        Assert.Contains("My payroll is down", user.TextContent);
        Assert.Contains("chat-msg-user", user.ClassList);
    }

    [Fact]
    [Trait("Feature", "F27")]
    public void Send_AssistantReply_UsesDistinctAssistantStyling()
    {
        var cut = RenderAssistant();

        Send(cut, "Hi");

        var assistant = cut.Find("[data-testid=chat-message-assistant]");
        Assert.Contains("Hello from assistant", assistant.TextContent);
        Assert.Contains("chat-msg-assistant", assistant.ClassList);
        Assert.DoesNotContain("chat-msg-user", assistant.ClassList);
    }

    [Fact]
    [Trait("Feature", "F27")]
    public void Send_Messages_ShowRoleLabelsWithoutAvatars()
    {
        var cut = RenderAssistant();

        Send(cut, "Hi");

        Assert.Empty(cut.FindAll("[data-testid=chat-avatar]"));
        Assert.Equal("YOU", cut.Find("[data-testid=chat-message-user] .chat-msg-author").TextContent);
        Assert.Equal("SERVICE DESK AI", cut.Find("[data-testid=chat-message-assistant] .chat-msg-author").TextContent);
    }

    [Fact]
    [Trait("Feature", "F27")]
    public void Send_Messages_ExposeAccessibleAuthorLabels()
    {
        var cut = RenderAssistant();

        Send(cut, "Hi");

        Assert.Equal("YOU", cut.Find("[data-testid=chat-message-user]").GetAttribute("aria-label"));
        Assert.Equal("SERVICE DESK AI", cut.Find("[data-testid=chat-message-assistant]").GetAttribute("aria-label"));
    }

    [Fact]
    [Trait("Feature", "F27")]
    public async Task SubmitAsync_SubmitRequest_AppearsAsUserMessage()
    {
        var cut = RenderAssistant();

        var sent = await cut.InvokeAsync(() => cut.Instance.SubmitAsync());
        Assert.True(sent);
        cut.WaitForState(() => cut.FindAll("[data-testid=chat-message-user]").Count > 0);

        Assert.Contains(SupportAgentPanel.SubmitIntent, cut.Find("[data-testid=chat-message-user]").TextContent);
    }

    [Fact]
    [Trait("Feature", "F27")]
    public void Render_Transcript_IsPoliteLiveLogRegion()
    {
        var cut = RenderAssistant();

        var transcript = cut.Find("[data-testid=chat-transcript]");
        Assert.Equal("polite", transcript.GetAttribute("aria-live"));
        Assert.Equal("log", transcript.GetAttribute("role"));
    }

    [Fact]
    [Trait("Feature", "F46")]
    public void Send_Messages_RenderLabelAboveFlatPlainText()
    {
        var cut = RenderAssistant();

        Send(cut, "Hi");

        foreach (var id in new[] { "chat-message-user", "chat-message-assistant" })
        {
            var msg = cut.Find($"[data-testid={id}]");
            Assert.Equal(["chat-msg-author", "chat-msg-text"], msg.Children.Select(c => c.ClassList.First()).ToArray());
            Assert.DoesNotContain("sc-ai-message__bubble", msg.ClassList);
            Assert.Empty(msg.QuerySelectorAll("img, svg"));
        }
    }

    [Fact]
    [Trait("Feature", "F27")]
    public void Send_MessageWithMarkup_IsEncodedNotRendered()
    {
        var cut = RenderAssistant();

        Send(cut, "<img src=x onerror=alert(1)><b>bold</b>");

        Assert.Empty(cut.FindAll("[data-testid=chat-message-user] img"));
        Assert.Empty(cut.FindAll("[data-testid=chat-message-user] b"));
        Assert.Contains("<b>bold</b>", cut.Find("[data-testid=chat-message-user]").TextContent);
    }
}
