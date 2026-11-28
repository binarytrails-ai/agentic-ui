using System.ComponentModel;
using AgenticUiDemo.Contracts;
using ModelContextProtocol.Server;

namespace AgenticUiDemo.SupportDeskService;

/// <summary>MCP surface used by the agent. A thin wrapper over <see cref="SupportTicketService"/>.</summary>
[McpServerToolType]
public sealed class SupportRequestTools(SupportTicketService tickets)
{
    public const string ValidationFailedStatus = "ValidationFailed";
    public const string CreateToolName = "create_support_request";
    public const string GetToolName = "get_support_request";
    public const string ListToolName = "list_support_requests";

    [McpServerTool(Name = CreateToolName)]
    [Description("Creates a support ticket from a complete, user-approved support request. Repeating the same content or idempotency key returns the original ticket.")]
    public CreateSupportRequestResult CreateSupportRequest(CreateSupportRequestInput input)
    {
        var outcome = tickets.Create(input);
        if (outcome.Ticket is not { } ticket)
        {
            var summary = string.Join("; ", outcome.Issues.Select(i => $"{i.Field}: {i.Message}"));
            return new CreateSupportRequestResult(
                string.Empty, ValidationFailedStatus, DateTimeOffset.UtcNow, $"Validation failed. {summary}");
        }

        return ToResult(ticket, outcome.IsDuplicate);
    }

    [McpServerTool(Name = GetToolName, ReadOnly = true)]
    [Description("Returns a stored support ticket by id, or a not-found result.")]
    public SupportTicketLookup GetSupportRequest(
        [Description("Ticket id such as SUP-1042.")] string ticketId) => tickets.Get(ticketId);

    [McpServerTool(Name = ListToolName, ReadOnly = true)]
    [Description("Lists stored support tickets as summaries (ticketId, title, status, severity, createdAt), newest first.")]
    public ListSupportRequestsResult ListSupportRequests() => new(tickets.List());

    /// <summary>The create result shape shared by the MCP tool and the REST endpoint.</summary>
    public static CreateSupportRequestResult ToResult(SupportTicket ticket, bool isDuplicate) =>
        new(
            ticket.TicketId,
            ticket.Status.ToString(),
            ticket.CreatedAt,
            isDuplicate
                ? $"Duplicate submission; returning existing ticket {ticket.TicketId}."
                : $"Support request {ticket.TicketId} created.");
}
