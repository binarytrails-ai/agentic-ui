using System.Runtime.CompilerServices;
using System.Text.Json;
using AgenticUiDemo.Contracts;
using Microsoft.Extensions.AI;

namespace AgenticUiDemo.AgentServer.Agent;

/// <summary>
/// Sits below function invocation. A submit call whose draft fails deterministic validation is rewritten into a
/// validate_support_request call, so approval is never requested (and MCP never called) for an invalid request.
/// </summary>
public sealed class SubmissionGuardChatClient(IChatClient inner) : DelegatingChatClient(inner)
{
    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var response = await base.GetResponseAsync(messages, options, cancellationToken);
        foreach (var message in response.Messages)
        {
            Guard(message.Contents);
        }

        return response;
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await foreach (var update in base.GetStreamingResponseAsync(messages, options, cancellationToken))
        {
            Guard(update.Contents);
            yield return update;
        }
    }

    private static void Guard(IList<AIContent> contents)
    {
        for (var i = 0; i < contents.Count; i++)
        {
            if (contents[i] is FunctionCallContent { Name: SupportAgent.SubmitToolName } call && !IsValid(call))
            {
                var arguments = new Dictionary<string, object?> { ["draft"] = Request(call) };
                contents[i] = new FunctionCallContent(call.CallId, SupportAgent.ValidationToolName, arguments);
            }
        }
    }

    private static object? Request(FunctionCallContent call) =>
        call.Arguments is not null && call.Arguments.TryGetValue("request", out var value) ? value : null;

    private static bool IsValid(FunctionCallContent call)
    {
        try
        {
            var raw = Request(call);
            var draft = raw switch
            {
                SupportRequestDraft typed => typed,
                JsonElement json => json.Deserialize<SupportRequestDraft>(JsonSerializerOptions.Web),
                null => null,
                _ => JsonSerializer.Deserialize<SupportRequestDraft>(JsonSerializer.Serialize(raw, JsonSerializerOptions.Web), JsonSerializerOptions.Web),
            };
            return draft is not null && SupportRequestValidator.Validate(draft).IsReadyForSubmission;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
