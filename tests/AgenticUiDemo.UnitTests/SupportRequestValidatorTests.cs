using AgenticUiDemo.Contracts;

namespace AgenticUiDemo.UnitTests;

public class SupportRequestValidatorTests
{
    private static SupportRequestDraft Valid() => new(
        Title: "Payroll down",
        AffectedService: SupportService.Payroll,
        Category: SupportCategory.ServiceUnavailable,
        Severity: SupportSeverity.High,
        AffectedScope: AffectedScope.Team,
        Description: "Cannot run payroll.");

    [Fact]
    [Trait("Feature", "F06")]
    public void Validate_CompleteDraft_IsReady()
    {
        var result = SupportRequestValidator.Validate(Valid());
        Assert.True(result.IsReadyForSubmission);
        Assert.Empty(result.Issues);
    }

    [Fact]
    [Trait("Feature", "F06")]
    public void Validate_EmptyDraft_ReportsAllRequiredFields()
    {
        var result = SupportRequestValidator.Validate(new SupportRequestDraft());
        var fields = result.Issues.Where(i => i.Code == SupportRequestValidator.RequiredCode).Select(i => i.Field).ToHashSet();
        string[] expected =
        [
            SupportFieldNames.Title, SupportFieldNames.AffectedService, SupportFieldNames.Category,
            SupportFieldNames.Severity, SupportFieldNames.AffectedScope, SupportFieldNames.Description,
        ];
        Assert.True(expected.ToHashSet().SetEquals(fields));
        Assert.False(result.IsReadyForSubmission);
    }

    [Theory]
    [Trait("Feature", "F06")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public void Validate_WhitespaceTitle_CountsAsMissing(string title)
    {
        var result = SupportRequestValidator.Validate(Valid() with { Title = title });
        Assert.Contains(result.Issues, i => i.Field == SupportFieldNames.Title && i.Code == SupportRequestValidator.RequiredCode);
    }

    [Fact]
    [Trait("Feature", "F26")]
    public void Validate_CompleteDraftWithoutRemovedFields_IsReady()
    {
        var result = SupportRequestValidator.Validate(Valid());
        Assert.True(result.IsReadyForSubmission);
        Assert.DoesNotContain(result.Issues, i => i.Field is "businessImpact" or "contactEmail" or "errorDetails");
    }

    [Fact]
    [Trait("Feature", "F26")]
    public void Validate_CriticalWithTeamScopeAndJustification_IsReady()
    {
        var draft = Valid() with
        {
            Severity = SupportSeverity.Critical,
            AffectedScope = AffectedScope.Team,
            CriticalJustification = "Payroll run is blocked.",
        };
        Assert.True(SupportRequestValidator.Validate(draft).IsReadyForSubmission);
        Assert.False(SupportRequestValidator.Validate(draft with { CriticalJustification = null }).IsReadyForSubmission);
    }

    [Fact]
    [Trait("Feature", "F06")]
    public void Validate_UndefinedEnumValue_ReportsInvalidEnum()
    {
        var result = SupportRequestValidator.Validate(Valid() with { Category = (SupportCategory)999 });
        Assert.Contains(result.Issues, i => i.Field == SupportFieldNames.Category && i.Code == SupportRequestValidator.InvalidEnumCode);
    }

    [Fact]
    [Trait("Feature", "F06")]
    public void Validate_OverlongFields_ReportTooLong()
    {
        var result = SupportRequestValidator.Validate(Valid() with
        {
            Title = new string('a', SupportRequestValidator.MaxTitleLength + 1),
            Description = new string('a', SupportRequestValidator.MaxDescriptionLength + 1),
        });
        var tooLong = result.Issues.Where(i => i.Code == SupportRequestValidator.TooLongCode).Select(i => i.Field).ToHashSet();
        Assert.Contains(SupportFieldNames.Title, tooLong);
        Assert.Contains(SupportFieldNames.Description, tooLong);
    }

    [Fact]
    [Trait("Feature", "F06")]
    public void Validate_FieldsAtMaximumLength_AreAccepted()
    {
        var result = SupportRequestValidator.Validate(Valid() with { Title = new string('a', SupportRequestValidator.MaxTitleLength) });
        Assert.True(result.IsReadyForSubmission);
    }

    [Theory]
    [Trait("Feature", "F06")]
    [InlineData(AffectedScope.OneUser, null, false)]
    [InlineData(AffectedScope.MultipleUsers, "  ", false)]
    [InlineData(AffectedScope.Team, null, false)]
    [InlineData(AffectedScope.Office, "", false)]
    [InlineData(AffectedScope.OrganisationWide, null, true)]
    [InlineData(AffectedScope.CustomerFacing, null, true)]
    [InlineData(AffectedScope.OneUser, "Board-level deadline", true)]
    [InlineData(AffectedScope.Office, "Safety risk", true)]
    [InlineData(AffectedScope.OrganisationWide, "Also justified", true)]
    public void Validate_CriticalSeverity_AppliesCriticalRule(AffectedScope scope, string? justification, bool ready)
    {
        var result = SupportRequestValidator.Validate(Valid() with
        {
            Severity = SupportSeverity.Critical,
            AffectedScope = scope,
            CriticalJustification = justification,
        });

        Assert.Equal(ready, result.IsReadyForSubmission);
        if (!ready)
        {
            var issue = Assert.Single(result.Issues);
            Assert.Equal(SupportRequestValidator.CriticalRuleCode, issue.Code);
            Assert.Equal(ValidationSeverity.Warning, issue.Severity);
        }
    }

    [Fact]
    [Trait("Feature", "F06")]
    public void Validate_NonCriticalSeverityWithoutJustification_HasNoCriticalIssue()
    {
        var result = SupportRequestValidator.Validate(Valid() with { Severity = SupportSeverity.High, AffectedScope = AffectedScope.OneUser });
        Assert.DoesNotContain(result.Issues, i => i.Code == SupportRequestValidator.CriticalRuleCode);
    }

    [Fact]
    [Trait("Feature", "F06")]
    public void Validate_State_MatchesDraftValidation()
    {
        var state = new SupportRequestState { Title = "x" };
        var result = SupportRequestValidator.Validate(state);
        Assert.DoesNotContain(result.Issues, i => i.Field == SupportFieldNames.Title);
        Assert.False(result.IsReadyForSubmission);
    }

    [Theory]
    [Trait("Feature", "F06")]
    [InlineData(SupportRequestStatus.Draft, SupportRequestStatus.AwaitingApproval)]
    [InlineData(SupportRequestStatus.AwaitingApproval, SupportRequestStatus.Submitting)]
    [InlineData(SupportRequestStatus.AwaitingApproval, SupportRequestStatus.Draft)]
    [InlineData(SupportRequestStatus.Submitting, SupportRequestStatus.Submitted)]
    [InlineData(SupportRequestStatus.Submitting, SupportRequestStatus.Failed)]
    [InlineData(SupportRequestStatus.Failed, SupportRequestStatus.AwaitingApproval)]
    public void CanTransition_ValidTransition_ReturnsTrue(SupportRequestStatus from, SupportRequestStatus to)
    {
        Assert.True(SupportRequestStatusTransitions.CanTransition(from, to));
    }

    [Theory]
    [Trait("Feature", "F06")]
    [InlineData(SupportRequestStatus.Draft, SupportRequestStatus.Submitting)]
    [InlineData(SupportRequestStatus.Draft, SupportRequestStatus.Submitted)]
    [InlineData(SupportRequestStatus.Failed, SupportRequestStatus.Submitting)]
    [InlineData(SupportRequestStatus.Submitting, SupportRequestStatus.Draft)]
    public void CanTransition_SubmittingOnlyFromAwaitingApproval_Rejected(SupportRequestStatus from, SupportRequestStatus to)
    {
        Assert.False(SupportRequestStatusTransitions.CanTransition(from, to));
    }

    [Theory]
    [Trait("Feature", "F06")]
    [InlineData(SupportRequestStatus.Draft)]
    [InlineData(SupportRequestStatus.AwaitingApproval)]
    [InlineData(SupportRequestStatus.Submitting)]
    [InlineData(SupportRequestStatus.Submitted)]
    [InlineData(SupportRequestStatus.Failed)]
    public void CanTransition_FromSubmitted_AlwaysRejected(SupportRequestStatus to)
    {
        Assert.False(SupportRequestStatusTransitions.CanTransition(SupportRequestStatus.Submitted, to));
    }

    [Fact]
    [Trait("Feature", "F06")]
    public void EnsureTransition_InvalidTransition_Throws()
    {
        Assert.Throws<InvalidOperationException>(() =>
            SupportRequestStatusTransitions.EnsureTransition(SupportRequestStatus.Submitted, SupportRequestStatus.Draft));
    }
}
