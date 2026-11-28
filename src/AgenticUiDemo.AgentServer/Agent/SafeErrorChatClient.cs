using System.Runtime.CompilerServices;
using AgenticUiDemo.AgentServer.Model;
using Microsoft.Extensions.AI;

namespace AgenticUiDemo.AgentServer.Agent;

/// <summary>An error whose message is safe to show to the user. Technical details are logged, never carried.</summary>
public sealed class AgentUserFacingException(string message) : Exception(message);

/// <summary>
/// Converts model failures (missing configuration, timeouts, provider errors) into concise user-safe errors and logs the
/// technical details server-side. Prompt and message contents are never logged.
/// </summary>
public sealed class SafeErrorChatClient(IChatClient inner, ILogger<SafeErrorChatClient> logger) : DelegatingChatClient(inner)
{
    public const string NotConfiguredMessage = "The assistant is not configured yet. Ask an administrator to set the model settings.";
    public const string TimeoutMessage = "The assistant took too long to respond. Your draft is kept. Please try again.";
    public const string FailureMessage = "The assistant ran into a problem. Your draft is kept. Please try again.";

    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.GetResponseAsync(messages, options, cancellationToken);
        }
        catch (Exception ex) when (ShouldConvert(ex, cancellationToken))
        {
            throw Convert(ex);
        }
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        IAsyncEnumerator<ChatResponseUpdate> enumerator;
        try
        {
            enumerator = base.GetStreamingResponseAsync(messages, options, cancellationToken).GetAsyncEnumerator(cancellationToken);
        }
        catch (Exception ex) when (ShouldConvert(ex, cancellationToken))
        {
            throw Convert(ex);
        }

        await using (enumerator)
        {
            while (true)
            {
                ChatResponseUpdate current;
                try
                {
                    if (!await enumerator.MoveNextAsync())
                    {
                        yield break;
                    }

                    current = enumerator.Current;
                }
                catch (Exception ex) when (ShouldConvert(ex, cancellationToken))
                {
                    throw Convert(ex);
                }

                yield return current;
            }
        }
    }

    private static bool ShouldConvert(Exception ex, CancellationToken cancellationToken) =>
        ex is not AgentUserFacingException && !cancellationToken.IsCancellationRequested;

    private AgentUserFacingException Convert(Exception ex)
    {
        switch (ex)
        {
            case ModelConfigurationMissingException missing:
                logger.LogError("Model configuration is missing: {MissingSettings}", string.Join(", ", missing.Missing));
                return new AgentUserFacingException(NotConfiguredMessage);
            case TimeoutException or OperationCanceledException:
                logger.LogError("Model request timed out ({ExceptionType})", ex.GetType().Name);
                return new AgentUserFacingException(TimeoutMessage);
            default:
                logger.LogError(ex, "Model request failed ({ExceptionType})", ex.GetType().Name);
                return new AgentUserFacingException(FailureMessage);
        }
    }
}
