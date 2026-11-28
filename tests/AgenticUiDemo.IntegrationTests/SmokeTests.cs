using Aspire.Hosting.Testing;

namespace AgenticUiDemo.IntegrationTests;

public class SmokeTests
{
    [Fact]
    [Trait("Feature", "F03")]
    public async Task CreateAppHostBuilder_WhenBuilt_DeclaresThreeProjectResources()
    {
        var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.AgenticUiDemo_AppHost>(
            TestContext.Current.CancellationToken);

        var names = appHost.Resources.Select(r => r.Name).ToArray();

        Assert.Contains("web", names);
        Assert.Contains("agent-server", names);
        Assert.Contains("support-desk", names);
    }

    [Fact]
    [Trait("Feature", "F04")]
    public async Task StartAppHost_WhenAllServicesStart_ResourcesBecomeHealthy()
    {
        var ct = TestContext.Current.CancellationToken;
        var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.AgenticUiDemo_AppHost>(ct);
        await using var app = await appHost.BuildAsync(ct);
        await app.StartAsync(ct);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(3));

        foreach (var name in new[] { "support-desk", "agent-server", "web" })
        {
            await app.ResourceNotifications.WaitForResourceHealthyAsync(name, timeout.Token);
        }
    }

    [Fact]
    [Trait("Feature", "F04")]
    public async Task CreateAppHostBuilder_WhenBuilt_WebReferencesAgentServerAndSupportDesk()
    {
        var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.AgenticUiDemo_AppHost>(
            TestContext.Current.CancellationToken);

        var referenced = ReferencedBy(appHost, "web");

        Assert.Contains("agent-server", referenced);
        Assert.Contains("support-desk", referenced);
    }

    [Fact]
    [Trait("Feature", "F04")]
    public async Task CreateAppHostBuilder_WhenBuilt_AgentServerReferencesOnlySupportDesk()
    {
        var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.AgenticUiDemo_AppHost>(
            TestContext.Current.CancellationToken);

        var referenced = ReferencedBy(appHost, "agent-server");

        Assert.Contains("support-desk", referenced);
        Assert.DoesNotContain("web", referenced);
    }

    private static string[] ReferencedBy(IDistributedApplicationTestingBuilder appHost, string resourceName) =>
        appHost.Resources.Single(r => r.Name == resourceName)
            .Annotations.OfType<Aspire.Hosting.ApplicationModel.ResourceRelationshipAnnotation>()
            .Select(a => a.Resource.Name).ToArray();
}
