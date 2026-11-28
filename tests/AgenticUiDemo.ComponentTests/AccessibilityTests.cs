using AgenticUiDemo.Contracts;
using AgenticUiDemo.Web.Components;
using AgenticUiDemo.Web.Components.Pages;
using Bunit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace AgenticUiDemo.ComponentTests;

public class AccessibilityTests : BunitContext
{
    private sealed class FakeEnv : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";
        public string ApplicationName { get; set; } = "Test";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    public AccessibilityTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddHttpClient();
        FakeSupportRequestsClient.Register(this);
        Services.AddSingleton<AgenticUiDemo.Web.State.SupportAgentFactory>();
        Services.AddSingleton<AgenticUiDemo.Web.State.ISupportDraftStore, InMemoryDraftStore>();
        Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        Services.AddSingleton<IHostEnvironment>(new FakeEnv());
    }

    [Fact]
    [Trait("Feature", "F22")]
    public void Render_SupportPage_HasSkipLinkTargetingMainLandmark()
    {
        var cut = Render<Support>();

        var skip = cut.Find("a.skip-link");
        Assert.Equal("#main-content", skip.GetAttribute("href"));
        Assert.Equal("main", cut.Find("#main-content").TagName.ToLowerInvariant());
    }

    [Fact]
    [Trait("Feature", "F22")]
    public void Render_SupportPage_HeadingLevelsHaveNoGaps()
    {
        var cut = Render<Support>();

        var levels = cut.FindAll("h1,h2,h3,h4,h5,h6").Select(h => int.Parse(h.TagName.Substring(1))).ToList();
        Assert.Equal(1, levels[0]);
        for (var i = 1; i < levels.Count; i++)
        {
            Assert.True(levels[i] - levels[i - 1] <= 1, $"Heading jump at index {i}: h{levels[i - 1]} -> h{levels[i]}");
        }
    }
}
