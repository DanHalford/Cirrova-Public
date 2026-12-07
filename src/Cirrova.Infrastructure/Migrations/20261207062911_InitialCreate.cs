using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Cirrova.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:PostgresExtension:citext", ",,");

            migrationBuilder.CreateTable(
                name: "AksClusters",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiryTagInvalid = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    KubernetesVersion = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    ProvisioningState = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    NodePoolCount = table.Column<int>(type: "integer", nullable: true),
                    SystemNodePoolVmSize = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    NetworkPlugin = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    CpuPercentAvg = table.Column<double>(type: "double precision", nullable: true),
                    CpuPercentP95 = table.Column<double>(type: "double precision", nullable: true),
                    CpuPercentMax = table.Column<double>(type: "double precision", nullable: true),
                    MemoryRssPercentAvg = table.Column<double>(type: "double precision", nullable: true),
                    MemoryRssPercentP95 = table.Column<double>(type: "double precision", nullable: true),
                    MemoryRssPercentMax = table.Column<double>(type: "double precision", nullable: true),
                    NodeCountAvg = table.Column<double>(type: "double precision", nullable: true),
                    NodeCountMax = table.Column<double>(type: "double precision", nullable: true),
                    MetricsCollectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AksClusters", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "AlertChannels",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganisationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    ConfigJson = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AlertChannels", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AlertRuleDeliveries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AlertRuleId = table.Column<Guid>(type: "uuid", nullable: false),
                    AlertChannelId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    EntityId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    EntityStateKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    AttemptedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ErrorMessage = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AlertRuleDeliveries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AlertRules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganisationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    EventType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    ScopeJson = table.Column<string>(type: "text", nullable: true),
                    ChannelIdsJson = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AlertRules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ApplicationLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Timestamp = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Level = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    MessageTemplate = table.Column<string>(type: "text", nullable: false),
                    RenderedMessage = table.Column<string>(type: "text", nullable: false),
                    Exception = table.Column<string>(type: "text", nullable: true),
                    OrganisationId = table.Column<Guid>(type: "uuid", nullable: true),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    EventType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    IpAddress = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    UserAgent = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Properties = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApplicationLogs", x => new { x.Id, x.Timestamp });
                });

            migrationBuilder.CreateTable(
                name: "AppServicePlans",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiryTagInvalid = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    Os = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    PricingTier = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    NumberOfApps = table.Column<int>(type: "integer", nullable: true),
                    CpuPercentAvg = table.Column<double>(type: "double precision", nullable: true),
                    CpuPercentP95 = table.Column<double>(type: "double precision", nullable: true),
                    CpuPercentMax = table.Column<double>(type: "double precision", nullable: true),
                    MemoryPercentAvg = table.Column<double>(type: "double precision", nullable: true),
                    MemoryPercentP95 = table.Column<double>(type: "double precision", nullable: true),
                    MemoryPercentMax = table.Column<double>(type: "double precision", nullable: true),
                    DataInMbTotal = table.Column<double>(type: "double precision", nullable: true),
                    DataOutMbTotal = table.Column<double>(type: "double precision", nullable: true),
                    HttpQueueLengthAvg = table.Column<double>(type: "double precision", nullable: true),
                    HttpQueueLengthP95 = table.Column<double>(type: "double precision", nullable: true),
                    HttpQueueLengthMax = table.Column<double>(type: "double precision", nullable: true),
                    MetricsCollectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppServicePlans", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "AppServices",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiryTagInvalid = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    AppServicePlanName = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: true),
                    PricingTier = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    CpuPercentAvg = table.Column<double>(type: "double precision", nullable: true),
                    CpuPercentP95 = table.Column<double>(type: "double precision", nullable: true),
                    CpuPercentMax = table.Column<double>(type: "double precision", nullable: true),
                    MemoryWorkingSetMbAvg = table.Column<double>(type: "double precision", nullable: true),
                    MemoryWorkingSetMbP95 = table.Column<double>(type: "double precision", nullable: true),
                    MemoryWorkingSetMbMax = table.Column<double>(type: "double precision", nullable: true),
                    RequestsPerHour = table.Column<long>(type: "bigint", nullable: true),
                    AverageResponseTimeMs = table.Column<double>(type: "double precision", nullable: true),
                    MetricsCollectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppServices", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "AzureLocations",
                columns: table => new
                {
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    RegionalDisplayName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    LastRefreshedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AzureLocations", x => x.Name);
                });

            migrationBuilder.CreateTable(
                name: "BackupVaults",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiryTagInvalid = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    StorageRedundancy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BackupVaults", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "Budgets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenancyId = table.Column<Guid>(type: "uuid", nullable: true),
                    TenancyName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    OrganisationId = table.Column<Guid>(type: "uuid", nullable: true),
                    SubscriptionTargetsJson = table.Column<string>(type: "text", nullable: true),
                    ResourceGroupTargetsJson = table.Column<string>(type: "text", nullable: true),
                    TagKey = table.Column<string>(type: "citext", maxLength: 256, nullable: true),
                    TagValue = table.Column<string>(type: "citext", maxLength: 256, nullable: true),
                    Scope = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Period = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                    Currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Name = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    AlertThresholdsJson = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    AlertRecipientUserIdsJson = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    LastAlertedThreshold = table.Column<int>(type: "integer", nullable: true),
                    LastAlertedPeriodStart = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Budgets", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CognitiveServicesAccounts",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiryTagInvalid = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    Kind = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    SkuName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Endpoint = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    PublicNetworkAccess = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    CustomSubDomainName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    TotalCallsTotal = table.Column<double>(type: "double precision", nullable: true),
                    SuccessfulCallsTotal = table.Column<double>(type: "double precision", nullable: true),
                    TotalErrorsTotal = table.Column<double>(type: "double precision", nullable: true),
                    BlockedCallsTotal = table.Column<double>(type: "double precision", nullable: true),
                    TotalTokenCallsTotal = table.Column<double>(type: "double precision", nullable: true),
                    LatencyAvg = table.Column<double>(type: "double precision", nullable: true),
                    LatencyP95 = table.Column<double>(type: "double precision", nullable: true),
                    MetricsCollectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CognitiveServicesAccounts", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "CosmosDbAccounts",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiryTagInvalid = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    ApiKind = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    ConsistencyLevel = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    IsServerless = table.Column<bool>(type: "boolean", nullable: false),
                    GeoReplicationRegionCount = table.Column<int>(type: "integer", nullable: true),
                    TotalRequestUnitsTotal = table.Column<double>(type: "double precision", nullable: true),
                    NormalizedRuConsumptionAvg = table.Column<double>(type: "double precision", nullable: true),
                    NormalizedRuConsumptionMax = table.Column<double>(type: "double precision", nullable: true),
                    DataUsageGbAvg = table.Column<double>(type: "double precision", nullable: true),
                    MetricsCollectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CosmosDbAccounts", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "CostAnomalies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ResourceArmId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    ResourceName = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    ResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    Severity = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    BaselineDailyAverage = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                    AnomalyDailyAverage = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                    Currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Detail = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    AnomalyStartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DetectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AcknowledgedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ResolvedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CostAnomalies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DataProtectionKeys",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FriendlyName = table.Column<string>(type: "text", nullable: true),
                    Xml = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DataProtectionKeys", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DiskSnapshots",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiryTagInvalid = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    SizeGb = table.Column<int>(type: "integer", nullable: true),
                    StorageType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    SourceDiskArmId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    IsIncremental = table.Column<bool>(type: "boolean", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DiskSnapshots", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "FrontDoors",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiryTagInvalid = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    PricingTier = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FrontDoors", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "FunctionApps",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiryTagInvalid = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    AppServicePlanName = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: true),
                    PricingTier = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Kind = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CpuPercentAvg = table.Column<double>(type: "double precision", nullable: true),
                    CpuPercentP95 = table.Column<double>(type: "double precision", nullable: true),
                    CpuPercentMax = table.Column<double>(type: "double precision", nullable: true),
                    MemoryWorkingSetMbAvg = table.Column<double>(type: "double precision", nullable: true),
                    MemoryWorkingSetMbP95 = table.Column<double>(type: "double precision", nullable: true),
                    MemoryWorkingSetMbMax = table.Column<double>(type: "double precision", nullable: true),
                    FunctionExecutionCountTotal = table.Column<long>(type: "bigint", nullable: true),
                    FunctionExecutionUnitsTotal = table.Column<double>(type: "double precision", nullable: true),
                    MetricsCollectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FunctionApps", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "KustoClusters",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiryTagInvalid = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    Sku = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Tier = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    State = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    CpuPercentAvg = table.Column<double>(type: "double precision", nullable: true),
                    CpuPercentP95 = table.Column<double>(type: "double precision", nullable: true),
                    CpuPercentMax = table.Column<double>(type: "double precision", nullable: true),
                    IngestionLatencySecAvg = table.Column<double>(type: "double precision", nullable: true),
                    IngestionLatencySecP95 = table.Column<double>(type: "double precision", nullable: true),
                    IngestionLatencySecMax = table.Column<double>(type: "double precision", nullable: true),
                    IngestionUtilizationAvg = table.Column<double>(type: "double precision", nullable: true),
                    IngestionUtilizationMax = table.Column<double>(type: "double precision", nullable: true),
                    CacheUtilizationAvg = table.Column<double>(type: "double precision", nullable: true),
                    CacheUtilizationMax = table.Column<double>(type: "double precision", nullable: true),
                    QueryDurationMsAvg = table.Column<double>(type: "double precision", nullable: true),
                    QueryDurationMsP95 = table.Column<double>(type: "double precision", nullable: true),
                    QueryDurationMsMax = table.Column<double>(type: "double precision", nullable: true),
                    ThrottledQueriesTotal = table.Column<double>(type: "double precision", nullable: true),
                    MaterializedViewAgeMinsAvg = table.Column<double>(type: "double precision", nullable: true),
                    MaterializedViewAgeMinsMax = table.Column<double>(type: "double precision", nullable: true),
                    MetricsCollectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KustoClusters", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "LogAnalyticsWorkspaces",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiryTagInvalid = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    SkuName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    RetentionDays = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LogAnalyticsWorkspaces", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "LogicApps",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiryTagInvalid = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    Plan = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    State = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    RunsStartedTotal = table.Column<long>(type: "bigint", nullable: true),
                    RunsSucceededTotal = table.Column<long>(type: "bigint", nullable: true),
                    RunsFailedTotal = table.Column<long>(type: "bigint", nullable: true),
                    RunsThrottledTotal = table.Column<long>(type: "bigint", nullable: true),
                    ActionLatencyAvgMs = table.Column<double>(type: "double precision", nullable: true),
                    TriggerLatencyAvgMs = table.Column<double>(type: "double precision", nullable: true),
                    MetricsCollectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LogicApps", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "ManagedDisks",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiryTagInvalid = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    StorageType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    SizeGb = table.Column<int>(type: "integer", nullable: true),
                    DiskState = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    ReadOpsPerSecAvg = table.Column<double>(type: "double precision", nullable: true),
                    ReadOpsPerSecP95 = table.Column<double>(type: "double precision", nullable: true),
                    WriteOpsPerSecAvg = table.Column<double>(type: "double precision", nullable: true),
                    WriteOpsPerSecP95 = table.Column<double>(type: "double precision", nullable: true),
                    ReadBytesPerSecAvg = table.Column<double>(type: "double precision", nullable: true),
                    ReadBytesPerSecP95 = table.Column<double>(type: "double precision", nullable: true),
                    WriteBytesPerSecAvg = table.Column<double>(type: "double precision", nullable: true),
                    WriteBytesPerSecP95 = table.Column<double>(type: "double precision", nullable: true),
                    MetricsCollectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ManagedDisks", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "Organisations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Slug = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DefaultCurrency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false, defaultValue: "USD"),
                    EnforceMfa = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    LogoData = table.Column<byte[]>(type: "bytea", nullable: true),
                    LogoMediaType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ScheduleOffsetMinutes = table.Column<int>(type: "integer", nullable: false),
                    ScheduleIntervalHours = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Organisations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PlatformSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    EmailSenderAddress = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    EmailSenderDisplayName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PrivateEndpoints",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiryTagInvalid = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    PrivateIpAddress = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PrivateEndpoints", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "PublicIpAddresses",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiryTagInvalid = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    IpAddress = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    IsAttached = table.Column<bool>(type: "boolean", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PublicIpAddresses", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "Recommendations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ResourceArmId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    ResourceName = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    ResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(260)", maxLength: 260, nullable: false),
                    Category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Severity = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    EstimatedMonthlySaving = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    Currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    Detail = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    DetectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DismissedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ActionTaken = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    SnoozedUntil = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Recommendations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RecoveryServicesVaults",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiryTagInvalid = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    SkuName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecoveryServicesVaults", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "RedisCaches",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiryTagInvalid = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    Sku = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Size = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    CpuPercentAvg = table.Column<double>(type: "double precision", nullable: true),
                    CpuPercentP95 = table.Column<double>(type: "double precision", nullable: true),
                    CpuPercentMax = table.Column<double>(type: "double precision", nullable: true),
                    UsedMemoryPercentAvg = table.Column<double>(type: "double precision", nullable: true),
                    UsedMemoryPercentP95 = table.Column<double>(type: "double precision", nullable: true),
                    UsedMemoryPercentMax = table.Column<double>(type: "double precision", nullable: true),
                    OperationsPerSecAvg = table.Column<double>(type: "double precision", nullable: true),
                    OperationsPerSecP95 = table.Column<double>(type: "double precision", nullable: true),
                    MetricsCollectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RedisCaches", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "ResourceDailyCosts",
                columns: table => new
                {
                    ResourceArmId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    Cost = table.Column<decimal>(type: "numeric(18,6)", nullable: false),
                    Currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    LastUpdatedByRunId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResourceDailyCosts", x => new { x.ResourceArmId, x.Date });
                });

            migrationBuilder.CreateTable(
                name: "ResourceMetricDataPoints",
                columns: table => new
                {
                    ResourceArmId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    MetricName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    PeriodStart = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PeriodEnd = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Average = table.Column<double>(type: "double precision", nullable: true),
                    Maximum = table.Column<double>(type: "double precision", nullable: true),
                    Total = table.Column<double>(type: "double precision", nullable: true),
                    Minimum = table.Column<double>(type: "double precision", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResourceMetricDataPoints", x => new { x.ResourceArmId, x.MetricName, x.PeriodStart });
                });

            migrationBuilder.CreateTable(
                name: "Resources",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiryTagInvalid = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Resources", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "ResourceTags",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ArmResourceId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Key = table.Column<string>(type: "citext", maxLength: 512, nullable: false),
                    Value = table.Column<string>(type: "citext", maxLength: 256, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResourceTags", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ResourceTypeTagSupport",
                columns: table => new
                {
                    ArmResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    SupportsTags = table.Column<bool>(type: "boolean", nullable: false),
                    Source = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResourceTypeTagSupport", x => x.ArmResourceType);
                });

            migrationBuilder.CreateTable(
                name: "SqlDatabases",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiryTagInvalid = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    ServerName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Edition = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ServiceObjective = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    MaxSizeGb = table.Column<int>(type: "integer", nullable: true),
                    PurchasingModel = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    SkuCapacity = table.Column<int>(type: "integer", nullable: true),
                    MinVCores = table.Column<double>(type: "double precision", nullable: true),
                    AutoPauseDelayMinutes = table.Column<int>(type: "integer", nullable: true),
                    LicenseType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    DtuPercentAvg = table.Column<double>(type: "double precision", nullable: true),
                    DtuPercentP95 = table.Column<double>(type: "double precision", nullable: true),
                    DtuPercentMax = table.Column<double>(type: "double precision", nullable: true),
                    CpuPercentAvg = table.Column<double>(type: "double precision", nullable: true),
                    CpuPercentP95 = table.Column<double>(type: "double precision", nullable: true),
                    CpuPercentMax = table.Column<double>(type: "double precision", nullable: true),
                    SqlInstanceCpuPercentAvg = table.Column<double>(type: "double precision", nullable: true),
                    SqlInstanceCpuPercentP95 = table.Column<double>(type: "double precision", nullable: true),
                    SqlInstanceCpuPercentMax = table.Column<double>(type: "double precision", nullable: true),
                    DataIoPercentAvg = table.Column<double>(type: "double precision", nullable: true),
                    DataIoPercentP95 = table.Column<double>(type: "double precision", nullable: true),
                    DataIoPercentMax = table.Column<double>(type: "double precision", nullable: true),
                    StoragePercent = table.Column<double>(type: "double precision", nullable: true),
                    ConnectionsSuccessful = table.Column<long>(type: "bigint", nullable: true),
                    Deadlocks = table.Column<long>(type: "bigint", nullable: true),
                    MetricsCollectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SqlDatabases", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "StorageAccounts",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiryTagInvalid = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    Kind = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    SkuName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    AccessTier = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    UsedCapacityBytesAvg = table.Column<double>(type: "double precision", nullable: true),
                    TransactionsTotal = table.Column<double>(type: "double precision", nullable: true),
                    MetricsCollectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StorageAccounts", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "TenancyEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenancyId = table.Column<Guid>(type: "uuid", nullable: false),
                    OccurredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    TagKey = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    TagValue = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenancyEvents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    PasswordHash = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ExternalIssuer = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ExternalSubject = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastLoginAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    MustChangePassword = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    IsDisabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    TotpSecretEncrypted = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    TotpEnabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    PasswordResetTokenHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    PasswordResetTokenExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    InvitationTokenHash = table.Column<string>(type: "text", nullable: true),
                    InvitationTokenExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TimeZoneId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    WeeklyDigestEnabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    WeeklyDigestLastSentAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "VirtualMachines",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiryTagInvalid = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    OsType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    VmSize = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Status = table.Column<string>(type: "text", nullable: true),
                    PublicIpAddress = table.Column<string>(type: "text", nullable: true),
                    LicenseType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    CpuPercentAvg = table.Column<double>(type: "double precision", nullable: true),
                    CpuPercentP95 = table.Column<double>(type: "double precision", nullable: true),
                    CpuPercentMax = table.Column<double>(type: "double precision", nullable: true),
                    AvailableMemoryMbAvg = table.Column<double>(type: "double precision", nullable: true),
                    AvailableMemoryMbP95 = table.Column<double>(type: "double precision", nullable: true),
                    AvailableMemoryMbMin = table.Column<double>(type: "double precision", nullable: true),
                    DiskReadOpsPerSecAvg = table.Column<double>(type: "double precision", nullable: true),
                    DiskReadOpsPerSecP95 = table.Column<double>(type: "double precision", nullable: true),
                    DiskWriteOpsPerSecAvg = table.Column<double>(type: "double precision", nullable: true),
                    DiskWriteOpsPerSecP95 = table.Column<double>(type: "double precision", nullable: true),
                    DiskReadBytesPerSecAvg = table.Column<double>(type: "double precision", nullable: true),
                    DiskReadBytesPerSecP95 = table.Column<double>(type: "double precision", nullable: true),
                    DiskWriteBytesPerSecAvg = table.Column<double>(type: "double precision", nullable: true),
                    DiskWriteBytesPerSecP95 = table.Column<double>(type: "double precision", nullable: true),
                    NetworkInMbTotal = table.Column<double>(type: "double precision", nullable: true),
                    NetworkOutMbTotal = table.Column<double>(type: "double precision", nullable: true),
                    MetricsCollectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VirtualMachines", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "VirtualMachineScaleSets",
                columns: table => new
                {
                    ArmResourceId = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroup = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceGroupId = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Name = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ArmResourceType = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourceTypeFriendly = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Properties = table.Column<string>(type: "text", nullable: true),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ExpiryTagInvalid = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    OsType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    SkuName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LicenseType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    CpuPercentAvg = table.Column<double>(type: "double precision", nullable: true),
                    CpuPercentP95 = table.Column<double>(type: "double precision", nullable: true),
                    CpuPercentMax = table.Column<double>(type: "double precision", nullable: true),
                    NetworkInMbTotal = table.Column<double>(type: "double precision", nullable: true),
                    NetworkOutMbTotal = table.Column<double>(type: "double precision", nullable: true),
                    MetricsCollectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VirtualMachineScaleSets", x => x.ArmResourceId);
                });

            migrationBuilder.CreateTable(
                name: "AzureTenancies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganisationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    AzureTenantId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    CostCentreTagPrefix = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ExpiryTagName = table.Column<string>(type: "text", nullable: true),
                    AnomalyMinDailyIncrease = table.Column<decimal>(type: "numeric(18,4)", nullable: true),
                    AnomalyMinPercentageIncrease = table.Column<decimal>(type: "numeric(5,4)", nullable: true),
                    AnomalyAlertRecipientsJson = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    TeamsWebhookUrl = table.Column<string>(type: "text", nullable: true),
                    SlackWebhookUrl = table.Column<string>(type: "text", nullable: true),
                    CredentialStatus = table.Column<int>(type: "integer", nullable: false),
                    CredentialLastChecked = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CredentialLastError = table.Column<string>(type: "text", nullable: true),
                    CredentialFailureNotifiedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AzureTenancies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AzureTenancies_Organisations_OrganisationId",
                        column: x => x.OrganisationId,
                        principalTable: "Organisations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RequiredTags",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganisationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Key = table.Column<string>(type: "citext", maxLength: 512, nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RequiredTags", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RequiredTags_Organisations_OrganisationId",
                        column: x => x.OrganisationId,
                        principalTable: "Organisations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ApiKeys",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganisationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    KeyHash = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    KeyPrefix = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastUsedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsRevoked = table.Column<bool>(type: "boolean", nullable: false),
                    RevokedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApiKeys", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApiKeys_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OrganisationMemberships",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganisationId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsOwner = table.Column<bool>(type: "boolean", nullable: false),
                    JoinedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    InvitedByUserId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrganisationMemberships", x => new { x.UserId, x.OrganisationId });
                    table.ForeignKey(
                        name: "FK_OrganisationMemberships_Organisations_OrganisationId",
                        column: x => x.OrganisationId,
                        principalTable: "Organisations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrganisationMemberships_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Reports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganisationId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ReportType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    DefinitionJson = table.Column<string>(type: "text", nullable: false),
                    ScheduleJson = table.Column<string>(type: "text", nullable: true),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Reports_Organisations_OrganisationId",
                        column: x => x.OrganisationId,
                        principalTable: "Organisations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Reports_Users_CreatedByUserId",
                        column: x => x.CreatedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "UserFavourites",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganisationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    ItemKey = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserFavourites", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserFavourites_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserPasskeys",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CredentialId = table.Column<byte[]>(type: "bytea", maxLength: 1023, nullable: false),
                    PublicKey = table.Column<byte[]>(type: "bytea", nullable: false),
                    SignCount = table.Column<long>(type: "bigint", nullable: false),
                    AaGuid = table.Column<Guid>(type: "uuid", nullable: false),
                    Transports = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    IsBackupEligible = table.Column<bool>(type: "boolean", nullable: false),
                    IsBackedUp = table.Column<bool>(type: "boolean", nullable: false),
                    AttestationFormat = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastUsedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserPasskeys", x => x.Id);
                    table.ForeignKey(
                        name: "FK_UserPasskeys_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AzureSubscriptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenancyId = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastSeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AzureSubscriptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AzureSubscriptions_AzureTenancies_TenancyId",
                        column: x => x.TenancyId,
                        principalTable: "AzureTenancies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SnapshotRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganisationId = table.Column<Guid>(type: "uuid", nullable: true),
                    TenancyId = table.Column<Guid>(type: "uuid", nullable: true),
                    StartedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<string>(type: "text", nullable: false),
                    TriggerSource = table.Column<string>(type: "text", nullable: false),
                    RunType = table.Column<string>(type: "text", nullable: false, defaultValue: "Standard"),
                    ResourcesCollected = table.Column<int>(type: "integer", nullable: false),
                    CostRowsCollected = table.Column<int>(type: "integer", nullable: false),
                    UtilisationRowsCollected = table.Column<int>(type: "integer", nullable: false),
                    ErrorMessage = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SnapshotRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SnapshotRuns_AzureTenancies_TenancyId",
                        column: x => x.TenancyId,
                        principalTable: "AzureTenancies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SnapshotRuns_Organisations_OrganisationId",
                        column: x => x.OrganisationId,
                        principalTable: "Organisations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TenancyCredentials",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenancyId = table.Column<Guid>(type: "uuid", nullable: false),
                    CredentialType = table.Column<string>(type: "text", nullable: false),
                    ClientId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    EncryptedSecret = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    CertificateThumbprint = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenancyCredentials", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenancyCredentials_AzureTenancies_TenancyId",
                        column: x => x.TenancyId,
                        principalTable: "AzureTenancies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenancyMemberships",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenancyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Role = table.Column<string>(type: "text", nullable: false),
                    GrantedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    GrantedByUserId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenancyMemberships", x => new { x.UserId, x.TenancyId });
                    table.ForeignKey(
                        name: "FK_TenancyMemberships_AzureTenancies_TenancyId",
                        column: x => x.TenancyId,
                        principalTable: "AzureTenancies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TenancyMemberships_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenancyWebhooks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TenancyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Url = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    EventTypesJson = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    SigningKey = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    CustomHeadersJson = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenancyWebhooks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenancyWebhooks_AzureTenancies_TenancyId",
                        column: x => x.TenancyId,
                        principalTable: "AzureTenancies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ReportRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ReportId = table.Column<Guid>(type: "uuid", nullable: false),
                    TriggeredByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    QueuedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ErrorMessage = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    BlobPath = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    FileSizeBytes = table.Column<long>(type: "bigint", nullable: true),
                    RowCount = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReportRuns_Reports_ReportId",
                        column: x => x.ReportId,
                        principalTable: "Reports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ReportRuns_Users_TriggeredByUserId",
                        column: x => x.TriggeredByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "SnapshotRunSubscriptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SnapshotRunId = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionId = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    SubscriptionName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ResourcesCollected = table.Column<int>(type: "integer", nullable: false),
                    CostRowsCollected = table.Column<int>(type: "integer", nullable: false),
                    UtilisationRowsCollected = table.Column<int>(type: "integer", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ErrorMessage = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SnapshotRunSubscriptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SnapshotRunSubscriptions_SnapshotRuns_SnapshotRunId",
                        column: x => x.SnapshotRunId,
                        principalTable: "SnapshotRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenancyWebhookDeliveries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WebhookId = table.Column<Guid>(type: "uuid", nullable: false),
                    TenancyId = table.Column<Guid>(type: "uuid", nullable: false),
                    EventType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Payload = table.Column<string>(type: "text", nullable: false),
                    AttemptNumber = table.Column<int>(type: "integer", nullable: false),
                    AttemptedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    NextRetryAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ResponseStatusCode = table.Column<int>(type: "integer", nullable: true),
                    ResponseBody = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ErrorMessage = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenancyWebhookDeliveries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenancyWebhookDeliveries_TenancyWebhooks_WebhookId",
                        column: x => x.WebhookId,
                        principalTable: "TenancyWebhooks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AksClusters_ArmResourceType",
                table: "AksClusters",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_AksClusters_Id",
                table: "AksClusters",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AlertChannels_OrganisationId",
                table: "AlertChannels",
                column: "OrganisationId");

            migrationBuilder.CreateIndex(
                name: "IX_AlertRuleDeliveries_AlertChannelId_EntityId_EntityStateKey",
                table: "AlertRuleDeliveries",
                columns: new[] { "AlertChannelId", "EntityId", "EntityStateKey" });

            migrationBuilder.CreateIndex(
                name: "IX_AlertRuleDeliveries_AlertRuleId",
                table: "AlertRuleDeliveries",
                column: "AlertRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_AlertRules_OrganisationId",
                table: "AlertRules",
                column: "OrganisationId");

            migrationBuilder.CreateIndex(
                name: "IX_AlertRules_OrganisationId_EventType",
                table: "AlertRules",
                columns: new[] { "OrganisationId", "EventType" });

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeys_KeyHash",
                table: "ApiKeys",
                column: "KeyHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeys_OrganisationId",
                table: "ApiKeys",
                column: "OrganisationId");

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeys_UserId",
                table: "ApiKeys",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationLogs_OrganisationId_Timestamp",
                table: "ApplicationLogs",
                columns: new[] { "OrganisationId", "Timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationLogs_Timestamp",
                table: "ApplicationLogs",
                column: "Timestamp");

            migrationBuilder.CreateIndex(
                name: "IX_AppServicePlans_ArmResourceType",
                table: "AppServicePlans",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_AppServicePlans_Id",
                table: "AppServicePlans",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppServices_ArmResourceType",
                table: "AppServices",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_AppServices_Id",
                table: "AppServices",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AzureSubscriptions_SubscriptionId",
                table: "AzureSubscriptions",
                column: "SubscriptionId");

            migrationBuilder.CreateIndex(
                name: "IX_AzureSubscriptions_TenancyId",
                table: "AzureSubscriptions",
                column: "TenancyId");

            migrationBuilder.CreateIndex(
                name: "IX_AzureTenancies_AzureTenantId",
                table: "AzureTenancies",
                column: "AzureTenantId");

            migrationBuilder.CreateIndex(
                name: "IX_AzureTenancies_OrganisationId",
                table: "AzureTenancies",
                column: "OrganisationId");

            migrationBuilder.CreateIndex(
                name: "IX_BackupVaults_ArmResourceType",
                table: "BackupVaults",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_BackupVaults_Id",
                table: "BackupVaults",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Budgets_CreatedByUserId",
                table: "Budgets",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Budgets_OrganisationId",
                table: "Budgets",
                column: "OrganisationId");

            migrationBuilder.CreateIndex(
                name: "IX_Budgets_TenancyId",
                table: "Budgets",
                column: "TenancyId");

            migrationBuilder.CreateIndex(
                name: "IX_Budgets_TenancyId_Scope",
                table: "Budgets",
                columns: new[] { "TenancyId", "Scope" });

            migrationBuilder.CreateIndex(
                name: "IX_CognitiveServicesAccounts_ArmResourceType",
                table: "CognitiveServicesAccounts",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_CognitiveServicesAccounts_Id",
                table: "CognitiveServicesAccounts",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CosmosDbAccounts_ArmResourceType",
                table: "CosmosDbAccounts",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_CosmosDbAccounts_Id",
                table: "CosmosDbAccounts",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CostAnomalies_ResourceArmId_Status",
                table: "CostAnomalies",
                columns: new[] { "ResourceArmId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_CostAnomalies_Status",
                table: "CostAnomalies",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_CostAnomalies_SubscriptionId",
                table: "CostAnomalies",
                column: "SubscriptionId");

            migrationBuilder.CreateIndex(
                name: "IX_DiskSnapshots_ArmResourceType",
                table: "DiskSnapshots",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_DiskSnapshots_Id",
                table: "DiskSnapshots",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FrontDoors_ArmResourceType",
                table: "FrontDoors",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_FrontDoors_Id",
                table: "FrontDoors",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FunctionApps_ArmResourceType",
                table: "FunctionApps",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_FunctionApps_Id",
                table: "FunctionApps",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_KustoClusters_ArmResourceType",
                table: "KustoClusters",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_KustoClusters_Id",
                table: "KustoClusters",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LogAnalyticsWorkspaces_ArmResourceType",
                table: "LogAnalyticsWorkspaces",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_LogAnalyticsWorkspaces_Id",
                table: "LogAnalyticsWorkspaces",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LogicApps_ArmResourceType",
                table: "LogicApps",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_LogicApps_Id",
                table: "LogicApps",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ManagedDisks_ArmResourceType",
                table: "ManagedDisks",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_ManagedDisks_Id",
                table: "ManagedDisks",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrganisationMemberships_OrganisationId",
                table: "OrganisationMemberships",
                column: "OrganisationId");

            migrationBuilder.CreateIndex(
                name: "IX_Organisations_Slug",
                table: "Organisations",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PrivateEndpoints_ArmResourceType",
                table: "PrivateEndpoints",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_PrivateEndpoints_Id",
                table: "PrivateEndpoints",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PublicIpAddresses_ArmResourceType",
                table: "PublicIpAddresses",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_PublicIpAddresses_Id",
                table: "PublicIpAddresses",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Recommendations_Category",
                table: "Recommendations",
                column: "Category");

            migrationBuilder.CreateIndex(
                name: "IX_Recommendations_DismissedAt",
                table: "Recommendations",
                column: "DismissedAt");

            migrationBuilder.CreateIndex(
                name: "IX_Recommendations_ResourceArmId_Category",
                table: "Recommendations",
                columns: new[] { "ResourceArmId", "Category" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Recommendations_SubscriptionId",
                table: "Recommendations",
                column: "SubscriptionId");

            migrationBuilder.CreateIndex(
                name: "IX_RecoveryServicesVaults_ArmResourceType",
                table: "RecoveryServicesVaults",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_RecoveryServicesVaults_Id",
                table: "RecoveryServicesVaults",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RedisCaches_ArmResourceType",
                table: "RedisCaches",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_RedisCaches_Id",
                table: "RedisCaches",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReportRuns_ReportId_QueuedAt",
                table: "ReportRuns",
                columns: new[] { "ReportId", "QueuedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_ReportRuns_TriggeredByUserId",
                table: "ReportRuns",
                column: "TriggeredByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Reports_CreatedByUserId",
                table: "Reports",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Reports_OrganisationId",
                table: "Reports",
                column: "OrganisationId");

            migrationBuilder.CreateIndex(
                name: "IX_RequiredTags_OrganisationId_Key",
                table: "RequiredTags",
                columns: new[] { "OrganisationId", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ResourceMetricDataPoints_PeriodStart",
                table: "ResourceMetricDataPoints",
                column: "PeriodStart");

            migrationBuilder.CreateIndex(
                name: "IX_Resources_ArmResourceType",
                table: "Resources",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_Resources_Id",
                table: "Resources",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Resources_ResourceGroupId",
                table: "Resources",
                column: "ResourceGroupId");

            migrationBuilder.CreateIndex(
                name: "IX_Resources_SubscriptionId",
                table: "Resources",
                column: "SubscriptionId");

            migrationBuilder.CreateIndex(
                name: "IX_ResourceTags_ArmResourceId",
                table: "ResourceTags",
                column: "ArmResourceId");

            migrationBuilder.CreateIndex(
                name: "IX_ResourceTags_Key_Value",
                table: "ResourceTags",
                columns: new[] { "Key", "Value" });

            migrationBuilder.CreateIndex(
                name: "IX_SnapshotRuns_OrganisationId",
                table: "SnapshotRuns",
                column: "OrganisationId");

            migrationBuilder.CreateIndex(
                name: "IX_SnapshotRuns_TenancyId",
                table: "SnapshotRuns",
                column: "TenancyId");

            migrationBuilder.CreateIndex(
                name: "IX_SnapshotRuns_TenancyId_StartedAt",
                table: "SnapshotRuns",
                columns: new[] { "TenancyId", "StartedAt" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "IX_SnapshotRunSubscriptions_SnapshotRunId",
                table: "SnapshotRunSubscriptions",
                column: "SnapshotRunId");

            migrationBuilder.CreateIndex(
                name: "IX_SnapshotRunSubscriptions_SubscriptionId",
                table: "SnapshotRunSubscriptions",
                column: "SubscriptionId");

            migrationBuilder.CreateIndex(
                name: "IX_SqlDatabases_ArmResourceType",
                table: "SqlDatabases",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_SqlDatabases_Id",
                table: "SqlDatabases",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StorageAccounts_ArmResourceType",
                table: "StorageAccounts",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_StorageAccounts_Id",
                table: "StorageAccounts",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenancyCredentials_TenancyId",
                table: "TenancyCredentials",
                column: "TenancyId");

            migrationBuilder.CreateIndex(
                name: "IX_TenancyEvents_CreatedByUserId",
                table: "TenancyEvents",
                column: "CreatedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_TenancyEvents_TenancyId",
                table: "TenancyEvents",
                column: "TenancyId");

            migrationBuilder.CreateIndex(
                name: "IX_TenancyEvents_TenancyId_OccurredAt",
                table: "TenancyEvents",
                columns: new[] { "TenancyId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_TenancyMemberships_TenancyId",
                table: "TenancyMemberships",
                column: "TenancyId");

            migrationBuilder.CreateIndex(
                name: "IX_TenancyWebhookDeliveries_Status_NextRetryAt",
                table: "TenancyWebhookDeliveries",
                columns: new[] { "Status", "NextRetryAt" });

            migrationBuilder.CreateIndex(
                name: "IX_TenancyWebhookDeliveries_TenancyId",
                table: "TenancyWebhookDeliveries",
                column: "TenancyId");

            migrationBuilder.CreateIndex(
                name: "IX_TenancyWebhookDeliveries_WebhookId",
                table: "TenancyWebhookDeliveries",
                column: "WebhookId");

            migrationBuilder.CreateIndex(
                name: "IX_TenancyWebhooks_TenancyId",
                table: "TenancyWebhooks",
                column: "TenancyId");

            migrationBuilder.CreateIndex(
                name: "IX_UserFavourites_UserId",
                table: "UserFavourites",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_UserFavourites_UserId_Type_ItemKey",
                table: "UserFavourites",
                columns: new[] { "UserId", "Type", "ItemKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserPasskeys_CredentialId",
                table: "UserPasskeys",
                column: "CredentialId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserPasskeys_UserId",
                table: "UserPasskeys",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_ExternalIssuer_ExternalSubject",
                table: "Users",
                columns: new[] { "ExternalIssuer", "ExternalSubject" },
                unique: true,
                filter: "\"ExternalSubject\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_VirtualMachines_ArmResourceType",
                table: "VirtualMachines",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_VirtualMachines_Id",
                table: "VirtualMachines",
                column: "Id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VirtualMachineScaleSets_ArmResourceType",
                table: "VirtualMachineScaleSets",
                column: "ArmResourceType");

            migrationBuilder.CreateIndex(
                name: "IX_VirtualMachineScaleSets_Id",
                table: "VirtualMachineScaleSets",
                column: "Id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AksClusters");

            migrationBuilder.DropTable(
                name: "AlertChannels");

            migrationBuilder.DropTable(
                name: "AlertRuleDeliveries");

            migrationBuilder.DropTable(
                name: "AlertRules");

            migrationBuilder.DropTable(
                name: "ApiKeys");

            migrationBuilder.DropTable(
                name: "ApplicationLogs");

            migrationBuilder.DropTable(
                name: "AppServicePlans");

            migrationBuilder.DropTable(
                name: "AppServices");

            migrationBuilder.DropTable(
                name: "AzureLocations");

            migrationBuilder.DropTable(
                name: "AzureSubscriptions");

            migrationBuilder.DropTable(
                name: "BackupVaults");

            migrationBuilder.DropTable(
                name: "Budgets");

            migrationBuilder.DropTable(
                name: "CognitiveServicesAccounts");

            migrationBuilder.DropTable(
                name: "CosmosDbAccounts");

            migrationBuilder.DropTable(
                name: "CostAnomalies");

            migrationBuilder.DropTable(
                name: "DataProtectionKeys");

            migrationBuilder.DropTable(
                name: "DiskSnapshots");

            migrationBuilder.DropTable(
                name: "FrontDoors");

            migrationBuilder.DropTable(
                name: "FunctionApps");

            migrationBuilder.DropTable(
                name: "KustoClusters");

            migrationBuilder.DropTable(
                name: "LogAnalyticsWorkspaces");

            migrationBuilder.DropTable(
                name: "LogicApps");

            migrationBuilder.DropTable(
                name: "ManagedDisks");

            migrationBuilder.DropTable(
                name: "OrganisationMemberships");

            migrationBuilder.DropTable(
                name: "PlatformSettings");

            migrationBuilder.DropTable(
                name: "PrivateEndpoints");

            migrationBuilder.DropTable(
                name: "PublicIpAddresses");

            migrationBuilder.DropTable(
                name: "Recommendations");

            migrationBuilder.DropTable(
                name: "RecoveryServicesVaults");

            migrationBuilder.DropTable(
                name: "RedisCaches");

            migrationBuilder.DropTable(
                name: "ReportRuns");

            migrationBuilder.DropTable(
                name: "RequiredTags");

            migrationBuilder.DropTable(
                name: "ResourceDailyCosts");

            migrationBuilder.DropTable(
                name: "ResourceMetricDataPoints");

            migrationBuilder.DropTable(
                name: "Resources");

            migrationBuilder.DropTable(
                name: "ResourceTags");

            migrationBuilder.DropTable(
                name: "ResourceTypeTagSupport");

            migrationBuilder.DropTable(
                name: "SnapshotRunSubscriptions");

            migrationBuilder.DropTable(
                name: "SqlDatabases");

            migrationBuilder.DropTable(
                name: "StorageAccounts");

            migrationBuilder.DropTable(
                name: "TenancyCredentials");

            migrationBuilder.DropTable(
                name: "TenancyEvents");

            migrationBuilder.DropTable(
                name: "TenancyMemberships");

            migrationBuilder.DropTable(
                name: "TenancyWebhookDeliveries");

            migrationBuilder.DropTable(
                name: "UserFavourites");

            migrationBuilder.DropTable(
                name: "UserPasskeys");

            migrationBuilder.DropTable(
                name: "VirtualMachines");

            migrationBuilder.DropTable(
                name: "VirtualMachineScaleSets");

            migrationBuilder.DropTable(
                name: "Reports");

            migrationBuilder.DropTable(
                name: "SnapshotRuns");

            migrationBuilder.DropTable(
                name: "TenancyWebhooks");

            migrationBuilder.DropTable(
                name: "Users");

            migrationBuilder.DropTable(
                name: "AzureTenancies");

            migrationBuilder.DropTable(
                name: "Organisations");
        }
    }
}
