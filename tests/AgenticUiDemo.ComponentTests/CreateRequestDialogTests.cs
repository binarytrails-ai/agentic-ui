using AgenticUiDemo.Contracts;
using AgenticUiDemo.Web.Components;
using AgenticUiDemo.Web.State;
using Bunit;

namespace AgenticUiDemo.ComponentTests;

public class CreateRequestDialogTests : BunitContext
{
    private readonly FakeSupportRequestsClient _client;

    public CreateRequestDialogTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _client = FakeSupportRequestsClient.Register(this);
    }

    private static readonly CreateSupportRequestResult Created =
        new("SUP-1043", "Created", DateTimeOffset.UtcNow, "ok");

    private IRenderedComponent<CreateRequestDialog> RenderDialog(Action? onClose = null) =>
        Render<CreateRequestDialog>(p => p.Add(c => c.OnClose, () => onClose?.Invoke()));

    private static void FillValid(IRenderedComponent<CreateRequestDialog> cut)
    {
        cut.Find("#field-title").Change("Payroll down");
        cut.Find("#field-description").Change("Cannot run payroll.");
        cut.Find("#field-service").Change("Payroll");
        cut.Find("#field-category").Change("ServiceUnavailable");
        cut.Find("#field-severity").Change("High");
        cut.Find("#field-scope").Change("Team");
    }

    [Fact]
    [Trait("Feature", "F38")]
    public void Render_Dialog_OpensNativeDialogThroughHelper()
    {
        RenderDialog();

        JSInterop.VerifyInvoke("supportFlow.showDialog");
    } 

    [Fact]
    [Trait("Feature", "F38")]
    public void Create_InvalidForm_ShowsInlineErrorsAndDoesNotCallClient()
    {
        var cut = RenderDialog();

        cut.Find("[data-testid=submit-create]").Click();

        Assert.Empty(_client.Created);
        Assert.Contains("Title is required.", cut.Find("#error-title").TextContent);
        Assert.Equal("true", cut.Find("#field-title").GetAttribute("aria-invalid"));
        JSInterop.VerifyInvoke("supportFlow.focusField");
    }

    [Fact]
    [Trait("Feature", "F38")]
    public void Create_ValidForm_PostsDraftRefreshesStoreMarksIdShowsToastAndCloses()
    {
        _client.OnCreate = _ => Task.FromResult(new SupportCreateResult(Created, [], null));
        _client.Tickets.Add(new SupportTicketSummary("SUP-1043", "Payroll down", SupportRequestStatus.Submitted, SupportSeverity.High, DateTimeOffset.UtcNow));
        var closed = false;
        var cut = RenderDialog(() => closed = true);
        FillValid(cut);

        cut.Find("[data-testid=submit-create]").Click();

        var draft = Assert.Single(_client.Created);
        Assert.Equal("Payroll down", draft.Title);
        Assert.Equal(SupportSeverity.High, draft.Severity);
        var store = Services.GetService(typeof(SupportRequestsStore)) as SupportRequestsStore;
        Assert.Equal("SUP-1043", store!.LastCreatedId);
        Assert.Single(store.Requests);
        var toast = Assert.Single(((ToastService)Services.GetService(typeof(ToastService))!).Toasts);
        Assert.Equal("✓ SUP-1043 created successfully", toast.Message);
        Assert.True(closed);
        JSInterop.VerifyInvoke("supportFlow.closeDialog");
    }

    [Fact]
    [Trait("Feature", "F38")]
    public void Create_ServerReturnsValidationIssues_ShowsThemInlinePerFieldAndStaysOpen()
    {
        _client.OnCreate = _ => Task.FromResult(new SupportCreateResult(null,
            [new SupportValidationIssue("title", "too_long", "Title must be 120 characters or fewer.")], "The request has validation issues."));
        var closed = false;
        var cut = RenderDialog(() => closed = true);
        FillValid(cut);

        cut.Find("[data-testid=submit-create]").Click();

        Assert.Contains("Title must be 120 characters or fewer.", cut.Find("#error-title").TextContent);
        Assert.False(closed);
        Assert.Empty(((ToastService)Services.GetService(typeof(ToastService))!).Toasts);
        Assert.False(cut.Find("[data-testid=submit-create]").HasAttribute("disabled"));

        cut.Find("#field-title").Change("Shorter");
        Assert.Empty(cut.FindAll("#error-title"));
    }

    [Fact]
    [Trait("Feature", "F38")]
    public void Cancel_Clicked_ClosesWithoutCallingClient()
    {
        var closed = false;
        var cut = RenderDialog(() => closed = true);

        cut.Find("[data-testid=cancel-create]").Click();

        Assert.True(closed);
        Assert.Empty(_client.Created);
        JSInterop.VerifyInvoke("supportFlow.closeDialog");
    }

    [Fact]
    [Trait("Feature", "F38")]
    public async Task NativeClosed_EscapeKey_RaisesCloseOnce()
    {
        var closes = 0;
        var cut = RenderDialog(() => closes++);

        await cut.InvokeAsync(() => cut.Instance.NativeClosed());
        await cut.InvokeAsync(() => cut.Instance.NativeClosed());

        Assert.Equal(1, closes);
    }
}
