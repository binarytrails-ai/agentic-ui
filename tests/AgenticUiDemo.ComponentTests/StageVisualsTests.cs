using System.Text.Json;
using AGUI.Abstractions;
using AgenticUiDemo.Contracts;
using AgenticUiDemo.Web.Components;
using AgenticUiDemo.Web.Components.Agent;
using AgenticUiDemo.Web.State;
using Bunit;
using Microsoft.AspNetCore.Components.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace AgenticUiDemo.ComponentTests;

public class StageVisualsTests : BunitContext
{
    private sealed class ActivityClient(string source) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            yield return new ChatResponseUpdate
            {
                Role = ChatRole.Assistant,
                RawRepresentation = new ActivitySnapshotEvent
                {
                    MessageId = "activity-1",
                    ActivityType = AgentActivity.ActivityType,
                    Content = JsonSerializer.SerializeToElement(new
                    {
                        title = "Investigating your issue",
                        source,
                        steps = new object[]
                        {
                            new { label = "Identified application: Dynamics 365", state = "done" },
                            new { label = "Preparing the request", state = "active" },
                            new { label = "Waiting for approval", state = "pending" },
                        },
                    }),
                },
            };
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }

    public StageVisualsTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<ToastService>();
        FakeSupportRequestsClient.Register(this);
    }

    private IRenderedComponent<SupportAgentPanel> RenderPanel(string source) =>
        Render<SupportAgentPanel>(p => p
            .Add(c => c.Agent, new UIAgent<SupportRequestState>(new ActivityClient(source), o => o.AddBlockHandler(new SupportActivityHandler()), new SupportRequestState()))
            .Add(c => c.Surface, new SupportToolSurface())
            .Add(c => c.State, new SupportRequestState()));

    [Fact]
    [Trait("Feature", "F47")]
    public void Send_ActivitySnapshotOverAgui_RendersActivityCardWithDemoLabel()
    {
        var cut = RenderPanel("agent");

        cut.Find("textarea").Input("hi");
        cut.Find("button.sc-ai-input__send").Click();

        var card = cut.WaitForElement("[data-testid=agent-activity]");
        Assert.Contains("Investigating your issue", card.TextContent);
        Assert.Contains("Identified application: Dynamics 365", card.TextContent);
        Assert.Single(card.QuerySelectorAll(".activity-step-done"));
        Assert.Single(card.QuerySelectorAll(".activity-step-active"));
        Assert.Single(card.QuerySelectorAll(".activity-step-pending"));
    }

    [Fact]
    [Trait("Feature", "F47")]
    public void Render_MissingInformationBlock_RadioQuestionsUseCompactSegmentedControls()
    {
        MissingInformationPrompt.TryCreate("h", [new MissingInformationQuestionInput("severity", "How much is this affecting your work?", "radio"), new MissingInformationQuestionInput("affectedScope", "Who is affected?", "radio")], out var prompt, out _);

        var cut = Render<MissingInformationBlock>(p => p.Add(c => c.Request, prompt));

        var groups = cut.FindAll("[data-testid=segmented-options]");
        Assert.Equal(2, groups.Count);
        Assert.Equal(3, groups[0].QuerySelectorAll("input[type=radio]").Length);
        Assert.Equal(6, groups[1].QuerySelectorAll("input[type=radio]").Length);
        Assert.Equal("Continue", cut.Find("[data-testid=missing-info-continue]").TextContent.Trim());
    }

    [Fact]
    [Trait("Feature", "F39")]
    public void Render_MissingInformationBlock_OpenUntilContinueThenClosedOnTracker()
    {
        MissingInformationPrompt.TryCreate("h", [new MissingInformationQuestionInput("severity", "How much is this affecting your work?", "radio")], out var prompt, out _);
        var tracker = new DraftApprovalTracker();

        var cut = Render<MissingInformationBlock>(p => p.Add(c => c.Request, prompt).Add(c => c.Tracker, tracker));
        Assert.True(tracker.HasOpenQuestions);

        cut.Find("[data-testid=segmented-options] input[type=radio]").Change(true);
        cut.Find("[data-testid=missing-info-continue]").Click();

        Assert.False(tracker.HasOpenQuestions);
    }

    [Fact]
    [Trait("Feature", "F47")]
    public void AppCss_HighlightsLastAboutTwoSecondsAndAreDisabledForReducedMotion()
    {
        var css = File.ReadAllText(FindCss());

        Assert.Contains(".row-highlight { animation: row-fade 1.8s", css);
        Assert.Contains(".field-changed { animation: draft-flash 1.8s", css);
        var reduced = css[css.IndexOf("prefers-reduced-motion", StringComparison.Ordinal)..];
        Assert.Contains(".row-highlight { animation: none; }", css);
        Assert.Contains(".field-changed { animation: none; }", css);
        Assert.NotEmpty(reduced);
    }

    private static string FindCss()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "src", "AgenticUiDemo.Web", "wwwroot", "app.css")))
        {
            dir = dir.Parent;
        }

        return Path.Combine(dir!.FullName, "src", "AgenticUiDemo.Web", "wwwroot", "app.css");
    }
}
