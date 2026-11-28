using System.Diagnostics;
using System.Text.Json;
using AgenticUiDemo.AgentServer.Agent;
using AgenticUiDemo.Contracts;
using Microsoft.Extensions.AI;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace AgenticUiDemo.AgentServer.Mcp;

public sealed class McpClientOptions
{
    public const string HttpClientName = "support-desk";

    /// <summary>Aspire service-discovery address of the support desk MCP endpoint; resolved by the discovery-enabled HttpClient.</summary>
    public Uri Endpoint { get; set; } = new("http://support-desk/mcp");

    public TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromSeconds(15);

    public TimeSpan ToolTimeout { get; set; } = TimeSpan.FromSeconds(30);
}

public sealed class McpUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Owns one reusable MCP SDK client and exposes the discovered tools to the agent.</summary>
public sealed class McpSupportClient(
    IHttpClientFactory httpClientFactory,
    McpClientOptions options,
    ILogger<McpSupportClient> logger) : IAsyncDisposable
{
    public const string CreateToolName = "create_support_request";
    public const string GetToolName = "get_support_request";
    public const string UnavailableMessage = "The ticket system is currently unavailable. No ticket was created. Please try again shortly.";
    public const string TimeoutMessage = "The ticket system timed out. No ticket was created.";
    public const string CreateFailedMessage = "The ticket could not be created. No ticket was created. Please try again.";
    public const string MalformedMessage = "The support request input was missing or malformed. No ticket was created.";

    private readonly SemaphoreSlim gate = new(1, 1);
    private McpClient? client;
    private AIFunction? guardedCreate;

    public async Task<IReadOnlyList<McpClientTool>> DiscoverToolsAsync(CancellationToken cancellationToken = default)
    {
        var tools = await CallAsync("tool discovery", options.ConnectTimeout, UnavailableMessage,
            (mcp, token) => mcp.ListToolsAsync(cancellationToken: token).AsTask(), cancellationToken);
        logger.LogInformation("Discovered {ToolCount} MCP tools", tools.Count);
        return tools.ToList();
    }

    /// <summary>Returns create_support_request guarded so it fails safely. Callers must wrap it with an approval requirement.</summary>
    /// <remarks>
    /// Resolved lazily and cached: the agent registers the submit tool at startup without waiting for the support desk,
    /// and a failed resolution is retried on the next call. The guarded wrapper reconnects on its own after failures.
    /// </remarks>
    public async ValueTask<AIFunction> GetGuardedCreateToolAsync(CancellationToken cancellationToken = default)
    {
        if (guardedCreate is { } cached)
        {
            return cached;
        }

        var create = await FindCreateToolAsync(cancellationToken);
        var guarded = new GuardedMcpFunction(create, ReconnectAsync, options.ToolTimeout, logger);
        return Interlocked.CompareExchange(ref guardedCreate, guarded, null) ?? guarded;
    }

    /// <summary>Reads a stored ticket through the MCP SDK (get_support_request). Never throws for MCP failures.</summary>
    public async Task<SupportTicketLookup> GetTicketAsync(string ticketId, CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await CallAsync(GetToolName, options.ToolTimeout, UnavailableLookupMessage,
                (mcp, token) => mcp.CallToolAsync(GetToolName, new Dictionary<string, object?> { ["ticketId"] = ticketId }, cancellationToken: token).AsTask(),
                cancellationToken);
            var lookup = result.IsError == true ? null : ReadJson<SupportTicketLookup>(result);
            return lookup ?? new SupportTicketLookup(false, ticketId, null, "The ticket could not be read.");
        }
        catch (McpUnavailableException)
        {
            return new SupportTicketLookup(false, ticketId, null, UnavailableLookupMessage);
        }
    }

    private static readonly JsonSerializerOptions LookupJson = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Runs one MCP call with a timeout. On failure it drops the connection so the next call reconnects, logs only the
    /// operation and exception type, and throws <see cref="McpUnavailableException"/> with the user-safe message.
    /// </summary>
    private async Task<T> CallAsync<T>(
        string operation, TimeSpan timeout, string unavailableMessage,
        Func<McpClient, CancellationToken, Task<T>> call, CancellationToken cancellationToken)
    {
        try
        {
            var mcp = await GetClientAsync(cancellationToken);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            linked.CancelAfter(timeout);
            return await call(mcp, linked.Token);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            await ResetAsync();
            logger.LogError("MCP {Operation} failed ({ExceptionType})", operation, ex.GetType().Name);
            throw new McpUnavailableException(unavailableMessage, ex);
        }
    }

    private static T? ReadJson<T>(CallToolResult result) where T : class
    {
        var json = result.StructuredContent is { ValueKind: JsonValueKind.Object } structured
            ? structured.GetRawText()
            : result.Content.OfType<TextContentBlock>().FirstOrDefault()?.Text;
        return json is null ? null : JsonSerializer.Deserialize<T>(json, LookupJson);
    }

    public const string UnavailableLookupMessage = "The ticket system is currently unavailable. Please try again shortly.";

    private async Task<AIFunction> ReconnectAsync(CancellationToken cancellationToken)
    {
        await ResetAsync();
        return await FindCreateToolAsync(cancellationToken);
    }
    private async Task<AIFunction> FindCreateToolAsync(CancellationToken cancellationToken)
    {
        var tools = await DiscoverToolsAsync(cancellationToken);
        var create = tools.FirstOrDefault(t => t.Name == CreateToolName);
        if (create is null)
        {
            logger.LogError("MCP server does not expose required tool {ToolName}", CreateToolName);
            throw new McpUnavailableException(UnavailableMessage);
        }

        return create;
    }

    private async Task<McpClient> GetClientAsync(CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (client is not null)
            {
                return client;
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(options.ConnectTimeout);
            var http = httpClientFactory.CreateClient(McpClientOptions.HttpClientName);
            var transport = new HttpClientTransport(new HttpClientTransportOptions { Endpoint = options.Endpoint }, http);
            client = await McpClient.CreateAsync(transport, cancellationToken: timeout.Token);
            logger.LogInformation("Connected to MCP server");
            return client;
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task ResetAsync()
    {
        await gate.WaitAsync();
        try
        {
            var old = client;
            client = null;
            if (old is not null)
            {
                await old.DisposeAsync();
            }
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Disposing MCP client failed");
        }
        finally
        {
            gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await ResetAsync();
        gate.Dispose();
    }

    /// <summary>Logs start/completion/duration/failure (never arguments or results) and converts failures to a user-safe result.</summary>
    public sealed class GuardedMcpFunction(
        AIFunction inner,
        Func<CancellationToken, Task<AIFunction>> refresh,
        TimeSpan timeout,
        ILogger logger) : DelegatingAIFunction(inner)
    {
        private AIFunction target = inner;

        protected override async ValueTask<object?> InvokeCoreAsync(AIFunctionArguments arguments, CancellationToken cancellationToken)
        {
            if (arguments.Count == 0 || !arguments.TryGetValue("input", out var input) || input is null)
            {
                logger.LogWarning("MCP tool {ToolName} rejected: malformed input", Name);
                return MalformedMessage;
            }

            logger.LogInformation("MCP tool {ToolName} started", Name);
            SupportTelemetry.Emit(SupportTelemetry.McpCreateStarted, (SupportTelemetry.ToolTag, Name));
            var stopwatch = Stopwatch.StartNew();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(timeout);
            try
            {
                var result = await target.InvokeAsync(arguments, cts.Token);
                if (IsErrorResult(result))
                {
                    logger.LogError("MCP tool {ToolName} returned an error result after {ElapsedMs} ms", Name, stopwatch.ElapsedMilliseconds);
                    Complete(stopwatch, "failed");
                    return CreateFailedMessage;
                }

                logger.LogInformation("MCP tool {ToolName} completed in {ElapsedMs} ms", Name, stopwatch.ElapsedMilliseconds);
                Complete(stopwatch, "succeeded");
                return result;
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError("MCP tool {ToolName} failed after {ElapsedMs} ms ({ExceptionType})",
                    Name, stopwatch.ElapsedMilliseconds, ex.GetType().Name);
                Complete(stopwatch, "failed");
                if (ex is McpException)
                {
                    return CreateFailedMessage;
                }

                await TryRefreshAsync();
                return ex is OperationCanceledException ? TimeoutMessage : UnavailableMessage;
            }
        }

        private static void Complete(Stopwatch stopwatch, string outcome)
        {
            SupportTelemetry.Emit(SupportTelemetry.McpCreateCompleted,
                (SupportTelemetry.OutcomeTag, outcome), (SupportTelemetry.DurationMsTag, stopwatch.ElapsedMilliseconds));
            SupportTelemetry.RecordMcpCreateDuration(stopwatch.Elapsed.TotalMilliseconds, outcome);
        }

        private static bool IsErrorResult(object? result) => result switch
        {
            CallToolResult call => call.IsError == true,
            JsonElement { ValueKind: JsonValueKind.Object } json =>
                json.TryGetProperty("isError", out var flag) && flag.ValueKind == JsonValueKind.True,
            _ => false,
        };

        // Reconnect so a later attempt does not reuse a dead connection.
        private async Task TryRefreshAsync()
        {
            try
            {
                using var cts = new CancellationTokenSource(timeout);
                target = await refresh(cts.Token);
            }
            catch (Exception)
            {
            }
        }
    }
}
