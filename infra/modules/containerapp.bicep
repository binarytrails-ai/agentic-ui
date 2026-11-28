param name string
param location string = resourceGroup().location
param tags object = {}

@description('Name of the Container Apps environment')
param containerAppsEnvironmentName string

@description('Name of the Azure Container Registry the app pulls from')
param containerRegistryName string

@description('Name of the user-assigned identity used for AcrPull and Azure SDK calls')
param identityName string

@description('True once azd has deployed the app; keeps the deployed image across re-provisioning')
param exists bool = false

@description('Port the container listens on (.NET images default to 8080)')
param targetPort int = 8080

@description('Expose ingress outside the Container Apps environment')
param external bool = false

@description('Allow plain HTTP for in-environment calls (http://<app name>)')
param allowInsecure bool = false

@description('Pin a client to one replica (Blazor Server circuits)')
param stickySessions bool = false

param containerCpuCoreCount string = '0.5'
param containerMemory string = '1.0Gi'

@minValue(0)
param containerMinReplicas int = 1

@minValue(1)
param containerMaxReplicas int = 1

@description('Plain environment variables: [{ name, value }]')
param env array = []

@secure()
@description('Container app secrets as { secretName: value }')
param secrets object = {}

@description('Environment variables backed by secrets: [{ name, secretRef }]')
param secretEnv array = []

var acrPullRoleId = subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '7f951dda-4ed3-4680-a7ca-43fe172d538d')
var placeholderImage = 'mcr.microsoft.com/azuredocs/containerapps-helloworld:latest'

resource userIdentity 'Microsoft.ManagedIdentity/userAssignedIdentities@2024-11-30' existing = {
  name: identityName
}

resource containerRegistry 'Microsoft.ContainerRegistry/registries@2025-11-01' existing = {
  name: containerRegistryName
}

resource containerAppsEnvironment 'Microsoft.App/managedEnvironments@2026-01-01' existing = {
  name: containerAppsEnvironmentName
}

resource acrPull 'Microsoft.Authorization/roleAssignments@2022-04-01' = {
  name: guid(containerRegistry.id, userIdentity.id, acrPullRoleId)
  scope: containerRegistry
  properties: {
    principalId: userIdentity.properties.principalId
    roleDefinitionId: acrPullRoleId
    principalType: 'ServicePrincipal'
  }
}

module fetchImage 'fetch-container-image.bicep' = {
  name: '${name}-image'
  params: {
    exists: exists
    name: name
  }
}

var deployedContainers = fetchImage.outputs.containers

resource app 'Microsoft.App/containerApps@2026-01-01' = {
  name: name
  location: location
  tags: tags
  dependsOn: [acrPull]
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${userIdentity.id}': {}
    }
  }
  properties: {
    managedEnvironmentId: containerAppsEnvironment.id
    configuration: {
      activeRevisionsMode: 'Single'
      ingress: {
        external: external
        targetPort: targetPort
        transport: 'auto'
        allowInsecure: allowInsecure
        stickySessions: {
          affinity: stickySessions ? 'sticky' : 'none'
        }
      }
      registries: [
        {
          server: containerRegistry.properties.loginServer
          identity: userIdentity.id
        }
      ]
      secrets: [
        for secret in items(secrets): {
          name: secret.key
          #disable-next-line use-secure-value-for-secure-inputs // value comes from the @secure() secrets object
          value: secret.value
        }
      ]
    }
    template: {
      containers: [
        {
          image: empty(deployedContainers) ? placeholderImage : deployedContainers[0].image
          name: 'main'
          env: concat(env, secretEnv)
          resources: {
            cpu: json(containerCpuCoreCount)
            memory: containerMemory
          }
        }
      ]
      scale: {
        minReplicas: containerMinReplicas
        maxReplicas: containerMaxReplicas
      }
    }
  }
}

output name string = app.name
output fqdn string = app.properties.configuration.ingress.fqdn
output uri string = 'https://${app.properties.configuration.ingress.fqdn}'
