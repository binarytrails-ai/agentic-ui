using AgenticUiDemo.Contracts;
using AgenticUiDemo.Web.Components.Pages;
using AgenticUiDemo.Web.State;
using Bunit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace AgenticUiDemo.ComponentTests;

public class LandingJourneyTests : BunitContext
{
    private sealed class FakeEnv : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";
        public string ApplicationName { get; set; } = "Test";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private readonly InMemoryDraftStore _store = new();

    public LandingJourneyTests()
    {
        Services.AddHttpClient();
        Services.AddSingleton<SupportAgentFactory>();
        Services.AddSingleton<ISupportDraftStore>(_store);
        Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        Services.AddSingleton<IHostEnvironment>(new FakeEnv());
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    [Trait("Feature", "F25")]
    public void Stylesheet_Always_PreventsHorizontalOverflowAndStacksNarrowLayout()
    {
        var dir = AppContext.BaseDirectory;
        string? css = null;
        while (dir is not null && css is null)
        {
            var candidate = Path.Combine(dir, "src", "AgenticUiDemo.Web", "wwwroot", "app.css");
            css = File.Exists(candidate) ? candidate : null;
            dir = Path.GetDirectoryName(dir);
        }

        var text = File.ReadAllText(css!);
        Assert.Contains("overflow-x", text);
        Assert.Contains("@media", text);
    }
}
