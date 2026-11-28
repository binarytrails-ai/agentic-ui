using System.Net;
using System.Net.Http.Json;
using AgenticUiDemo.Contracts;
using AgenticUiDemo.Web.State;

namespace AgenticUiDemo.ComponentTests;

public class SupportRequestsClientTests
{
    private static readonly SupportRequestDraft Draft = new(
        "Payroll down", SupportService.Payroll, SupportCategory.ServiceUnavailable, SupportSeverity.High,
        AffectedScope.Team, "Melbourne", "Cannot run payroll.");

    [Fact]
    [Trait("Feature", "F36")]
    public async Task ListAsync_ServerReturnsSummaries_ReturnsThemInOrder()
    {
        var created = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        var summaries = new[]
        {
            new SupportTicketSummary("SUP-1043", "B", SupportRequestStatus.Submitted, SupportSeverity.Low, created),
            new SupportTicketSummary("SUP-1042", "A", SupportRequestStatus.Submitted, SupportSeverity.High, created),
        };
        var client = new SupportDeskRequestsClient(new StubFactory(_ => Json(HttpStatusCode.OK, summaries)));

        var result = await client.ListAsync(TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.Equal(["SUP-1043", "SUP-1042"], result.Tickets.Select(t => t.TicketId));
    }

    [Fact]
    [Trait("Feature", "F36")]
    public async Task ListAsync_ServerUnavailable_ReturnsSafeFailure()
    {
        var client = new SupportDeskRequestsClient(new StubFactory(_ => throw new HttpRequestException("boom")));

        var result = await client.ListAsync(TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Equal(SupportDeskRequestsClient.ListFailureMessage, result.Message);
    }

    [Fact]
    [Trait("Feature", "F36")]
    public async Task CreateAsync_Created_ReturnsResult()
    {
        var body = new CreateSupportRequestResult("SUP-1042", "Submitted", DateTimeOffset.UtcNow, "ok");
        var client = new SupportDeskRequestsClient(new StubFactory(r =>
        {
            Assert.Equal(HttpMethod.Post, r.Method);
            return Json(HttpStatusCode.Created, body);
        }));

        var result = await client.CreateAsync(Draft, TestContext.Current.CancellationToken);

        Assert.True(result.Success);
        Assert.Equal("SUP-1042", result.Created!.TicketId);
    }

    [Fact]
    [Trait("Feature", "F36")]
    public async Task CreateAsync_BadRequest_ReturnsValidationIssues()
    {
        var issues = new SupportValidationResult([new SupportValidationIssue(SupportFieldNames.Title, "required", "Title is required.", ValidationSeverity.Error)]);
        var client = new SupportDeskRequestsClient(new StubFactory(_ => Json(HttpStatusCode.BadRequest, issues)));

        var result = await client.CreateAsync(new SupportRequestDraft(), TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Single(result.Issues);
    }

    [Fact]
    [Trait("Feature", "F36")]
    public async Task CreateAsync_ServiceUnavailable_ReturnsServerMessage()
    {
        var client = new SupportDeskRequestsClient(new StubFactory(_ =>
            Json(HttpStatusCode.ServiceUnavailable, new { message = "Ticket system down." })));

        var result = await client.CreateAsync(Draft, TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Equal("Ticket system down.", result.Message);
    }

    [Fact]
    [Trait("Feature", "F36")]
    public async Task RefreshAsync_ListSucceeds_UpdatesRequestsAndRaisesChanged()
    {
        var summary = new SupportTicketSummary("SUP-1042", "A", SupportRequestStatus.Submitted, SupportSeverity.High, DateTimeOffset.UtcNow);
        var store = new SupportRequestsStore(new StubFactory(_ => Json(HttpStatusCode.OK, new[] { summary })).AsClient());
        var changed = 0;
        store.Changed += () => changed++;

        await store.RefreshAsync(TestContext.Current.CancellationToken);
        store.MarkCreated("SUP-1042");

        Assert.Equal("SUP-1042", Assert.Single(store.Requests).TicketId);
        Assert.Equal("SUP-1042", store.LastCreatedId);
        Assert.Equal(2, changed);
    }

    [Fact]
    [Trait("Feature", "F36")]
    public async Task RefreshAsync_ListFails_KeepsPreviousRequestsAndSetsError()
    {
        var fail = false;
        var summary = new SupportTicketSummary("SUP-1042", "A", SupportRequestStatus.Submitted, SupportSeverity.High, DateTimeOffset.UtcNow);
        var store = new SupportRequestsStore(new StubFactory(_ => fail
            ? throw new HttpRequestException("boom")
            : Json(HttpStatusCode.OK, new[] { summary })).AsClient());
        await store.RefreshAsync(TestContext.Current.CancellationToken);

        fail = true;
        await store.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.Single(store.Requests);
        Assert.Equal(SupportDeskRequestsClient.ListFailureMessage, store.ErrorMessage);
    }

    private static HttpResponseMessage Json<T>(HttpStatusCode status, T body) =>
        new(status) { Content = JsonContent.Create(body, options: new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)) };

    private sealed class StubFactory(Func<HttpRequestMessage, HttpResponseMessage> respond) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new Handler(respond)) { BaseAddress = new Uri("http://support-desk") };

        public ISupportRequestsClient AsClient() => new SupportDeskRequestsClient(this);

        private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
                Task.FromResult(respond(request));
        }
    }
}
