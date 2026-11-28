namespace AgenticUiDemo.Contracts;

/// <summary>Deterministic, framework-independent validation shared by Web, Agent Server and MCP server.</summary>
public static class SupportRequestValidator
{
    public const int MaxTitleLength = 120;
    public const int MaxLocationLength = 100;
    public const int MaxDescriptionLength = 4000;
    public const int MaxCriticalJustificationLength = 1000;

    public const string RequiredCode = "required";
    public const string TooLongCode = "too_long";
    public const string InvalidEnumCode = "invalid_enum";
    public const string CriticalRuleCode = "critical_requires_justification";

    public static SupportValidationResult Validate(SupportRequestDraft draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        var issues = new List<SupportValidationIssue>();

        RequireText(issues, SupportFieldNames.Title, "Title", draft.Title, MaxTitleLength);
        RequireEnum(issues, SupportFieldNames.AffectedService, "Affected service", draft.AffectedService);
        RequireEnum(issues, SupportFieldNames.Category, "Category", draft.Category);
        RequireEnum(issues, SupportFieldNames.Severity, "Severity", draft.Severity);
        RequireEnum(issues, SupportFieldNames.AffectedScope, "Affected scope", draft.AffectedScope);
        RequireText(issues, SupportFieldNames.Description, "Problem description", draft.Description, MaxDescriptionLength);

        CheckLength(issues, SupportFieldNames.Location, "Location", draft.Location, MaxLocationLength);
        CheckLength(issues, SupportFieldNames.CriticalJustification, "Critical justification", draft.CriticalJustification, MaxCriticalJustificationLength);

        if (draft.Severity == SupportSeverity.Critical
            && draft.AffectedScope is not (AffectedScope.OrganisationWide or AffectedScope.CustomerFacing)
            && string.IsNullOrWhiteSpace(draft.CriticalJustification))
        {
            issues.Add(new SupportValidationIssue(
                SupportFieldNames.Severity,
                CriticalRuleCode,
                "Critical severity needs organisation-wide or customer-facing scope, or a critical justification. Change the severity or provide a justification.",
                ValidationSeverity.Warning));
        }

        return new SupportValidationResult(issues);
    }

    public static SupportValidationResult Validate(SupportRequestState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return Validate(ToDraft(state));
    }

    public static SupportRequestDraft ToDraft(SupportRequestState state) => new(
        state.Title, state.AffectedService, state.Category, state.Severity, state.AffectedScope,
        state.Location, state.Description, state.CriticalJustification);

    private static void RequireText(List<SupportValidationIssue> issues, string field, string label, string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            issues.Add(new SupportValidationIssue(field, RequiredCode, $"{label} is required."));
            return;
        }

        CheckLength(issues, field, label, value, max);
    }

    private static void CheckLength(List<SupportValidationIssue> issues, string field, string label, string? value, int max)
    {
        if (value is not null && value.Trim().Length > max)
        {
            issues.Add(new SupportValidationIssue(field, TooLongCode, $"{label} must be {max} characters or fewer."));
        }
    }

    private static void RequireEnum<TEnum>(List<SupportValidationIssue> issues, string field, string label, TEnum? value)
        where TEnum : struct, Enum
    {
        if (value is null)
        {
            issues.Add(new SupportValidationIssue(field, RequiredCode, $"{label} is required."));
        }
        else if (!Enum.IsDefined(value.Value))
        {
            issues.Add(new SupportValidationIssue(field, InvalidEnumCode, $"{label} is not a valid value."));
        }
    }
}

/// <summary>Request status state machine.</summary>
public static class SupportRequestStatusTransitions
{
    public static bool CanTransition(SupportRequestStatus from, SupportRequestStatus to) => from switch
    {
        SupportRequestStatus.Draft => to is SupportRequestStatus.AwaitingApproval,
        SupportRequestStatus.AwaitingApproval => to is SupportRequestStatus.Draft or SupportRequestStatus.Submitting,
        SupportRequestStatus.Submitting => to is SupportRequestStatus.Submitted or SupportRequestStatus.Failed,
        SupportRequestStatus.Failed => to is SupportRequestStatus.Draft or SupportRequestStatus.AwaitingApproval,
        _ => false, // Submitted is terminal
    };

    public static SupportRequestStatus EnsureTransition(SupportRequestStatus from, SupportRequestStatus to) =>
        CanTransition(from, to)
            ? to
            : throw new InvalidOperationException($"Invalid status transition from {from} to {to}.");
}
