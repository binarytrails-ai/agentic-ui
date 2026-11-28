using System.Text.Json;
using AgenticUiDemo.Web.Components;
using AgenticUiDemo.Web.Components.Agent;
using AgenticUiDemo.Web.State;
using Bunit;

namespace AgenticUiDemo.ComponentTests;

public class AssistantRenderersTests : BunitContext
{
    [Fact]
    [Trait("Feature", "F17")]
    public void Render_AgentActivityCard_ShowsDonePendingAndActiveSteps()
    {
        var activity = new AgentActivity("Understanding the issue",
        [
            new ActivityStep("Identified affected service", ActivityStepState.Done),
            new ActivityStep("Checking required information", ActivityStepState.Active),
            new ActivityStep("Preparing the request", ActivityStepState.Pending),
        ]);

        var cut = Render<AgentActivityCard>(p => p.Add(c => c.Activity, activity));

        Assert.Equal("polite", cut.Find("ol").GetAttribute("aria-live"));
        Assert.Single(cut.FindAll("li.activity-step-done"));
        Assert.Equal("step", cut.Find("li.activity-step-active").GetAttribute("aria-current"));
        Assert.Contains("✓", cut.Find("li.activity-step-done").TextContent);
        Assert.Contains("○", cut.Find("li.activity-step-pending").TextContent);
    }

    [Fact]
    [Trait("Feature", "F17")]
    public void Render_AgentActivityCard_ModelMarkupIsEncoded()
    {
        var activity = new AgentActivity("<b>x</b>", [new ActivityStep("<script>alert(1)</script>", ActivityStepState.Done)]);

        var cut = Render<AgentActivityCard>(p => p.Add(c => c.Activity, activity));

        Assert.Empty(cut.FindAll("script"));
        Assert.Empty(cut.FindAll("b"));
    }

    [Fact]
    [Trait("Feature", "F17")]
    public void TryParse_ValidAndInvalidContent_ParsesOnlyTypedSteps()
    {
        using var valid = JsonDocument.Parse("""{"title":"Submitting","steps":[{"label":"Approved","state":"done"},{"label":"Creating","state":"bogus"},{"state":"done"}]}""");
        using var invalid = JsonDocument.Parse("\"just text\"");

        var parsed = AgentActivity.TryParse(valid.RootElement);

        Assert.NotNull(parsed);
        Assert.Equal("Submitting", parsed.Title);
        Assert.Equal([ActivityStepState.Done, ActivityStepState.Pending], parsed.Steps.Select(s => s.State));
        Assert.Null(AgentActivity.TryParse(invalid.RootElement));
        Assert.Null(AgentActivity.TryParse(null));
    }

    [Fact]
    [Trait("Feature", "F17")]
    public void Render_NotificationCard_ErrorIsAssertiveAndSuccessIsPolite()
    {
        var error = Render<NotificationCard>(p => p.Add(c => c.Notification, new SupportNotification(NotificationVariant.Error, "Failed")));
        var success = Render<NotificationCard>(p => p.Add(c => c.Notification, new SupportNotification(NotificationVariant.Success, "Done")));

        Assert.Equal("assertive", error.Find("[data-testid=notification]").GetAttribute("aria-live"));
        Assert.Equal("polite", success.Find("[data-testid=notification]").GetAttribute("aria-live"));
    }

    [Fact]
    [Trait("Feature", "F17")]
    public void Render_SupportSummaryCard_ShowsProvidedAndMissingValues()
    {
        var state = new AgenticUiDemo.Contracts.SupportRequestState { Title = "Payroll down" };

        var cut = Render<SupportSummaryCard>(p => p.Add(c => c.State, state));

        Assert.Contains("Payroll down", cut.Markup);
        Assert.Contains("Not provided", cut.Markup);
    }

    [Fact]
    [Trait("Feature", "F17")]
    public void Constants_SupportAgentPanel_MatchSpecText()
    {
        Assert.Equal("Describe your issue, and I’ll help you create the right support request.", SupportAgentPanel.InitialMessage);
        Assert.Equal("Describe the issue...", SupportAgentPanel.Placeholder);
    }
}
