using Azure.ResourceManager;
using Azure.ResourceManager.OperationalInsights;
using Cirrova.Core.Collection;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models.Resources;

namespace Cirrova.Infrastructure.Enrichers;

/// <summary>
/// Enriches <c>microsoft.operationalinsights/workspaces</c> ARM resources with pricing tier,
/// data retention period, and daily ingestion cap.
/// </summary>
public sealed class LogAnalyticsWorkspaceEnricher : IResourceEnricher
{
    /// <inheritdoc />
    public string ArmResourceType => "microsoft.operationalinsights/workspaces";

    /// <inheritdoc />
    public async Task<AzureResourceBase> EnrichAsync(
        object armClient,
        ResourceEnrichmentContext context,
        CancellationToken cancellationToken = default)
    {
        var client = (ArmClient)armClient;
        var b = ResourceBuilder.From(context);

        var workspaceResource = client.GetOperationalInsightsWorkspaceResource(
            OperationalInsightsWorkspaceResource.CreateResourceIdentifier(
                context.SubscriptionId,
                context.ResourceGroupName,
                context.ResourceName));

        var workspace = await workspaceResource.GetAsync(cancellationToken: cancellationToken);

        return new LogAnalyticsWorkspaceResource
        {
            Id               = b.Id,

            SubscriptionId   = b.SubscriptionId,
            SubscriptionName = b.SubscriptionName,
            ResourceGroup    = b.ResourceGroup,
            ResourceGroupId  = b.ResourceGroupId,
            Name             = b.Name,
            ArmResourceType  = b.ArmResourceType,
            ResourceTypeFriendly = b.ResourceTypeFriendly,
            Location         = b.Location,
            ArmResourceId    = b.ArmResourceId,
            CollectedTags    = b.Tags,
            SkuName          = workspace.Value.Data.Sku?.Name.ToString(),
            RetentionDays    = workspace.Value.Data.RetentionInDays,
        };
    }
}
