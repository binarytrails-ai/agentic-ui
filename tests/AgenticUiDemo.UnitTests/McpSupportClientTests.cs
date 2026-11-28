using AgenticUiDemo.AgentServer.Mcp;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace AgenticUiDemo.UnitTests;

public class McpSupportClientTests
{
    private const string Secret = "secret.person@example.com";

    [Fact]
    [Trait("Feature", "F11")]
    public async Task DiscoverToolsAsync_ServerUnreachable_ThrowsUserSafeUnavailable()
    {
        var logger = new CapturingLogger<McpSupportClient>();
        await using var client = new McpSupportClient(
            new FakeHttpClientFactory(new ThrowingHandler()),
            new McpClientOptions { Endpoint = new Uri("http://support-desk/mcp"), ConnectTimeout = TimeSpan.FromSeconds(5) },
            logger);

        var ex = await Assert.ThrowsAsync<McpUnavailableException>(
            () => client.DiscoverToolsAsync(TestContext.Current.CancellationToken));

        Assert.Equal(McpSupportClient.UnavailableMessage, ex.Message);
        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Error);
    }

    [Fact]
    [Trait("Feature", "F11")]
    public async Task InvokeAsync_MissingInput_ReturnsMalformedWithoutCallingTool()
    {
        var called = false;
        var guarded = Guard(AIFunctionFactory.Create((string input) => { called = true; return "x"; }, "create_support_request"));

        var result = await guarded.InvokeAsync(new AIFunctionArguments(), TestContext.Current.CancellationToken);

        Assert.Equal(McpSupportClient.MalformedMessage, result);
        Assert.False(called);
    }

    [Fact]
    [Trait("Feature", "F11")]
    public async Task InvokeAsync_ToolThrows_ReturnsSafeMessageAndLogsNoInput()
    {
        var logger = new CapturingLogger<McpSupportClient>();
        var inner = AIFunctionFactory.Create(
            (Func<string, string>)(input => throw new InvalidOperationException(input)),
            new AIFunctionFactoryOptions { Name = "create_support_request" });
        var guarded = Guard(inner, logger);

        var result = await guarded.InvokeAsync(
            new AIFunctionArguments { ["input"] = Secret }, TestContext.Current.CancellationToken);

        Assert.Equal(McpSupportClient.UnavailableMessage, result);
        Assert.DoesNotContain(logger.Entries, e => e.Text.Contains(Secret, StringComparison.Ordinal));
        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Error && e.Text.Contains("failed"));
    }

    [Fact]
    [Trait("Feature", "F11")]
    public async Task InvokeAsync_ToolExceedsTimeout_ReturnsTimeoutMessage()
    {
        var inner = AIFunctionFactory.Create(
            async (string input, CancellationToken ct) => { await Task.Delay(TimeSpan.FromSeconds(30), ct); return "x"; },
            new AIFunctionFactoryOptions { Name = "create_support_request" });
        var guarded = new McpSupportClient.GuardedMcpFunction(
            inner, _ => Task.FromResult<AIFunction>(inner), TimeSpan.FromMilliseconds(50), new CapturingLogger<McpSupportClient>());

        var result = await guarded.InvokeAsync(
            new AIFunctionArguments { ["input"] = "a" }, TestContext.Current.CancellationToken);

        Assert.Equal(McpSupportClient.TimeoutMessage, result);
    }

    private static McpSupportClient.GuardedMcpFunction Guard(AIFunction inner, ILogger? logger = null) =>
        new(inner, _ => Task.FromResult(inner), TimeSpan.FromSeconds(5), logger ?? new CapturingLogger<McpSupportClient>());

    private sealed class ThrowingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("connection refused");
    }

    private sealed class FakeHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Text)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception) + exception));
    }
}
