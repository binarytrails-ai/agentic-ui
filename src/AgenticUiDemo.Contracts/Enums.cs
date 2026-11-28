using System.Text.Json.Serialization;

namespace AgenticUiDemo.Contracts;

[JsonConverter(typeof(JsonStringEnumConverter<SupportService>))]
public enum SupportService
{
    Payroll,
    CustomerPortal,
    IdentityAndAccess,
    Microsoft365,
    Network,
    DeveloperPlatform,
    Other,
}

[JsonConverter(typeof(JsonStringEnumConverter<SupportCategory>))]
public enum SupportCategory
{
    ServiceUnavailable,
    PerformanceDegradation,
    AccessIssue,
    ApplicationError,
    DataIssue,
    SecurityConcern,
    GeneralRequest,
    Other,
}

[JsonConverter(typeof(JsonStringEnumConverter<SupportSeverity>))]
public enum SupportSeverity
{
    Low,
    Medium,
    High,
    Critical,
}

[JsonConverter(typeof(JsonStringEnumConverter<AffectedScope>))]
public enum AffectedScope
{
    OneUser,
    MultipleUsers,
    Team,
    Office,
    OrganisationWide,
    CustomerFacing,
}

[JsonConverter(typeof(JsonStringEnumConverter<SupportRequestStatus>))]
public enum SupportRequestStatus
{
    Draft,
    AwaitingApproval,
    Submitting,
    Submitted,
    Failed,
}

[JsonConverter(typeof(JsonStringEnumConverter<ValidationSeverity>))]
public enum ValidationSeverity
{
    Error,
    Warning,
    Info,
}
