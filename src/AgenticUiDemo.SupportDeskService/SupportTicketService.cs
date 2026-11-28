using AgenticUiDemo.Contracts;

namespace AgenticUiDemo.SupportDeskService;

/// <summary>Raw create input. Enum values are text so invalid values become validation errors, not binding failures.</summary>
public sealed record CreateSupportRequestInput(
    string? Title,
    string? AffectedService,
    string? Category,
    string? Severity,
    string? AffectedScope,
    string? Location,
    string? Description,
    string? CriticalJustification,
    string? IdempotencyKey = null);

/// <summary>Outcome of a create: the stored ticket (new or duplicate), or the blocking validation issues.</summary>
public sealed record SupportTicketCreateOutcome(
    SupportTicket? Ticket,
    bool IsDuplicate,
    IReadOnlyList<SupportValidationIssue> Issues)
{
    public bool IsCreated => Ticket is not null;
}

/// <summary>
/// The single place tickets are validated and stored. The MCP tools (agent path) and the REST endpoints
/// (traditional path) are thin wrappers over it, so validation, duplicate handling and telemetry cannot drift.
/// </summary>
public sealed class SupportTicketService(ISupportTicketStore store, ILogger<SupportTicketService> logger)
{
    public const string DefaultLocation = "Melbourne";

    public SupportTicketCreateOutcome Create(CreateSupportRequestInput? input)
    {
        var issues = new List<SupportValidationIssue>();
        var draft = ToDraft(input, issues);
        issues.AddRange(SupportRequestValidator.Validate(draft).Issues);

        var blocking = issues
            .Where(i => i.Severity != ValidationSeverity.Info)
            .GroupBy(i => (i.Field, i.Code))
            .Select(g => g.First())
            .ToList();
        if (blocking.Count > 0)
        {
            logger.LogWarning("Support request rejected with {IssueCount} validation issues", blocking.Count);
            return new SupportTicketCreateOutcome(null, false, blocking);
        }

        var submission = new SupportRequestSubmission(
            draft.Title!.Trim(), draft.AffectedService!.Value, draft.Category!.Value, draft.Severity!.Value,
            draft.AffectedScope!.Value, string.IsNullOrWhiteSpace(draft.Location) ? DefaultLocation : draft.Location.Trim(),
            draft.Description!.Trim(), draft.CriticalJustification?.Trim());

        var result = store.Create(submission, input!.IdempotencyKey);
        if (!result.IsDuplicate)
        {
            SupportTelemetry.Emit(SupportTelemetry.TicketCreated, (SupportTelemetry.TicketIdTag, result.Ticket.TicketId));
        }

        logger.LogInformation("Support request {Outcome} ticket {TicketId}",
            result.IsDuplicate ? "returned existing" : "created", result.Ticket.TicketId);
        return new SupportTicketCreateOutcome(result.Ticket, result.IsDuplicate, []);
    }

    /// <summary>Typed convenience for the REST path: enums are already bound, so they are passed as their names.</summary>
    public SupportTicketCreateOutcome Create(SupportRequestDraft draft) =>
        Create(new CreateSupportRequestInput(
            draft.Title,
            draft.AffectedService?.ToString(),
            draft.Category?.ToString(),
            draft.Severity?.ToString(),
            draft.AffectedScope?.ToString(),
            draft.Location,
            draft.Description,
            draft.CriticalJustification));

    public SupportTicketLookup Get(string? ticketId)
    {
        var ticket = ticketId is null ? null : store.Get(ticketId);
        return ticket is null
            ? new SupportTicketLookup(false, ticketId ?? string.Empty, null, "Support request not found.")
            : new SupportTicketLookup(true, ticket.TicketId, ticket, "Support request found.");
    }

    /// <summary>Ticket summaries, newest first.</summary>
    public IReadOnlyList<SupportTicketSummary> List() =>
        store.List()
            .Select(t => new SupportTicketSummary(t.TicketId, t.Request.Title, t.Status, t.Request.Severity, t.CreatedAt))
            .ToList();

    private static SupportRequestDraft ToDraft(CreateSupportRequestInput? input, List<SupportValidationIssue> issues)
    {
        if (input is null)
        {
            return new SupportRequestDraft();
        }

        return new SupportRequestDraft(
            input.Title,
            Parse<SupportService>(input.AffectedService, SupportFieldNames.AffectedService, SupportEnumNormalizer.TryNormalize, issues),
            Parse<SupportCategory>(input.Category, SupportFieldNames.Category, SupportEnumNormalizer.TryNormalize, issues),
            Parse<SupportSeverity>(input.Severity, SupportFieldNames.Severity, SupportEnumNormalizer.TryNormalize, issues),
            Parse<AffectedScope>(input.AffectedScope, SupportFieldNames.AffectedScope, SupportEnumNormalizer.TryNormalize, issues),
            input.Location,
            input.Description,
            input.CriticalJustification);
    }

    private delegate bool TryNormalize<T>(string? value, out T result);

    private static T? Parse<T>(string? text, string field, TryNormalize<T> tryNormalize, List<SupportValidationIssue> issues)
        where T : struct
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (tryNormalize(text, out var value))
        {
            return value;
        }

        issues.Add(new SupportValidationIssue(field, SupportRequestValidator.InvalidEnumCode, $"'{text}' is not a valid value."));
        return null;
    }
}
