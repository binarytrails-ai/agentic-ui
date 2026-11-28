using Aspire.Hosting.Testing;
using ModelContextProtocol.Client;

namespace AgenticUiDemo.IntegrationTests;

public class SupportDeskMcpTests
{
    [Fact]
    [Trait("Feature", "F07")]
    public async Task McpEndpoint_ListsAndCallsTools_OverHttp()
    {
        var ct = TestContext.Current.CancellationToken;
        var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.AgenticUiDemo_AppHost>(ct);
        await using var app = await appHost.BuildAsync(ct);
        await app.StartAsync(ct);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(3));
        await app.ResourceNotifications.WaitForResourceHealthyAsync("support-desk", timeout.Token);

        var endpoint = new Uri(app.GetEndpoint("support-desk"), "/mcp");
        await using var client = await McpClient.CreateAsync(
            new HttpClientTransport(new HttpClientTransportOptions { Endpoint = endpoint }),
            cancellationToken: timeout.Token);

        var tools = await client.ListToolsAsync(cancellationToken: timeout.Token);
        Assert.Contains(tools, t => t.Name == "create_support_request");
        Assert.Contains(tools, t => t.Name == "get_support_request");

        var input = new Dictionary<string, object?>
        {
            ["title"] = "Portal login failing",
            ["affectedService"] = "CustomerPortal",
            ["category"] = "AccessIssue",
            ["severity"] = "Medium",
            ["affectedScope"] = "Team",
            ["location"] = "Melbourne",
            ["description"] = "Users cannot sign in to the portal.",
        };
        var created = await client.CallToolAsync(
            "create_support_request", new Dictionary<string, object?> { ["input"] = input }, cancellationToken: timeout.Token);
        Assert.NotEqual(true, created.IsError);
        var createdText = string.Join(' ', created.Content.OfType<ModelContextProtocol.Protocol.TextContentBlock>().Select(b => b.Text));
        Assert.Contains("SUP-", createdText);

        var missing = await client.CallToolAsync(
            "get_support_request", new Dictionary<string, object?> { ["ticketId"] = "SUP-0" }, cancellationToken: timeout.Token);
        var missingText = string.Join(' ', missing.Content.OfType<ModelContextProtocol.Protocol.TextContentBlock>().Select(b => b.Text));
        Assert.Contains("not found", missingText, StringComparison.OrdinalIgnoreCase);
    }
}
