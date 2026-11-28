using System.ClientModel;
using System.ClientModel.Primitives;
using Azure.Identity;
using Microsoft.Extensions.AI;
using OpenAI;

namespace AgenticUiDemo.AgentServer.Model;

public static class ModelServiceCollectionExtensions
{
    private const string FoundryScope = "https://ai.azure.com/.default";

    public static IServiceCollection AddSupportFlowChatClient(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(SupportFlowModelOptions.SectionName).Get<SupportFlowModelOptions>()
            ?? new SupportFlowModelOptions();

        var missing = options.MissingSettings();
        if (missing.Count > 0)
        {
            return services.AddSingleton<IChatClient>(_ => new MissingModelChatClient(missing));
        }

        return services.AddSingleton<IChatClient>(_ => CreateLiveClient(options));
    }

    private static IChatClient CreateLiveClient(SupportFlowModelOptions options)
    {
        var clientOptions = new OpenAIClientOptions { Endpoint = new Uri(options.Endpoint!, UriKind.Absolute) };

        // Foundry's OpenAI-compatible /openai/v1/ endpoint accepts either an API key or an Entra ID token.
#pragma warning disable OPENAI001
        var client = string.IsNullOrWhiteSpace(options.ApiKey)
            ? new OpenAIClient(new BearerTokenPolicy(new DefaultAzureCredential(), FoundryScope), clientOptions)
            : new OpenAIClient(new ApiKeyCredential(options.ApiKey), clientOptions);

        // Reasoning models reject function tools with reasoning effort on chat/completions, so use the Responses API.
        var responses = client.GetResponsesClient();
        return responses.AsIChatClient(options.Deployment);
#pragma warning restore OPENAI001
    }
}
