using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting;
using Aspire.Hosting.Testing;

namespace AgenticUiDemo.IntegrationTests;

public class SupportRequestsApiTests
{
    private static object Draft(string title) => new
    {
        title,
        affectedService = "Payroll",
        category = "ServiceUnavailable",
        severity = "High",
        affectedScope = "Team",
        location = "Melbourne",
        description = $"Details for {title}.",
    };

    [Fact]
    [Trait("Feature", "F36")]
    public async Task SupportRequestsApi_CreateListAndRepost_BehavesAsSpecified()
    {
        var ct = TestContext.Current.CancellationToken;
        var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.AgenticUiDemo_AppHost>(ct);
        await using var app = await appHost.BuildAsync(ct);
        await app.StartAsync(ct);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(3));
        await app.ResourceNotifications.WaitForResourceHealthyAsync("support-desk", timeout.Token);
        using var http = app.CreateHttpClient("support-desk");

        // Invalid draft -> 400 with issues, and nothing is created.
        using var invalid = await http.PostAsJsonAsync("/api/support-requests", new { title = "x" }, ct);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var issues = (await invalid.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("issues");
        Assert.True(issues.GetArrayLength() > 0);
        Assert.Empty(await ListIdsAsync(http, ct));

        // Valid drafts -> 201, then visible newest first.
        using var first = await http.PostAsJsonAsync("/api/support-requests", Draft("First problem"), ct);
        Assert.True(first.StatusCode == HttpStatusCode.Created, await first.Content.ReadAsStringAsync(ct));
        var firstId = (await first.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("ticketId").GetString()!;
        Assert.Matches(@"^SUP-\d{4}$", firstId);
        using var second = await http.PostAsJsonAsync("/api/support-requests", Draft("Second problem"), ct);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        var secondId = (await second.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("ticketId").GetString()!;

        var list = await http.GetFromJsonAsync<JsonElement>("/api/support-requests", ct);
        Assert.Equal([secondId, firstId], list.EnumerateArray().Select(t => t.GetProperty("ticketId").GetString()));
        var summary = list[0];
        Assert.Equal("Second problem", summary.GetProperty("title").GetString());
        Assert.Equal("High", summary.GetProperty("severity").GetString());
        Assert.Equal("Submitted", summary.GetProperty("status").GetString());
        Assert.True(summary.TryGetProperty("createdAt", out _));

        // Re-posting the same draft returns the original ticket and adds nothing.
        using var repeat = await http.PostAsJsonAsync("/api/support-requests", Draft("First problem"), ct);
        Assert.Equal(HttpStatusCode.Created, repeat.StatusCode);
        Assert.Equal(firstId, (await repeat.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("ticketId").GetString());
        Assert.Equal(2, (await ListIdsAsync(http, ct)).Count);
    }

    [Fact]
    [Trait("Feature", "F36")]
    public async Task AgentServer_SupportRequestsPath_IsNotServed()
    {
        var ct = TestContext.Current.CancellationToken;
        var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.AgenticUiDemo_AppHost>(ct);
        await using var app = await appHost.BuildAsync(ct);
        await app.StartAsync(ct);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(3));
        await app.ResourceNotifications.WaitForResourceHealthyAsync("agent-server", timeout.Token);
        using var http = app.CreateHttpClient("agent-server");

        // The agent server is the agent and the MCP client only; tickets are served by the support desk.
        using var response = await http.GetAsync("/api/support-requests", ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static async Task<List<string?>> ListIdsAsync(HttpClient http, CancellationToken ct) =>
        (await http.GetFromJsonAsync<JsonElement>("/api/support-requests", ct))
            .EnumerateArray().Select(t => t.GetProperty("ticketId").GetString()).ToList();
}
