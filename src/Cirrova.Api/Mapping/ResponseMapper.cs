using Cirrova.Api.Models.Responses;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Identity;
using Cirrova.Core.Models.Resources;



namespace Cirrova.Api.Mapping;

internal static class ResponseMapper
{
    public static AuthResponse ToAuthResponse(this TokenResult result, User user, Organisation org, bool isOwner, string status = "ok") => new()
    {
        Status = status,
        Token = result.Token,
        ExpiresAt = result.ExpiresAt,
        User = user.ToResponse(),
        Organisation = org.ToSummaryResponse(isOwner)
    };

    public static OrganisationSummaryResponse ToSummaryResponse(this Organisation org, bool isOwner) => new()
    {
        Id = org.Id,
        Name = org.Name,
        Slug = org.Slug,
        IsOwner = isOwner,
        DefaultCurrency = org.DefaultCurrency,
        EnforceMfa = org.EnforceMfa,
        HasLogo = org.LogoData is not null
    };

    public static UserResponse ToResponse(this User user) => new()
    {
        Id = user.Id,
        Email = user.Email,
        DisplayName = user.DisplayName,
        CreatedAt = user.CreatedAt,
        LastLoginAt = user.LastLoginAt,
        MfaEnabled = user.TotpEnabled,
        MustChangePassword = user.MustChangePassword,
        IsDisabled = user.IsDisabled,
        IsPlatformAdmin = user.IsPlatformAdmin,
        TimeZoneId = user.TimeZoneId,
        WeeklyDigestEnabled = user.WeeklyDigestEnabled
    };

    public static OrganisationResponse ToResponse(this Organisation org) => new()
    {
        Id = org.Id,
        Name = org.Name,
        Slug = org.Slug,
        IsEnabled = org.IsEnabled,
        CreatedAt = org.CreatedAt,
        DefaultCurrency = org.DefaultCurrency,
        EnforceMfa = org.EnforceMfa,
        HasLogo = org.LogoData is not null,
        LicenceLevel = org.SaasLicenceLevel.ToString(),
        Members = org.Members.Select(m => m.ToResponse()).ToList()
    };

    public static MemberResponse ToResponse(this OrganisationMembership m) => new()
    {
        UserId = m.UserId,
        Email = m.User.Email,
        DisplayName = m.User.DisplayName,
        IsOwner = m.IsOwner,
        JoinedAt = m.JoinedAt,
        LastSeenAt = m.User.LastLoginAt,
        // A true SSO-only account has no password and no pending invitation token.
        // A newly-invited local account also has no password yet (set on first login),
        // but does have an InvitationTokenHash, so it should still report as "Local".
        AccountType = m.User.PasswordHash is null && m.User.InvitationTokenHash is null ? "SsoOnly" : "Local",
        MfaEnabled = m.User.TotpEnabled,
        IsDisabled = m.User.IsDisabled,
        HasPendingInvitation = m.User.InvitationTokenHash is not null
    };

    public static ApiKeyResponse ToResponse(this ApiKey key) => new()
    {
        Id = key.Id,
        Name = key.Name,
        KeyPrefix = key.KeyPrefix,
        CreatedAt = key.CreatedAt,
        ExpiresAt = key.ExpiresAt,
        LastUsedAt = key.LastUsedAt
    };

    public static ApiKeyCreatedResponse ToCreatedResponse(this ApiKey key, string rawKey) => new()
    {
        Id = key.Id,
        Name = key.Name,
        Key = rawKey,
        KeyPrefix = key.KeyPrefix,
        CreatedAt = key.CreatedAt,
        ExpiresAt = key.ExpiresAt,
        LastUsedAt = key.LastUsedAt
    };

    public static RunResponse ToResponse(this SnapshotRun run) => new()
    {
        Id = run.Id,
        TenancyId = run.TenancyId,
        StartedAt = run.StartedAt,
        CompletedAt = run.CompletedAt,
        Status = run.Status.ToString(),
        TriggerSource = run.TriggerSource.ToString(),
        RunType = run.RunType.ToString(),
        ResourcesCollected = run.ResourcesCollected,
        CostRowsCollected = run.CostRowsCollected,
        UtilisationRowsCollected = run.UtilisationRowsCollected,
        ErrorMessage = run.ErrorMessage,
        Subscriptions = run.Subscriptions.Select(s => s.ToResponse()).ToList()
    };

    public static RunSubscriptionResponse ToResponse(this SnapshotRunSubscription sub) => new()
    {
        SubscriptionId = sub.SubscriptionId,
        SubscriptionName = sub.SubscriptionName,
        ResourcesCollected = sub.ResourcesCollected,
        CostRowsCollected = sub.CostRowsCollected,
        UtilisationRowsCollected = sub.UtilisationRowsCollected,
        CompletedAt = sub.CompletedAt,
        ErrorMessage = sub.ErrorMessage
    };

    public static TenancyResponse ToResponse(this AzureTenancy tenancy) => new()
    {
        Id = tenancy.Id,
        Name = tenancy.Name,
        AzureTenantId = tenancy.AzureTenantId,
        IsEnabled = tenancy.IsEnabled,
        CostCentreTagPrefix = tenancy.CostCentreTagPrefix,
        ExpiryTagName = tenancy.ExpiryTagName,
        AnomalyMinDailyIncrease = tenancy.AnomalyMinDailyIncrease,
        AnomalyMinPercentageIncrease = tenancy.AnomalyMinPercentageIncrease,
        AnomalyAlertRecipients = tenancy.AnomalyAlertRecipients,
        TeamsWebhookUrl = tenancy.TeamsWebhookUrl,
        SlackWebhookUrl = tenancy.SlackWebhookUrl,
        CredentialStatus = tenancy.CredentialStatus.ToString(),
        CredentialLastChecked = tenancy.CredentialLastChecked,
        CredentialLastError = tenancy.CredentialLastError,
        CreatedAt = tenancy.CreatedAt,
        UpdatedAt = tenancy.UpdatedAt,
        SubscriptionIds = tenancy.Subscriptions.Select(s => s.SubscriptionId).ToList(),
        Credentials = tenancy.Credentials.Select(c => c.ToCredentialSummary()).ToList()
    };

    public static CredentialSummaryResponse ToCredentialSummary(this TenancyCredential c) => new()
    {
        Id             = c.Id,
        CredentialType = c.CredentialType.ToString(),
        ClientId       = c.ClientId,
        IsActive       = c.IsActive,
        CreatedAt      = c.CreatedAt
    };

    public static ResourceResponse ToResponse(this AzureResourceBase r)
    {
        var (typeDetails, typeMetrics, metricsCollectedAt) = GetTypeSpecificData(r);
        return new()
        {
            Id = r.Id,
            Name = r.Name,
            ResourceGroup = r.ResourceGroup,
            SubscriptionName = r.SubscriptionName,
            ArmResourceType = r.ArmResourceType,
            ResourceTypeFriendly = r.ResourceTypeFriendly,
            Location = r.Location,
            ArmResourceId = r.ArmResourceId,
            Properties = r.Properties,
            TypeDetails = typeDetails,
            TypeMetrics = typeMetrics,
            MetricsCollectedAt = metricsCollectedAt,
            FirstSeenAt = r.FirstSeenAt,
            ExpiresAt = r.ExpiresAt,
            ExpiryTagInvalid = r.ExpiryTagInvalid
        };
    }

    public static SubscriptionResponse ToResponse(this AzureSubscription s) => new()
    {
        SubscriptionId = s.SubscriptionId,
        Name           = s.Name,
        IsEnabled      = s.IsEnabled,
        TenancyId      = s.TenancyId,
        TenancyName    = s.Tenancy.Name,
        FirstSeenAt    = s.FirstSeenAt,
        LastSeenAt     = s.LastSeenAt
    };

    public static ResourceGroupSummaryResponse ToResponse(this ResourceGroupSummary s) => new()
    {
        ResourceGroup              = s.ResourceGroup,
        SubscriptionId             = s.SubscriptionId,
        SubscriptionName           = s.SubscriptionName,
        ResourceCount              = s.ResourceCount,
        TotalEstimatedMonthlyCost  = s.TotalEstimatedMonthlyCost,
        TotalLast30DayCost         = s.TotalLast30DayCost,
        Currency                   = s.Currency
    };

    public static ResourceResponse ToResponse(this ResourceWithCost rwc)
    {
        var (typeDetails, typeMetrics, metricsCollectedAt) = GetTypeSpecificData(rwc.Resource);
        return new()
        {
            Id = rwc.Resource.Id,
            Name = rwc.Resource.Name,
            ResourceGroup = rwc.Resource.ResourceGroup,
            SubscriptionName = rwc.Resource.SubscriptionName,
            ArmResourceType = rwc.Resource.ArmResourceType,
            ResourceTypeFriendly = rwc.Resource.ResourceTypeFriendly,
            Location = rwc.Resource.Location,
            ArmResourceId = rwc.Resource.ArmResourceId,
            Tags = rwc.Tags,
            Properties = rwc.Resource.Properties,
            AvgDailyCost = rwc.AvgDailyCost,
            EstimatedMonthlyCost = rwc.EstimatedMonthlyCost,
            Last30DayCost = rwc.Last30DayCost,
            Currency = rwc.Currency,
            TypeDetails = typeDetails,
            TypeMetrics = typeMetrics,
            MetricsCollectedAt = metricsCollectedAt,
            FirstSeenAt = rwc.Resource.FirstSeenAt,
            ExpiresAt = rwc.Resource.ExpiresAt,
            ExpiryTagInvalid = rwc.Resource.ExpiryTagInvalid,
            DeletedAt = rwc.Resource.DeletedAt
        };
    }

    private static (Dictionary<string, string>? typeDetails, Dictionary<string, double>? typeMetrics, DateTime? metricsCollectedAt)
        GetTypeSpecificData(AzureResourceBase r)
    {
        switch (r)
        {
            case VirtualMachineResource vm:
            {
                var d = new Dictionary<string, string>();
                if (vm.Status          != null) d["Status"]     = vm.Status;
                if (vm.VmSize          != null) d["VM size"]    = vm.VmSize;
                if (vm.OsType          != null) d["OS type"]    = vm.OsType;
                if (vm.PublicIpAddress != null) d["Public IP"]  = vm.PublicIpAddress;
                var m = new Dictionary<string, double>();
                if (vm.CpuPercentAvg        != null) m["CPU avg %"]              = vm.CpuPercentAvg.Value;
                if (vm.CpuPercentMax        != null) m["CPU max %"]              = vm.CpuPercentMax.Value;
                if (vm.AvailableMemoryMbAvg != null) m["Avail. memory avg (MB)"] = vm.AvailableMemoryMbAvg.Value;
                if (vm.AvailableMemoryMbMin != null) m["Avail. memory min (MB)"] = vm.AvailableMemoryMbMin.Value;
                return (d.Count > 0 ? d : null, m.Count > 0 ? m : null, vm.MetricsCollectedAt);
            }
            case VirtualMachineScaleSetResource vmss:
            {
                var d = new Dictionary<string, string>();
                if (vmss.OsType  != null) d["OS type"] = vmss.OsType;
                if (vmss.SkuName != null) d["SKU"]     = vmss.SkuName;
                return (d.Count > 0 ? d : null, null, null);
            }
            case AppServiceResource app:
            {
                var d = new Dictionary<string, string>();
                if (app.AppServicePlanName != null) d["App Service Plan"] = app.AppServicePlanName;
                if (app.PricingTier        != null) d["Pricing tier"]     = app.PricingTier;
                var m = new Dictionary<string, double>();
                if (app.CpuPercentAvg            != null) m["CPU avg %"]        = app.CpuPercentAvg.Value;
                if (app.CpuPercentMax            != null) m["CPU max %"]        = app.CpuPercentMax.Value;
                if (app.MemoryWorkingSetMbAvg    != null) m["Memory avg (MB)"]  = app.MemoryWorkingSetMbAvg.Value;
                if (app.MemoryWorkingSetMbMax    != null) m["Memory max (MB)"]  = app.MemoryWorkingSetMbMax.Value;
                if (app.RequestsPerHour          != null) m["Requests/hr"]      = app.RequestsPerHour.Value;
                if (app.AverageResponseTimeMs    != null) m["Avg response (ms)"] = app.AverageResponseTimeMs.Value;
                return (d.Count > 0 ? d : null, m.Count > 0 ? m : null, app.MetricsCollectedAt);
            }
            case AppServicePlanResource plan:
            {
                var d = new Dictionary<string, string>();
                if (plan.Os          != null) d["OS"]           = plan.Os;
                if (plan.PricingTier != null) d["Pricing tier"] = plan.PricingTier;
                var m = new Dictionary<string, double>();
                if (plan.CpuPercentAvg      != null) m["CPU avg %"]           = plan.CpuPercentAvg.Value;
                if (plan.CpuPercentMax      != null) m["CPU max %"]           = plan.CpuPercentMax.Value;
                if (plan.MemoryPercentAvg   != null) m["Memory avg %"]        = plan.MemoryPercentAvg.Value;
                if (plan.MemoryPercentMax   != null) m["Memory max %"]        = plan.MemoryPercentMax.Value;
                if (plan.DataInMbTotal      != null) m["Data in (MB)"]        = plan.DataInMbTotal.Value;
                if (plan.DataOutMbTotal     != null) m["Data out (MB)"]       = plan.DataOutMbTotal.Value;
                if (plan.HttpQueueLengthAvg != null) m["HTTP queue avg"]      = plan.HttpQueueLengthAvg.Value;
                return (d.Count > 0 ? d : null, m.Count > 0 ? m : null, plan.MetricsCollectedAt);
            }
            case SqlDatabaseResource sql:
            {
                var d = new Dictionary<string, string>();
                if (sql.ServerName        != null) d["Server"]           = sql.ServerName;
                if (sql.Edition           != null) d["Edition"]          = sql.Edition;
                if (sql.ServiceObjective  != null) d["Service objective"] = sql.ServiceObjective;
                if (sql.SkuCapacity != null)
                {
                    if (sql.PurchasingModel == "DTU")
                        d["DTU limit"] = sql.SkuCapacity.Value.ToString();
                    else
                        d["Max vCores"] = sql.SkuCapacity.Value.ToString();
                }
                if (sql.MinVCores != null) d["Min vCores"] = sql.MinVCores.Value.ToString("0.##");
                if (sql.AutoPauseDelayMinutes != null)
                    d["Auto-pause"] = sql.AutoPauseDelayMinutes.Value == -1
                        ? "Disabled"
                        : $"After {sql.AutoPauseDelayMinutes.Value} min idle";
                if (sql.MaxSizeGb         != null) d["Max size"]         = $"{sql.MaxSizeGb} GB";
                var m = new Dictionary<string, double>();
                if (sql.CpuPercentAvg        != null) m["CPU avg %"]       = sql.CpuPercentAvg.Value;
                if (sql.CpuPercentMax        != null) m["CPU max %"]       = sql.CpuPercentMax.Value;
                if (sql.DtuPercentAvg        != null) m["DTU avg %"]       = sql.DtuPercentAvg.Value;
                if (sql.StoragePercent       != null) m["Storage %"]       = sql.StoragePercent.Value;
                if (sql.ConnectionsSuccessful != null) m["Connections/hr"] = sql.ConnectionsSuccessful.Value;
                if (sql.Deadlocks            != null) m["Deadlocks/hr"]    = sql.Deadlocks.Value;
                return (d.Count > 0 ? d : null, m.Count > 0 ? m : null, sql.MetricsCollectedAt);
            }
            case ManagedDiskResource disk:
            {
                var d = new Dictionary<string, string>();
                if (disk.StorageType != null) d["Storage type"] = disk.StorageType;
                if (disk.SizeGb      != null) d["Size"]         = $"{disk.SizeGb} GB";
                var m = new Dictionary<string, double>();
                if (disk.ReadOpsPerSecAvg    != null) m["Read IOPS avg"]    = Math.Round(disk.ReadOpsPerSecAvg.Value, 1);
                if (disk.WriteOpsPerSecAvg   != null) m["Write IOPS avg"]   = Math.Round(disk.WriteOpsPerSecAvg.Value, 1);
                if (disk.ReadBytesPerSecAvg  != null) m["Read avg (MB/s)"]  = Math.Round(disk.ReadBytesPerSecAvg.Value / (1024.0 * 1024), 2);
                if (disk.WriteBytesPerSecAvg != null) m["Write avg (MB/s)"] = Math.Round(disk.WriteBytesPerSecAvg.Value / (1024.0 * 1024), 2);
                return (d.Count > 0 ? d : null, m.Count > 0 ? m : null, disk.MetricsCollectedAt);
            }
            case StorageAccountResource storage:
            {
                var d = new Dictionary<string, string>();
                if (storage.Kind       != null) d["Kind"]        = storage.Kind;
                if (storage.SkuName    != null) d["SKU"]         = storage.SkuName;
                if (storage.AccessTier != null) d["Access tier"] = storage.AccessTier;
                var m = new Dictionary<string, double>();
                if (storage.UsedCapacityBytesAvg != null) m["Used capacity (GB)"] = Math.Round(storage.UsedCapacityBytesAvg.Value / (1024.0 * 1024 * 1024), 2);
                if (storage.TransactionsTotal    != null) m["Transactions/hr"]    = Math.Round(storage.TransactionsTotal.Value, 0);
                return (d.Count > 0 ? d : null, m.Count > 0 ? m : null, storage.MetricsCollectedAt);
            }
            case RedisCacheResource redis:
            {
                var d = new Dictionary<string, string>();
                if (redis.Sku  != null) d["SKU"]  = redis.Sku;
                if (redis.Size != null) d["Size"] = redis.Size;
                return (d.Count > 0 ? d : null, null, null);
            }
            case FunctionAppResource func:
            {
                var d = new Dictionary<string, string>();
                if (func.AppServicePlanName != null) d["App Service Plan"] = func.AppServicePlanName;
                if (func.PricingTier        != null) d["Pricing tier"]     = func.PricingTier;
                if (func.Kind               != null) d["Kind"]             = func.Kind;
                var m = new Dictionary<string, double>();
                if (func.CpuPercentAvg               != null) m["CPU avg %"]             = func.CpuPercentAvg.Value;
                if (func.CpuPercentMax               != null) m["CPU max %"]             = func.CpuPercentMax.Value;
                if (func.MemoryWorkingSetMbAvg        != null) m["Memory avg (MB)"]       = func.MemoryWorkingSetMbAvg.Value;
                if (func.MemoryWorkingSetMbMax        != null) m["Memory max (MB)"]       = func.MemoryWorkingSetMbMax.Value;
                if (func.FunctionExecutionCountTotal  != null) m["Executions"]            = func.FunctionExecutionCountTotal.Value;
                if (func.FunctionExecutionUnitsTotal  != null) m["Execution units (MB·ms)"] = Math.Round(func.FunctionExecutionUnitsTotal.Value, 0);
                return (d.Count > 0 ? d : null, m.Count > 0 ? m : null, func.MetricsCollectedAt);
            }
            case LogicAppResource logic:
            {
                var d = new Dictionary<string, string>();
                if (logic.Plan  != null) d["Plan"]  = logic.Plan;
                if (logic.State != null) d["State"] = logic.State;
                var m = new Dictionary<string, double>();
                if (logic.RunsStartedTotal   != null) m["Runs started"]      = logic.RunsStartedTotal.Value;
                if (logic.RunsSucceededTotal != null) m["Runs succeeded"]    = logic.RunsSucceededTotal.Value;
                if (logic.RunsFailedTotal    != null) m["Runs failed"]       = logic.RunsFailedTotal.Value;
                if (logic.RunsThrottledTotal != null) m["Runs throttled"]    = logic.RunsThrottledTotal.Value;
                if (logic.ActionLatencyAvgMs != null) m["Action latency (ms)"] = logic.ActionLatencyAvgMs.Value;
                if (logic.TriggerLatencyAvgMs != null) m["Trigger latency (ms)"] = logic.TriggerLatencyAvgMs.Value;
                return (d.Count > 0 ? d : null, m.Count > 0 ? m : null, logic.MetricsCollectedAt);
            }
            case FrontDoorResource fd:
            {
                var d = new Dictionary<string, string>();
                if (fd.PricingTier != null) d["Pricing tier"] = fd.PricingTier;
                return (d.Count > 0 ? d : null, null, null);
            }
            case BackupVaultResource bv:
            {
                var d = new Dictionary<string, string>();
                if (bv.StorageRedundancy != null) d["Storage redundancy"] = bv.StorageRedundancy;
                return (d.Count > 0 ? d : null, null, null);
            }
            case DiskSnapshotResource snap:
            {
                var d = new Dictionary<string, string>();
                if (snap.SizeGb          != null) d["Size"]         = $"{snap.SizeGb} GB";
                if (snap.StorageType     != null) d["Storage type"] = snap.StorageType;
                if (snap.CreatedAt       != null) d["Created"]      = snap.CreatedAt.Value.ToString("yyyy-MM-dd HH:mm") + " UTC";
                if (snap.IsIncremental   != null) d["Type"]         = snap.IsIncremental.Value ? "Incremental" : "Full";
                if (snap.SourceDiskArmId != null) d["Source disk"]  = snap.SourceDiskArmId;
                return (d.Count > 0 ? d : null, null, null);
            }
            case LogAnalyticsWorkspaceResource law:
            {
                var d = new Dictionary<string, string>();
                if (law.SkuName       != null) d["Pricing tier"]   = law.SkuName;
                if (law.RetentionDays != null) d["Data retention"] = $"{law.RetentionDays} days";
                return (d.Count > 0 ? d : null, null, null);
            }
            case RecoveryServicesVaultResource rsv:
            {
                var d = new Dictionary<string, string>();
                if (rsv.SkuName != null) d["SKU"] = rsv.SkuName;
                return (d.Count > 0 ? d : null, null, null);
            }
            default:
                return (null, null, null);
        }
    }
}
