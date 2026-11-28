using System.Text.RegularExpressions;
using AgenticUiDemo.Web.Components.Pages;
using Bunit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace AgenticUiDemo.ComponentTests;

public class BrandingTests : BunitContext
{
    private sealed class FakeEnv(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "Test";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private IRenderedComponent<Support> RenderSupport()
    {
        Services.AddHttpClient();
        FakeSupportRequestsClient.Register(this);
        Services.AddSingleton<AgenticUiDemo.Web.State.SupportAgentFactory>();
        Services.AddSingleton<AgenticUiDemo.Web.State.ISupportDraftStore, InMemoryDraftStore>();
        Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        Services.AddSingleton<IHostEnvironment>(new FakeEnv("Development"));
        return Render<Support>();
    }

    private static string ReadCss()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null)
        {
            var candidate = Path.Combine(dir, "src", "AgenticUiDemo.Web", "wwwroot", "app.css");
            if (File.Exists(candidate))
            {
                return File.ReadAllText(candidate);
            }

            dir = Path.GetDirectoryName(dir);
        }

        throw new FileNotFoundException("app.css not found");
    }

    [Fact]
    [Trait("Feature", "F28")]
    public void Render_SupportPage_ContainsNoDemoOrientedBranding()
    {
        var cut = RenderSupport();

        Assert.DoesNotContain(".NET", cut.Markup);
        Assert.DoesNotContain("Aspire", cut.Markup, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Agentic Support Experience", cut.Markup, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Feature", "F37")]
    public void Stylesheet_Layout_DefinesLightTokensAndTwoColumnBreakpoint()
    {
        var css = ReadCss();
        var root = Regex.Match(css, @":root\s*\{(?<body>[^}]*)\}").Groups["body"].Value;

        Assert.Contains("--bg: #f5f7fa", root);
        Assert.Contains("--border: #e2e8f0", root);
        Assert.Contains("max-width: 1440px", css);
        Assert.Matches(@"@media \(min-width: 1024px\)\s*\{\s*\.support-layout \{ grid-template-columns: minmax\(0, 60fr\) minmax\(0, 40fr\)", css);
    }

    [Fact]
    [Trait("Feature", "F28")]
    public void Stylesheet_Root_DefinesSharedDesignTokens()
    {
        var css = ReadCss();
        var root = Regex.Match(css, @":root\s*\{(?<body>[^}]*)\}").Groups["body"].Value;

        foreach (var token in new[] { "--space-1", "--space-4", "--radius-md", "--shadow-sm", "--text-sm", "--text-xl", "--primary", "--warning-bg", "--success-bg", "--error-bg", "--neutral-bg" })
        {
            Assert.Contains(token + ":", root);
        }
    }

    [Fact]
    [Trait("Feature", "F28")]
    public void Stylesheet_AppBar_StaysWithinCompactHeight()
    {
        var css = ReadCss();

        var height = Regex.Match(css, @"--appbar-height:\s*(?<v>[\d.]+)rem");
        Assert.True(height.Success);
        Assert.True(double.Parse(height.Groups["v"].Value, System.Globalization.CultureInfo.InvariantCulture) <= 4.0);
        Assert.Contains("min-height: var(--appbar-height)", css);
    }
}
