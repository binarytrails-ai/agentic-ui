using System.Runtime.CompilerServices;
using AgenticUiDemo.Contracts;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace AgenticUiDemo.AgentServer.Agent;

/// <summary>
/// Emits the approval workflow events. A request is observed in the agent output; a response (accepted or denied)
/// is observed in the input of the run that resumes the paused call. No arguments or content are recorded.
/// </summary>
public sealed class ApprovalTelemetryAgent(AIAgent inner) : DelegatingAIAgent(inner)
{
    protected override async Task<AgentResponse> RunCoreAsync(
        IEnumerable<ChatMessage> messages, AgentSession? session, AgentRunOptions? options, CancellationToken cancellationToken)
    {
        var input = messages as IList<ChatMessage> ?? messages.ToList();
        ObserveResponses(input.SelectMany(m => m.Contents));
        var response = await base.RunCoreAsync(input, session, options, cancellationToken);
        ObserveRequests(response.Messages.SelectMany(m => m.Contents));
        return response;
    }

    protected override async IAsyncEnumerable<AgentResponseUpdate> RunCoreStreamingAsync(
        IEnumerable<ChatMessage> messages, AgentSession? session, AgentRunOptions? options,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var input = messages as IList<ChatMessage> ?? messages.ToList();
        ObserveResponses(input.SelectMany(m => m.Contents));
        await foreach (var update in base.RunCoreStreamingAsync(input, session, options, cancellationToken))
        {
            ObserveRequests(update.Contents);
            yield return update;
        }
    }

    private static void ObserveRequests(IEnumerable<AIContent> contents)
    {
        foreach (var request in contents.OfType<ToolApprovalRequestContent>())
        {
            SupportTelemetry.Emit(SupportTelemetry.ApprovalRequested, (SupportTelemetry.ToolTag, ToolName(request.ToolCall)));
        }
    }

    private static void ObserveResponses(IEnumerable<AIContent> contents)
    {
        foreach (var response in contents.OfType<ToolApprovalResponseContent>())
        {
            SupportTelemetry.Emit(
                response.Approved ? SupportTelemetry.ApprovalAccepted : SupportTelemetry.ApprovalDenied,
                (SupportTelemetry.ToolTag, ToolName(response.ToolCall)));
        }
    }

    private static string? ToolName(ToolCallContent? call) => (call as FunctionCallContent)?.Name;
}
