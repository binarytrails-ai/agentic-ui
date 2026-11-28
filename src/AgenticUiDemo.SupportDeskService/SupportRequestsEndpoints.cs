using AgenticUiDemo.Contracts;

namespace AgenticUiDemo.SupportDeskService;

/// <summary>
/// REST surface used by the traditional web UI. A thin wrapper over <see cref="SupportTicketService"/>.
/// The user's own "Create request" click is the approval for POST (spec 33.2); the agent never calls these.
/// </summary>
public static class SupportRequestsEndpoints
{
    public const string BasePath = "/api/support-requests";

    public static IEndpointRouteBuilder MapSupportRequestsApi(this IEndpointRouteBuilder app)
    {
        app.MapGet(BasePath, (SupportTicketService tickets) => Results.Ok(tickets.List()));

        app.MapGet($"{BasePath}/{{ticketId}}", (string ticketId, SupportTicketService tickets) =>
        {
            var lookup = tickets.Get(ticketId);
            return lookup.Found ? Results.Ok(lookup) : Results.NotFound(lookup);
        });

        app.MapPost(BasePath, (SupportRequestDraft draft, SupportTicketService tickets) =>
        {
            var outcome = tickets.Create(draft);
            return outcome.Ticket is { } ticket
                ? Results.Created($"{BasePath}/{ticket.TicketId}", SupportRequestTools.ToResult(ticket, outcome.IsDuplicate))
                : Results.BadRequest(new SupportValidationResult(outcome.Issues));
        });

        return app;
    }
}
