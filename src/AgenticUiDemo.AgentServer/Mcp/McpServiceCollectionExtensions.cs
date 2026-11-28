namespace AgenticUiDemo.AgentServer.Mcp;

public static class McpServiceCollectionExtensions
{
    public static IServiceCollection AddSupportFlowMcpClient(this IServiceCollection services)
    {
        services.AddSingleton(new McpClientOptions());
        services.AddHttpClient(McpClientOptions.HttpClientName)
            .ConfigureHttpClient(c => c.Timeout = Timeout.InfiniteTimeSpan);
        services.AddSingleton<McpSupportClient>();
        return services;
    }
}
