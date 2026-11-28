using System.ComponentModel;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AgenticUiDemo.AgentServer.Mcp;
using AgenticUiDemo.Contracts;
using Microsoft.Extensions.AI;

namespace AgenticUiDemo.AgentServer.Agent;

/// <summary>
/// The approval-required submission operation. The function framework pauses the run for human approval before
/// this body runs; the body validates again and only then calls the guarded MCP create tool.
/// </summary>
public static class SupportSubmission
{
    public const string DeniedMessage = "Nothing was submitted. You can continue editing the request.";
    public const string InvalidMessage = "The request is not ready to submit. No ticket was created.";
    public const string EditedRejectionReason = "The user edited the request.";
    public const string SupersededRejectionReason = "Superseded by a new user message.";

    /// <summary>True when a rejection means the draft changed and must be re-validated and re-proposed, not that the user declined.</summary>
    public static bool IsReproposeRejection(string? text) =>
        text is not null
        && (text.Contains(EditedRejectionReason, StringComparison.Ordinal)
            || text.Contains(SupersededRejectionReason, StringComparison.Ordinal));

    public static AITool CreateApprovalRequiredTool(AIFunction createTool) =>
        CreateApprovalRequiredTool(_ => ValueTask.FromResult(createTool));

    /// <summary>
    /// Registers the submit tool without resolving the MCP create tool yet. The resolver runs only after approval, so the
    /// agent starts even when the support desk is not reachable and recovers once it is.
    /// </summary>
    public static AITool CreateApprovalRequiredTool(Func<CancellationToken, ValueTask<AIFunction>> resolveCreateTool) =>
        new ApprovalRequiredAIFunction(AIFunctionFactory.Create(
            async (
                [Description("The complete support request to submit. It is validated before approval is requested.")] SupportRequestDraft request,
                CancellationToken cancellationToken) => await SubmitAsync(resolveCreateTool, request, cancellationToken),
            SupportAgent.SubmitToolName,
            "Submits the support request as a ticket. Requires explicit human approval; call only after validate_support_request reports the request is ready."));

    public static Task<object?> SubmitAsync(AIFunction createTool, SupportRequestDraft request, CancellationToken cancellationToken) =>
        SubmitAsync(_ => ValueTask.FromResult(createTool), request, cancellationToken);

    public static async Task<object?> SubmitAsync(
        Func<CancellationToken, ValueTask<AIFunction>> resolveCreateTool, SupportRequestDraft request, CancellationToken cancellationToken)
    {
        if (!SupportRequestValidator.Validate(request).IsReadyForSubmission)
        {
            return InvalidMessage;
        }

        AIFunction createTool;
        try
        {
            createTool = await resolveCreateTool(cancellationToken);
        }
        catch (McpUnavailableException ex)
        {
            return ex.Message;
        }

        var input = new Dictionary<string, object?>
        {
            ["title"] = request.Title!.Trim(),
            ["affectedService"] = request.AffectedService!.Value.ToString(),
            ["category"] = request.Category!.Value.ToString(),
            ["severity"] = request.Severity!.Value.ToString(),
            ["affectedScope"] = request.AffectedScope!.Value.ToString(),
            ["location"] = request.Location?.Trim(),
            ["description"] = request.Description!.Trim(),
            ["criticalJustification"] = request.CriticalJustification?.Trim(),
            ["idempotencyKey"] = IdempotencyKey(request),
        };

        return await createTool.InvokeAsync(new AIFunctionArguments { ["input"] = input }, cancellationToken);
    }

    /// <summary>Same content always yields the same key so a repeated approval cannot create a second ticket.</summary>
    public static string IdempotencyKey(SupportRequestDraft request)
    {
        var normalized = JsonSerializer.Serialize(request with
        {
            Title = request.Title?.Trim(),
            Location = request.Location?.Trim(),
            Description = request.Description?.Trim(),
            CriticalJustification = request.CriticalJustification?.Trim(),
        });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
    }
}
