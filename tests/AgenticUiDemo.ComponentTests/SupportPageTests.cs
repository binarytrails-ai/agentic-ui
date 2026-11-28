using AgenticUiDemo.Web.Components;
using AgenticUiDemo.Web.Components.Pages;
using Bunit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace AgenticUiDemo.ComponentTests;

public class SupportPageTests : BunitContext
{
    private sealed class FakeEnv(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "Test";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private void Configure(string environment)
    {
        Services.AddHttpClient();
        FakeSupportRequestsClient.Register(this);
        Services.AddSingleton<AgenticUiDemo.Web.State.SupportAgentFactory>();
        Services.AddSingleton<AgenticUiDemo.Web.State.ISupportDraftStore, InMemoryDraftStore>();
        Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        Services.AddSingleton<IHostEnvironment>(new FakeEnv(environment));
    }

     
    [Fact]
    [Trait("Feature", "F45")]
    public void Render_SupportPage_CreateManuallyOpensTraditionalModal()
    {
        Configure("Development");
        JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = Render<Support>();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-testid=create-request]")));

        cut.Find("[data-testid=create-request]").Click();

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-testid=submit-create]")));
    }

    [Fact]
    [Trait("Feature", "F45")]
    public void Render_SupportPage_HeaderHoldsCreateManuallyWithoutNeedHelpStrip()
    {
        Configure("Development");
        JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = Render<Support>();

        var header = cut.Find(".my-requests .section-header");
        Assert.Equal("My requests", header.QuerySelector("h2")!.TextContent);
        Assert.Equal("Track and manage your support requests.", header.QuerySelector(".section-copy")!.TextContent);
        Assert.Equal("+ New request", header.QuerySelector("[data-testid=create-request]")!.TextContent.Trim());
        Assert.Empty(cut.FindAll("[data-testid=need-help]"));
        Assert.Empty(cut.FindAll("[data-testid=ask-agent]"));
    }

    [Fact]
    [Trait("Feature", "F45")]
    public void Render_SupportPage_AgentPanelIsLabelledByItsHeading()
    {
        Configure("Development");
        JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = Render<Support>();

        var aside = cut.Find("aside.assistant-panel");
        Assert.Equal("SERVICE DESK AI", cut.Find("#" + aside.GetAttribute("aria-labelledby")).TextContent);
    }
}
