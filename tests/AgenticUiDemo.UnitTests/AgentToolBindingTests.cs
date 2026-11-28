using AgenticUiDemo.AgentServer.Agent;
using AgenticUiDemo.AgentServer.Mcp;
using AgenticUiDemo.Contracts;
using Microsoft.Extensions.AI;

namespace AgenticUiDemo.UnitTests;

public class AgentToolBindingTests
{
    private static readonly SupportRequestDraft ReadyDraft = new(
        "Payroll application unavailable", SupportService.Payroll, SupportCategory.ServiceUnavailable, SupportSeverity.High,
        AffectedScope.Office, "Melbourne", "Users receive HTTP 503.");

    [Fact]
    [Trait("Feature", "F36")]
    public async Task SubmitAsync_SupportDeskUnreachable_ReturnsUnavailableMessage()
    {
        var result = await SupportSubmission.SubmitAsync(
            _ => throw new McpUnavailableException(McpSupportClient.UnavailableMessage),
            ReadyDraft,
            TestContext.Current.CancellationToken);

        Assert.Equal(McpSupportClient.UnavailableMessage, result);
    }

    [Fact]
    [Trait("Feature", "F36")]
    public async Task SubmitAsync_ResolverFailedEarlier_RetriesAndCreatesOnNextCall()
    {
        var attempts = 0;
        var created = 0;
        var create = AIFunctionFactory.Create((object input) => { created++; return "Support request SUP-1 created."; }, "create_support_request");
        ValueTask<AIFunction> Resolve(CancellationToken _) =>
            ++attempts == 1 ? throw new McpUnavailableException(McpSupportClient.UnavailableMessage) : ValueTask.FromResult(create);

        await SupportSubmission.SubmitAsync(Resolve, ReadyDraft, TestContext.Current.CancellationToken);
        await SupportSubmission.SubmitAsync(Resolve, ReadyDraft, TestContext.Current.CancellationToken);

        Assert.Equal(2, attempts);
        Assert.Equal(1, created);
    }

    [Fact]
    [Trait("Feature", "F36")]
    public async Task SubmitAsync_InvalidDraft_DoesNotResolveCreateTool()
    {
        var resolved = false;

        await SupportSubmission.SubmitAsync(
            _ => { resolved = true; throw new InvalidOperationException(); },
            new SupportRequestDraft(Title: "Only a title"),
            TestContext.Current.CancellationToken);

        Assert.False(resolved);
    }

    [Fact]
    [Trait("Feature", "F36")]
    public void CreateApprovalRequiredTool_WithResolver_StillRequiresApproval()
    {
        var tool = SupportSubmission.CreateApprovalRequiredTool(_ => throw new InvalidOperationException("not resolved at registration"));

        Assert.IsType<ApprovalRequiredAIFunction>(tool);
    }
}
