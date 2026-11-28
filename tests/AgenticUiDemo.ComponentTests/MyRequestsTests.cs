using AgenticUiDemo.Contracts;
using AgenticUiDemo.Web.Components;
using AgenticUiDemo.Web.State;
using Bunit;
using Microsoft.Extensions.DependencyInjection;

namespace AgenticUiDemo.ComponentTests;

public class MyRequestsTests : BunitContext
{
    private readonly FakeSupportRequestsClient _client;

    public MyRequestsTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _client = FakeSupportRequestsClient.Register(this);
    }

    private static SupportTicketSummary Summary(string id, string title, SupportSeverity severity = SupportSeverity.High) =>
        new(id, title, SupportRequestStatus.Submitted, severity, DateTimeOffset.UtcNow);

    private static SupportTicket Ticket(string id) => new(id, SupportRequestStatus.Submitted, DateTimeOffset.UtcNow, new SupportRequestSubmission(
        "Dynamics access denied", SupportService.Microsoft365, SupportCategory.AccessIssue, SupportSeverity.High, AffectedScope.OneUser,
        "Melbourne", "Access denied since today.", null));

    [Fact]
    [Trait("Feature", "F37")]
    public void CreateRequest_Clicked_RaisesCallback()
    {
        var raised = 0;
        var cut = Render<MyRequests>(p => p.Add(c => c.OnCreateRequested, () => raised++));
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-testid=requests-empty]")));

        cut.Find("[data-testid=create-request]").Click();

        Assert.Equal(1, raised);
    }

    [Fact]
    [Trait("Feature", "F37")]
    public void Render_WithRequests_ShowsTableColumnsAndRows()
    {
        _client.Tickets.Add(Summary("SUP-1043", "Dynamics 365 access denied", SupportSeverity.Critical));

        var cut = Render<MyRequests>();

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("table")));
        Assert.Equal(["Request", "Status", "Priority", "Updated"], cut.FindAll("th").Select(h => h.TextContent).ToArray());
        var cells = cut.Find("tbody tr").QuerySelectorAll("td").Select(c => c.TextContent.Trim()).ToArray();
        Assert.Equal("Dynamics 365 access denied", cut.Find("tbody tr .request-title").TextContent);
        Assert.Equal("SUP-1043", cut.Find("tbody tr .request-id").TextContent);
        Assert.Equal("Submitted", cells[1]);
        Assert.Equal("Critical", cells[2]);
        Assert.Equal("Just now", cells[3]);
        Assert.Empty(cut.FindAll("[data-testid=requests-empty]"));
    }

    [Theory]
    [Trait("Feature", "F37")]
    [InlineData("Enter")]
    [InlineData(" ")]
    public void Row_ActivatedByKeyboard_OpensDetailsDialogLoadedThroughClient(string key)
    {
        _client.Tickets.Add(Summary("SUP-1043", "Dynamics 365 access denied"));
        _client.Lookup = new SupportTicketLookup(true, "SUP-1043", Ticket("SUP-1043"), "found");
        var cut = Render<MyRequests>();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("tr.request-row")));
        var row = cut.Find("tr.request-row");
        Assert.Equal("0", row.GetAttribute("tabindex"));

        row.KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = key });

        cut.WaitForAssertion(() => Assert.Equal("Dynamics access denied", cut.Find("[data-testid=details-title]").TextContent));
        Assert.Equal(["SUP-1043"], _client.Requested);
    }

    [Fact]
    [Trait("Feature", "F37")]
    public void Dialog_TicketNotFound_ShowsSafeError()
    {
        _client.Tickets.Add(Summary("SUP-1043", "Dynamics 365 access denied"));
        var cut = Render<MyRequests>();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("tr.request-row")));

        cut.Find("tr.request-row").Click();

        cut.WaitForAssertion(() => Assert.Equal("not found", cut.Find("[data-testid=details-error]").TextContent));
    }

    [Fact]
    [Trait("Feature", "F37")]
    public void Store_TicketCreated_RefreshesListAndHighlightsMatchingRow()
    {
        var store = Services.GetRequiredService<SupportRequestsStore>();
        _client.Tickets.Add(Summary("SUP-1043", "First"));
        var cut = Render<MyRequests>();
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("tr.request-row")));

        _client.Tickets.Insert(0, Summary("SUP-1044", "Second"));
        store.MarkCreated("SUP-1044");
        cut.InvokeAsync(() => store.RefreshAsync());

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("tr.request-row").Count));
        var rows = cut.FindAll("tr.request-row");
        Assert.Contains("row-highlight", rows[0].ClassList);
        Assert.DoesNotContain("row-highlight", rows[1].ClassList);
    }

    [Theory]
    [Trait("Feature", "F37")]
    [InlineData(10, "Just now")]
    [InlineData(90, "1 minute ago")]
    [InlineData(2 * 3600, "2 hours ago")]
    [InlineData(3 * 86400, "3 days ago")]
    public void RelativeTime_Format_DescribesAge(int secondsAgo, string expected)
    {
        var now = new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);

        Assert.Equal(expected, RelativeTime.Format(now.AddSeconds(-secondsAgo), now));
    }
}
