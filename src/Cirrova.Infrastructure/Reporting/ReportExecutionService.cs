using System.Text;
using System.Text.Json;
using Cirrova.Core.Enums;
using Cirrova.Core.Helpers;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Resources;
using Cirrova.Core.Models.Reporting;
using Cirrova.Infrastructure.Data;
using Cirrova.Infrastructure.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Text.Json.Serialization;

namespace Cirrova.Infrastructure.Reporting;

/// <summary>
/// Scoped service that executes a single report run end-to-end.
/// </summary>
public partial class ReportExecutionService(
    IReportRepository reportRepository,
    IReportStorageService storageService,
    IOrganisationRepository organisationRepository,
    IPlatformSettingsRepository platformSettingsRepository,
    IUserRepository userRepository,
    CirrovaDbContext dbContext,
    ITagPolicyRepository tagPolicyRepository,
    IEmailService? emailService,
    ILogger<ReportExecutionService> logger) : IReportService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    /// <inheritdoc />
    public async Task ExecuteAsync(Guid reportRunId, CancellationToken ct = default)
    {
        var run = await reportRepository.GetRunByIdAsync(reportRunId, ct)
            ?? throw new InvalidOperationException($"Report run {reportRunId} not found.");

        var report = run.Report;

        logger.LogInformation(
            "Executing report run {RunId} for report {ReportId} ({ReportName})",
            run.Id, report.Id, report.Name);

        run.Status    = ReportStatus.Running;
        run.StartedAt = DateTime.UtcNow;
        await reportRepository.UpdateRunAsync(run, ct);

        try
        {
            var definition = string.IsNullOrWhiteSpace(report.DefinitionJson)
                ? new ReportDefinition()
                : JsonSerializer.Deserialize<ReportDefinition>(report.DefinitionJson, JsonOptions)
                  ?? new ReportDefinition();

            // Resolve the definition's scope filters to a concrete set of subscription IDs.
            // This is the organisation boundary for every report type — see ResolveSubscriptionScopeAsync.
            var subscriptionIds = await ResolveSubscriptionScopeAsync(
                definition, report.OrganisationId, ct);

            var csvBytes = await GenerateCsvAsync(
                report.ReportType, definition, subscriptionIds, report.OrganisationId, ct);

            await using var stream = new MemoryStream(csvBytes);
            var blobPath = await storageService.UploadAsync(
                report.OrganisationId, report.Id, run.Id, stream, ct);

            run.BlobPath      = blobPath;
            run.FileSizeBytes = csvBytes.Length;
            run.RowCount      = CountDataRows(csvBytes);
            run.Status        = ReportStatus.Completed;
            run.CompletedAt   = DateTime.UtcNow;
            await reportRepository.UpdateRunAsync(run, ct);

            logger.LogInformation(
                "Report run {RunId} completed — {Rows} rows, {Bytes} bytes, blob: {BlobPath}",
                run.Id, run.RowCount, run.FileSizeBytes, blobPath);

            // Send notification emails for scheduled runs
            if (report.ScheduleJson is not null && run.TriggeredByUserId is null)
                await SendNotificationsAsync(report, run, csvBytes, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            run.Status       = ReportStatus.Failed;
            run.CompletedAt  = DateTime.UtcNow;
            run.ErrorMessage = ex.Message.Length > 2000
                ? ex.Message[..2000]
                : ex.Message;

            await reportRepository.UpdateRunAsync(run, ct);

            logger.LogError(ex, "Report run {RunId} failed", run.Id);
            throw;
        }
    }

    // -------------------------------------------------------------------------
    // CSV generation
    // -------------------------------------------------------------------------

    /// <summary>
    /// Resolves the set of ARM subscription IDs a report run is permitted to read.
    /// </summary>
    /// <remarks>
    /// Starts from every subscription belonging to <paramref name="organisationId"/> and narrows
    /// it by the definition's tenancy and subscription filters. Narrowing only: IDs named in the
    /// definition that fall outside the organisation are discarded rather than added, so a stale
    /// or tampered <c>DefinitionJson</c> cannot widen a run beyond the organisation that owns the
    /// report. An organisation with no subscriptions yields an empty set, and the generators below
    /// then return no rows — failing closed.
    /// </remarks>
    private async Task<string[]> ResolveSubscriptionScopeAsync(
        ReportDefinition definition,
        Guid organisationId,
        CancellationToken ct)
    {
        var tenancies = dbContext.AzureTenancies
            .Where(t => t.OrganisationId == organisationId);

        if (definition.TenancyIds?.Length > 0)
            tenancies = tenancies.Where(t => definition.TenancyIds.Contains(t.Id));

        var scoped = await tenancies
            .SelectMany(t => t.Subscriptions)
            .Select(s => s.SubscriptionId)
            .ToListAsync(ct);

        if (definition.SubscriptionIds?.Length > 0)
            scoped = scoped
                .Intersect(definition.SubscriptionIds, StringComparer.OrdinalIgnoreCase)
                .ToList();

        return [.. scoped];
    }

    private async Task<byte[]> GenerateCsvAsync(
        ReportType reportType,
        ReportDefinition definition,
        string[] subscriptionIds,
        Guid organisationId,
        CancellationToken ct) => reportType switch
    {
        ReportType.CostByResource         => await GenerateCostByResourceCsvAsync(definition, subscriptionIds, ct),
        ReportType.CostByResourceGroup    => await GenerateCostByResourceGroupCsvAsync(definition, subscriptionIds, ct),
        ReportType.CostByResourceType     => await GenerateCostByResourceTypeCsvAsync(definition, subscriptionIds, ct),
        ReportType.ResourceInventory      => await GenerateResourceInventoryCsvAsync(definition, subscriptionIds, ct),
        ReportType.CostByCostCentre       => await GenerateCostByCostCentreCsvAsync(definition, subscriptionIds, organisationId, ct),
        ReportType.NewlyDiscoveredResources => await GenerateNewlyDiscoveredResourcesCsvAsync(definition, subscriptionIds, ct),
        ReportType.CostByTag              => await GenerateCostByTagCsvAsync(definition, subscriptionIds, ct),
        ReportType.ExpiredResources       => await GenerateExpiredResourcesCsvAsync(definition, subscriptionIds, ct),
        ReportType.MissingMandatoryTags   => await GenerateMissingMandatoryTagsCsvAsync(definition, subscriptionIds, organisationId, ct),
        ReportType.ResourcesByTag         => await GenerateResourcesByTagCsvAsync(definition, subscriptionIds, organisationId, ct),
        _ => throw new NotSupportedException($"Report type {reportType} is not supported.")
    };

    private async Task<byte[]> GenerateCostByResourceCsvAsync(
        ReportDefinition definition, string[] subscriptionIds, CancellationToken ct)
    {
        var query = ApplyTagFilters(dbContext.AllResources.Where(r => r.DeletedAt == null), definition.TagFilters)
            .Join(dbContext.ResourceCostSummaries,
                r => r.ArmResourceId,
                c => c.ResourceArmId,
                (r, c) => new
                {
                    r.Name,
                    r.ArmResourceType,
                    r.ResourceTypeFriendly,
                    r.SubscriptionName,
                    r.ResourceGroup,
                    r.Location,
                    r.SubscriptionId,
                    c.AvgDailyCost,
                    c.EstimatedMonthlyCost,
                    c.Currency,
                    c.DaysOfData
                });

        query = query.Where(x => subscriptionIds.Contains(x.SubscriptionId));

        if (definition.ResourceGroupNames?.Length > 0)
            query = query.Where(x => definition.ResourceGroupNames.Contains(x.ResourceGroup));

        if (definition.ResourceTypes?.Length > 0)
            query = query.Where(x => definition.ResourceTypes.Contains(x.ArmResourceType));

        var rows = await query
            .OrderByDescending(x => x.EstimatedMonthlyCost)
            .ToListAsync(ct);

        var sb = new StringBuilder();
        sb.AppendLine("Name,Resource Type,Subscription,Resource Group,Location,Avg Daily Cost,Est. Monthly Cost,Currency,Days of Data");

        foreach (var row in rows)
        {
            sb.AppendLine(string.Join(",",
                CsvEscape(row.Name),
                CsvEscape(row.ResourceTypeFriendly),
                CsvEscape(row.SubscriptionName),
                CsvEscape(row.ResourceGroup),
                CsvEscape(row.Location),
                row.AvgDailyCost.ToString("F4"),
                row.EstimatedMonthlyCost.ToString("F2"),
                CsvEscape(row.Currency),
                row.DaysOfData.ToString()));
        }

        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    private async Task<byte[]> GenerateCostByResourceGroupCsvAsync(
        ReportDefinition definition, string[] subscriptionIds, CancellationToken ct)
    {
        var query = ApplyTagFilters(dbContext.AllResources.Where(r => r.DeletedAt == null), definition.TagFilters)
            .Join(dbContext.ResourceCostSummaries,
                r => r.ArmResourceId,
                c => c.ResourceArmId,
                (r, c) => new
                {
                    r.SubscriptionName,
                    r.SubscriptionId,
                    r.ResourceGroup,
                    c.AvgDailyCost,
                    c.EstimatedMonthlyCost,
                    c.Currency
                });

        query = query.Where(x => subscriptionIds.Contains(x.SubscriptionId));

        if (definition.ResourceGroupNames?.Length > 0)
            query = query.Where(x => definition.ResourceGroupNames.Contains(x.ResourceGroup));

        var rows = await query.ToListAsync(ct);

        var grouped = rows
            .GroupBy(x => new { x.ResourceGroup, x.SubscriptionName, x.Currency })
            .Select(g => new
            {
                g.Key.ResourceGroup,
                g.Key.SubscriptionName,
                g.Key.Currency,
                ResourceCount         = g.Count(),
                TotalAvgDailyCost     = g.Sum(x => x.AvgDailyCost),
                TotalEstMonthlyCost   = g.Sum(x => x.EstimatedMonthlyCost)
            })
            .OrderByDescending(x => x.TotalEstMonthlyCost)
            .ToList();

        var sb = new StringBuilder();
        sb.AppendLine("Resource Group,Subscription,Resource Count,Total Avg Daily Cost,Total Est. Monthly Cost,Currency");

        foreach (var row in grouped)
        {
            sb.AppendLine(string.Join(",",
                CsvEscape(row.ResourceGroup),
                CsvEscape(row.SubscriptionName),
                row.ResourceCount.ToString(),
                row.TotalAvgDailyCost.ToString("F4"),
                row.TotalEstMonthlyCost.ToString("F2"),
                CsvEscape(row.Currency)));
        }

        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    private async Task<byte[]> GenerateCostByResourceTypeCsvAsync(
        ReportDefinition definition, string[] subscriptionIds, CancellationToken ct)
    {
        var query = ApplyTagFilters(dbContext.AllResources.Where(r => r.DeletedAt == null), definition.TagFilters)
            .Join(dbContext.ResourceCostSummaries,
                r => r.ArmResourceId,
                c => c.ResourceArmId,
                (r, c) => new
                {
                    r.ArmResourceType,
                    r.ResourceTypeFriendly,
                    r.SubscriptionId,
                    c.AvgDailyCost,
                    c.EstimatedMonthlyCost,
                    c.Currency
                });

        query = query.Where(x => subscriptionIds.Contains(x.SubscriptionId));

        if (definition.ResourceTypes?.Length > 0)
            query = query.Where(x => definition.ResourceTypes.Contains(x.ArmResourceType));

        var rows = await query.ToListAsync(ct);

        var grouped = rows
            .GroupBy(x => new { x.ResourceTypeFriendly, x.Currency })
            .Select(g => new
            {
                g.Key.ResourceTypeFriendly,
                g.Key.Currency,
                ResourceCount       = g.Count(),
                TotalAvgDailyCost   = g.Sum(x => x.AvgDailyCost),
                TotalEstMonthlyCost = g.Sum(x => x.EstimatedMonthlyCost)
            })
            .OrderByDescending(x => x.TotalEstMonthlyCost)
            .ToList();

        var sb = new StringBuilder();
        sb.AppendLine("Resource Type,Resource Count,Total Avg Daily Cost,Total Est. Monthly Cost,Currency");

        foreach (var row in grouped)
        {
            sb.AppendLine(string.Join(",",
                CsvEscape(row.ResourceTypeFriendly),
                row.ResourceCount.ToString(),
                row.TotalAvgDailyCost.ToString("F4"),
                row.TotalEstMonthlyCost.ToString("F2"),
                CsvEscape(row.Currency)));
        }

        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    private async Task<byte[]> GenerateResourceInventoryCsvAsync(
        ReportDefinition definition, string[] subscriptionIds, CancellationToken ct)
    {
        var query = ApplyTagFilters(dbContext.AllResources.Where(r => r.DeletedAt == null), definition.TagFilters);

        query = query.Where(r => subscriptionIds.Contains(r.SubscriptionId));

        if (definition.ResourceGroupNames?.Length > 0)
            query = query.Where(r => definition.ResourceGroupNames.Contains(r.ResourceGroup));

        if (definition.ResourceTypes?.Length > 0)
            query = query.Where(r => definition.ResourceTypes.Contains(r.ArmResourceType));

        var rows = await query
            .OrderBy(r => r.SubscriptionName)
            .ThenBy(r => r.ResourceGroup)
            .ThenBy(r => r.Name)
            .Select(r => new
            {
                r.Name,
                r.ResourceTypeFriendly,
                r.SubscriptionName,
                r.ResourceGroup,
                r.Location,
                r.FirstSeenAt,
                r.ArmResourceId
            })
            .ToListAsync(ct);

        var tagsByResource = await LoadVisibleTagsAsync(query.Select(r => r.ArmResourceId), ct);

        var sb = new StringBuilder();
        sb.AppendLine("Name,Resource Type,Subscription,Resource Group,Location,First Seen (UTC),Tags");

        foreach (var row in rows)
        {
            sb.AppendLine(string.Join(",",
                CsvEscape(row.Name),
                CsvEscape(row.ResourceTypeFriendly),
                CsvEscape(row.SubscriptionName),
                CsvEscape(row.ResourceGroup),
                CsvEscape(row.Location),
                row.FirstSeenAt.ToString("yyyy-MM-dd HH:mm:ss"),
                CsvEscape(FormatTags(tagsByResource.GetValueOrDefault(row.ArmResourceId)))));
        }

        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    private async Task<byte[]> GenerateCostByCostCentreCsvAsync(
        ReportDefinition definition, string[] subscriptionIds, Guid organisationId, CancellationToken ct)
    {
        // Build a lookup: subscriptionId → (tenancyName, costCentreTagKey)
        var tenancies = await dbContext.AzureTenancies
            .Where(t => t.OrganisationId == organisationId)
            .Include(t => t.Subscriptions)
            .ToListAsync(ct);

        var subLookup = tenancies
            .SelectMany(t => t.Subscriptions, (t, s) => new
            {
                s.SubscriptionId,
                TenancyName      = t.Name,
                CostCentreTagKey = t.CostCentreTagPrefix
            })
            .ToDictionary(x => x.SubscriptionId, x => (x.TenancyName, x.CostCentreTagKey),
                StringComparer.OrdinalIgnoreCase);

        var baseQuery = ApplyTagFilters(dbContext.AllResources.Where(r => r.DeletedAt == null), definition.TagFilters)
            .Join(dbContext.ResourceCostSummaries,
                r => r.ArmResourceId,
                c => c.ResourceArmId,
                (r, c) => new
                {
                    r.SubscriptionId,
                    r.ResourceGroup,
                    r.ArmResourceType,
                    r.ArmResourceId,
                    c.AvgDailyCost,
                    c.EstimatedMonthlyCost,
                    c.Currency
                });

        baseQuery = baseQuery.Where(x => subscriptionIds.Contains(x.SubscriptionId));

        if (definition.ResourceGroupNames?.Length > 0)
            baseQuery = baseQuery.Where(x => definition.ResourceGroupNames.Contains(x.ResourceGroup));

        if (definition.ResourceTypes?.Length > 0)
            baseQuery = baseQuery.Where(x => definition.ResourceTypes.Contains(x.ArmResourceType));

        var rows = await baseQuery.ToListAsync(ct);

        var costCentreKeys = subLookup.Values
            .Select(v => v.CostCentreTagKey)
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Select(k => k!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var costCentreValues = await LoadTagValuesAsync(baseQuery.Select(x => x.ArmResourceId), costCentreKeys, ct);

        var grouped = rows
            .Select(x =>
            {
                subLookup.TryGetValue(x.SubscriptionId, out var info);
                var tenancyName      = info.TenancyName ?? x.SubscriptionId;
                var costCentreKey    = info.CostCentreTagKey;
                var costCentreValue  = costCentreKey is not null
                    ? (costCentreValues.GetValueOrDefault((x.ArmResourceId, costCentreKey)) ?? "Untagged")
                    : "Untagged";
                return new
                {
                    TenancyName           = tenancyName,
                    CostCentre            = costCentreValue,
                    x.AvgDailyCost,
                    x.EstimatedMonthlyCost,
                    x.Currency
                };
            })
            .GroupBy(x => new { x.TenancyName, x.CostCentre, x.Currency })
            .Select(g => new
            {
                g.Key.TenancyName,
                g.Key.CostCentre,
                g.Key.Currency,
                ResourceCount       = g.Count(),
                TotalAvgDailyCost   = g.Sum(x => x.AvgDailyCost),
                TotalEstMonthlyCost = g.Sum(x => x.EstimatedMonthlyCost)
            })
            .OrderBy(x => x.TenancyName)
            .ThenByDescending(x => x.TotalEstMonthlyCost)
            .ToList();

        var sb = new StringBuilder();
        sb.AppendLine("Tenancy,Cost Centre,Resource Count,Total Avg Daily Cost,Total Est. Monthly Cost,Currency");

        foreach (var row in grouped)
        {
            sb.AppendLine(string.Join(",",
                CsvEscape(row.TenancyName),
                CsvEscape(row.CostCentre),
                row.ResourceCount.ToString(),
                row.TotalAvgDailyCost.ToString("F4"),
                row.TotalEstMonthlyCost.ToString("F2"),
                CsvEscape(row.Currency)));
        }

        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    private async Task<byte[]> GenerateNewlyDiscoveredResourcesCsvAsync(
        ReportDefinition definition, string[] subscriptionIds, CancellationToken ct)
    {
        var cutoff = DateTime.UtcNow.AddDays(-Math.Max(1, definition.DateRangeDays));

        var query = ApplyTagFilters(
            dbContext.AllResources.Where(r => r.DeletedAt == null && r.FirstSeenAt >= cutoff), definition.TagFilters);

        query = query.Where(r => subscriptionIds.Contains(r.SubscriptionId));

        if (definition.ResourceGroupNames?.Length > 0)
            query = query.Where(r => definition.ResourceGroupNames.Contains(r.ResourceGroup));

        if (definition.ResourceTypes?.Length > 0)
            query = query.Where(r => definition.ResourceTypes.Contains(r.ArmResourceType));

        var rows = await query
            .OrderByDescending(r => r.FirstSeenAt)
            .ThenBy(r => r.SubscriptionName)
            .ThenBy(r => r.Name)
            .Select(r => new
            {
                r.Name,
                r.ResourceTypeFriendly,
                r.SubscriptionName,
                r.ResourceGroup,
                r.Location,
                r.FirstSeenAt,
                r.ArmResourceId
            })
            .ToListAsync(ct);

        var tagsByResource = await LoadVisibleTagsAsync(query.Select(r => r.ArmResourceId), ct);

        var sb = new StringBuilder();
        sb.AppendLine("Name,Resource Type,Subscription,Resource Group,Location,First Seen (UTC),Tags");

        foreach (var row in rows)
        {
            sb.AppendLine(string.Join(",",
                CsvEscape(row.Name),
                CsvEscape(row.ResourceTypeFriendly),
                CsvEscape(row.SubscriptionName),
                CsvEscape(row.ResourceGroup),
                CsvEscape(row.Location),
                row.FirstSeenAt.ToString("yyyy-MM-dd HH:mm:ss"),
                CsvEscape(FormatTags(tagsByResource.GetValueOrDefault(row.ArmResourceId)))));
        }

        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    private async Task<byte[]> GenerateCostByTagCsvAsync(
        ReportDefinition definition, string[] subscriptionIds, CancellationToken ct)
    {
        var tagKey = definition.GroupByTagName?.Trim();

        var query = ApplyTagFilters(dbContext.AllResources.Where(r => r.DeletedAt == null), definition.TagFilters)
            .Join(dbContext.ResourceCostSummaries,
                r => r.ArmResourceId,
                c => c.ResourceArmId,
                (r, c) => new
                {
                    r.SubscriptionId,
                    r.ResourceGroup,
                    r.ArmResourceType,
                    r.ArmResourceId,
                    c.AvgDailyCost,
                    c.EstimatedMonthlyCost,
                    c.Currency
                });

        query = query.Where(x => subscriptionIds.Contains(x.SubscriptionId));

        if (definition.ResourceGroupNames?.Length > 0)
            query = query.Where(x => definition.ResourceGroupNames.Contains(x.ResourceGroup));

        if (definition.ResourceTypes?.Length > 0)
            query = query.Where(x => definition.ResourceTypes.Contains(x.ArmResourceType));

        var rows = await query.ToListAsync(ct);

        var tagValues = string.IsNullOrWhiteSpace(tagKey)
            ? []
            : await LoadTagValuesAsync(query.Select(x => x.ArmResourceId), [tagKey], ct);

        var tagKeyLabel = string.IsNullOrWhiteSpace(tagKey) ? "Tag Value" : tagKey;

        var grouped = rows
            .Select(x => new
            {
                TagValue            = string.IsNullOrWhiteSpace(tagKey)
                                        ? "Untagged"
                                        : (tagValues.GetValueOrDefault((x.ArmResourceId, tagKey!)) ?? "Untagged"),
                x.AvgDailyCost,
                x.EstimatedMonthlyCost,
                x.Currency
            })
            .GroupBy(x => new { x.TagValue, x.Currency })
            .Select(g => new
            {
                g.Key.TagValue,
                g.Key.Currency,
                ResourceCount       = g.Count(),
                TotalAvgDailyCost   = g.Sum(x => x.AvgDailyCost),
                TotalEstMonthlyCost = g.Sum(x => x.EstimatedMonthlyCost)
            })
            .OrderByDescending(x => x.TotalEstMonthlyCost)
            .ToList();

        var sb = new StringBuilder();
        sb.AppendLine($"{CsvEscape(tagKeyLabel)},Resource Count,Total Avg Daily Cost,Total Est. Monthly Cost,Currency");

        foreach (var row in grouped)
        {
            sb.AppendLine(string.Join(",",
                CsvEscape(row.TagValue),
                row.ResourceCount.ToString(),
                row.TotalAvgDailyCost.ToString("F4"),
                row.TotalEstMonthlyCost.ToString("F2"),
                CsvEscape(row.Currency)));
        }

        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    private async Task<byte[]> GenerateExpiredResourcesCsvAsync(
        ReportDefinition definition, string[] subscriptionIds, CancellationToken ct)
    {
        var now = DateTime.UtcNow;

        // Section 1 — resources that have passed their expiry date
        var expiredQuery = dbContext.AllResources
            .Where(r => r.DeletedAt == null && r.ExpiresAt != null && r.ExpiresAt < now)
            .GroupJoin(dbContext.ResourceCostSummaries,
                r => r.ArmResourceId,
                c => c.ResourceArmId,
                (r, costs) => new { Resource = r, Costs = costs })
            .SelectMany(
                x => x.Costs.DefaultIfEmpty(),
                (x, c) => new
                {
                    x.Resource.Name,
                    x.Resource.ResourceTypeFriendly,
                    x.Resource.ArmResourceType,
                    x.Resource.SubscriptionId,
                    x.Resource.SubscriptionName,
                    x.Resource.ResourceGroup,
                    x.Resource.ExpiresAt,
                    EstimatedMonthlyCost = c != null ? (double?)c.EstimatedMonthlyCost : null,
                    Currency = c != null ? c.Currency : null
                });

        expiredQuery = expiredQuery.Where(x => subscriptionIds.Contains(x.SubscriptionId));

        if (definition.ResourceGroupNames?.Length > 0)
            expiredQuery = expiredQuery.Where(x => definition.ResourceGroupNames.Contains(x.ResourceGroup));

        if (definition.ResourceTypes?.Length > 0)
            expiredQuery = expiredQuery.Where(x => definition.ResourceTypes.Contains(x.ArmResourceType));

        var expiredRows = await expiredQuery
            .OrderBy(x => x.ExpiresAt)
            .ThenBy(x => x.SubscriptionName)
            .ThenBy(x => x.Name)
            .ToListAsync(ct);

        // Section 2 — resources with an unparseable expiry tag value
        var invalidQuery = dbContext.AllResources
            .Where(r => r.DeletedAt == null && r.ExpiryTagInvalid)
            .GroupJoin(dbContext.ResourceCostSummaries,
                r => r.ArmResourceId,
                c => c.ResourceArmId,
                (r, costs) => new { Resource = r, Costs = costs })
            .SelectMany(
                x => x.Costs.DefaultIfEmpty(),
                (x, c) => new
                {
                    x.Resource.Name,
                    x.Resource.ResourceTypeFriendly,
                    x.Resource.ArmResourceType,
                    x.Resource.SubscriptionId,
                    x.Resource.SubscriptionName,
                    x.Resource.ResourceGroup,
                    EstimatedMonthlyCost = c != null ? (double?)c.EstimatedMonthlyCost : null,
                    Currency = c != null ? c.Currency : null
                });

        invalidQuery = invalidQuery.Where(x => subscriptionIds.Contains(x.SubscriptionId));

        if (definition.ResourceGroupNames?.Length > 0)
            invalidQuery = invalidQuery.Where(x => definition.ResourceGroupNames.Contains(x.ResourceGroup));

        if (definition.ResourceTypes?.Length > 0)
            invalidQuery = invalidQuery.Where(x => definition.ResourceTypes.Contains(x.ArmResourceType));

        var invalidRows = await invalidQuery
            .OrderBy(x => x.SubscriptionName)
            .ThenBy(x => x.Name)
            .ToListAsync(ct);

        var sb = new StringBuilder();

        // Section 1 header + rows
        sb.AppendLine("Name,Resource Type,Resource Group,Subscription,Expiry Date,Days Overdue,Est. Monthly Cost,Currency");

        foreach (var row in expiredRows)
        {
            var daysOverdue = (int)Math.Floor((now - row.ExpiresAt!.Value).TotalDays);
            sb.AppendLine(string.Join(",",
                CsvEscape(row.Name),
                CsvEscape(row.ResourceTypeFriendly),
                CsvEscape(row.ResourceGroup),
                CsvEscape(row.SubscriptionName),
                row.ExpiresAt.Value.ToString("yyyy-MM-dd"),
                daysOverdue.ToString(),
                row.EstimatedMonthlyCost.HasValue ? row.EstimatedMonthlyCost.Value.ToString("F2") : string.Empty,
                CsvEscape(row.Currency ?? string.Empty)));
        }

        if (invalidRows.Count > 0)
        {
            // Blank separator line then section 2 header + rows
            sb.AppendLine();
            sb.AppendLine("Resources with invalid expiry tag values");
            sb.AppendLine("Name,Resource Type,Resource Group,Subscription,Est. Monthly Cost,Currency");

            foreach (var row in invalidRows)
            {
                sb.AppendLine(string.Join(",",
                    CsvEscape(row.Name),
                    CsvEscape(row.ResourceTypeFriendly),
                    CsvEscape(row.ResourceGroup),
                    CsvEscape(row.SubscriptionName),
                    row.EstimatedMonthlyCost.HasValue ? row.EstimatedMonthlyCost.Value.ToString("F2") : string.Empty,
                    CsvEscape(row.Currency ?? string.Empty)));
            }
        }

        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    // -------------------------------------------------------------------------
    // Email notifications
    // -------------------------------------------------------------------------

    private async Task SendNotificationsAsync(Report report, ReportRun run, byte[] csvBytes, CancellationToken ct)
    {
        if (emailService is null)
        {
            logger.LogWarning("Email service is not configured; skipping report notifications for run {RunId}", run.Id);
            return;
        }

        var schedule = JsonSerializer.Deserialize<ReportSchedule>(report.ScheduleJson!, JsonOptions);
        if (schedule is null || schedule.RecipientUserIds.Length == 0)
            return;

        var platformSettings = await platformSettingsRepository.GetAsync(ct);
        if (string.IsNullOrWhiteSpace(platformSettings.EmailSenderAddress))
        {
            logger.LogWarning(
                "No platform sender email configured; skipping report notifications for run {RunId}", run.Id);
            return;
        }

        // Build attachments from the requested formats
        var formats = schedule.AttachmentFormats;
        List<EmailAttachment> attachments = [];

        if (formats.Length > 0)
        {
            var completedAt = run.CompletedAt ?? run.QueuedAt;

            // Build export context only if PDF or XLSX is needed (requires CSV parsing + org lookup)
            var needsContext = formats.Contains(ReportAttachmentFormat.Pdf)
                            || formats.Contains(ReportAttachmentFormat.Xlsx);
            ReportExportContext? ctx = needsContext
                ? await BuildExportContextFromCsvAsync(report, run, csvBytes, ct)
                : null;

            if (formats.Contains(ReportAttachmentFormat.Csv))
                attachments.Add(new EmailAttachment(
                    SanitiseFileName(report.Name, completedAt, "csv"),
                    "text/csv",
                    csvBytes));

            if (formats.Contains(ReportAttachmentFormat.Pdf))
                attachments.Add(new EmailAttachment(
                    SanitiseFileName(report.Name, completedAt, "pdf"),
                    "application/pdf",
                    ReportPdfGenerator.Generate(ctx!)));

            if (formats.Contains(ReportAttachmentFormat.Xlsx))
                attachments.Add(new EmailAttachment(
                    SanitiseFileName(report.Name, completedAt, "xlsx"),
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    ReportExcelGenerator.Generate(ctx!)));
        }

        foreach (var userId in schedule.RecipientUserIds)
        {
            try
            {
                var user = await userRepository.GetByIdAsync(userId, ct);
                if (user is null) continue;

                var body = EmailTemplateRenderer.Render("report-ready.html", new Dictionary<string, string>
                {
                    ["RecipientName"] = user.DisplayName,
                    ["ReportName"]    = report.Name,
                    ["RunDate"]       = run.CompletedAt?.ToString("dd MMM yyyy HH:mm") + " UTC" ?? "Unknown",
                    ["RowCount"]      = run.RowCount?.ToString("N0") ?? "0",
                });

                await emailService.SendAsync(
                    fromAddress:       platformSettings.EmailSenderAddress,
                    fromDisplayName:   platformSettings.EmailSenderDisplayName ?? platformSettings.EmailSenderAddress,
                    toAddress:         user.Email,
                    toDisplayName:     user.DisplayName,
                    subject:           $"Cirrova Report Ready: {report.Name}",
                    htmlBody:          body,
                    attachments:       attachments.Count > 0 ? attachments : null,
                    cancellationToken: ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Non-fatal — log and continue to next recipient
                logger.LogError(ex, "Failed to send report notification to user {UserId} for run {RunId}", userId, run.Id);
            }
        }
    }

    private async Task<ReportExportContext> BuildExportContextFromCsvAsync(
        Report report, ReportRun run, byte[] csvBytes, CancellationToken ct)
    {
        var (headers, rows) = CsvParser.Parse(Encoding.UTF8.GetString(csvBytes));

        var org  = await organisationRepository.GetByIdAsync(report.OrganisationId, ct);
        var logo = await organisationRepository.GetLogoAsync(report.OrganisationId, ct);

        return new ReportExportContext(
            OrganisationName: org?.Name ?? "Cirrova",
            LogoData:         logo?.Data,
            ReportName:       report.Name,
            GeneratedBy:      "Scheduled",
            GeneratedAt:      run.CompletedAt ?? run.QueuedAt,
            Headers:          headers,
            Rows:             rows);
    }

    private static string SanitiseFileName(string reportName, DateTime date, string extension)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var safe    = string.Concat(reportName.Select(c => invalid.Contains(c) ? '_' : c)).Trim();
        if (string.IsNullOrWhiteSpace(safe)) safe = "report";
        return $"{safe}_{date:yyyy-MM-dd}.{extension}";
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    /// <summary>Counts data rows in a CSV byte array (total lines minus the header line).</summary>
    private static int CountDataRows(byte[] csvBytes)
    {
        var text = Encoding.UTF8.GetString(csvBytes);
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        return Math.Max(0, lines.Length - 1); // subtract header
    }

    /// <summary>
    /// Wraps a value in double-quotes and escapes internal double-quotes per RFC 4180.
    /// </summary>
    private static string CsvEscape(string value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var escaped = value.Replace("\"", "\"\"");
        return $"\"{escaped}\"";
    }

    private static readonly JsonSerializerOptions TagCsvJsonOptions = new()
    {
        // CSV output, not HTML — keep characters such as & and + readable.
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>
    /// Restricts <paramref name="resources"/> to those carrying every tag key/value pair in
    /// <paramref name="filters"/>. Key and value comparisons are case-insensitive (column collation).
    /// </summary>
    private IQueryable<AzureResourceBase> ApplyTagFilters(
        IQueryable<AzureResourceBase> resources, Dictionary<string, string>? filters)
    {
        if (filters is null) return resources;

        foreach (var (key, value) in filters)
        {
            resources = resources.Where(r => dbContext.ResourceTags.Any(t =>
                t.ArmResourceId == r.ArmResourceId && t.Key == key && t.Value == value));
        }

        return resources;
    }

    /// <summary>
    /// Values of the given tag keys for the given resources, keyed by (ARM resource ID, tag key),
    /// both case-insensitive. Blank values are omitted so they read as untagged.
    /// </summary>
    private async Task<Dictionary<(string ArmResourceId, string Key), string>> LoadTagValuesAsync(
        IQueryable<string> armResourceIds, IReadOnlyCollection<string> keys, CancellationToken ct)
    {
        var result = new Dictionary<(string ArmResourceId, string Key), string>(TagLookupComparer.Instance);
        if (keys.Count == 0) return result;

        var rows = await dbContext.ResourceTags
            .Where(t => keys.Contains(t.Key) && t.Value.Trim() != "" && armResourceIds.Contains(t.ArmResourceId))
            .Select(t => new { t.ArmResourceId, t.Key, t.Value })
            .ToListAsync(ct);

        foreach (var row in rows)
            result.TryAdd((row.ArmResourceId, row.Key), row.Value);
        return result;
    }

    /// <summary>
    /// All displayable tags (Azure-internal hidden tags excluded) for the given resources,
    /// keyed by ARM resource ID.
    /// </summary>
    private async Task<Dictionary<string, SortedDictionary<string, string>>> LoadVisibleTagsAsync(
        IQueryable<string> armResourceIds, CancellationToken ct)
    {
        var rows = await dbContext.ResourceTags
            .Where(t => armResourceIds.Contains(t.ArmResourceId) && !t.Key.StartsWith(ResourceTagParser.HiddenTagPrefix))
            .Select(t => new { t.ArmResourceId, t.Key, t.Value })
            .ToListAsync(ct);

        var result = new Dictionary<string, SortedDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            if (!result.TryGetValue(row.ArmResourceId, out var tags))
                result[row.ArmResourceId] = tags = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            tags.TryAdd(row.Key, row.Value);
        }
        return result;
    }

    /// <summary>Tags as a JSON object for the CSV "Tags" column, or empty when there are none.</summary>
    private static string FormatTags(SortedDictionary<string, string>? tags) =>
        tags is { Count: > 0 } ? JsonSerializer.Serialize(tags, TagCsvJsonOptions) : string.Empty;

    private sealed class TagLookupComparer : IEqualityComparer<(string ArmResourceId, string Key)>
    {
        public static readonly TagLookupComparer Instance = new();

        public bool Equals((string ArmResourceId, string Key) x, (string ArmResourceId, string Key) y) =>
            StringComparer.OrdinalIgnoreCase.Equals(x.ArmResourceId, y.ArmResourceId) &&
            StringComparer.OrdinalIgnoreCase.Equals(x.Key, y.Key);

        public int GetHashCode((string ArmResourceId, string Key) obj) => HashCode.Combine(
            StringComparer.OrdinalIgnoreCase.GetHashCode(obj.ArmResourceId),
            StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Key));
    }
}
