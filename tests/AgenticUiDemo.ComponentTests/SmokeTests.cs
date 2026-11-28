using AgenticUiDemo.Web.Components;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace AgenticUiDemo.ComponentTests;

public class SmokeTests : BunitContext
{
    [Fact]
    [Trait("Feature", "F03")]
    public void Render_RoutesWithoutMatch_ShowsNotFoundMessage()
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo("/no-such-page");

        var cut = Render<Routes>();

        Assert.Contains("Page not found.", cut.Markup);
    }
}
