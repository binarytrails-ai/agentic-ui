param name string
param location string = resourceGroup().location
param tags object = {}

@description('Admin user stays disabled; container apps pull with their managed identity (AcrPull).')
param adminUserEnabled bool = false

param publicNetworkAccess string = 'Enabled'

param sku object = {
  name: 'Basic'
}

resource containerRegistry 'Microsoft.ContainerRegistry/registries@2025-11-01' = {
  name: name
  location: location
  tags: tags
  sku: sku
  properties: {
    adminUserEnabled: adminUserEnabled
    publicNetworkAccess: publicNetworkAccess
  }
}

output loginServer string = containerRegistry.properties.loginServer
output name string = containerRegistry.name
output id string = containerRegistry.id
