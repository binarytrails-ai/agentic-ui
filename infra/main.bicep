// SupportFlow on Azure Container Apps: web (external) -> agent-server (internal, AG-UI) -> support-desk (internal, MCP),
// and web -> support-desk (internal, REST) for the traditional ticket UI.
// The model is bring-your-own: no AI resources are provisioned here.
targetScope = 'subscription'

@minLength(1)
@maxLength(64)
@description('azd environment name; used for the resource group and resource naming')
param environmentName string

@minLength(1)
@description('Primary location for all resources')
param location string

@description('OpenAI-compatible model endpoint, e.g. https://<resource>.services.ai.azure.com/openai/v1/')
param modelEndpoint string = ''

@description('Model deployment name')
param modelDeployment string = ''

@secure()
@description('Optional model API key. Leave empty to use the agent-server managed identity (Entra ID).')
param modelApiKey string = ''

@description('Set by azd once each service has been deployed, so re-provisioning keeps the deployed image')
param webExists bool = false
param agentServerExists bool = false
param supportDeskExists bool = false

var abbrs = loadJsonContent('./abbreviations.json')
var resourceToken = substring(uniqueString(subscription().id, environmentName, location), 0, 6)
var tags = {
  'azd-env-name': environmentName
}

var names = {
  logAnalytics: '${abbrs.operationalInsightsWorkspaces}${resourceToken}'
  appInsights: '${abbrs.insightsComponents}${resourceToken}'
  containerRegistry: '${abbrs.containerRegistryRegistries}supportflow${resourceToken}'
  containerAppsEnvironment: '${abbrs.appManagedEnvironments}${resourceToken}'
  webIdentity: '${abbrs.managedIdentityUserAssignedIdentities}web-${resourceToken}'
  agentIdentity: '${abbrs.managedIdentityUserAssignedIdentities}agent-${resourceToken}'
  deskIdentity: '${abbrs.managedIdentityUserAssignedIdentities}desk-${resourceToken}'
  webApp: '${abbrs.appContainerApps}web-${resourceToken}'
  agentApp: '${abbrs.appContainerApps}agent-${resourceToken}'
  deskApp: '${abbrs.appContainerApps}desk-${resourceToken}'
}

resource rg 'Microsoft.Resources/resourceGroups@2025-04-01' = {
  name: '${abbrs.resourceGroups}${environmentName}'
  location: location
  tags: tags
}

module shared 'modules/shared.bicep' = {
  scope: rg
  name: 'shared'
  params: {
    location: location
    tags: tags
    logAnalyticsWorkspaceName: names.logAnalytics
    appInsightsName: names.appInsights
  }
}

module containerRegistry 'modules/container-registry.bicep' = {
  scope: rg
  name: 'container-registry'
  params: {
    name: names.containerRegistry
    location: location
    tags: tags
  }
}

module containerAppsEnvironment 'modules/container-apps-environment.bicep' = {
  scope: rg
  name: 'container-apps-environment'
  params: {
    name: names.containerAppsEnvironment
    location: location
    tags: tags
    logAnalyticsWorkspaceName: shared.outputs.logAnalyticsWorkspaceName
  }
}

module webIdentity 'modules/managed-identity.bicep' = {
  scope: rg
  name: 'web-identity'
  params: {
    name: names.webIdentity
    location: location
    tags: tags
  }
}

module agentIdentity 'modules/managed-identity.bicep' = {
  scope: rg
  name: 'agent-identity'
  params: {
    name: names.agentIdentity
    location: location
    tags: tags
  }
}

module deskIdentity 'modules/managed-identity.bicep' = {
  scope: rg
  name: 'desk-identity'
  params: {
    name: names.deskIdentity
    location: location
    tags: tags
  }
}

// Support desk service (MCP for the agent, REST for the web app): internal only. One replica because the ticket store is in memory.
module supportDeskApp 'modules/containerapp.bicep' = {
  scope: rg
  name: 'support-desk-app'
  params: {
    name: names.deskApp
    location: location
    tags: union(tags, { 'azd-service-name': 'support-desk' })
    containerAppsEnvironmentName: containerAppsEnvironment.outputs.name
    containerRegistryName: containerRegistry.outputs.name
    identityName: deskIdentity.outputs.name
    exists: supportDeskExists
    external: false
    allowInsecure: true
    containerMinReplicas: 1
    containerMaxReplicas: 1
    env: [
      { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: shared.outputs.appInsightsConnectionString }
    ]
  }
}

// Agent server: internal only, the single MCP client. The AG-UI endpoint is stateless (approval resumes echo the tool
// call), so replicas could be raised; one always-on replica keeps the demo simple and avoids cold starts mid-run.
module agentServerApp 'modules/containerapp.bicep' = {
  scope: rg
  name: 'agent-server-app'
  params: {
    name: names.agentApp
    location: location
    tags: union(tags, { 'azd-service-name': 'agent-server' })
    containerAppsEnvironmentName: containerAppsEnvironment.outputs.name
    containerRegistryName: containerRegistry.outputs.name
    identityName: agentIdentity.outputs.name
    exists: agentServerExists
    external: false
    allowInsecure: true
    containerMinReplicas: 1
    containerMaxReplicas: 1
    env: [
      // Aspire service discovery: McpClientOptions.Endpoint is http://support-desk/mcp.
      { name: 'services__support-desk__http__0', value: 'http://${supportDeskApp.outputs.name}' }
      { name: 'SupportFlow__Model__Endpoint', value: modelEndpoint }
      { name: 'SupportFlow__Model__Deployment', value: modelDeployment }
      // Lets DefaultAzureCredential pick the user-assigned identity when no API key is supplied.
      { name: 'AZURE_CLIENT_ID', value: agentIdentity.outputs.clientId }
      { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: shared.outputs.appInsightsConnectionString }
    ]
    secrets: empty(modelApiKey) ? {} : { 'model-api-key': modelApiKey }
    secretEnv: empty(modelApiKey) ? [] : [
      { name: 'SupportFlow__Model__ApiKey', secretRef: 'model-api-key' }
    ]
  }
}

// Web: the only public endpoint. Sticky sessions and one replica keep Blazor Server circuits on one instance.
module webApp 'modules/containerapp.bicep' = {
  scope: rg
  name: 'web-app'
  params: {
    name: names.webApp
    location: location
    tags: union(tags, { 'azd-service-name': 'web' })
    containerAppsEnvironmentName: containerAppsEnvironment.outputs.name
    containerRegistryName: containerRegistry.outputs.name
    identityName: webIdentity.outputs.name
    exists: webExists
    external: true
    stickySessions: true
    containerMinReplicas: 0
    containerMaxReplicas: 1
    env: [
      // Aspire service discovery: the web HttpClients use https+http://agent-server (AG-UI) and https+http://support-desk (REST).
      { name: 'services__agent-server__http__0', value: 'http://${agentServerApp.outputs.name}' }
      { name: 'services__support-desk__http__0', value: 'http://${supportDeskApp.outputs.name}' }
      { name: 'ASPNETCORE_FORWARDEDHEADERS_ENABLED', value: 'true' }
      { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', value: shared.outputs.appInsightsConnectionString }
    ]
  }
}

output AZURE_LOCATION string = location
output AZURE_TENANT_ID string = tenant().tenantId
output AZURE_RESOURCE_GROUP string = rg.name
output AZURE_CONTAINER_REGISTRY_NAME string = containerRegistry.outputs.name
output AZURE_CONTAINER_REGISTRY_ENDPOINT string = containerRegistry.outputs.loginServer
output AZURE_CONTAINER_APPS_ENVIRONMENT_NAME string = containerAppsEnvironment.outputs.name
output AZURE_CONTAINER_APPS_ENVIRONMENT_ID string = containerAppsEnvironment.outputs.id
output AZURE_CONTAINER_APPS_ENVIRONMENT_DEFAULT_DOMAIN string = containerAppsEnvironment.outputs.defaultDomain
output AZURE_APP_INSIGHTS_NAME string = shared.outputs.appInsightsName
output WEB_URI string = webApp.outputs.uri
output AGENT_SERVER_IDENTITY_PRINCIPAL_ID string = agentIdentity.outputs.principalId
