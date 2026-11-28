using System.Net;
using System.Text.Json;
using AgenticUiDemo.Contracts;
using AgenticUiDemo.Web.Components;
using AgenticUiDemo.Web.State;
using Bunit;
using Microsoft.Extensions.DependencyInjection;

namespace AgenticUiDemo.ComponentTests;

public class TicketCreatedCardTests : BunitContext
{
    private static readonly DateTimeOffset Created = new(2026, 12, 1, 18, 42, 0, TimeSpan.Zero);

    private sealed class FakeLookup(SupportTicketLookup result) : ISupportRequestsClient
    {
        public List<string> Requested { get; } = [];

        public Task<SupportTicketLookup> GetAsync(string ticketId, CancellationToken cancellationToken = default)
        {
            Requested.Add(ticketId);
            return Task.FromResult(result);
        }

        public Task<SupportListResult> ListAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<SupportCreateResult> CreateAsync(SupportRequestDraft draft, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private static SupportTicket Ticket() => new("SUP-1042", SupportRequestStatus.Submitted, Created, new SupportRequestSubmission(
        "Payroll down", SupportService.Payroll, SupportCategory.ServiceUnavailable, SupportSeverity.High, AffectedScope.Team,
        "Melbourne", "Cannot run payroll.", null));

    private (IRenderedComponent<TicketCreatedCard> Cut, FakeLookup Lookup) RenderCard(SupportTicketLookup? lookup = null, Action? startNew = null)
    {
        var fake = new FakeLookup(lookup ?? new SupportTicketLookup(true, "SUP-1042", Ticket(), "found"));
        Services.AddSingleton<ISupportRequestsClient>(fake);
        var cut = Render<TicketCreatedCard>(p =>
        {
            p.Add(c => c.TicketId, "SUP-1042");
            p.Add(c => c.Title, "Payroll down");
            p.Add(c => c.Severity, SupportSeverity.High);
            p.Add(c => c.CreatedAt, Created);
            p.Add(c => c.OnStartNew, () => startNew?.Invoke());
        });
        return (cut, fake);
    }

    [Fact]
    [Trait("Feature", "F19")]
    public void Render_Card_ShowsRealTicketDetails()
    {
        var (cut, _) = RenderCard();

        Assert.Equal("SUP-1042", cut.Find("[data-testid=ticket-id]").TextContent);
        Assert.Equal("Payroll down", cut.Find("[data-testid=ticket-title]").TextContent);
        Assert.Equal("High", cut.Find("[data-testid=ticket-severity]").TextContent);
        Assert.Equal("Submitted", cut.Find("[data-testid=ticket-status]").TextContent);
        Assert.Equal("1 December 2026, 6:42 PM UTC", cut.Find("[data-testid=ticket-created]").TextContent);
    }

    [Fact]
    [Trait("Feature", "F19")]
    public void CopyTicketId_Clicked_InvokesFixedHelperWithTicketId()
    {
        JSInterop.Setup<bool>("supportFlow.copyText", "SUP-1042").SetResult(true);
        var (cut, _) = RenderCard();

        cut.Find("[data-testid=copy-ticket-id]").Click();

        Assert.Equal("Ticket ID copied.", cut.Find("[data-testid=ticket-message]").TextContent);
        JSInterop.VerifyInvoke("supportFlow.copyText");
    }

    [Fact]
    [Trait("Feature", "F19")]
    public void CopyTicketId_ClipboardDenied_ShowsFallbackMessage()
    {
        JSInterop.Setup<bool>("supportFlow.copyText", "SUP-1042").SetResult(false);
        var (cut, _) = RenderCard();

        cut.Find("[data-testid=copy-ticket-id]").Click();

        Assert.Contains("Could not copy", cut.Find("[data-testid=ticket-message]").TextContent);
    }

    [Fact]
    [Trait("Feature", "F19")]
    public void ViewDetails_Clicked_LoadsStoredTicketThroughLookup()
    {
        var (cut, lookup) = RenderCard();

        cut.Find("[data-testid=view-details]").Click();

        Assert.Equal(["SUP-1042"], lookup.Requested);
        Assert.Contains("Cannot run payroll.", cut.Find("[data-testid=ticket-details]").TextContent);
    }

    [Fact]
    [Trait("Feature", "F19")]
    public void ViewDetails_LookupFails_ShowsMessageWithoutDetails()
    {
        var (cut, _) = RenderCard(new SupportTicketLookup(false, "SUP-1042", null, "Support request not found."));

        cut.Find("[data-testid=view-details]").Click();

        Assert.Empty(cut.FindAll("[data-testid=ticket-details]"));
        Assert.Equal("Support request not found.", cut.Find("[data-testid=ticket-message]").TextContent);
    }

    [Fact]
    [Trait("Feature", "F19")]
    public void StartNewRequest_Clicked_RaisesCallback()
    {
        var raised = 0;
        var (cut, _) = RenderCard(startNew: () => raised++);

        cut.Find("[data-testid=start-new-request]").Click();

        Assert.Equal(1, raised);
    }

    [Fact]
    [Trait("Feature", "F19")]
    public async Task GetAsync_AgentServerReturnsTicket_DeserializesLookup()
    {
        var json = JsonSerializer.Serialize(new SupportTicketLookup(true, "SUP-1042", Ticket(), "found"), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var lookup = new SupportDeskRequestsClient(new StubFactory(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") }));

        var result = await lookup.GetAsync("SUP-1042", Xunit.TestContext.Current.CancellationToken);

        Assert.True(result.Found);
        Assert.Equal(SupportSeverity.High, result.Ticket!.Request.Severity);
    }

    [Fact]
    [Trait("Feature", "F19")]
    public async Task GetAsync_AgentServerUnavailable_ReturnsNotFoundWithSafeMessage()
    {
        var lookup = new SupportDeskRequestsClient(new StubFactory(_ => throw new HttpRequestException("boom")));

        var result = await lookup.GetAsync("SUP-1042", Xunit.TestContext.Current.CancellationToken);

        Assert.False(result.Found);
        Assert.Equal(SupportDeskRequestsClient.FailureMessage, result.Message);
    }

    private sealed class StubFactory(Func<HttpRequestMessage, HttpResponseMessage> respond) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new Handler(respond)) { BaseAddress = new Uri("http://support-desk") };

        private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
                Task.FromResult(respond(request));
        }
    }
}
