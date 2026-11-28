using AgenticUiDemo.Contracts;
using AgenticUiDemo.SupportDeskService;

namespace AgenticUiDemo.UnitTests;

public class SupportTicketListTests
{
    private static SupportRequestSubmission Submission(string title) => new(
        title, SupportService.Payroll, SupportCategory.ServiceUnavailable, SupportSeverity.High,
        AffectedScope.Team, "Melbourne", $"Description for {title}", null);

    [Fact]
    [Trait("Feature", "F36")]
    public void List_MultipleTickets_ReturnsNewestFirst()
    {
        var store = new InMemorySupportTicketStore(new FixedTime(DateTimeOffset.UnixEpoch));
        store.Create(Submission("first"));
        store.Create(Submission("second"));
        store.Create(Submission("third"));

        var titles = store.List().Select(t => t.Request.Title);

        Assert.Equal(["third", "second", "first"], titles);
    }

    [Fact]
    [Trait("Feature", "F36")]
    public void List_DuplicateCreate_DoesNotAddSecondEntry()
    {
        var store = new InMemorySupportTicketStore();
        store.Create(Submission("same"), "key-1");
        store.Create(Submission("same"), "key-1");

        Assert.Single(store.List());
    }

    [Fact]
    [Trait("Feature", "F36")]
    public void ListSupportRequests_StoredTickets_ReturnsSummariesNewestFirst()
    {
        var store = new InMemorySupportTicketStore();
        store.Create(Submission("older"));
        store.Create(Submission("newer"));
        var tools = new SupportRequestTools(new SupportTicketService(store, Microsoft.Extensions.Logging.Abstractions.NullLogger<SupportTicketService>.Instance));

        var result = tools.ListSupportRequests();

        Assert.Equal(["newer", "older"], result.Tickets.Select(t => t.Title));
        Assert.All(result.Tickets, t => Assert.Equal(SupportSeverity.High, t.Severity));
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
