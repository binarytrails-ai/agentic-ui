using AgenticUiDemo.Contracts;
using AgenticUiDemo.Web.State;
using Microsoft.Extensions.AI;

namespace AgenticUiDemo.ComponentTests;

public class UnsupportedToolTests
{
    [Fact]
    [Trait("Feature", "F20")]
    public async Task GetResponseAsync_ModelCallsUnregisteredTool_ReturnsNotFoundResultAndShowsNothing()
    {
        var surface = new SupportToolSurface();
        var tools = new SupportFrontendTools(surface);
        var model = new ScriptedClient();
        var client = new FunctionInvokingChatClient(model);

        await client.GetResponseAsync(
            [new ChatMessage(ChatRole.User, "go")],
            new ChatOptions { Tools = [.. tools.CreateFunctions()] },
            TestContext.Current.CancellationToken);

        var result = model.Seen.SelectMany(m => m.Contents).OfType<FunctionResultContent>().Single();
        Assert.False(string.IsNullOrWhiteSpace(result.Result?.ToString()));
        Assert.Null(surface.Notification);
    }

    [Fact]
    [Trait("Feature", "F20")]
    public void SubmissionResult_ErrorMessageInsteadOfTicket_ReturnsNoTicketId()
    {
        Assert.Null(SubmissionResult.TryGetTicketId("The ticket system is currently unavailable. No ticket was created. Please try again shortly."));
    }

    private sealed class ScriptedClient : IChatClient
    {
        public List<ChatMessage> Seen { get; } = [];

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            var list = messages.ToList();
            Seen.AddRange(list);
            return Task.FromResult(list.Any(m => m.Contents.OfType<FunctionResultContent>().Any())
                ? new ChatResponse(new ChatMessage(ChatRole.Assistant, "done"))
                : new ChatResponse(new ChatMessage(ChatRole.Assistant, [new FunctionCallContent("c1", "delete_everything", new Dictionary<string, object?>())])));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
