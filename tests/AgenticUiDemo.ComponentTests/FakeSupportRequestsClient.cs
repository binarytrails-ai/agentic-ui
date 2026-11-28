using AgenticUiDemo.Contracts;
using AgenticUiDemo.Web.State;
using Bunit;
using Microsoft.Extensions.DependencyInjection;

namespace AgenticUiDemo.ComponentTests;

internal sealed class FakeSupportRequestsClient : ISupportRequestsClient
{
    public List<SupportTicketSummary> Tickets { get; } = [];

    public List<string> Requested { get; } = [];

    public SupportTicketLookup? Lookup { get; set; }

    public Task<SupportListResult> ListAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new SupportListResult(true, Tickets.ToList(), null));

    public Task<SupportTicketLookup> GetAsync(string ticketId, CancellationToken cancellationToken = default)
    {
        Requested.Add(ticketId);
        return Task.FromResult(Lookup ?? new SupportTicketLookup(false, ticketId, null, "not found"));
    }

    public List<SupportRequestDraft> Created { get; } = [];

    public Func<SupportRequestDraft, Task<SupportCreateResult>>? OnCreate { get; set; }

    public Task<SupportCreateResult> CreateAsync(SupportRequestDraft draft, CancellationToken cancellationToken = default)
    {
        Created.Add(draft);
        return OnCreate?.Invoke(draft) ?? throw new NotSupportedException();
    }

    public static FakeSupportRequestsClient Register(BunitContext context)
    {
        var fake = new FakeSupportRequestsClient();
        context.Services.AddSingleton<ISupportRequestsClient>(fake);
        context.Services.AddSingleton<SupportRequestsStore>();
        context.Services.AddSingleton<ToastService>();
        return fake;
    }
}
