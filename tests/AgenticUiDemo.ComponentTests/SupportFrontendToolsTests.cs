using AgenticUiDemo.Contracts;
using AgenticUiDemo.Web.Components;
using AgenticUiDemo.Web.State;
using Bunit;
using Microsoft.AspNetCore.Components.AI;
using Microsoft.Extensions.AI;

namespace AgenticUiDemo.ComponentTests;

public class SupportFrontendToolsTests : BunitContext
{
    private readonly SupportToolSurface _surface = new();
    private readonly SupportFrontendTools _tools;

    public SupportFrontendToolsTests()
    {
        _tools = new SupportFrontendTools(_surface);
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private static MissingInformationQuestionInput Q(string field, string control, string question = "Question?") => new(field, question, control);

    private static Dictionary<string, object?> SeverityScopeArguments() => new()
    {
        ["heading"] = "<b>Quick questions</b>",
        ["questions"] = new List<Dictionary<string, object?>>
        {
            new() { ["field"] = "severity", ["question"] = "How much is this affecting your work?", ["controlType"] = "radio" },
            new() { ["field"] = "affectedScope", ["question"] = "Who is affected?", ["controlType"] = "radio" },
        },
    };

    [Fact]
    [Trait("Feature", "F40")]
    public void CreateFunctions_Always_RegistersNotificationAsToolAndQuestionsAsUIAction()
    {
        Assert.Equal(["show_notification"], _tools.CreateFunctions().Select(f => f.Name));
        Assert.Equal(["request_missing_information"], _tools.CreateUIActions().Select(f => f.Name));
    }

    [Fact]
    [Trait("Feature", "F40")]
    public void RequestMissingInformation_ValidQuestionsWithAnswers_ReturnsTheAnswersOnce()
    {
        _surface.ProvideAnswers(new MissingInformationAnswers([new MissingInformationAnswer("severity", "High")], "Impact: Some work is blocked"));

        var result = _tools.RequestMissingInformation("Details", [Q("severity", "radio"), Q("location", "shortText"), Q("affectedService", "select")]);

        Assert.True(result.Success);
        Assert.Equal([("severity", "High")], result.Answers.Select(a => (a.Field, a.Value)));
        Assert.Null(_surface.TakeAnswers());
    }

    [Fact]
    [Trait("Feature", "F40")]
    public void RequestMissingInformation_ValidQuestionsWithoutAnswers_ReportsNotAnswered()
    {
        var result = _tools.RequestMissingInformation("Details", [Q("severity", "radio")]);

        Assert.False(result.Success);
        Assert.Empty(result.Answers);
    }

    [Theory]
    [InlineData("unknownField", "shortText")]
    [InlineData("title", "datePicker")]
    [InlineData("severity", "shortText")]
    [InlineData("title", "radio")]
    [InlineData("contactEmail", "shortText")]
    [Trait("Feature", "F40")]
    public void RequestMissingInformation_InvalidFieldOrControl_IsRejected(string field, string control)
    {
        Assert.False(_tools.RequestMissingInformation("x", [Q(field, control)]).Success);
    }

    [Fact]
    [Trait("Feature", "F40")]
    public void RequestMissingInformation_WrongQuestionCountOrDuplicateField_IsRejected()
    {
        Assert.False(_tools.RequestMissingInformation("x", []).Success);
        Assert.False(_tools.RequestMissingInformation("x", null).Success);
        Assert.False(_tools.RequestMissingInformation("x", [Q("title", "shortText"), Q("location", "shortText"), Q("description", "longText"), Q("criticalJustification", "longText")]).Success);
        Assert.False(_tools.RequestMissingInformation("x", [Q("title", "shortText"), Q("title", "shortText")]).Success);
    }

    [Fact]
    [Trait("Feature", "F40")]
    public void TryCreate_SeverityAndScope_UseConversationalFrontendOptions()
    {
        MissingInformationPrompt.TryCreate("h", [Q("severity", "radio"), Q("affectedScope", "radio")], out var prompt, out _);

        Assert.Equal(["I can continue working", "Some work is blocked", "I can't work"], prompt.Questions[0].Options.Select(o => o.Label));
        Assert.Equal(["Medium", "High", "Critical"], prompt.Questions[0].Options.Select(o => o.Value));
        Assert.Equal(
            ["Just me", "A few people", "My team", "Our office", "Everyone in the organisation", "Customers"],
            prompt.Questions[1].Options.Select(o => o.Label));
    }

    [Theory]
    [InlineData("information", true)]
    [InlineData("Warning", true)]
    [InlineData("critical", false)]
    [InlineData("7", false)]
    [Trait("Feature", "F16")]
    public void ShowNotification_Variant_IsValidated(string variant, bool accepted)
    {
        var result = _tools.ShowNotification(variant, "Hello");

        Assert.Equal(accepted, result.Success);
        Assert.Equal(accepted, _surface.Notification is not null);
    }

    private IRenderedComponent<MissingInformationBlock> RenderCard(Action<MissingInformationAnswers>? onContinue = null)
    {
        MissingInformationPrompt.TryCreate("Quick questions", [Q("severity", "radio", "How much is this affecting your work?"), Q("affectedScope", "radio", "Who is affected?")], out var prompt, out _);
        return Render<MissingInformationBlock>(p => p
            .Add(c => c.Request, prompt)
            .Add(c => c.OnContinue, a => onContinue?.Invoke(a)));
    }

    [Fact]
    [Trait("Feature", "F40")]
    public void Render_MissingInformationBlock_ContinueIsDisabledUntilEveryQuestionIsAnswered()
    {
        var cut = RenderCard();
        Assert.True(cut.Find("[data-testid=missing-info-continue]").HasAttribute("disabled"));

        cut.FindAll("input[type=radio]")[0].Change("Medium");
        Assert.True(cut.Find("[data-testid=missing-info-continue]").HasAttribute("disabled"));

        cut.FindAll("fieldset")[1].QuerySelectorAll("input[type=radio]")[0].Change("OneUser");
        Assert.False(cut.Find("[data-testid=missing-info-continue]").HasAttribute("disabled"));
    }

    [Fact]
    [Trait("Feature", "F40")]
    public void Continue_AllAnswered_RaisesStructuredMessageOnceAndLocksTheCard()
    {
        var raised = new List<MissingInformationAnswers>();
        var cut = RenderCard(raised.Add);
        cut.FindAll("fieldset")[0].QuerySelectorAll("input[type=radio]")[1].Change("High");
        cut.FindAll("fieldset")[1].QuerySelectorAll("input[type=radio]")[0].Change("OneUser");

        cut.Find("[data-testid=missing-info-continue]").Click();

        var answers = Assert.Single(raised);
        Assert.Equal("Impact: Some work is blocked · Affected: Just me", answers.Message);
        Assert.Equal([("severity", "High"), ("affectedScope", "OneUser")], answers.Answers.Select(a => (a.Field, a.Value)));
        Assert.Empty(cut.FindAll("[data-testid=missing-info-continue]"));
        Assert.All(cut.FindAll("fieldset"), f => Assert.True(f.HasAttribute("disabled")));
        Assert.Equal("Impact: Some work is blocked · Affected: Just me", cut.Find("[data-testid=missing-info-summary]").TextContent);
    }


}
