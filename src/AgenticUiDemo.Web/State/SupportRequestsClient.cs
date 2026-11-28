using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AgenticUiDemo.Contracts;

namespace AgenticUiDemo.Web.State;

public sealed record SupportListResult(bool Success, IReadOnlyList<SupportTicketSummary> Tickets, string? Message);

/// <summary>Outcome of the traditional create: a created ticket, validation issues (400) or a safe failure message.</summary>
public sealed record SupportCreateResult(
    CreateSupportRequestResult? Created,
    IReadOnlyList<SupportValidationIssue> Issues,
    string? Message)
{
    public bool Success => Created is not null;
}

/// <summary>Reads and creates support requests over the support desk REST API (the traditional path). Never MCP.</summary>
public interface ISupportRequestsClient
{
    Task<SupportListResult> ListAsync(CancellationToken cancellationToken = default);

    Task<SupportTicketLookup> GetAsync(string ticketId, CancellationToken cancellationToken = default);

    Task<SupportCreateResult> CreateAsync(SupportRequestDraft draft, CancellationToken cancellationToken = default);
}

public sealed class SupportDeskRequestsClient(IHttpClientFactory httpClientFactory) : ISupportRequestsClient
{
    public const string HttpClientName = "support-desk";
    public const string FailureMessage = "The request details could not be loaded right now. Please try again.";
    public const string ListFailureMessage = "The ticket list could not be loaded right now. Please try again.";
    public const string CreateFailureMessage = "The ticket could not be created right now. No ticket was created. Please try again.";
    private const string BasePath = "/api/support-requests";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<SupportListResult> ListAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var http = httpClientFactory.CreateClient(HttpClientName);
            using var response = await http.GetAsync(BasePath, cancellationToken);
            var tickets = response.IsSuccessStatusCode
                ? await response.Content.ReadFromJsonAsync<List<SupportTicketSummary>>(Json, cancellationToken)
                : null;
            return tickets is null ? new SupportListResult(false, [], ListFailureMessage) : new SupportListResult(true, tickets, null);
        }
        catch (Exception ex) when (IsTransport(ex))
        {
            return new SupportListResult(false, [], ListFailureMessage);
        }
    }

    public async Task<SupportTicketLookup> GetAsync(string ticketId, CancellationToken cancellationToken = default)
    {
        try
        {
            var http = httpClientFactory.CreateClient(HttpClientName);
            using var response = await http.GetAsync($"{BasePath}/{Uri.EscapeDataString(ticketId)}", cancellationToken);
            var lookup = await response.Content.ReadFromJsonAsync<SupportTicketLookup>(Json, cancellationToken);
            return lookup is not null && (response.IsSuccessStatusCode == lookup.Found)
                ? lookup
                : new SupportTicketLookup(false, ticketId, null, lookup?.Message is { Length: > 0 } m ? m : FailureMessage);
        }
        catch (Exception ex) when (IsTransport(ex))
        {
            return new SupportTicketLookup(false, ticketId, null, FailureMessage);
        }
    }

    public async Task<SupportCreateResult> CreateAsync(SupportRequestDraft draft, CancellationToken cancellationToken = default)
    {
        try
        {
            var http = httpClientFactory.CreateClient(HttpClientName);
            using var response = await http.PostAsJsonAsync(BasePath, draft, Json, cancellationToken);
            switch (response.StatusCode)
            {
                case HttpStatusCode.Created:
                    var created = await response.Content.ReadFromJsonAsync<CreateSupportRequestResult>(Json, cancellationToken);
                    return created is null ? Failure(CreateFailureMessage) : new SupportCreateResult(created, [], null);
                case HttpStatusCode.BadRequest:
                    var validation = await response.Content.ReadFromJsonAsync<SupportValidationResult>(Json, cancellationToken);
                    return new SupportCreateResult(null, validation?.Issues ?? [], "The request has validation issues. No ticket was created.");
                default:
                    var message = await ReadMessageAsync(response, cancellationToken);
                    return Failure(message ?? CreateFailureMessage);
            }
        }
        catch (Exception ex) when (IsTransport(ex))
        {
            return Failure(CreateFailureMessage);
        }
    }

    private static SupportCreateResult Failure(string message) => new(null, [], message);

    private static async Task<string?> ReadMessageAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            using var doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            return doc.RootElement.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool IsTransport(Exception ex) =>
        ex is HttpRequestException or JsonException or NotSupportedException or TaskCanceledException;
}
