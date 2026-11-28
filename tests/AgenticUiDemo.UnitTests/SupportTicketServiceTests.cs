using AgenticUiDemo.Contracts;
using AgenticUiDemo.SupportDeskService;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgenticUiDemo.UnitTests;

[Collection("SupportTelemetry")]
public class SupportTicketServiceTests
{
    private static readonly SupportRequestDraft ReadyDraft = new(
        "Payroll application unavailable", SupportService.Payroll, SupportCategory.ServiceUnavailable, SupportSeverity.High,
        AffectedScope.Office, null, "Users receive HTTP 503.");

    private static SupportTicketService Service(ISupportTicketStore? store = null) =>
        new(store ?? new InMemorySupportTicketStore(), NullLogger<SupportTicketService>.Instance);

    [Fact]
    [Trait("Feature", "F36")]
    public void Create_IncompleteDraft_ReturnsBlockingIssuesAndStoresNothing()
    {
        var store = new InMemorySupportTicketStore();

        var outcome = Service(store).Create(new SupportRequestDraft(Title: "Only a title"));

        Assert.False(outcome.IsCreated);
        Assert.NotEmpty(outcome.Issues);
        Assert.All(outcome.Issues, i => Assert.NotEqual(ValidationSeverity.Info, i.Severity));
        Assert.Empty(store.List());
    }

    [Fact]
    [Trait("Feature", "F36")]
    public void Create_UnknownEnumText_ReportsInvalidValueForThatField()
    {
        var outcome = Service().Create(new CreateSupportRequestInput(
            "Payroll down", "NotAService", "ServiceUnavailable", "High", "Team", null, "Payroll cannot be opened.", null));

        Assert.Contains(outcome.Issues, i =>
            i.Field == SupportFieldNames.AffectedService && i.Code == SupportRequestValidator.InvalidEnumCode);
    }

    [Fact]
    [Trait("Feature", "F36")]
    public void Create_ReadyDraftWithoutLocation_StoresTicketWithDefaultLocation()
    {
        var outcome = Service().Create(ReadyDraft);

        Assert.True(outcome.IsCreated);
        Assert.False(outcome.IsDuplicate);
        Assert.Equal(SupportTicketService.DefaultLocation, outcome.Ticket!.Request.Location);
    }

    [Fact]
    [Trait("Feature", "F36")]
    public void Create_SameContentTwice_ReturnsOriginalTicketAsDuplicate()
    {
        var service = Service();
        var first = service.Create(ReadyDraft);

        var second = service.Create(ReadyDraft with { Title = "  Payroll application unavailable  " });

        Assert.True(second.IsDuplicate);
        Assert.Equal(first.Ticket!.TicketId, second.Ticket!.TicketId);
    }

    [Fact]
    [Trait("Feature", "F36")]
    public void ListSupportRequests_TicketCreatedThroughRestPath_IsVisibleToMcpTools()
    {
        var service = Service();
        var tools = new SupportRequestTools(service);

        var created = service.Create(ReadyDraft);

        var listed = Assert.Single(tools.ListSupportRequests().Tickets);
        Assert.Equal(created.Ticket!.TicketId, listed.TicketId);
        Assert.True(tools.GetSupportRequest(created.Ticket.TicketId).Found);
    }

    [Fact]
    [Trait("Feature", "F36")]
    public void Get_UnknownId_ReturnsNotFound()
    {
        var lookup = Service().Get("SUP-0");

        Assert.False(lookup.Found);
        Assert.Null(lookup.Ticket);
    }
}
