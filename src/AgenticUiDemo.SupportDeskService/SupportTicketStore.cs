using System.Security.Cryptography;
using System.Text;
using AgenticUiDemo.Contracts;

namespace AgenticUiDemo.SupportDeskService;

public sealed record StoreResult(SupportTicket Ticket, bool IsDuplicate);

public interface ISupportTicketStore
{
    /// <summary>
    /// Creates a ticket. A repeated idempotency key or identical content returns the original ticket
    /// (IsDuplicate = true) instead of creating a second one.
    /// </summary>
    StoreResult Create(SupportRequestSubmission request, string? idempotencyKey = null);

    SupportTicket? Get(string ticketId);

    /// <summary>Returns all tickets, newest first.</summary>
    IReadOnlyList<SupportTicket> List();
}

/// <summary>Thread-safe in-memory ticket store with monotonic SUP-nnnn identifiers.</summary>
public sealed class InMemorySupportTicketStore(TimeProvider? timeProvider = null) : ISupportTicketStore
{
    public const int FirstTicketNumber = 1042;

    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    private readonly object _gate = new();
    private readonly Dictionary<string, SupportTicket> _tickets = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _byKey = new(StringComparer.Ordinal);
    private int _next = FirstTicketNumber;

    public StoreResult Create(SupportRequestSubmission request, string? idempotencyKey = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        var fingerprint = "fp:" + Fingerprint(request);
        var key = string.IsNullOrWhiteSpace(idempotencyKey) ? null : "key:" + idempotencyKey.Trim();

        lock (_gate)
        {
            if ((key is not null && _byKey.TryGetValue(key, out var byKey))
                || _byKey.TryGetValue(fingerprint, out byKey))
            {
                if (key is not null)
                {
                    _byKey[key] = byKey!;
                }

                return new StoreResult(_tickets[byKey!], true);
            }

            var ticket = new SupportTicket(
                $"SUP-{_next++}", SupportRequestStatus.Submitted, _time.GetUtcNow(), request);
            _tickets[ticket.TicketId] = ticket;
            _byKey[fingerprint] = ticket.TicketId;
            if (key is not null)
            {
                _byKey[key] = ticket.TicketId;
            }

            return new StoreResult(ticket, false);
        }
    }

    public SupportTicket? Get(string ticketId)
    {
        if (string.IsNullOrWhiteSpace(ticketId))
        {
            return null;
        }

        lock (_gate)
        {
            return _tickets.GetValueOrDefault(ticketId.Trim());
        }
    }

    public IReadOnlyList<SupportTicket> List()
    {
        lock (_gate)
        {
            // Ids are monotonic, so the id breaks ties between tickets created in the same instant.
            return _tickets.Values
                .OrderByDescending(t => t.CreatedAt)
                .ThenByDescending(t => int.Parse(t.TicketId.AsSpan(4), System.Globalization.CultureInfo.InvariantCulture))
                .ToList();
        }
    }

    private static string Fingerprint(SupportRequestSubmission r)
    {
        static string N(string? s) => (s ?? string.Empty).Trim().ToLowerInvariant();
        var canonical = string.Join('\u001F',
            N(r.Title), r.AffectedService, r.Category, r.Severity, r.AffectedScope, N(r.Location),
            N(r.Description), N(r.CriticalJustification));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }
}
