using Microsoft.Extensions.AI;

namespace AgenticUiDemo.AgentServer.Model;

public sealed class SupportFlowModelOptions
{
    public const string SectionName = "SupportFlow:Model";

    public string? Endpoint { get; set; }

    public string? Deployment { get; set; }

    public string? ApiKey { get; set; }

    public IReadOnlyList<string> MissingSettings()
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(Endpoint))
        {
            missing.Add($"{SectionName}:{nameof(Endpoint)}");
        }

        if (string.IsNullOrWhiteSpace(Deployment))
        {
            missing.Add($"{SectionName}:{nameof(Deployment)}");
        }

        return missing;
    }
}

public sealed class ModelConfigurationMissingException(IReadOnlyList<string> missing)
    : InvalidOperationException(
        $"Model configuration missing: set {string.Join(", ", missing)}.")
{
    public IReadOnlyList<string> Missing { get; } = missing;
}

// Registered when model settings are absent so the server still starts and reports a clear error on use.
internal sealed class MissingModelChatClient(IReadOnlyList<string> missing) : IChatClient
{
    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        => throw new ModelConfigurationMissingException(missing);

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        => throw new ModelConfigurationMissingException(missing);

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}

