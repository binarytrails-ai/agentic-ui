namespace AgenticUiDemo.Contracts;

public sealed class SupportRequestState
{
    public string? Title { get; set; }

    public SupportService? AffectedService { get; set; }

    public SupportCategory? Category { get; set; }

    public SupportSeverity? Severity { get; set; }

    public AffectedScope? AffectedScope { get; set; }

    public string? Location { get; set; } = "Melbourne";

    public string? Description { get; set; }

    public string? CriticalJustification { get; set; }

    public HashSet<string> AiSuggestedFields { get; set; } = [];

    public HashSet<string> UserConfirmedFields { get; set; } = [];

    public SupportRequestStatus Status { get; set; }

    public string? TicketId { get; set; }

    public DateTimeOffset? SubmittedAt { get; set; }
}

/// <summary>Editable draft values; every value may be missing.</summary>
public sealed record SupportRequestDraft(
    string? Title = null,
    SupportService? AffectedService = null,
    SupportCategory? Category = null,
    SupportSeverity? Severity = null,
    AffectedScope? AffectedScope = null,
    string? Location = null,
    string? Description = null,
    string? CriticalJustification = null);

/// <summary>Complete, validated values sent to create_support_request.</summary>
public sealed record SupportRequestSubmission(
    string Title,
    SupportService AffectedService,
    SupportCategory Category,
    SupportSeverity Severity,
    AffectedScope AffectedScope,
    string Location,
    string Description,
    string? CriticalJustification);

public sealed record SupportTicket(
    string TicketId,
    SupportRequestStatus Status,
    DateTimeOffset CreatedAt,
    SupportRequestSubmission Request);

/// <summary>Result of looking up a stored ticket; shared by the MCP tool, the Agent Server endpoint and the Web client.</summary>
public sealed record SupportTicketLookup(bool Found, string TicketId, SupportTicket? Ticket, string Message);

/// <summary>Row-level ticket data for the ticket list.</summary>
public sealed record SupportTicketSummary(
    string TicketId,
    string Title,
    SupportRequestStatus Status,
    SupportSeverity Severity,
    DateTimeOffset CreatedAt);

/// <summary>Result of the read-only list_support_requests MCP tool; tickets are newest first.</summary>
public sealed record ListSupportRequestsResult(IReadOnlyList<SupportTicketSummary> Tickets);

public sealed record CreateSupportRequestResult(
    string TicketId,
    string Status,
    DateTimeOffset CreatedAt,
    string Message);

/// <summary>
/// A proposed value for one allowlisted field. Values are raw text until normalized.
/// <paramref name="UserRequestedChange"/> is set only when the user explicitly asked for this change in their latest message.
/// </summary>
public sealed record SupportFieldUpdate(string Field, string? Value, string? Reason = null, bool UserRequestedChange = false);

public sealed record SupportValidationIssue(
    string Field,
    string Code,
    string Message,
    ValidationSeverity Severity = ValidationSeverity.Error);

public sealed record SupportValidationResult(IReadOnlyList<SupportValidationIssue> Issues)
{
    /// <summary>Errors and warnings block submission; only Info issues do not.</summary>
    public bool IsReadyForSubmission => !Issues.Any(i => i.Severity != ValidationSeverity.Info);
}
