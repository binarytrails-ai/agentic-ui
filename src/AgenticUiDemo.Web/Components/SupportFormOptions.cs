using AgenticUiDemo.Contracts;
using AgenticUiDemo.Web.State;

namespace AgenticUiDemo.Web.Components;

/// <summary>Display labels for the form option sets, in the order the spec lists them.</summary>
public static class SupportFormOptions
{
    public static string Label(SupportService value) => value switch
    {
        SupportService.Payroll => "Payroll",
        SupportService.CustomerPortal => "Customer Portal",
        SupportService.IdentityAndAccess => "Identity and Access",
        SupportService.Microsoft365 => "Microsoft 365",
        SupportService.Network => "Network",
        SupportService.DeveloperPlatform => "Developer Platform",
        _ => "Other",
    };

    public static string Label(SupportCategory value) => value switch
    {
        SupportCategory.ServiceUnavailable => "Service unavailable",
        SupportCategory.PerformanceDegradation => "Performance degradation",
        SupportCategory.AccessIssue => "Access issue",
        SupportCategory.ApplicationError => "Application error",
        SupportCategory.DataIssue => "Data issue",
        SupportCategory.SecurityConcern => "Security concern",
        SupportCategory.GeneralRequest => "General request",
        _ => "Other",
    };

    public static string Label(SupportSeverity value) => value.ToString();

    public static string Label(AffectedScope value) => value switch
    {
        AffectedScope.OneUser => "One user",
        AffectedScope.MultipleUsers => "Multiple users",
        AffectedScope.Team => "Team",
        AffectedScope.Office => "Office",
        AffectedScope.OrganisationWide => "Organisation-wide",
        _ => "Customer-facing",
    };

    /// <summary>Trusted choices for enum-backed fields; null for free-text fields.</summary>
    public static IReadOnlyList<ChoiceOption>? OptionsFor(string field) => field switch
    {
        SupportFieldNames.AffectedService => Enum.GetValues<SupportService>().Select(v => new ChoiceOption(v.ToString(), Label(v))).ToList(),
        SupportFieldNames.Category => Enum.GetValues<SupportCategory>().Select(v => new ChoiceOption(v.ToString(), Label(v))).ToList(),
        SupportFieldNames.Severity => Enum.GetValues<SupportSeverity>().Select(v => new ChoiceOption(v.ToString(), Label(v))).ToList(),
        SupportFieldNames.AffectedScope => Enum.GetValues<AffectedScope>().Select(v => new ChoiceOption(v.ToString(), Label(v))).ToList(),
        _ => null,
    };

    /// <summary>Conversational labels for the in-chat card (spec 33.8); the values are the same enum names.</summary>
    public static IReadOnlyList<ChoiceOption>? ConversationalOptionsFor(string field) => field switch
    {
        SupportFieldNames.Severity =>
        [
            new(nameof(SupportSeverity.Medium), "I can continue working"),
            new(nameof(SupportSeverity.High), "Some work is blocked"),
            new(nameof(SupportSeverity.Critical), "I can't work"),
        ],
        SupportFieldNames.AffectedScope =>
        [
            new(nameof(AffectedScope.OneUser), "Just me"),
            new(nameof(AffectedScope.MultipleUsers), "A few people"),
            new(nameof(AffectedScope.Team), "My team"),
            new(nameof(AffectedScope.Office), "Our office"),
            new(nameof(AffectedScope.OrganisationWide), "Everyone in the organisation"),
            new(nameof(AffectedScope.CustomerFacing), "Customers"),
        ],
        _ => OptionsFor(field),
    };

    /// <summary>The DOM id of the control for an allowlisted field.</summary>
    public static string FieldId(string field) => field switch
    {
        SupportFieldNames.AffectedService => "field-service",
        SupportFieldNames.AffectedScope => "field-scope",
        SupportFieldNames.CriticalJustification => "field-justification",
        _ => $"field-{field}",
    };
}
