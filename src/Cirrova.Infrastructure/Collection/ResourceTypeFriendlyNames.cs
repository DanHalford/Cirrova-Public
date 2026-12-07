namespace Cirrova.Infrastructure.Collection;

/// <summary>
/// Maps lowercase ARM resource type strings to human-readable display names.
/// Add new entries here; the key must be fully lowercase.
/// </summary>
internal static class ResourceTypeFriendlyNames
{
    internal static readonly IReadOnlyDictionary<string, string> Map =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // Microsoft.AAD
            ["microsoft.aad/domainservices"]                                                          = "Azure AD Domain Services",

            // Microsoft.AlertsManagement
            ["microsoft.alertsmanagement/actionrules"]                                                = "Alerts Management Action Rule",
            ["microsoft.alertsmanagement/smartdetectoralertrules"]                                    = "Alerts Smart Detector Rule",

            // Microsoft.ApiManagement
            ["microsoft.apimanagement/service"]                                                       = "API Management Service",
            ["microsoft.apimanagement/service/apis"]                                                  = "API Management API",
            ["microsoft.apimanagement/service/products"]                                              = "API Management Product",
            ["microsoft.apimanagement/service/namedvalues"]                                           = "API Management Named Value",

            // Microsoft.App
            ["microsoft.app/containerapps"]                                                           = "Container App",
            ["microsoft.app/managedenvironments"]                                                     = "Container Apps Environment",
            ["microsoft.app/jobs"]                                                                    = "Container App Job",

            // Microsoft.Authorization
            ["microsoft.authorization/locks"]                                                         = "Resource Lock",
            ["microsoft.authorization/policyassignments"]                                             = "Policy Assignment",
            ["microsoft.authorization/policydefinitions"]                                             = "Policy Definition",
            ["microsoft.authorization/roleassignments"]                                               = "Role Assignment",
            ["microsoft.authorization/roledefinitions"]                                               = "Role Definition",

            // Microsoft.Automation
            ["microsoft.automation/automationaccounts"]                                               = "Automation Account",
            ["microsoft.automation/automationaccounts/runbooks"]                                      = "Automation Runbook",
            ["microsoft.automation/automationaccounts/schedules"]                                     = "Automation Schedule",
            ["microsoft.automation/automationaccounts/webhooks"]                                      = "Automation Webhook",

            // Microsoft.AzureStackHCI
            ["microsoft.azurestackhci/clusters"]                                                      = "Azure Stack HCI Cluster",
            ["microsoft.azurestackhci/logicalnetworks"]                                               = "Azure Stack HCI Logical Network",
            ["microsoft.azurestackhci/marketplacegalleryimages"]                                      = "Azure Stack HCI Marketplace Gallery Image",
            ["microsoft.azurestackhci/networkinterfaces"]                                             = "Azure Stack HCI Network Interface",
            ["microsoft.azurestackhci/storagecontainers"]                                             = "Azure Stack HCI Storage Container",
            ["microsoft.azurestackhci/virtualharddisks"]                                              = "Azure Stack HCI Virtual Hard Disk",

            // Microsoft.Batch
            ["microsoft.batch/batchaccounts"]                                                         = "Batch Account",
            ["microsoft.batch/batchaccounts/pools"]                                                   = "Batch Pool",

            // Microsoft.Cache
            ["microsoft.cache/redis"]                                                                 = "Azure Cache for Redis",
            ["microsoft.cache/redisenterprise"]                                                       = "Azure Cache for Redis Enterprise",
            ["microsoft.cache/redisenterprise/databases"]                                             = "Redis Enterprise Database",

            // Microsoft.Cdn
            ["microsoft.cdn/profiles"]                                                                = "CDN Profile",
            ["microsoft.cdn/profiles/endpoints"]                                                      = "CDN Endpoint",
            ["microsoft.cdn/profiles/afdendpoints"]                                                   = "Front Door Endpoint",
            ["microsoft.cdn/profiles/origingroups"]                                                   = "Front Door Origin Group",
            ["microsoft.cdn/profiles/rulesets"]                                                       = "Front Door Rule Set",
            ["microsoft.cdn/profiles/securitypolicies"]                                               = "Front Door Security Policy",

            // Microsoft.CognitiveServices
            ["microsoft.cognitiveservices/accounts"]                                                  = "Cognitive Services Account",
            ["microsoft.cognitiveservices/accounts/projects"]                                         = "Cognitive Services Project",

            // Microsoft.Communication
            ["microsoft.communication/communicationservices"]                                         = "Communication Service",
            ["microsoft.communication/emailservices"]                                                 = "Email Communication Service",
            ["microsoft.communication/emailservices/domains"]                                         = "Email Communication Domain",

            // Microsoft.Compute
            ["microsoft.compute/availabilitysets"]                                                    = "Availability Set",
            ["microsoft.compute/capacityreservationgroups"]                                           = "Capacity Reservation Group",
            ["microsoft.compute/capacityreservationgroups/capacityreservations"]                      = "Capacity Reservation",
            ["microsoft.compute/diskaccesses"]                                                        = "Disk Access",
            ["microsoft.compute/diskencryptionsets"]                                                  = "Disk Encryption Set",
            ["microsoft.compute/disks"]                                                               = "Managed Disk",
            ["microsoft.compute/galleries"]                                                           = "Shared Image Gallery",
            ["microsoft.compute/galleries/images"]                                                    = "Gallery Image Definition",
            ["microsoft.compute/galleries/images/versions"]                                           = "Gallery Image Version",
            ["microsoft.compute/hostgroups"]                                                          = "Dedicated Host Group",
            ["microsoft.compute/hostgroups/hosts"]                                                    = "Dedicated Host",
            ["microsoft.compute/images"]                                                              = "VM Image",
            ["microsoft.compute/proximityplacementgroups"]                                            = "Proximity Placement Group",
            ["microsoft.compute/restorepointcollections"]                                             = "Restore Point Collection",
            ["microsoft.compute/snapshots"]                                                           = "Disk Snapshot",
            ["microsoft.compute/sshpublickeys"]                                                       = "SSH Public Key",
            ["microsoft.compute/virtualmachines"]                                                     = "Virtual Machine",
            ["microsoft.compute/virtualmachines/extensions"]                                          = "VM Extension",
            ["microsoft.compute/virtualmachinescalesets"]                                             = "VM Scale Set",
            ["microsoft.compute/virtualmachinescalesets/virtualmachines"]                             = "VM Scale Set Instance",

            // Microsoft.ContainerInstance
            ["microsoft.containerinstance/containergroups"]                                           = "Container Instance",

            // Microsoft.ContainerRegistry
            ["microsoft.containerregistry/registries"]                                                = "Container Registry",
            ["microsoft.containerregistry/registries/replications"]                                   = "Container Registry Replication",
            ["microsoft.containerregistry/registries/webhooks"]                                       = "Container Registry Webhook",
            ["microsoft.containerregistry/registries/tasks"]                                          = "Container Registry Task",

            // Microsoft.ContainerService
            ["microsoft.containerservice/managedclusters"]                                            = "AKS Cluster",
            ["microsoft.containerservice/managedclusters/agentpools"]                                 = "AKS Node Pool",
            ["microsoft.containerservice/snapshots"]                                                  = "AKS Node Pool Snapshot",

            // Microsoft.DataFactory
            ["microsoft.datafactory/factories"]                                                       = "Data Factory",
            ["microsoft.datafactory/factories/pipelines"]                                             = "Data Factory Pipeline",
            ["microsoft.datafactory/factories/datasets"]                                              = "Data Factory Dataset",
            ["microsoft.datafactory/factories/linkedservices"]                                        = "Data Factory Linked Service",
            ["microsoft.datafactory/factories/integrationruntimes"]                                   = "Data Factory Integration Runtime",

            // Microsoft.Databricks
            ["microsoft.databricks/workspaces"]                                                       = "Databricks Workspace",

            // Microsoft.DBforMariaDB
            ["microsoft.dbformariadb/servers"]                                                        = "Azure Database for MariaDB",

            // Microsoft.DBforMySQL
            ["microsoft.dbformysql/servers"]                                                          = "Azure Database for MySQL",
            ["microsoft.dbformysql/flexibleservers"]                                                  = "Azure Database for MySQL Flexible Server",

            // Microsoft.DBforPostgreSQL
            ["microsoft.dbforpostgresql/servers"]                                                     = "Azure Database for PostgreSQL",
            ["microsoft.dbforpostgresql/flexibleservers"]                                             = "Azure Database for PostgreSQL Flexible Server",
            ["microsoft.dbforpostgresql/servergroupsv2"]                                              = "Azure Cosmos DB for PostgreSQL",

            // Microsoft.DevCenter
            ["microsoft.devcenter/devcenters"]                                                        = "Dev Center",

            // Microsoft.DevTestLab
            ["microsoft.devtestlab/schedules"]                                                        = "Dev Test Lab Schedule",

            // Microsoft.DocumentDB
            ["microsoft.documentdb/databaseaccounts"]                                                 = "Cosmos DB Account",
            ["microsoft.documentdb/databaseaccounts/sqldatabases"]                                    = "Cosmos DB SQL Database",
            ["microsoft.documentdb/databaseaccounts/mongodbdatabases"]                                = "Cosmos DB MongoDB Database",
            ["microsoft.documentdb/databaseaccounts/cassandrakeyspaces"]                              = "Cosmos DB Cassandra Keyspace",
            ["microsoft.documentdb/databaseaccounts/tables"]                                          = "Cosmos DB Table",
            ["microsoft.documentdb/databaseaccounts/gremlingraphs"]                                   = "Cosmos DB Gremlin Graph",

            // Microsoft.EventGrid
            ["microsoft.eventgrid/domains"]                                                           = "Event Grid Domain",
            ["microsoft.eventgrid/eventsubscriptions"]                                                = "Event Grid Subscription",
            ["microsoft.eventgrid/systemtopics"]                                                      = "Event Grid System Topic",
            ["microsoft.eventgrid/topics"]                                                            = "Event Grid Topic",
            ["microsoft.eventgrid/namespaces"]                                                        = "Event Grid Namespace",

            // Microsoft.EventHub
            ["microsoft.eventhub/namespaces"]                                                         = "Event Hubs Namespace",
            ["microsoft.eventhub/namespaces/eventhubs"]                                               = "Event Hub",
            ["microsoft.eventhub/namespaces/eventhubs/consumergroups"]                                = "Event Hub Consumer Group",
            ["microsoft.eventhub/clusters"]                                                           = "Event Hubs Dedicated Cluster",

            // Microsoft.Fabric
            ["microsoft.fabric/capacities"]                                                           = "Fabric Capacity",

            // Microsoft.FrontDoor
            ["microsoft.network/frontdoors"]                                                          = "Front Door (Classic)",
            ["microsoft.network/frontdoorwebapplicationfirewallpolicies"]                             = "Front Door WAF Policy",

            // Microsoft.HDInsight
            ["microsoft.hdinsight/clusters"]                                                          = "HDInsight Cluster",

            // Microsoft.HealthcareApis
            ["microsoft.healthcareapis/services"]                                                     = "Azure API for FHIR",
            ["microsoft.healthcareapis/workspaces"]                                                   = "Health Data Services Workspace",
            ["microsoft.healthcareapis/workspaces/fhirservices"]                                      = "FHIR Service",
            ["microsoft.healthcareapis/workspaces/dicomservices"]                                     = "DICOM Service",

            // Microsoft.Insights / Microsoft.Monitor
            ["microsoft.insights/actiongroups"]                                                       = "Action Group",
            ["microsoft.insights/activitylogalerts"]                                                  = "Activity Log Alert",
            ["microsoft.insights/alertrules"]                                                         = "Classic Metric Alert",
            ["microsoft.insights/autoscalesettings"]                                                  = "Autoscale Setting",
            ["microsoft.insights/components"]                                                         = "Application Insights",
            ["microsoft.insights/dashboards"]                                                         = "Azure Dashboard",
            ["microsoft.insights/datacollectionendpoints"]                                            = "Data Collection Endpoint",
            ["microsoft.insights/datacollectionrules"]                                                = "Data Collection Rule",
            ["microsoft.insights/metricalerts"]                                                       = "Metric Alert",
            ["microsoft.insights/privatelinkscopes"]                                                  = "Azure Monitor Private Link Scope",
            ["microsoft.insights/scheduledqueryrules"]                                                = "Log Search Alert",
            ["microsoft.insights/webtests"]                                                           = "Application Insights Web Test",
            ["microsoft.insights/workbooks"]                                                          = "Azure Workbook",
            ["microsoft.insights/workbooktemplates"]                                                  = "Azure Workbook Template",
            ["microsoft.monitor/accounts"]                                                            = "Azure Monitor Workspace",

            // Microsoft.IoTHub
            ["microsoft.devices/iothubs"]                                                             = "IoT Hub",
            ["microsoft.devices/provisioningservices"]                                                = "IoT Hub Device Provisioning Service",

            // Microsoft.KeyVault
            ["microsoft.keyvault/vaults"]                                                             = "Key Vault",
            ["microsoft.keyvault/managedhsms"]                                                        = "Key Vault Managed HSM",

            // Microsoft.Kubernetes
            ["microsoft.kubernetes/connectedclusters"]                                                = "Arc-Enabled Kubernetes Cluster",
            ["microsoft.kubernetesconfiguration/extensions"]                                          = "Kubernetes Configuration Extension",
            ["microsoft.kubernetesconfiguration/fluxconfigurations"]                                  = "Flux Configuration",

            // Microsoft.Kusto
            ["microsoft.kusto/clusters"]                                                              = "Azure Data Explorer Cluster",
            ["microsoft.kusto/clusters/databases"]                                                    = "Azure Data Explorer Database",

            // Microsoft.Logic
            ["microsoft.logic/integrationaccounts"]                                                   = "Logic App Integration Account",
            ["microsoft.logic/integrationserviceenvironments"]                                        = "Integration Service Environment",
            ["microsoft.logic/workflows"]                                                             = "Logic App",

            // Microsoft.MachineLearningServices
            ["microsoft.machinelearningservices/workspaces"]                                          = "Azure Machine Learning Workspace",
            ["microsoft.machinelearningservices/workspaces/computes"]                                 = "Azure Machine Learning Compute",
            ["microsoft.machinelearningservices/workspaces/onlineendpoints"]                          = "Azure ML Online Endpoint",

            // Microsoft.ManagedIdentity
            ["microsoft.managedidentity/userassignedidentities"]                                      = "User Assigned Managed Identity",

            // Microsoft.Maps
            ["microsoft.maps/accounts"]                                                               = "Azure Maps Account",

            // Microsoft.Media
            ["microsoft.media/mediaservices"]                                                         = "Media Services Account",
            ["microsoft.media/mediaservices/liveevents"]                                              = "Media Services Live Event",

            // Microsoft.MixedReality
            ["microsoft.mixedreality/spatialanchorsaccounts"]                                         = "Spatial Anchors Account",
            ["microsoft.mixedreality/remoterenderingaccounts"]                                        = "Remote Rendering Account",

            // Microsoft.NetApp
            ["microsoft.netapp/netappaccounts"]                                                       = "NetApp Account",
            ["microsoft.netapp/netappaccounts/capacitypools"]                                         = "NetApp Capacity Pool",
            ["microsoft.netapp/netappaccounts/capacitypools/volumes"]                                 = "NetApp Volume",
            ["microsoft.netapp/netappaccounts/capacitypools/volumes/snapshots"]                       = "NetApp Volume Snapshot",

            // Microsoft.Network
            ["microsoft.network/applicationgateways"]                                                 = "Application Gateway",
            ["microsoft.network/applicationgatewaywebapplicationfirewallpolicies"]                   = "Application Gateway WAF Policy",
            ["microsoft.network/applicationsecuritygroups"]                                           = "Application Security Group",
            ["microsoft.network/azurefirewalls"]                                                      = "Azure Firewall",
            ["microsoft.network/azurefirewallpolicies"]                                               = "Azure Firewall Policy",
            ["microsoft.network/bastionhosts"]                                                        = "Azure Bastion",
            ["microsoft.network/connections"]                                                         = "VPN Connection",
            ["microsoft.network/customipprefixes"]                                                    = "Custom IP Prefix",
            ["microsoft.network/ddoscustompolicies"]                                                  = "DDoS Custom Policy",
            ["microsoft.network/ddosprotectionplans"]                                                 = "DDoS Protection Plan",
            ["microsoft.network/dnsforwardingrulesets"]                                               = "DNS Forwarding Ruleset",
            ["microsoft.network/dnsresolvers"]                                                        = "DNS Private Resolver",
            ["microsoft.network/dnszones"]                                                            = "DNS Zone",
            ["microsoft.network/expressroutecircuits"]                                                = "ExpressRoute Circuit",
            ["microsoft.network/expressroutegateways"]                                                = "ExpressRoute Gateway",
            ["microsoft.network/expressrouteports"]                                                   = "ExpressRoute Direct Port",
            ["microsoft.network/firewallpolicies"]                                                    = "Firewall Policy",
            ["microsoft.network/ipgroups"]                                                            = "IP Group",
            ["microsoft.network/loadbalancers"]                                                       = "Load Balancer",
            ["microsoft.network/localnetworkgateways"]                                                = "Local Network Gateway",
            ["microsoft.network/natgateways"]                                                         = "NAT Gateway",
            ["microsoft.network/networkinterfaces"]                                                   = "Network Interface",
            ["microsoft.network/networksecuritygroups"]                                               = "Network Security Group",
            ["microsoft.network/networkwatchers"]                                                     = "Network Watcher",
            ["microsoft.network/networkwatchers/flowlogs"]                                            = "NSG Flow Log",
            ["microsoft.network/p2svpngateways"]                                                      = "P2S VPN Gateway",
            ["microsoft.network/privatednszones"]                                                     = "Private DNS Zone",
            ["microsoft.network/privatednszones/virtualnetworklinks"]                                 = "Private DNS Virtual Network Link",
            ["microsoft.network/privateendpoints"]                                                    = "Private Endpoint",
            ["microsoft.network/privatelinkservices"]                                                 = "Private Link Service",
            ["microsoft.network/publicipaddresses"]                                                   = "Public IP Address",
            ["microsoft.network/publicipprefixes"]                                                    = "Public IP Prefix",
            ["microsoft.network/routefilters"]                                                        = "Route Filter",
            ["microsoft.network/routetables"]                                                         = "Route Table",
            ["microsoft.network/serviceendpointpolicies"]                                             = "Service Endpoint Policy",
            ["microsoft.network/trafficmanagerprofiles"]                                              = "Traffic Manager Profile",
            ["microsoft.network/virtualhubs"]                                                         = "Virtual WAN Hub",
            ["microsoft.network/virtualnetworkgateways"]                                              = "VPN / ExpressRoute Gateway",
            ["microsoft.network/virtualnetworks"]                                                     = "Virtual Network",
            ["microsoft.network/virtualnetworks/subnets"]                                             = "Virtual Network Subnet",
            ["microsoft.network/virtualnetworkpeerings"]                                              = "VNet Peering",
            ["microsoft.network/virtualwans"]                                                         = "Virtual WAN",
            ["microsoft.network/vpngateways"]                                                         = "VPN Gateway",
            ["microsoft.network/vpnsites"]                                                            = "VPN Site",
            ["microsoft.network/vpnserverconfigurations"]                                             = "VPN Server Configuration",

            // Microsoft.NotificationHubs
            ["microsoft.notificationhubs/namespaces"]                                                 = "Notification Hubs Namespace",
            ["microsoft.notificationhubs/namespaces/notificationhubs"]                                = "Notification Hub",

            // Microsoft.OperationalInsights
            ["microsoft.operationalinsights/clusters"]                                                = "Log Analytics Dedicated Cluster",
            ["microsoft.operationalinsights/workspaces"]                                              = "Log Analytics Workspace",
            ["microsoft.operationalinsights/workspaces/datasources"]                                  = "Log Analytics Data Source",
            ["microsoft.operationalinsights/workspaces/savedsearches"]                                = "Log Analytics Saved Search",

            // Microsoft.OperationsManagement
            ["microsoft.operationsmanagement/solutions"]                                              = "Log Analytics Solution",

            // Microsoft.Portal
            ["microsoft.portal/dashboards"]                                                           = "Azure Portal Dashboard",

            // Microsoft.PowerBI
            ["microsoft.powerbidedicated/capacities"]                                                 = "Power BI Embedded Capacity",

            // Microsoft.Purview
            ["microsoft.purview/accounts"]                                                            = "Microsoft Purview Account",

            // Microsoft.RecoveryServices / Microsoft.DataProtection
            ["microsoft.recoveryservices/vaults"]                                                     = "Recovery Services Vault",
            ["microsoft.recoveryservices/vaults/backuppolicies"]                                      = "Backup Policy",
            ["microsoft.recoveryservices/vaults/backupfabrics/protectioncontainers/protecteditems"]   = "Backup Item",
            ["microsoft.dataprotection/backupvaults"]                                                 = "Backup Vault",
            ["microsoft.dataprotection/backupvaults/backuppolicies"]                                  = "Backup Vault Policy",

            // Microsoft.Relay
            ["microsoft.relay/namespaces"]                                                            = "Relay Namespace",

            // Microsoft.Resources
            ["microsoft.resources/deployments"]                                                       = "Resource Deployment",
            ["microsoft.resources/resourcegroups"]                                                    = "Resource Group",
            ["microsoft.resources/subscriptions"]                                                     = "Subscription",
            ["microsoft.resources/tags"]                                                              = "Resource Tag",
            ["microsoft.resources/templatespecs"]                                                     = "Template Spec",

            // Microsoft.Search
            ["microsoft.search/searchservices"]                                                       = "Azure AI Search",

            // Microsoft.SecurityInsights (Sentinel)
            ["microsoft.securityinsights/alertrules"]                                                 = "Sentinel Analytics Rule",
            ["microsoft.securityinsights/automationrules"]                                            = "Sentinel Automation Rule",
            ["microsoft.securityinsights/dataconnectors"]                                             = "Sentinel Data Connector",
            ["microsoft.securityinsights/watchlists"]                                                 = "Sentinel Watchlist",

            // Microsoft.ServiceBus
            ["microsoft.servicebus/namespaces"]                                                       = "Service Bus Namespace",
            ["microsoft.servicebus/namespaces/queues"]                                                = "Service Bus Queue",
            ["microsoft.servicebus/namespaces/topics"]                                                = "Service Bus Topic",
            ["microsoft.servicebus/namespaces/topics/subscriptions"]                                  = "Service Bus Subscription",

            // Microsoft.ServiceFabric
            ["microsoft.servicefabric/clusters"]                                                      = "Service Fabric Cluster",
            ["microsoft.servicefabric/managedclusters"]                                               = "Service Fabric Managed Cluster",

            // Microsoft.SignalRService
            ["microsoft.signalrservice/signalr"]                                                      = "Azure SignalR Service",
            ["microsoft.signalrservice/webpubsub"]                                                    = "Azure Web PubSub",

            // Microsoft.Sql
            ["microsoft.sql/managedinstances"]                                                        = "SQL Managed Instance",
            ["microsoft.sql/managedinstances/databases"]                                              = "SQL Managed Instance Database",
            ["microsoft.sql/servers"]                                                                 = "SQL Server",
            ["microsoft.sql/servers/databases"]                                                       = "SQL Database",
            ["microsoft.sql/servers/elasticpools"]                                                    = "SQL Elastic Pool",
            ["microsoft.sql/servers/failovergroups"]                                                  = "SQL Failover Group",
            ["microsoft.sql/servers/firewallrules"]                                                   = "SQL Server Firewall Rule",
            ["microsoft.sql/virtualclusters"]                                                         = "SQL Virtual Cluster",

            // Microsoft.Storage
            ["microsoft.storage/storageaccounts"]                                                     = "Storage Account",
            ["microsoft.storage/storageaccounts/blobservices"]                                        = "Blob Service",
            ["microsoft.storage/storageaccounts/fileservices"]                                        = "File Service",
            ["microsoft.storage/storageaccounts/queueservices"]                                       = "Queue Service",
            ["microsoft.storage/storageaccounts/tableservices"]                                       = "Table Service",
            ["microsoft.storagesync/storagesyncservices"]                                             = "Storage Sync Service",

            // Microsoft.StreamAnalytics
            ["microsoft.streamanalytics/streamingjobs"]                                               = "Stream Analytics Job",
            ["microsoft.streamanalytics/clusters"]                                                    = "Stream Analytics Cluster",

            // Microsoft.Synapse
            ["microsoft.synapse/workspaces"]                                                          = "Synapse Analytics Workspace",
            ["microsoft.synapse/workspaces/bigdatapools"]                                             = "Synapse Spark Pool",
            ["microsoft.synapse/workspaces/sqlpools"]                                                 = "Synapse Dedicated SQL Pool",
            ["microsoft.synapse/workspaces/sqlpools/schemas"]                                         = "Synapse SQL Pool Schema",

            // Microsoft.Web
            ["microsoft.web/certificates"]                                                            = "App Service Certificate",
            ["microsoft.web/connections"]                                                             = "API Connection",
            ["microsoft.web/customapis"]                                                              = "Custom Connector",
            ["microsoft.web/hostingenvironments"]                                                     = "App Service Environment",
            ["microsoft.web/serverfarms"]                                                             = "App Service Plan",
            ["microsoft.web/sites"]                                                                   = "App Service",
            ["microsoft.web/sites/slots"]                                                             = "App Service Deployment Slot",
            ["microsoft.web/staticsites"]                                                             = "Static Web App",

            // Microsoft.HybridCompute
            ["microsoft.hybridcompute/machines"]                                                      = "Arc-Enabled Server",
            ["microsoft.hybridcompute/machines/extensions"]                                           = "Arc Server Extension",

            // Microsoft.DesktopVirtualization
            ["microsoft.desktopvirtualization/applicationgroups"]                                     = "AVD Application Group",
            ["microsoft.desktopvirtualization/hostpools"]                                             = "AVD Host Pool",
            ["microsoft.desktopvirtualization/scalingplans"]                                          = "AVD Scaling Plan",
            ["microsoft.desktopvirtualization/workspaces"]                                            = "AVD Workspace",
        };
}
