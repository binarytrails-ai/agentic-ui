using AgenticUiDemo.AgentServer.Agent;
using AgenticUiDemo.Contracts;
using Microsoft.Extensions.AI;

namespace AgenticUiDemo.UnitTests;

public class SupportAgentTests
{
    [Fact]
    [Trait("Feature", "F09")]
    public void ValidationTool_IncompleteDraft_ReportsNotReady()
    {
        var result = SupportAgent.ValidateSupportRequest(new SupportRequestDraft(Title: "Printer down"));

        Assert.False(result.IsReadyForSubmission);
        Assert.Contains(result.Issues, i => i.Field == SupportFieldNames.Description);
    }

    [Fact]
    [Trait("Feature", "F09")]
    public void Create_ChatClient_ReturnsSingleNamedAgentWithValidationTool()
    {
        var agent = SupportAgent.Create(new NoopClient());

        Assert.Equal(SupportAgent.Name, agent.Name);
        Assert.Equal(SupportAgent.ValidationToolName, SupportAgent.CreateValidationTool().Name);
    }

    [Fact]
    [Trait("Feature", "F09")]
    public void Instructions_Always_CoverSafetyRules()
    {
        Assert.Contains("Never change a value the user gave", SupportAgent.Instructions);
        Assert.Contains("validate_support_request", SupportAgent.Instructions);
        Assert.Contains("Never generate HTML", SupportAgent.Instructions);
        Assert.Contains("ticket ID", SupportAgent.Instructions);
    }

    [Fact]
    [Trait("Feature", "F42")]
    public void Instructions_Always_DescribeConversationFlowAndRejectionHandling()
    {
        Assert.Contains("ask one short clarifying question", SupportAgent.Instructions);
        Assert.Contains("request_missing_information once", SupportAgent.Instructions);
        Assert.Contains("Put facts that have no field", SupportAgent.Instructions);
        Assert.Contains("unless the user explicitly asks to change it in their latest message", SupportAgent.Instructions);
        Assert.Contains("submit_support_request with the same complete draft", SupportAgent.Instructions);
        Assert.Contains("fill criticalJustification from the user's words", SupportAgent.Instructions);
        Assert.Contains(SupportSubmission.EditedRejectionReason, SupportAgent.Instructions);
        Assert.Contains(SupportSubmission.SupersededRejectionReason, SupportAgent.Instructions);
        Assert.Contains($"reply exactly: {SupportSubmission.DeniedMessage}", SupportAgent.Instructions);
    }

    [Theory]
    [Trait("Feature", "F42")]
    [InlineData("open_support_form")]
    [InlineData("focus_support_field")]
    [InlineData("show_support_summary")]
    [InlineData("update_support_form")]
    public void Instructions_Always_OmitRemovedTools(string removedTool)
    {
        Assert.DoesNotContain(removedTool, SupportAgent.Instructions);
    }

    private sealed class NoopClient : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
