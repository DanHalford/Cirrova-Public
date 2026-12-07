using System.Text;
using Cirrova.Core.Helpers;
using Cirrova.Core.Models.Reporting;
using Microsoft.EntityFrameworkCore;

namespace Cirrova.Infrastructure.Reporting;

// Mandatory-tag compliance and tag-based listing reports, plus organisation scoping.
public partial class ReportExecutionService
{
    private async Task<Dictionary<string, string>> GetTenancyNamesBySubscriptionAsync(
        Guid organisationId, CancellationToken ct)
    {
        var rows = await dbContext.AzureTenancies
            .Where(t => t.OrganisationId == organisationId)
            .SelectMany(t => t.Subscriptions.Select(s => new { s.SubscriptionId, TenancyName = t.Name }))
            .ToListAsync(ct);

        return rows.ToDictionary(x => x.SubscriptionId, x => x.TenancyName, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Active resources that are missing one or more mandatory tags. A tag counts as missing when
    /// the key is absent or its value is blank. Resource types that cannot carry tags (per the
    /// tag-support reference list) are excluded.
    /// </summary>
    private async Task<byte[]> GenerateMissingMandatoryTagsCsvAsync(
        ReportDefinition definition, string[] subscriptionIds, Guid organisationId, CancellationToken ct)
    {
        var keys = (definition.MandatoryTagKeys ?? [])
            .Select(k => k?.Trim())
            .Where(k => !string.IsNullOrEmpty(k))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(k => k!)
            .ToList();

        if (keys.Count == 0)
        {
            keys = (await tagPolicyRepository.GetRequiredTagsAsync(organisationId, ct))
                .Select(t => t.Key)
                .ToList();
        }

        if (keys.Count == 0)
            throw new InvalidOperationException(
                "No mandatory tags are defined. Add mandatory tags to the organisation's tag policy, or list tag keys in the report definition.");

        var nonTaggable = await tagPolicyRepository.GetNonTaggableTypesAsync(ct);
        var tenancyBySub = await GetTenancyNamesBySubscriptionAsync(organisationId, ct);

        var resourceQuery = dbContext.AllResources.Where(r => r.DeletedAt == null);

        resourceQuery = resourceQuery.Where(r => subscriptionIds.Contains(r.SubscriptionId));

        if (definition.ResourceGroupNames?.Length > 0)
            resourceQuery = resourceQuery.Where(r => definition.ResourceGroupNames.Contains(r.ResourceGroup));

        if (definition.ResourceTypes?.Length > 0)
            resourceQuery = resourceQuery.Where(r => definition.ResourceTypes.Contains(r.ArmResourceType));

        var resources = await resourceQuery
            .Select(r => new
            {
                r.ArmResourceId,
                r.Name,
                r.ArmResourceType,
                r.ResourceTypeFriendly,
                r.SubscriptionId,
                r.SubscriptionName,
                r.ResourceGroup,
                r.Location
            })
            .ToListAsync(ct);

        // Presence of each mandatory key, with a non-blank value, per resource.
        var resourceIds = resourceQuery.Select(r => r.ArmResourceId);
        var present = await dbContext.ResourceTags
            .Where(t => keys.Contains(t.Key) && resourceIds.Contains(t.ArmResourceId))
            .Select(t => new { t.ArmResourceId, t.Key, t.Value })
            .ToListAsync(ct);

        var presentByResource = present
            .Where(t => ResourceTagParser.HasValue(t.Value))
            .GroupBy(t => t.ArmResourceId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.Select(t => t.Key).ToHashSet(StringComparer.OrdinalIgnoreCase),
                StringComparer.OrdinalIgnoreCase);

        var rows = new List<(string Tenancy, string Sub, string Rg, string Name, string Type, string Location, List<string> Missing)>();
        foreach (var r in resources)
        {
            if (nonTaggable.Contains(r.ArmResourceType)) continue;

            presentByResource.TryGetValue(r.ArmResourceId, out var have);
            var missing = keys.Where(k => have is null || !have.Contains(k)).ToList();
            if (missing.Count == 0) continue;

            tenancyBySub.TryGetValue(r.SubscriptionId, out var tenancy);
            rows.Add((tenancy ?? string.Empty, r.SubscriptionName, r.ResourceGroup, r.Name,
                      string.IsNullOrWhiteSpace(r.ResourceTypeFriendly) ? r.ArmResourceType : r.ResourceTypeFriendly,
                      r.Location, missing));
        }

        var sb = new StringBuilder();
        sb.AppendLine("Tenancy,Subscription,Resource Group,Name,Resource Type,Location,Missing Tags,Missing Count");

        foreach (var row in rows
                     .OrderBy(x => x.Tenancy).ThenBy(x => x.Sub).ThenBy(x => x.Rg).ThenBy(x => x.Name))
        {
            sb.AppendLine(string.Join(",",
                CsvEscape(row.Tenancy),
                CsvEscape(row.Sub),
                CsvEscape(row.Rg),
                CsvEscape(row.Name),
                CsvEscape(row.Type),
                CsvEscape(row.Location),
                CsvEscape(string.Join("; ", row.Missing)),
                row.Missing.Count.ToString()));
        }

        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    /// <summary>
    /// Every active resource carrying <see cref="ReportDefinition.TagKey"/> (optionally restricted
    /// to specific <see cref="ReportDefinition.TagValues"/>), across all of the organisation's
    /// tenancies, with estimated monthly cost where cost data exists.
    /// </summary>
    private async Task<byte[]> GenerateResourcesByTagCsvAsync(
        ReportDefinition definition, string[] subscriptionIds, Guid organisationId, CancellationToken ct)
    {
        var tagKey = definition.TagKey?.Trim();
        if (string.IsNullOrEmpty(tagKey))
            throw new InvalidOperationException("A tag key is required for a Resources by Tag report.");

        var values = (definition.TagValues ?? [])
            .Select(v => v?.Trim())
            .Where(v => !string.IsNullOrEmpty(v))
            .Select(v => v!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var tenancyBySub = await GetTenancyNamesBySubscriptionAsync(organisationId, ct);

        var resourceQuery = ApplyTagFilters(dbContext.AllResources.Where(r => r.DeletedAt == null), definition.TagFilters);

        resourceQuery = resourceQuery.Where(r => subscriptionIds.Contains(r.SubscriptionId));

        if (definition.ResourceGroupNames?.Length > 0)
            resourceQuery = resourceQuery.Where(r => definition.ResourceGroupNames.Contains(r.ResourceGroup));

        if (definition.ResourceTypes?.Length > 0)
            resourceQuery = resourceQuery.Where(r => definition.ResourceTypes.Contains(r.ArmResourceType));

        var tagQuery = dbContext.ResourceTags.Where(t => t.Key == tagKey);
        if (values.Count > 0)
            tagQuery = tagQuery.Where(t => values.Contains(t.Value));

        var rows = await (
            from r in resourceQuery
            join t in tagQuery on r.ArmResourceId equals t.ArmResourceId
            join c in dbContext.ResourceCostSummaries on r.ArmResourceId equals c.ResourceArmId into costs
            from c in costs.DefaultIfEmpty()
            select new
            {
                r.Name,
                r.ArmResourceType,
                r.ResourceTypeFriendly,
                r.SubscriptionId,
                r.SubscriptionName,
                r.ResourceGroup,
                r.Location,
                TagValue = t.Value,
                EstimatedMonthlyCost = (decimal?)c.EstimatedMonthlyCost,
                Currency = c.Currency
            })
            .ToListAsync(ct);

        var sb = new StringBuilder();
        sb.AppendLine("Tenancy,Subscription,Resource Group,Name,Resource Type,Location,Tag,Tag Value,Est. Monthly Cost,Currency");

        foreach (var row in rows
                     .Select(x => (Row: x, Tenancy: tenancyBySub.GetValueOrDefault(x.SubscriptionId) ?? string.Empty))
                     .OrderBy(x => x.Row.TagValue, StringComparer.OrdinalIgnoreCase)
                     .ThenBy(x => x.Tenancy).ThenBy(x => x.Row.SubscriptionName)
                     .ThenBy(x => x.Row.ResourceGroup).ThenBy(x => x.Row.Name))
        {
            var x = row.Row;
            sb.AppendLine(string.Join(",",
                CsvEscape(row.Tenancy),
                CsvEscape(x.SubscriptionName),
                CsvEscape(x.ResourceGroup),
                CsvEscape(x.Name),
                CsvEscape(string.IsNullOrWhiteSpace(x.ResourceTypeFriendly) ? x.ArmResourceType : x.ResourceTypeFriendly),
                CsvEscape(x.Location),
                CsvEscape(tagKey),
                CsvEscape(x.TagValue),
                x.EstimatedMonthlyCost?.ToString("F2") ?? string.Empty,
                CsvEscape(x.Currency ?? string.Empty)));
        }

        return Encoding.UTF8.GetBytes(sb.ToString());
    }
}
