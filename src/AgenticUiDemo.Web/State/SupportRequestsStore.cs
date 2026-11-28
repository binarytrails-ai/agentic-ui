using AgenticUiDemo.Contracts;

namespace AgenticUiDemo.Web.State;

/// <summary>Per-circuit ticket list shared by the chat and ticket columns.</summary>
public sealed class SupportRequestsStore(ISupportRequestsClient client)
{
    public IReadOnlyList<SupportTicketSummary> Requests { get; private set; } = [];

    /// <summary>The most recently created ticket id, so the list can highlight it.</summary>
    public string? LastCreatedId { get; private set; }

    /// <summary>Message from the last failed refresh; null when the list loaded.</summary>
    public string? ErrorMessage { get; private set; }

    /// <summary>The ticket shown in the workspace detail pane, or null while the list is shown.</summary>
    public string? SelectedTicketId { get; private set; }

    public event Action? Changed;

    public void Select(string? ticketId)
    {
        SelectedTicketId = string.IsNullOrWhiteSpace(ticketId) ? null : ticketId;
        Changed?.Invoke();
    }

    /// <summary>Reloads the list. A failed refresh keeps the previous list and sets <see cref="ErrorMessage"/>.</summary>
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        var result = await client.ListAsync(cancellationToken);
        if (result.Success)
        {
            Requests = result.Tickets;
        }

        ErrorMessage = result.Success ? null : result.Message;
        Changed?.Invoke();
    }

    public void MarkCreated(string ticketId)
    {
        LastCreatedId = ticketId;
        Changed?.Invoke();
    }
}
