using AgenticUiDemo.AgentServer.Agent;
using AgenticUiDemo.AgentServer.Mcp;
using AgenticUiDemo.AgentServer.Model;
using AgenticUiDemo.Contracts;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol;

namespace AgenticUiDemo.UnitTests;

public class ErrorHandlingTests
{
    private const string Secret = "secret.person@example.com";

    [Fact]
    [Trait("Feature", "F20")]
    public async Task GetResponseAsync_ModelConfigMissing_ThrowsUserSafeMessageWithoutSettingNames()
    {
        var configuration = new ConfigurationBuilder().Build();
        using var provider = new ServiceCollection().AddSupportFlowChatClient(configuration).BuildServiceProvider();
        var client = new SafeErrorChatClient(provider.GetRequiredService<IChatClient>(), NullLogger<SafeErrorChatClient>.Instance);

        var ex = await Assert.ThrowsAsync<AgentUserFacingException>(
            () => client.GetResponseAsync([new ChatMessage(ChatRole.User, "hi")], cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(SafeErrorChatClient.NotConfiguredMessage, ex.Message);
        Assert.DoesNotContain("SupportFlow:", ex.Message);
    }

    [Fact]
    [Trait("Feature", "F20")]
    public async Task GetStreamingResponseAsync_ProviderThrowsMidStream_ThrowsGenericMessageAndLogsNoContent()
    {
        var logger = new CapturingLogger<SafeErrorChatClient>();
        var client = new SafeErrorChatClient(new ThrowingChatClient(new InvalidOperationException(Secret)), logger);

        var ex = await Assert.ThrowsAsync<AgentUserFacingException>(async () =>
        {
            await foreach (var _ in client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, Secret)], cancellationToken: TestContext.Current.CancellationToken))
            {
            }
        });

        Assert.Equal(SafeErrorChatClient.FailureMessage, ex.Message);
        Assert.DoesNotContain(Secret, ex.Message);
        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Error);
    }

    [Fact]
    [Trait("Feature", "F20")]
    public async Task GetResponseAsync_ProviderTimesOut_ThrowsTimeoutMessage()
    {
        var client = new SafeErrorChatClient(new ThrowingChatClient(new TimeoutException()), NullLogger<SafeErrorChatClient>.Instance);

        var ex = await Assert.ThrowsAsync<AgentUserFacingException>(
            () => client.GetResponseAsync([new ChatMessage(ChatRole.User, "hi")], cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(SafeErrorChatClient.TimeoutMessage, ex.Message);
    }

    [Fact]
    [Trait("Feature", "F20")]
    public async Task InvokeAsync_McpToolErrors_ReturnsTicketNotCreatedMessage()
    {
        var inner = AIFunctionFactory.Create(
            (Func<string, string>)(input => throw new McpException("Tool failed with " + input)),
            new AIFunctionFactoryOptions { Name = "create_support_request" });
        var guarded = new McpSupportClient.GuardedMcpFunction(
            inner, _ => Task.FromResult<AIFunction>(inner), TimeSpan.FromSeconds(5), NullLogger.Instance);

        var result = await guarded.InvokeAsync(new AIFunctionArguments { ["input"] = "x" }, TestContext.Current.CancellationToken);

        Assert.Equal(McpSupportClient.CreateFailedMessage, result);
    }

    [Fact]
    [Trait("Feature", "F20")]
    public async Task SubmitAsync_McpUnavailable_ReturnsUnavailableMessageWithoutTicketId()
    {
        var create = AIFunctionFactory.Create(
            (Func<string, string>)(_ => throw new HttpRequestException("refused")),
            new AIFunctionFactoryOptions { Name = "create_support_request" });
        var guarded = new McpSupportClient.GuardedMcpFunction(
            create, _ => throw new McpUnavailableException("down"), TimeSpan.FromSeconds(5), NullLogger.Instance);

        var result = await SupportSubmission.SubmitAsync(guarded, ReadyDraft(), TestContext.Current.CancellationToken);

        Assert.Equal(McpSupportClient.UnavailableMessage, result);
        Assert.DoesNotContain("SUP-", (string)result!);
    }

    [Fact]
    [Trait("Feature", "F20")]
    public async Task SubmitAsync_InvalidDraft_ReturnsInvalidMessageWithoutCallingMcp()
    {
        var called = false;
        var create = AIFunctionFactory.Create((string input) => { called = true; return "x"; }, "create_support_request");

        var result = await SupportSubmission.SubmitAsync(create, new SupportRequestDraft(), TestContext.Current.CancellationToken);

        Assert.Equal(SupportSubmission.InvalidMessage, result);
        Assert.False(called);
    }

    private static SupportRequestDraft ReadyDraft() => new(
        "Payroll unavailable", SupportService.Payroll, SupportCategory.ServiceUnavailable, SupportSeverity.High, AffectedScope.Team,
        "Melbourne", "Payroll returns a 503 error for every user since this morning.", null);

    private sealed class ThrowingChatClient(Exception exception) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw exception;

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            yield return new ChatResponseUpdate(ChatRole.Assistant, "partial");
            await Task.Yield();
            throw exception;
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Text)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }
}
