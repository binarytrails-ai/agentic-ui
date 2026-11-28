using AgenticUiDemo.Contracts;
using AgenticUiDemo.SupportDeskService;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgenticUiDemo.UnitTests;

[Collection("SupportTelemetry")]
public class SupportTicketStoreTests
{
    private static SupportRequestSubmission Submission(string title = "Payroll down") => new(
        title, SupportService.Payroll, SupportCategory.ServiceUnavailable, SupportSeverity.High,
        AffectedScope.Team, "Melbourne", "Payroll cannot be opened.", null);

    private static CreateSupportRequestInput Input(string title = "Payroll down", string? key = null) => new(
        title, "Payroll", "ServiceUnavailable", "High", "Team", "Melbourne", "Payroll cannot be opened.",
                null, key);

    private static SupportRequestTools Tools(ISupportTicketStore? store = null) =>
        new(new SupportTicketService(store ?? new InMemorySupportTicketStore(), NullLogger<SupportTicketService>.Instance));

    [Fact]
    [Trait("Feature", "F07")]
    public void Create_WhenCalledConcurrently_ProducesUniqueMonotonicIds()
    {
        var store = new InMemorySupportTicketStore();

        var ids = Enumerable.Range(0, 200).AsParallel()
            .Select(n => store.Create(Submission($"Ticket {n}")).Ticket.TicketId)
            .ToList();

        Assert.Equal(200, ids.Distinct().Count());
        var numbers = ids.Select(id => int.Parse(id["SUP-".Length..])).OrderBy(n => n).ToList();
        Assert.Equal(Enumerable.Range(InMemorySupportTicketStore.FirstTicketNumber, 200), numbers);
    }

    [Fact]
    [Trait("Feature", "F07")]
    public void Create_FirstTicket_UsesSupPrefixedId()
    {
        var result = new InMemorySupportTicketStore().Create(Submission());

        Assert.Equal("SUP-1042", result.Ticket.TicketId);
        Assert.False(result.IsDuplicate);
    }

    [Fact]
    [Trait("Feature", "F07")]
    public void Create_WithSameContent_ReturnsOriginalTicket()
    {
        var store = new InMemorySupportTicketStore();
        var first = store.Create(Submission());

        var second = store.Create(Submission(" PAYROLL DOWN "));

        Assert.True(second.IsDuplicate);
        Assert.Equal(first.Ticket.TicketId, second.Ticket.TicketId);
    }

    [Fact]
    [Trait("Feature", "F07")]
    public void Create_WithSameIdempotencyKeyAndDifferentContent_ReturnsOriginalTicket()
    {
        var store = new InMemorySupportTicketStore();
        var first = store.Create(Submission("One"), "key-1");

        var second = store.Create(Submission("Two"), "key-1");

        Assert.True(second.IsDuplicate);
        Assert.Equal(first.Ticket.TicketId, second.Ticket.TicketId);
    }

    [Fact]
    [Trait("Feature", "F07")]
    public void CreateSupportRequest_WithInvalidInput_ReturnsValidationFailedWithoutTicket()
    {
        var store = new InMemorySupportTicketStore();
        var input = Input() with { Title = "", Severity = "Banana" };

        var result = Tools(store).CreateSupportRequest(input);

        Assert.Equal(SupportRequestTools.ValidationFailedStatus, result.Status);
        Assert.Equal(string.Empty, result.TicketId);
        Assert.Contains("severity", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Null(store.Get("SUP-1042"));
    }

    [Fact]
    [Trait("Feature", "F07")]
    public void CreateSupportRequest_WithCriticalAndNoJustification_IsRejected()
    {
        var result = Tools().CreateSupportRequest(Input() with { Severity = "Critical" });

        Assert.Equal(SupportRequestTools.ValidationFailedStatus, result.Status);
    }

    [Fact]
    [Trait("Feature", "F07")]
    public void CreateSupportRequest_WithValidInput_ReturnsSubmittedTicketAndGetFindsIt()
    {
        var tools = Tools();

        var created = tools.CreateSupportRequest(Input());
        var found = tools.GetSupportRequest(created.TicketId);

        Assert.Equal("Submitted", created.Status);
        Assert.True(found.Found);
        Assert.Equal("Payroll down", found.Ticket!.Request.Title);
    }

    [Fact]
    [Trait("Feature", "F07")]
    public void GetSupportRequest_WithUnknownId_ReturnsNotFound()
    {
        var result = Tools().GetSupportRequest("SUP-9999");

        Assert.False(result.Found);
        Assert.Null(result.Ticket);
    }

    [Fact]
    [Trait("Feature", "F26")]
    public void CreateSupportRequestInput_ReducedFieldSet_HasNoRemovedFields()
    {
        var names = typeof(CreateSupportRequestInput).GetProperties().Select(p => p.Name).ToList();
        Assert.DoesNotContain(names, n => n is "BusinessImpact" or "ContactEmail" or "ErrorDetails");

        var result = Tools().CreateSupportRequest(Input());

        Assert.StartsWith("SUP-", result.TicketId);
    }
}
