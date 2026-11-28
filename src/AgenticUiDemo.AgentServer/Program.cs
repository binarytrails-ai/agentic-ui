using AgenticUiDemo.AgentServer.Agent;
using AgenticUiDemo.AgentServer.Mcp;
using AgenticUiDemo.AgentServer.Model;
using AgenticUiDemo.Contracts;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Hosting.AGUI.AspNetCore;
using Microsoft.Extensions.AI;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddSupportFlowChatClient(builder.Configuration);
builder.Services.AddAGUIServer();
builder.Services.AddSupportFlowMcpClient();
builder.Services.AddSingleton<AIAgent>(sp =>
{
    // Prompt and response contents are only recorded when explicitly enabled; off by default.
    var sensitiveTelemetry = builder.Configuration.GetValue<bool>("SupportFlow:Telemetry:EnableSensitiveData");
    // Both tools reach the support desk only through MCP, and only when called: the agent starts even if the
    // support desk is not up yet, and recovers without a restart once it is.
    var mcp = sp.GetRequiredService<McpSupportClient>();
    var tools = new List<AITool>
    {
        SupportSubmission.CreateApprovalRequiredTool(mcp.GetGuardedCreateToolAsync)
    };

    var chatClient = new SafeErrorChatClient(
        new ChatClientBuilder(sp.GetRequiredService<IChatClient>())
            .UseOpenTelemetry(sourceName: SupportTelemetry.ChatSourceName, configure: c => c.EnableSensitiveData = sensitiveTelemetry)
            .Build(),
        sp.GetRequiredService<ILogger<SafeErrorChatClient>>());

    return new ApprovalTelemetryAgent(SupportAgent.Create(chatClient, tools))
        .AsBuilder()
        .UseOpenTelemetry(SupportTelemetry.AgentSourceName, c => c.EnableSensitiveData = sensitiveTelemetry)
        .Build();
});

var app = builder.Build();
app.MapDefaultEndpoints();
app.MapAGUIServer(SupportAgent.Endpoint, app.Services.GetRequiredService<AIAgent>());
app.Run();

public partial class Program;
