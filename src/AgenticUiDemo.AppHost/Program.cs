var builder = DistributedApplication.CreateBuilder(args);

// Support desk: the ticket system of record. MCP (/mcp) for the agent, REST (/api/support-requests) for the web UI.
// No external endpoint: only agent-server and web reach it, server to server.
var supportDesk = builder.AddProject<Projects.AgenticUiDemo_SupportDeskService>("support-desk")
    .WithHttpHealthCheck("/health");

var agentServer = builder.AddProject<Projects.AgenticUiDemo_AgentServer>("agent-server")
    .WithHttpHealthCheck("/health")
    .WithReference(supportDesk)
    .WaitFor(supportDesk);

// Model settings go to agent-server only; each is applied only when supplied (Parameters:* config, user secrets or env vars).
void PassParameter(string parameterName, string environmentName, bool secret = false)
{
    if (string.IsNullOrWhiteSpace(builder.Configuration[$"Parameters:{parameterName}"]))
    {
        return;
    }

    agentServer.WithEnvironment(environmentName, builder.AddParameter(parameterName, secret: secret));
}

PassParameter("model-endpoint", "SupportFlow__Model__Endpoint");
PassParameter("model-deployment", "SupportFlow__Model__Deployment");
PassParameter("model-api-key", "SupportFlow__Model__ApiKey", secret: true);

// Prompt/response contents in GenAI spans (Aspire dashboard GenAI view). Local run only, opt-in via AppHost config;
// never applied to published/deployed environments.
if (builder.ExecutionContext.IsRunMode && bool.TryParse(builder.Configuration["SupportFlow:Telemetry:EnableSensitiveData"], out var sensitive) && sensitive)
{
    agentServer.WithEnvironment("SupportFlow__Telemetry__EnableSensitiveData", "true");
}

builder.AddProject<Projects.AgenticUiDemo_Web>("web")
    .WithHttpHealthCheck("/health")
    .WithExternalHttpEndpoints()
    .WithReference(agentServer)
    .WaitFor(agentServer)
    .WithReference(supportDesk)
    .WaitFor(supportDesk);

builder.Build().Run();
