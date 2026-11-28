using AgenticUiDemo.AgentServer.Model;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AgenticUiDemo.UnitTests;

public class ModelConfigurationTests
{
    private static ServiceProvider Build(Dictionary<string, string?> values)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        return new ServiceCollection().AddSupportFlowChatClient(configuration).BuildServiceProvider();
    }

    private static readonly Dictionary<string, string?> ValidModel = new()
    {
        ["SupportFlow:Model:Endpoint"] = "https://example.invalid/openai/v1/",
        ["SupportFlow:Model:Deployment"] = "gpt-test",
        ["SupportFlow:Model:ApiKey"] = "test-key",
    };

    [Fact]
    [Trait("Feature", "F08")]
    public async Task GetResponseAsync_WithoutModelConfig_ThrowsModelConfigurationMissing()
    {
        using var provider = Build([]);
        var client = provider.GetRequiredService<IChatClient>();

        var ex = await Assert.ThrowsAsync<ModelConfigurationMissingException>(
            () => client.GetResponseAsync("hi"));

        Assert.Contains("Model configuration missing", ex.Message);
        Assert.Contains("SupportFlow:Model:Endpoint", ex.Missing);
        Assert.Contains("SupportFlow:Model:Deployment", ex.Missing);
    }

    [Fact]
    [Trait("Feature", "F08")]
    public void AddSupportFlowChatClient_WithModelConfig_RegistersRealClient()
    {
        using var provider = Build(ValidModel);

        var client = provider.GetRequiredService<IChatClient>();

        Assert.Equal("gpt-test", client.GetService<ChatClientMetadata>()?.DefaultModelId);
    }
}
