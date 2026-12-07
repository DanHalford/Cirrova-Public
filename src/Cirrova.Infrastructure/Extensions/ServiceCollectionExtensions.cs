using Azure.Core;
using Azure.Identity;
using Cirrova.Core.Interfaces;
using Cirrova.Infrastructure.Adx;
using Cirrova.Infrastructure.Auth;
using Cirrova.Infrastructure.Licensing;
using Cirrova.Infrastructure.Collection;
using Cirrova.Infrastructure.Data;
using Cirrova.Infrastructure.Email;
using Cirrova.Infrastructure.Notifications;
using Cirrova.Infrastructure.Enrichers;
using Cirrova.Infrastructure.Alerting;
using Cirrova.Infrastructure.Anomalies;
using Cirrova.Infrastructure.Beacon;
using Cirrova.Infrastructure.Logging;
using Cirrova.Infrastructure.Pricing;
using Cirrova.Infrastructure.Recommendations;
using Cirrova.Infrastructure.Reporting;
using Cirrova.Infrastructure.Repositories;
using Kusto.Data;
using Kusto.Data.Common;
using Kusto.Data.Net.Client;
using Kusto.Ingest;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Cirrova.Infrastructure.Extensions;

/// <summary>
/// Extension methods for <see cref="IServiceCollection"/> to register all Infrastructure
/// services in the DI container.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers EF Core, repositories, the collection pipeline, credential resolver,
    /// and all resource enrichers.
    /// </summary>
    /// <param name="services">The service collection to configure.</param>
    /// <param name="configuration">
    /// Application configuration; must contain a connection string named
    /// <c>CirrovaDb</c>.
    /// </param>
    /// <returns>The same <paramref name="services"/> instance for chaining.</returns>
    public static IServiceCollection AddCirrovaInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // -----------------------------------------------------------------------
        // EF Core
        // -----------------------------------------------------------------------
        services.AddDbContext<CirrovaDbContext>(options =>
            options.UseSqlServer(
                configuration.GetConnectionString("CirrovaDb"),
                sql => sql.MigrationsAssembly(typeof(CirrovaDbContext).Assembly.FullName)));

        // -----------------------------------------------------------------------
        // Repositories
        // -----------------------------------------------------------------------
        services.AddScoped<ITenancyRepository, TenancyRepository>();
        services.AddScoped<ISnapshotRunRepository, SnapshotRunRepository>();
        services.AddScoped<IResourceRepository, ResourceRepository>();
        // -----------------------------------------------------------------------
        // ADX clients
        // -----------------------------------------------------------------------
        services.AddSingleton<AdxOptions>(_ =>
            configuration.GetSection(AdxOptions.SectionName).Get<AdxOptions>()!);

        services.AddSingleton<TokenCredential>(sp =>
        {
            var opts = sp.GetRequiredService<AdxOptions>();
            return opts.HasClientCredentials
                ? new ClientSecretCredential(opts.TenantId, opts.ClientId, opts.ClientSecret)
                : new DefaultAzureCredential(new DefaultAzureCredentialOptions
                {
                    ManagedIdentityClientId = configuration["ManagedIdentityClientId"]
                });
        });

        services.AddSingleton<ICslQueryProvider>(sp =>
        {
            var opts       = sp.GetRequiredService<AdxOptions>();
            var credential = sp.GetRequiredService<TokenCredential>();
            var kcsb = new KustoConnectionStringBuilder(opts.ClusterUri)
                .WithAadTokenProviderAuthentication(() =>
                {
                    var token = credential.GetToken(
                        new TokenRequestContext(["https://kusto.kusto.windows.net/.default"]),
                        CancellationToken.None);
                    return token.Token;
                });
            return KustoClientFactory.CreateCslQueryProvider(kcsb);
        });

        services.AddSingleton<IKustoIngestClient>(sp =>
        {
            var opts       = sp.GetRequiredService<AdxOptions>();
            var credential = sp.GetRequiredService<TokenCredential>();

            // ManagedStreamingIngestClient uses the cluster URI directly (not the ingest-* endpoint).
            // It attempts streaming ingestion first (low-latency, immediate availability) for payloads
            // within the streaming size limit, and automatically falls back to queued ingestion for
            // larger ones. If the streaming policy is not enabled on the table the fallback is
            // transparent, so this is a safe drop-in replacement for the previous queued-only client.
            var kcsb = new KustoConnectionStringBuilder(opts.ClusterUri)
                .WithAadTokenProviderAuthentication(() =>
                {
                    var token = credential.GetToken(
                        new TokenRequestContext(["https://kusto.kusto.windows.net/.default"]),
                        CancellationToken.None);
                    return token.Token;
                });
            return KustoIngestFactory.CreateManagedStreamingIngestClient(kcsb);
        });

        services.AddScoped<IResourceMetricDataPointRepository, AdxResourceMetricDataPointRepository>();
        services.AddScoped<IAzureLocationRepository, AzureLocationRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IOrganisationRepository, OrganisationRepository>();
        services.AddScoped<IPlatformSettingsRepository, PlatformSettingsRepository>();
        services.AddScoped<IFavouriteRepository, FavouriteRepository>();
        services.AddScoped<IRecommendationRepository, RecommendationRepository>();
        services.AddScoped<ICostAnomalyRepository, CostAnomalyRepository>();
        services.AddScoped<IBudgetRepository, BudgetRepository>();
        services.AddScoped<ITagPolicyRepository, TagPolicyRepository>();
        services.AddScoped<ITenancyEventRepository, TenancyEventRepository>();
        services.AddScoped<ITenancyWebhookRepository, TenancyWebhookRepository>();
        services.AddScoped<IAlertChannelRepository, AlertChannelRepository>();
        services.AddScoped<IAlertRuleRepository, AlertRuleRepository>();

        // -----------------------------------------------------------------------
        // Audit logging
        // -----------------------------------------------------------------------
        services.AddHttpContextAccessor();
        services.AddSingleton<IAuditLogger, AuditLogger>();

        // -----------------------------------------------------------------------
        // Licensing
        // -----------------------------------------------------------------------
        services.AddSingleton<ILicenceService, LicenceService>();

        // -----------------------------------------------------------------------
        // Auth services
        // -----------------------------------------------------------------------
        services.AddScoped<ITokenService, JwtTokenService>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<ITotpService, TotpService>();

        // -----------------------------------------------------------------------
        // Email (Exchange Online via Microsoft Graph)
        // -----------------------------------------------------------------------
        var emailOptions = configuration.GetSection(EmailOptions.SectionName).Get<EmailOptions>();
        if (emailOptions is not null &&
            !string.IsNullOrWhiteSpace(emailOptions.TenantId) &&
            !string.IsNullOrWhiteSpace(emailOptions.ClientId) &&
            !string.IsNullOrWhiteSpace(emailOptions.ClientSecret))
        {
            services.AddSingleton(emailOptions);
            services.AddSingleton<IEmailService, GraphEmailService>();
        }
        else
        {
            services.AddSingleton<IEmailService, NullEmailService>();
        }

        // -----------------------------------------------------------------------
        // Beacon webhook
        // -----------------------------------------------------------------------
        services.AddHttpClient("BeaconWebhook");
        var beaconOptions = configuration.GetSection(BeaconOptions.SectionName).Get<BeaconOptions>() ?? new BeaconOptions();
        services.AddSingleton(beaconOptions);
        services.AddSingleton<IBeaconWebhookService, BeaconWebhookService>();


        // -----------------------------------------------------------------------
        // Teams webhook notifications
        // -----------------------------------------------------------------------
        services.AddHttpClient("TeamsWebhook");
        services.AddSingleton<ITeamsNotificationService, TeamsNotificationService>();

        // -----------------------------------------------------------------------
        // Slack webhook notifications
        // -----------------------------------------------------------------------
        services.AddHttpClient("SlackWebhook");
        services.AddSingleton<ISlackNotificationService, SlackNotificationService>();

        // -----------------------------------------------------------------------
        // Weekly insight / anomaly digest email
        // -----------------------------------------------------------------------
        services.AddScoped<IWeeklyDigestService, WeeklyDigestService>();

        // -----------------------------------------------------------------------
        // Customer-facing webhook delivery
        // -----------------------------------------------------------------------
        services.AddHttpClient("CustomerWebhook", c =>
        {
            c.Timeout = TimeSpan.FromSeconds(30);
        });
        services.AddScoped<IWebhookService, WebhookService>();

        // -----------------------------------------------------------------------
        // Central alert dispatcher (HTTP clients for each channel type)
        // -----------------------------------------------------------------------
        services.AddHttpClient("AlertTeamsWebhook", c => { c.Timeout = TimeSpan.FromSeconds(30); });
        services.AddHttpClient("AlertSlackWebhook", c => { c.Timeout = TimeSpan.FromSeconds(30); });
        services.AddHttpClient("AlertWebhook",      c => { c.Timeout = TimeSpan.FromSeconds(30); });
        services.AddScoped<IAlertDispatcher, AlertDispatcher>();

        // -----------------------------------------------------------------------
        // Blob storage (report CSV files)
        // -----------------------------------------------------------------------
        var storageOptions = configuration.GetSection(StorageOptions.SectionName).Get<StorageOptions>();
        if (storageOptions is not null)
        {
            services.AddSingleton(storageOptions);
            services.AddSingleton<IReportStorageService, ReportStorageService>();
        }

        // -----------------------------------------------------------------------
        // Reporting pipeline
        // -----------------------------------------------------------------------

        // QuestPDF licence — Community is free for orgs with net revenue < $1M USD.
        // Upgrade to LicenseType.Professional once a licence key is obtained.
        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

        services.AddSingleton<IReportQueue, ReportQueue>();
        services.AddScoped<IReportService, ReportExecutionService>();
        services.AddScoped<IReportRepository, ReportRepository>();

        // -----------------------------------------------------------------------
        // Collection pipeline
        // -----------------------------------------------------------------------
        services.AddHttpClient("AzureRetailPrices", c =>
        {
            c.BaseAddress = new Uri("https://prices.azure.com");
            c.DefaultRequestHeaders.Add("Accept", "application/json");
        });
        services.AddSingleton<IAzureRetailPriceService, AzureRetailPriceService>();

        services.AddSingleton<ICollectionQueue, CollectionQueue>();
        services.AddSingleton<IPostProcessingQueue, PostProcessingQueue>();
        services.AddScoped<AzureCollectionService>();
        services.AddScoped<Demo.DemoCollectionService>();
        services.AddScoped<Demo.DemoBackfillService>();
        services.AddScoped<ICollectionService, Collection.RoutingCollectionService>();
        services.AddScoped<IRecommendationEvaluator, RecommendationEvaluator>();
        services.AddScoped<ICostAnomalyDetector, CostAnomalyDetector>();
        services.AddScoped<IBudgetAlertService, BudgetAlertService>();
        services.AddSingleton<ICredentialResolver, CredentialResolver>();
        services.AddSingleton<ITenancyCredentialTestService, TenancyCredentialTestService>();

        // -----------------------------------------------------------------------
        // Resource enrichers — singletons; no DbContext or scoped dependency
        // -----------------------------------------------------------------------
        services.AddSingleton<IResourceEnricher, VirtualMachineEnricher>();
        services.AddSingleton<IResourceEnricher, VirtualMachineScaleSetEnricher>();
        services.AddSingleton<IResourceEnricher, ManagedDiskEnricher>();
        services.AddSingleton<IResourceEnricher, StorageAccountEnricher>();
        services.AddSingleton<IResourceEnricher, AppServicePlanEnricher>();
        services.AddSingleton<IResourceEnricher, AppServiceEnricher>();
        services.AddSingleton<IResourceEnricher, LogicAppEnricher>();
        services.AddSingleton<IResourceEnricher, FrontDoorEnricher>();
        services.AddSingleton<IResourceEnricher, PublicIpAddressEnricher>();
        services.AddSingleton<IResourceEnricher, PrivateEndpointEnricher>();
        services.AddSingleton<IResourceEnricher, RedisCacheEnricher>();
        services.AddSingleton<IResourceEnricher, KustoClusterEnricher>();
        services.AddSingleton<IResourceEnricher, SqlDatabaseEnricher>();
        services.AddSingleton<IResourceEnricher, DiskSnapshotEnricher>();
        services.AddSingleton<IResourceEnricher, LogAnalyticsWorkspaceEnricher>();
        services.AddSingleton<IResourceEnricher, RecoveryServicesVaultEnricher>();
        services.AddSingleton<IResourceEnricher, BackupVaultEnricher>();
        services.AddSingleton<IResourceEnricher, CosmosDbAccountEnricher>();
        services.AddSingleton<IResourceEnricher, AksClusterEnricher>();
        services.AddSingleton<IResourceEnricher, CognitiveServicesEnricher>();

        // Build the registry from all registered enrichers
        services.AddSingleton(sp =>
            new ResourceEnricherRegistry(sp.GetServices<IResourceEnricher>()));

        return services;
    }
}
