using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace AgenticUiDemo.Contracts;

/// <summary>
/// Custom ActivitySource and Meter shared by Web, Agent Server and MCP Server (registered in ServiceDefaults).
/// Event spans only ever carry the allow-listed, non-sensitive tags below: never the description or prompts.
/// </summary>
public static class SupportTelemetry
{
    public const string SourceName = "AgenticUiDemo.Support";

    /// <summary>Source names for Microsoft.Extensions.AI / Agent Framework telemetry created by this solution.</summary>
    public const string ChatSourceName = "AgenticUiDemo.AI.Chat";
    public const string AgentSourceName = "AgenticUiDemo.AI.Agent";

    public const string ApprovalRequested = "support.approval.requested";
    public const string ApprovalDenied = "support.approval.denied";
    public const string ApprovalAccepted = "support.approval.accepted";
    public const string McpCreateStarted = "support.mcp.create.started";
    public const string McpCreateCompleted = "support.mcp.create.completed";
    public const string TicketCreated = "support.ticket.created";

    public const string TicketIdTag = "support.ticket.id";
    public const string OutcomeTag = "support.outcome";
    public const string ToolTag = "support.tool.name";
    public const string DurationMsTag = "support.duration_ms";

    public static readonly ActivitySource Source = new(SourceName);
    public static readonly Meter Meter = new(SourceName);

    private static readonly Counter<long> Events = Meter.CreateCounter<long>("support.events", description: "Support workflow events by name.");
    private static readonly Histogram<double> McpCreateDuration = Meter.CreateHistogram<double>("support.mcp.create.duration", "ms", "Duration of MCP create_support_request calls.");

    public static IReadOnlyList<string> AllowedTagKeys { get; } = [TicketIdTag, OutcomeTag, ToolTag, DurationMsTag];

    /// <summary>Emits a short span for a workflow event and counts it. Tags are limited to <see cref="AllowedTagKeys"/>.</summary>
    public static void Emit(string eventName, params (string Key, object? Value)[] tags)
    {
        Events.Add(1, new KeyValuePair<string, object?>("event", eventName));
        using var activity = Source.StartActivity(eventName, ActivityKind.Internal);
        if (activity is null)
        {
            return;
        }

        foreach (var (key, value) in tags)
        {
            if (value is not null && AllowedTagKeys.Contains(key))
            {
                activity.SetTag(key, value);
            }
        }
    }

    public static void RecordMcpCreateDuration(double milliseconds, string outcome) =>
        McpCreateDuration.Record(milliseconds, new KeyValuePair<string, object?>(OutcomeTag, outcome));
}
