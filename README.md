# Building Agentic UIs with .NET 11 and AG-UI

**An Agentic Support Experience with .NET 11.** A Blazor support form with an AI assistant. One Microsoft Agent
Framework agent, reached over AG-UI, fills in the form and asks for your approval. Only then does it create a ticket
through MCP. .NET Aspire runs everything.

## Prerequisites

- .NET SDK 11
- A Microsoft Foundry or Azure OpenAI model deployment
- For deployment: the Azure Developer CLI (`azd`)

## Run locally

1. Set the model settings in the AppHost user secrets. Leave out the API key to sign in with Entra ID
   (`DefaultAzureCredential`) instead.

   ```powershell
   dotnet user-secrets set "Parameters:model-endpoint" "https://<resource>.services.ai.azure.com/openai/v1/" --project src/AgenticUiDemo.AppHost
   dotnet user-secrets set "Parameters:model-deployment" "<deployment>" --project src/AgenticUiDemo.AppHost
   dotnet user-secrets set "Parameters:model-api-key" "<key>" --project src/AgenticUiDemo.AppHost
   ```

2. Start the app:

   ```powershell
   dotnet run --project src/AgenticUiDemo.AppHost
   ```

3. Open the Aspire dashboard (http://localhost:15080), select the `web` endpoint and go to `/support`.

To run the tests: `dotnet test AgenticUiDemo.slnx`.

## Deploy to Azure

`azd` deploys the three services (`web`, `agent-server`, `support-desk`) to Azure Container Apps. Only `web` is public.
You bring your own model; no AI resources are created.

```powershell
azd auth login
azd env new supportflow-dev
azd env set SUPPORTFLOW_MODEL_ENDPOINT "https://<resource>.services.ai.azure.com/openai/v1/"
azd env set SUPPORTFLOW_MODEL_DEPLOYMENT "<deployment>"
azd env set SUPPORTFLOW_MODEL_API_KEY "<key>"   # optional, see below
azd up
```

`azd up` prints the app URL as `WEB_URI`.

If you skip the API key, `agent-server` uses its managed identity. After `azd up`, give it access to your model:

```powershell
az role assignment create --assignee-object-id $(azd env get-value AGENT_SERVER_IDENTITY_PRINCIPAL_ID) `
  --assignee-principal-type ServicePrincipal --role "Cognitive Services OpenAI User" --scope <model resource id>
```

Tickets are kept in memory and are lost when `support-desk` restarts. To remove everything, run `azd down --purge`.

## References

- [.NET 11 Blazor AI components](https://learn.microsoft.com/aspnet/core/blazor/components/ai-components)
- [AG-UI](https://docs.ag-ui.com)
- [Microsoft Agent Framework documentation](https://learn.microsoft.com/en-us/agent-framework/)
- [Microsoft Agent Framework + AG-UI](https://learn.microsoft.com/agent-framework/integrations/by-component/ui/ag-ui)
