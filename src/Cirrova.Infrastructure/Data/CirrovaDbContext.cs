using Cirrova.Core.Models;
using Cirrova.Core.Models.Alerting;
using Cirrova.Core.Models.Identity;
using Cirrova.Core.Models.Resources;
using Cirrova.Core.Models.Tagging;
using Cirrova.Infrastructure.Data.Configurations;
using Microsoft.EntityFrameworkCore;

namespace Cirrova.Infrastructure.Data;

/// <summary>
/// Primary EF Core database context for the Cirrova application.
/// Uses Table-per-Concrete-Type (TPC) mapping for the resource hierarchy.
/// </summary>
public class CirrovaDbContext(DbContextOptions<CirrovaDbContext> options) : DbContext(options)
{
    // -------------------------------------------------------------------------
    // Identity
    // -------------------------------------------------------------------------

    public DbSet<User> Users => Set<User>();
    public DbSet<Organisation> Organisations => Set<Organisation>();
    public DbSet<PlatformSettings> PlatformSettings => Set<PlatformSettings>();
    public DbSet<OrganisationMembership> OrganisationMemberships => Set<OrganisationMembership>();
    public DbSet<TenancyMembership> TenancyMemberships => Set<TenancyMembership>();
    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();
    public DbSet<UserPasskey> UserPasskeys => Set<UserPasskey>();
    public DbSet<UserFavourite> UserFavourites => Set<UserFavourite>();
    public DbSet<OrganisationSsoConfig> OrganisationSsoConfigs => Set<OrganisationSsoConfig>();

    // -------------------------------------------------------------------------
    // Tenancy / credential / subscription sets
    // -------------------------------------------------------------------------

    public DbSet<AzureTenancy> AzureTenancies => Set<AzureTenancy>();
    public DbSet<TenancyCredential> TenancyCredentials => Set<TenancyCredential>();
    public DbSet<AzureSubscription> AzureSubscriptions => Set<AzureSubscription>();

    // -------------------------------------------------------------------------
    // Location display name cache
    // -------------------------------------------------------------------------

    public DbSet<AzureLocation> AzureLocations => Set<AzureLocation>();

    // -------------------------------------------------------------------------
    // Snapshot run tracking
    // -------------------------------------------------------------------------

    public DbSet<SnapshotRun> SnapshotRuns => Set<SnapshotRun>();
    public DbSet<SnapshotRunSubscription> SnapshotRunSubscriptions => Set<SnapshotRunSubscription>();

    // -------------------------------------------------------------------------
    // Cost data
    // -------------------------------------------------------------------------

    public DbSet<ResourceDailyCost> ResourceDailyCosts => Set<ResourceDailyCost>();

    // -------------------------------------------------------------------------
    // Recommendations
    // -------------------------------------------------------------------------

    public DbSet<Recommendation> Recommendations => Set<Recommendation>();

    // -------------------------------------------------------------------------
    // Cost Anomalies
    // -------------------------------------------------------------------------

    public DbSet<CostAnomaly> CostAnomalies => Set<CostAnomaly>();

    // -------------------------------------------------------------------------
    // Budgets
    // -------------------------------------------------------------------------

    public DbSet<Budget> Budgets => Set<Budget>();

    // -------------------------------------------------------------------------
    // Tenancy Events
    // -------------------------------------------------------------------------

    public DbSet<TenancyEvent> TenancyEvents => Set<TenancyEvent>();

    // -------------------------------------------------------------------------
    // Webhooks
    // -------------------------------------------------------------------------

    public DbSet<TenancyWebhook> TenancyWebhooks => Set<TenancyWebhook>();
    public DbSet<TenancyWebhookDelivery> TenancyWebhookDeliveries => Set<TenancyWebhookDelivery>();

    // -------------------------------------------------------------------------
    // Alerting
    // -------------------------------------------------------------------------

    public DbSet<AlertChannel> AlertChannels => Set<AlertChannel>();
    public DbSet<AlertRule> AlertRules => Set<AlertRule>();
    public DbSet<AlertRuleDelivery> AlertRuleDeliveries => Set<AlertRuleDelivery>();

    // -------------------------------------------------------------------------
    // Reporting
    // -------------------------------------------------------------------------

    public DbSet<Report> Reports => Set<Report>();
    public DbSet<ReportRun> ReportRuns => Set<ReportRun>();

    // -------------------------------------------------------------------------
    // Tagging
    // -------------------------------------------------------------------------

    /// <summary>Normalised copy of each resource's tags (see <see cref="ResourceTag"/>).</summary>
    public DbSet<ResourceTag> ResourceTags => Set<ResourceTag>();

    /// <summary>Per-organisation mandatory tag keys.</summary>
    public DbSet<RequiredTag> RequiredTags => Set<RequiredTag>();

    /// <summary>Reference list of which ARM resource types can carry tags.</summary>
    public DbSet<ResourceTypeTagSupport> ResourceTypeTagSupport => Set<ResourceTypeTagSupport>();

    /// <summary>
    /// Read-only view: per-run cost aggregates (avg daily cost, estimated monthly cost)
    /// computed dynamically from <see cref="ResourceDailyCosts"/>.
    /// </summary>
    public DbSet<ResourceCostSummary> ResourceCostSummaries => Set<ResourceCostSummary>();

    // -------------------------------------------------------------------------
    // Concrete resource type sets (TPC — each maps to its own table)
    // -------------------------------------------------------------------------

    public DbSet<VirtualMachineResource> VirtualMachines => Set<VirtualMachineResource>();
    public DbSet<VirtualMachineScaleSetResource> VirtualMachineScaleSets => Set<VirtualMachineScaleSetResource>();
    public DbSet<ManagedDiskResource> ManagedDisks => Set<ManagedDiskResource>();
    public DbSet<DiskSnapshotResource> DiskSnapshots => Set<DiskSnapshotResource>();
    public DbSet<StorageAccountResource> StorageAccounts => Set<StorageAccountResource>();
    public DbSet<LogAnalyticsWorkspaceResource> LogAnalyticsWorkspaces => Set<LogAnalyticsWorkspaceResource>();
    public DbSet<RecoveryServicesVaultResource> RecoveryServicesVaults => Set<RecoveryServicesVaultResource>();
    public DbSet<BackupVaultResource> BackupVaults => Set<BackupVaultResource>();
    public DbSet<AppServicePlanResource> AppServicePlans => Set<AppServicePlanResource>();
    public DbSet<AppServiceResource> AppServices => Set<AppServiceResource>();
    public DbSet<FunctionAppResource> FunctionApps => Set<FunctionAppResource>();
    public DbSet<LogicAppResource> LogicApps => Set<LogicAppResource>();
    public DbSet<FrontDoorResource> FrontDoors => Set<FrontDoorResource>();
    public DbSet<PublicIpAddressResource> PublicIpAddresses => Set<PublicIpAddressResource>();
    public DbSet<PrivateEndpointResource> PrivateEndpoints => Set<PrivateEndpointResource>();
    public DbSet<SqlDatabaseResource> SqlDatabases => Set<SqlDatabaseResource>();
    public DbSet<RedisCacheResource> RedisCaches => Set<RedisCacheResource>();
    public DbSet<CognitiveServicesResource> CognitiveServicesAccounts => Set<CognitiveServicesResource>();
    public DbSet<KustoClusterResource> KustoClusters => Set<KustoClusterResource>();
    public DbSet<CosmosDbAccountResource> CosmosDbAccounts => Set<CosmosDbAccountResource>();
    public DbSet<AksClusterResource> AksClusters => Set<AksClusterResource>();
    public DbSet<GenericAzureResource> Resources => Set<GenericAzureResource>();

    /// <summary>Queryable view over all resource types via TPC UNION ALL.</summary>
    public DbSet<AzureResourceBase> AllResources => Set<AzureResourceBase>();

    // -------------------------------------------------------------------------
    // Model configuration
    // -------------------------------------------------------------------------

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<AzureLocation>(b =>
        {
            b.HasKey(l => l.Name);
            b.ToTable("AzureLocations");
            b.Property(l => l.Name).HasMaxLength(100);
            b.Property(l => l.DisplayName).IsRequired().HasMaxLength(200);
            b.Property(l => l.RegionalDisplayName).HasMaxLength(200);
        });

        modelBuilder.ApplyConfiguration(new UserConfiguration());
        modelBuilder.ApplyConfiguration(new UserFavouriteConfiguration());
        modelBuilder.ApplyConfiguration(new OrganisationConfiguration());
        modelBuilder.ApplyConfiguration(new PlatformSettingsConfiguration());
        modelBuilder.ApplyConfiguration(new OrganisationMembershipConfiguration());
        modelBuilder.ApplyConfiguration(new TenancyMembershipConfiguration());
        modelBuilder.ApplyConfiguration(new ApiKeyConfiguration());
        modelBuilder.ApplyConfiguration(new UserPasskeyConfiguration());
        modelBuilder.ApplyConfiguration(new OrganisationSsoConfigConfiguration());
        modelBuilder.ApplyConfiguration(new AzureTenancyConfiguration());
        modelBuilder.ApplyConfiguration(new TenancyCredentialConfiguration());
        modelBuilder.ApplyConfiguration(new AzureSubscriptionConfiguration());
        modelBuilder.ApplyConfiguration(new SnapshotRunConfiguration());
        modelBuilder.ApplyConfiguration(new SnapshotRunSubscriptionConfiguration());
        modelBuilder.ApplyConfiguration(new AzureResourceBaseConfiguration());
        modelBuilder.ApplyConfiguration(new ResourceDailyCostConfiguration());
        modelBuilder.ApplyConfiguration(new ResourceCostSummaryConfiguration());
        modelBuilder.ApplyConfiguration(new RecommendationConfiguration());
        modelBuilder.ApplyConfiguration(new CostAnomalyConfiguration());
        modelBuilder.ApplyConfiguration(new BudgetConfiguration());
        modelBuilder.ApplyConfiguration(new TenancyEventConfiguration());
        modelBuilder.ApplyConfiguration(new ReportConfiguration());
        modelBuilder.ApplyConfiguration(new ReportRunConfiguration());
        modelBuilder.ApplyConfiguration(new ResourceTagConfiguration());
        modelBuilder.ApplyConfiguration(new RequiredTagConfiguration());
        modelBuilder.ApplyConfiguration(new ResourceTypeTagSupportConfiguration());
        modelBuilder.ApplyConfiguration(new TenancyWebhookConfiguration());
        modelBuilder.ApplyConfiguration(new TenancyWebhookDeliveryConfiguration());
        modelBuilder.ApplyConfiguration(new AlertChannelConfiguration());
        modelBuilder.ApplyConfiguration(new AlertRuleConfiguration());
        modelBuilder.ApplyConfiguration(new AlertRuleDeliveryConfiguration());
        modelBuilder.ApplyConfiguration(new SqlDatabaseConfiguration());
        modelBuilder.ApplyConfiguration(new RedisCacheConfiguration());
        modelBuilder.ApplyConfiguration(new CognitiveServicesConfiguration());
        modelBuilder.ApplyConfiguration(new KustoClusterConfiguration());
        modelBuilder.ApplyConfiguration(new CosmosDbAccountConfiguration());
        modelBuilder.ApplyConfiguration(new AksClusterConfiguration());

        // Concrete type table names and extra column constraints (TPC)
        modelBuilder.Entity<VirtualMachineResource>(b =>
        {
            b.ToTable("VirtualMachines");
            b.Property(v => v.OsType).HasMaxLength(50);
            b.Property(v => v.VmSize).HasMaxLength(100);
            b.Property(v => v.LicenseType).HasMaxLength(50);
            b.Property(v => v.CpuPercentAvg).HasColumnType("float");
            b.Property(v => v.CpuPercentP95).HasColumnType("float");
            b.Property(v => v.CpuPercentMax).HasColumnType("float");
            b.Property(v => v.AvailableMemoryMbAvg).HasColumnType("float");
            b.Property(v => v.AvailableMemoryMbP95).HasColumnType("float");
            b.Property(v => v.AvailableMemoryMbMin).HasColumnType("float");
            b.Property(v => v.DiskReadOpsPerSecAvg).HasColumnType("float");
            b.Property(v => v.DiskReadOpsPerSecP95).HasColumnType("float");
            b.Property(v => v.DiskWriteOpsPerSecAvg).HasColumnType("float");
            b.Property(v => v.DiskWriteOpsPerSecP95).HasColumnType("float");
            b.Property(v => v.DiskReadBytesPerSecAvg).HasColumnType("float");
            b.Property(v => v.DiskReadBytesPerSecP95).HasColumnType("float");
            b.Property(v => v.DiskWriteBytesPerSecAvg).HasColumnType("float");
            b.Property(v => v.DiskWriteBytesPerSecP95).HasColumnType("float");
            b.Property(v => v.NetworkInMbTotal).HasColumnType("float");
            b.Property(v => v.NetworkOutMbTotal).HasColumnType("float");
            b.Property(v => v.MetricsCollectedAt).HasColumnType("datetime2");
            // MetricDataPoints is transient — populated during enrichment, then extracted
            // and written to ResourceMetricDataPoints. Not persisted on the VM entity.
            b.Ignore(v => v.MetricDataPoints);
        });

        modelBuilder.Entity<VirtualMachineScaleSetResource>(b =>
        {
            b.ToTable("VirtualMachineScaleSets");
            b.Property(v => v.OsType).HasMaxLength(50);
            b.Property(v => v.SkuName).HasMaxLength(100);
            b.Property(v => v.LicenseType).HasMaxLength(50);
            b.Property(v => v.CpuPercentAvg).HasColumnType("float");
            b.Property(v => v.CpuPercentP95).HasColumnType("float");
            b.Property(v => v.CpuPercentMax).HasColumnType("float");
            b.Property(v => v.NetworkInMbTotal).HasColumnType("float");
            b.Property(v => v.NetworkOutMbTotal).HasColumnType("float");
            b.Property(v => v.MetricsCollectedAt).HasColumnType("datetime2");
            // MetricDataPoints is transient — populated during enrichment, then extracted
            // by the collection pipeline. It is never persisted on this entity.
            b.Ignore(v => v.MetricDataPoints);
        });

        modelBuilder.Entity<ManagedDiskResource>(b =>
        {
            b.ToTable("ManagedDisks");
            b.Property(d => d.StorageType).HasMaxLength(100);
            b.Property(d => d.DiskState).HasMaxLength(50);
            b.Property(d => d.ReadOpsPerSecAvg).HasColumnType("float");
            b.Property(d => d.ReadOpsPerSecP95).HasColumnType("float");
            b.Property(d => d.WriteOpsPerSecAvg).HasColumnType("float");
            b.Property(d => d.WriteOpsPerSecP95).HasColumnType("float");
            b.Property(d => d.ReadBytesPerSecAvg).HasColumnType("float");
            b.Property(d => d.ReadBytesPerSecP95).HasColumnType("float");
            b.Property(d => d.WriteBytesPerSecAvg).HasColumnType("float");
            b.Property(d => d.WriteBytesPerSecP95).HasColumnType("float");
            b.Property(d => d.MetricsCollectedAt).HasColumnType("datetime2");
            b.Ignore(d => d.MetricDataPoints);
        });

        modelBuilder.Entity<DiskSnapshotResource>(b =>
        {
            b.ToTable("DiskSnapshots");
            b.Property(s => s.StorageType).HasMaxLength(100);
            b.Property(s => s.CreatedAt).HasColumnType("datetime2");
            b.Property(s => s.SourceDiskArmId).HasMaxLength(500);
        });

        modelBuilder.Entity<StorageAccountResource>(b =>
        {
            b.ToTable("StorageAccounts");
            b.Property(s => s.Kind).HasMaxLength(100);
            b.Property(s => s.SkuName).HasMaxLength(100);
            b.Property(s => s.AccessTier).HasMaxLength(50);
            b.Property(s => s.UsedCapacityBytesAvg).HasColumnType("float");
            b.Property(s => s.TransactionsTotal).HasColumnType("float");
            b.Property(s => s.MetricsCollectedAt).HasColumnType("datetime2");
            b.Ignore(s => s.MetricDataPoints);
        });

        modelBuilder.Entity<LogAnalyticsWorkspaceResource>(b =>
        {
            b.ToTable("LogAnalyticsWorkspaces");
            b.Property(w => w.SkuName).HasMaxLength(100);
        });

        modelBuilder.Entity<RecoveryServicesVaultResource>(b =>
        {
            b.ToTable("RecoveryServicesVaults");
            b.Property(v => v.SkuName).HasMaxLength(100);
        });

        modelBuilder.Entity<BackupVaultResource>(b =>
        {
            b.ToTable("BackupVaults");
            b.Property(v => v.StorageRedundancy).HasMaxLength(100);
        });

        modelBuilder.Entity<AppServicePlanResource>(b =>
        {
            b.ToTable("AppServicePlans");
            b.Property(a => a.Os).HasMaxLength(20);
            b.Property(a => a.PricingTier).HasMaxLength(200);
            b.Property(a => a.NumberOfApps);
            b.Property(a => a.CpuPercentAvg).HasColumnType("float");
            b.Property(a => a.CpuPercentP95).HasColumnType("float");
            b.Property(a => a.CpuPercentMax).HasColumnType("float");
            b.Property(a => a.MemoryPercentAvg).HasColumnType("float");
            b.Property(a => a.MemoryPercentP95).HasColumnType("float");
            b.Property(a => a.MemoryPercentMax).HasColumnType("float");
            b.Property(a => a.DataInMbTotal).HasColumnType("float");
            b.Property(a => a.DataOutMbTotal).HasColumnType("float");
            b.Property(a => a.HttpQueueLengthAvg).HasColumnType("float");
            b.Property(a => a.HttpQueueLengthP95).HasColumnType("float");
            b.Property(a => a.HttpQueueLengthMax).HasColumnType("float");
            b.Property(a => a.MetricsCollectedAt).HasColumnType("datetime2");
            // MetricDataPoints is transient — populated during enrichment, then extracted
            // by the collection pipeline. It is never persisted on this entity.
            b.Ignore(a => a.MetricDataPoints);
        });

        modelBuilder.Entity<AppServiceResource>(b =>
        {
            b.ToTable("AppServices");
            b.Property(a => a.AppServicePlanName).HasMaxLength(260);
            b.Property(a => a.PricingTier).HasMaxLength(200);
            b.Property(a => a.CpuPercentAvg).HasColumnType("float");
            b.Property(a => a.CpuPercentP95).HasColumnType("float");
            b.Property(a => a.CpuPercentMax).HasColumnType("float");
            b.Property(a => a.MemoryWorkingSetMbAvg).HasColumnType("float");
            b.Property(a => a.MemoryWorkingSetMbP95).HasColumnType("float");
            b.Property(a => a.MemoryWorkingSetMbMax).HasColumnType("float");
            b.Property(a => a.AverageResponseTimeMs).HasColumnType("float");
            b.Property(a => a.MetricsCollectedAt).HasColumnType("datetime2");
            // MetricDataPoints is transient — populated during enrichment, then extracted
            // by the collection pipeline. It is never persisted on this entity.
            b.Ignore(a => a.MetricDataPoints);
        });

        modelBuilder.Entity<FunctionAppResource>(b =>
        {
            b.ToTable("FunctionApps");
            b.Property(f => f.AppServicePlanName).HasMaxLength(260);
            b.Property(f => f.PricingTier).HasMaxLength(200);
            b.Property(f => f.Kind).HasMaxLength(100);
            b.Property(f => f.CpuPercentAvg).HasColumnType("float");
            b.Property(f => f.CpuPercentP95).HasColumnType("float");
            b.Property(f => f.CpuPercentMax).HasColumnType("float");
            b.Property(f => f.MemoryWorkingSetMbAvg).HasColumnType("float");
            b.Property(f => f.MemoryWorkingSetMbP95).HasColumnType("float");
            b.Property(f => f.MemoryWorkingSetMbMax).HasColumnType("float");
            b.Property(f => f.FunctionExecutionUnitsTotal).HasColumnType("float");
            b.Property(f => f.MetricsCollectedAt).HasColumnType("datetime2");
            b.Ignore(f => f.MetricDataPoints);
        });

        modelBuilder.Entity<LogicAppResource>(b =>
        {
            b.ToTable("LogicApps");
            b.Property(l => l.Plan).HasMaxLength(100);
            b.Property(l => l.State).HasMaxLength(50);
            b.Property(l => l.ActionLatencyAvgMs).HasColumnType("float");
            b.Property(l => l.TriggerLatencyAvgMs).HasColumnType("float");
            b.Property(l => l.MetricsCollectedAt).HasColumnType("datetime2");
            b.Ignore(l => l.MetricDataPoints);
        });

        modelBuilder.Entity<FrontDoorResource>(b =>
        {
            b.ToTable("FrontDoors");
            b.Property(f => f.PricingTier).HasMaxLength(200);
        });

        modelBuilder.Entity<PublicIpAddressResource>(b =>
        {
            b.ToTable("PublicIpAddresses");
            b.Property(p => p.IpAddress).HasMaxLength(45);
            // IsAttached is a plain bool — no extra column config needed
        });

        modelBuilder.Entity<PrivateEndpointResource>(b =>
        {
            b.ToTable("PrivateEndpoints");
            b.Property(p => p.PrivateIpAddress).HasMaxLength(45);
        });

        modelBuilder.Entity<GenericAzureResource>(b =>
        {
            b.ToTable("Resources");
        });

        modelBuilder.Entity<KustoClusterResource>(b =>
        {
            b.ToTable("KustoClusters");
            b.Ignore(k => k.MetricDataPoints);
        });

        // Add indexes to support common query patterns
        modelBuilder.Entity<SnapshotRunSubscription>(b =>
        {
            b.HasIndex(s => s.SubscriptionId);
        });

        modelBuilder.Entity<SnapshotRun>(b =>
        {
            b.HasIndex(s => s.TenancyId);
        });

        modelBuilder.Entity<GenericAzureResource>(b =>
        {
            b.HasIndex(r => new { r.SubscriptionId });
            b.HasIndex(r => new { r.ResourceGroupId });
            b.HasIndex(r => new { r.ArmResourceType });
        });
    }
}
