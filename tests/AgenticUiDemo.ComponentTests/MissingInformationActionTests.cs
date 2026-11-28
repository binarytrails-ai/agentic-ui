using AgenticUiDemo.Contracts;
using AgenticUiDemo.Web.Components.Agent;
using AgenticUiDemo.Web.State;
using Bunit;
using Microsoft.AspNetCore.Components.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace AgenticUiDemo.ComponentTests;

/// <summary>request_missing_information as a UI action: the card's answers go back as the tool result, not as a chat message.</summary>
public class MissingInformationActionTests : BunitContext
{
    private const string CallId = "q1";

    private sealed class ScriptedClient(Func<int, IEnumerable<AIContent>> script) : IChatClient
    {
        private int _call;

        public List<IReadOnlyList<ChatMessage>> Requests { get; } = [];

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            Requests.Add(messages.ToList());
            await Task.Yield();
            yield return new ChatResponseUpdate(ChatRole.Assistant, script(_call++).ToList());
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }

    private static Dictionary<string, object?> Questions(string heading = "<b>Quick questions</b>") => new()
    {
        ["heading"] = heading,
        ["questions"] = new List<Dictionary<string, object?>>
        {
            new() { ["field"] = "severity", ["question"] = "How much is this affecting your work?", ["controlType"] = "radio" },
            new() { ["field"] = "affectedScope", ["question"] = "Who is affected?", ["controlType"] = "radio" },
        },
    };

    private readonly SupportToolSurface _surface = new();
    private readonly List<(string Field, string? Value)> _answers = [];

    public MissingInformationActionTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        FakeSupportRequestsClient.Register(this);
        Services.AddSingleton<ToastService>();
    }

    private IRenderedComponent<SupportAgentPanel> RenderPanel(ScriptedClient client)
    {
        var tools = new SupportFrontendTools(_surface);
        var agent = new UIAgent<SupportRequestState>(client, o =>
        {
            foreach (var action in tools.CreateUIActions())
            {
                o.RegisterUIAction(action);
            }
        }, new SupportRequestState());

        var cut = Render<SupportAgentPanel>(p => p
            .Add(c => c.Agent, agent)
            .Add(c => c.Surface, _surface)
            .Add(c => c.State, new SupportRequestState())
            .Add(c => c.OnAnswered, a => _answers.Add(a)));
        cut.Find("textarea").Input("Dynamics 365 access denied");
        cut.Find("textarea").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Enter" });
        return cut;
    }

    private static IEnumerable<AIContent> AskThenReply(int call, Dictionary<string, object?> args) =>
        call == 0 ? [new FunctionCallContent(CallId, SupportFrontendTools.RequestInfoTool, args)] : [new TextContent("Thanks.")];

    [Fact]
    [Trait("Feature", "F40")]
    public void Render_RequestMissingInformation_ShowsCardWithPlainTextHeadingAndWaitsForInput()
    {
        var cut = RenderPanel(new ScriptedClient(n => AskThenReply(n, Questions())));

        cut.WaitForElement("[data-testid=missing-info]");
        Assert.Equal("<b>Quick questions</b>", cut.Find("[data-testid=missing-info] h3").TextContent);
        Assert.Empty(cut.FindAll("[data-testid=missing-info] b"));
        Assert.Equal("input", cut.Find("[data-testid=agent-status]").GetAttribute("data-state"));
    }

    [Fact]
    [Trait("Feature", "F40")]
    public void Continue_AllAnswered_ReturnsAnswersAsToolResultWithoutAChatMessage()
    {
        var client = new ScriptedClient(n => AskThenReply(n, Questions()));
        var cut = RenderPanel(client);
        cut.WaitForElement("[data-testid=missing-info]");
        cut.FindAll("fieldset")[0].QuerySelectorAll("input[type=radio]")[2].Change("Critical");
        cut.FindAll("fieldset")[1].QuerySelectorAll("input[type=radio]")[4].Change("Organisation");

        cut.Find("[data-testid=missing-info-continue]").Click();

        cut.WaitForAssertion(() => Assert.Equal(2, client.Requests.Count));
        var resumed = client.Requests[1];
        var result = resumed.SelectMany(m => m.Contents).OfType<FunctionResultContent>().Single(r => r.CallId == CallId);
        var payload = System.Text.Json.JsonSerializer.Serialize(result.Result);
        Assert.Contains("\"field\":\"severity\"", payload);
        Assert.Contains("\"value\":\"Critical\"", payload);
        Assert.Single(resumed, m => m.Role == ChatRole.User);
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-testid=chat-message-user]")));
        Assert.DoesNotContain("Impact:", cut.Find("[data-testid=chat-message-user]").TextContent);
        Assert.Contains(("severity", "Critical"), _answers);
        Assert.Equal("Impact: I can't work · Affected: Everyone in the organisation", cut.Find("[data-testid=missing-info-summary]").TextContent);
    }

    [Fact]
    [Trait("Feature", "F40")]
    public void Render_InvalidQuestions_ShowsNoCardAndReturnsTheValidationErrorAsToolResult()
    {
        var invalid = new Dictionary<string, object?> { ["heading"] = "h", ["questions"] = new List<Dictionary<string, object?>>() };
        var client = new ScriptedClient(n => AskThenReply(n, invalid));
        var cut = RenderPanel(client);

        cut.WaitForAssertion(() => Assert.Equal(2, client.Requests.Count));
        var result = client.Requests[1].SelectMany(m => m.Contents).OfType<FunctionResultContent>().Single(r => r.CallId == CallId);
        Assert.Contains("Between 1 and 3 questions are required.", System.Text.Json.JsonSerializer.Serialize(result.Result));
        Assert.Empty(cut.FindAll("[data-testid=missing-info]"));
    }
}
