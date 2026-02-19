@description('The location used for all deployed resources')
param location string = resourceGroup().location

@description('Tags that will be applied to all resources')
param tags object = {}


param proxyapiExists bool
param realapiExists bool

param waitDelay string

@description('Id of the user or app to assign application roles')
#disable-next-line no-unused-params
param principalId string

@description('Principal type of user or app')
#disable-next-line no-unused-params
param principalType string

@description('Name of the workprofile to use for the applications')
param appsWorkloadProfileName string = 'Consumption'

var abbrs = loadJsonContent('./abbreviations.json')
var resourceToken = uniqueString(subscription().id, resourceGroup().id, location)

// Monitor application with Azure Monitor
module monitoring 'br/public:avm/ptn/azd/monitoring:0.1.0' = {
  name: 'monitoring'
  params: {
    logAnalyticsName: '${abbrs.operationalInsightsWorkspaces}${resourceToken}'
    applicationInsightsName: '${abbrs.insightsComponents}${resourceToken}'
    applicationInsightsDashboardName: '${abbrs.portalDashboards}${resourceToken}'
    location: location
    tags: tags
  }
}
// Container registry
module containerRegistry 'br/public:avm/res/container-registry/registry:0.1.1' = {
  name: 'registry'
  params: {
    name: '${abbrs.containerRegistryRegistries}${resourceToken}'
    location: location
    tags: tags
    publicNetworkAccess: 'Enabled'
    roleAssignments:[
      {
        principalId: proxyapiIdentity.outputs.principalId
        principalType: 'ServicePrincipal'
        roleDefinitionIdOrName: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '7f951dda-4ed3-4680-a7ca-43fe172d538d')
      }
      {
        principalId: realapiIdentity.outputs.principalId
        principalType: 'ServicePrincipal'
        roleDefinitionIdOrName: subscriptionResourceId('Microsoft.Authorization/roleDefinitions', '7f951dda-4ed3-4680-a7ca-43fe172d538d')
      }
    ]
  }
}

// Virtual network with default subnet
module vnet 'br/public:avm/res/network/virtual-network:0.7.2' = {
  name: 'vnet'
  params: {
    name: '${abbrs.networkVirtualNetworks}${resourceToken}'
    location: location
    tags: tags
    addressPrefixes: [
      '10.0.0.0/16'
    ]
    subnets: [
      {
        name: 'default'
        addressPrefix: '10.0.0.0/24'
        //natGatewayResourceId: natGateway.outputs.resourceId
      }
      {
        name: 'environment'
        addressPrefix: '10.0.250.0/24'
        delegation: 'Microsoft.App/environments'                
      }
    ]
  }
}


// Container apps environment
resource containerAppsEnvironment 'Microsoft.App/managedEnvironments@2025-10-02-preview' = {
  name: '${abbrs.appManagedEnvironments}${resourceToken}'
  location: location
  tags: tags
  properties: {    
    zoneRedundant: false
    vnetConfiguration: {
      infrastructureSubnetId: vnet.outputs.subnetResourceIds[1]
    }    
    workloadProfiles: [
      {
        name: 'Consumption'
        workloadProfileType: 'Consumption'
      }      
      {
        name: 'IngressWp'
        workloadProfileType: 'D4'
        minimumCount: 2
			  maximumCount: 4
      }
    ]    
    ingressConfiguration: {      
		  workloadProfileName: 'IngressWp'
		  requestIdleTimeout: 8
	  }
  }
}

output containerAppsEnvironmentResourceId string = containerAppsEnvironment.id

module proxyapiIdentity 'br/public:avm/res/managed-identity/user-assigned-identity:0.2.1' = {
  name: 'proxyapiidentity'
  params: {
    name: '${abbrs.managedIdentityUserAssignedIdentities}proxyapi-${resourceToken}'
    location: location
  }
}
module proxyapiFetchLatestImage './modules/fetch-container-image.bicep' = {
  name: 'proxyapi-fetch-image'
  params: {
    exists: proxyapiExists
    name: 'proxyapi'
  }
}

module proxyapi 'br/public:avm/res/app/container-app:0.8.0' = {
  name: 'proxyapi'
  params: {
    name: 'proxyapi'
    workloadProfileName: appsWorkloadProfileName
    ingressExternal: true
    ingressTargetPort: 8080
    scaleMinReplicas: 1
    scaleMaxReplicas: 10
    secrets: {
      secureList:  [
      ]
    }
    containers: [
      {
        image: proxyapiFetchLatestImage.outputs.?containers[?0].?image ?? 'mcr.microsoft.com/azuredocs/containerapps-helloworld:latest'
        name: 'main'
        resources: {
          cpu: json('0.5')
          memory: '1.0Gi'
        }
        env: [
          {
            name: 'APPLICATIONINSIGHTS_CONNECTION_STRING'
            value: monitoring.outputs.applicationInsightsConnectionString
          }
          {
            name: 'AZURE_CLIENT_ID'
            value: proxyapiIdentity.outputs.clientId
          }
          {
            name: 'PORT'
            value: '8080'
          }
          { 
            name: 'realApi'
            value: realapi.outputs.fqdn
          }
        ]
      }
    ]
    managedIdentities:{
      systemAssigned: false
      userAssignedResourceIds: [proxyapiIdentity.outputs.resourceId]
    }
    registries:[
      {
        server: containerRegistry.outputs.loginServer
        identity: proxyapiIdentity.outputs.resourceId
      }
    ]
    environmentResourceId: containerAppsEnvironment.id
    location: location
    tags: union(tags, { 'azd-service-name': 'proxyapi' })
  }
}

module realapiIdentity 'br/public:avm/res/managed-identity/user-assigned-identity:0.2.1' = {
  name: 'realapiidentity'
  params: {
    name: '${abbrs.managedIdentityUserAssignedIdentities}realapi-${resourceToken}'
    location: location
  }
}
module realapiFetchLatestImage './modules/fetch-container-image.bicep' = {
  name: 'realapi-fetch-image'
  params: {
    exists: realapiExists
    name: 'realapi'
  }
}

module realapi 'br/public:avm/res/app/container-app:0.8.0' = {
  name: 'realapi'
  params: {
    name: 'realapi'
    workloadProfileName: appsWorkloadProfileName
    ingressExternal: true
    ingressTargetPort: 8080
    scaleMinReplicas: 1
    scaleMaxReplicas: 10
    secrets: {
      secureList:  [
      ]
    }
    containers: [
      {
        image: realapiFetchLatestImage.outputs.?containers[?0].?image ?? 'mcr.microsoft.com/azuredocs/containerapps-helloworld:latest'
        name: 'main'
        resources: {
          cpu: json('0.5')
          memory: '1.0Gi'
        }
        env: [
          {
            name: 'APPLICATIONINSIGHTS_CONNECTION_STRING'
            value: monitoring.outputs.applicationInsightsConnectionString
          }
          {
            name: 'AZURE_CLIENT_ID'
            value: realapiIdentity.outputs.clientId
          }
          {
            name: 'PORT'
            value: '8080'
          }
          {
            name: 'waitDelay'
            value: waitDelay
          }
        ]
      }
    ]
    managedIdentities:{
      systemAssigned: false
      userAssignedResourceIds: [realapiIdentity.outputs.resourceId]
    }
    registries:[
      {
        server: containerRegistry.outputs.loginServer
        identity: realapiIdentity.outputs.resourceId
      }
    ]
    environmentResourceId: containerAppsEnvironment.id
    location: location
    tags: union(tags, { 'azd-service-name': 'realapi' })
  }
}
output AZURE_CONTAINER_REGISTRY_ENDPOINT string = containerRegistry.outputs.loginServer
output AZURE_RESOURCE_PROXYAPI_ID string = proxyapi.outputs.resourceId
output AZURE_RESOURCE_REALAPI_ID string = realapi.outputs.resourceId
output REAL_API_FQDN string = realapi.outputs.fqdn
output PROXY_API_FQDN string = proxyapi.outputs.fqdn
