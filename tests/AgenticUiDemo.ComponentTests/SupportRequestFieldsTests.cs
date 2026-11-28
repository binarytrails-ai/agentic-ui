using AgenticUiDemo.Contracts;
using AgenticUiDemo.Web.Components.Shared;
using Bunit;

namespace AgenticUiDemo.ComponentTests;

public class SupportRequestFieldsTests : BunitContext
{
    public SupportRequestFieldsTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    private IRenderedComponent<SupportRequestFields> RenderFields(SupportRequestState? state = null, bool showAll = false) =>
        Render<SupportRequestFields>(p =>
        {
            p.Add(c => c.State, state ?? new SupportRequestState());
            p.Add(c => c.ShowAllErrors, showAll);
        });

    [Fact]
    [Trait("Feature", "F38")]
    public void Render_NewFields_DefaultsLocationToMelbourne()
    {
        var cut = RenderFields();

        Assert.Equal("Melbourne", cut.Find("#field-location").GetAttribute("value"));
    }

    [Fact]
    [Trait("Feature", "F38")]
    public void Render_Fields_ListSpecOptionSets()
    {
        var cut = RenderFields();

        var scope = cut.FindAll("#field-scope option").Select(o => o.TextContent).ToList();
        Assert.Equal(["Select a scope", "One user", "Multiple users", "Team", "Office", "Organisation-wide", "Customer-facing"], scope);
        Assert.Contains("Identity and Access", cut.FindAll("#field-service option").Select(o => o.TextContent));
        Assert.Equal(8, cut.FindAll("#field-category option").Count - 1);
    }

    [Fact]
    [Trait("Feature", "F38")]
    public void Render_ShowAllErrors_ShowsAssociatedErrors()
    {
        var cut = RenderFields(showAll: true);

        Assert.Contains("Title is required.", cut.Find("#error-title").TextContent);
        Assert.Equal("error-title", cut.Find("#field-title").GetAttribute("aria-describedby"));
        Assert.Equal("true", cut.Find("#field-title").GetAttribute("aria-invalid"));
    }

    [Fact]
    [Trait("Feature", "F38")]
    public void Render_Fields_EachControlHasAnAssociatedLabel()
    {
        var state = new SupportRequestState { Severity = SupportSeverity.Critical };
        var cut = RenderFields(state);

        foreach (var control in cut.FindAll("input, select, textarea"))
        {
            Assert.NotEmpty(cut.FindAll($"label[for='{control.Id}']"));
        }
    }

    [Fact]
    [Trait("Feature", "F38")]
    public void Edit_Field_MarksUserConfirmedAndClearsSuggestion()
    {
        var state = new SupportRequestState();
        state.AiSuggestedFields.Add("title");
        var cut = RenderFields(state);

        cut.Find("#field-title").Change("New title");

        Assert.Contains("title", state.UserConfirmedFields);
        Assert.DoesNotContain("title", state.AiSuggestedFields);
    }

}
