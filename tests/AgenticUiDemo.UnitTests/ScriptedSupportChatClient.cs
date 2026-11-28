using System.Text.Json;
using AgenticUiDemo.AgentServer.Agent;
using AgenticUiDemo.Contracts;
using Microsoft.Extensions.AI;

namespace AgenticUiDemo.UnitTests;

/// <summary>
/// Test-only stand-in for the model: validate, then propose submission, then react to the approval outcome.
/// Lets the real Agent Framework approval pipeline run without a live model.
/// </summary>
internal sealed class ScriptedSupportChatClient : IChatClient
{
    public static readonly SupportRequestDraft Draft = new(
        "Dynamics 365 access denied", SupportService.Microsoft365, SupportCategory.AccessIssue, SupportSeverity.High,
        AffectedScope.OneUser, Description: "Dynamics 365 shows an access denied message since today.");

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var list = messages.ToList();
        var turn = list.Count;
        var result = list.LastOrDefault()?.Contents.OfType<FunctionResultContent>().LastOrDefault();

        if (result is null || result.CallId.StartsWith(SupportAgent.SubmitToolName, StringComparison.Ordinal) && IsRepropose(result))
        {
            return Respond(Call(turn, SupportAgent.ValidationToolName, "draft"));
        }

        if (result.CallId.StartsWith(SupportAgent.ValidationToolName, StringComparison.Ordinal))
        {
            return Respond(Call(turn, SupportAgent.SubmitToolName, "request"));
        }

        // Successful creation: the frontend card is the response, so no text.
        return Text(result).Contains("SUP-", StringComparison.Ordinal)
            ? Respond()
            : Respond(new TextContent(SupportSubmission.DeniedMessage));
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }

    private static bool IsRepropose(FunctionResultContent result) => SupportSubmission.IsReproposeRejection(Text(result));

    private static string Text(FunctionResultContent result) => result.Result switch
    {
        null => string.Empty,
        string s => s,
        JsonElement json => json.GetRawText(),
        var other => JsonSerializer.Serialize(other),
    };

    private static FunctionCallContent Call(int turn, string name, string argument) =>
        new($"{name}-{turn}", name, new Dictionary<string, object?> { [argument] = Draft });

    private static Task<ChatResponse> Respond(params AIContent[] contents) =>
        Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, contents)));
}
