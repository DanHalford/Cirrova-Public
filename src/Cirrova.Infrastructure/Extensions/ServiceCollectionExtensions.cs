using Azure.Core;
using Azure.Identity;
using Cirrova.Core.Interfaces;
using Cirrova.Infrastructure.Auth;
using Cirrova.Infrastructure.Collection;
using Cirrova.Infrastructure.Data;
using Cirrova.Infrastructure.Email;
using Cirrova.Infrastructure.Notifications;
using Cirrova.Infrastructure.Enrichers;
using Cirrova.Infrastructure.Alerting;
using Cirrova.Infrastructure.Anomalies;
using Cirrova.Infrastructure.Logging;
using Cirrova.Infrastructure.Pricing;
using Cirrova.Infrastructure.Recommendations;
using Cirrova.Infrastructure.Reporting;
using Cirrova.Infrastructure.Repositories;
using Cirrova.Infrastructure.TimeSeries;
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
            options.UseNpgsql(
                configuration.GetConnectionString("CirrovaDb"),
                npgsql => npgsql
                    .MigrationsAssembly(typeof(CirrovaDbContext).Assembly.FullName)
                    .EnableRetryOnFailure()));

        // -----------------------------------------------------------------------
        // Repositories
        // -----------------------------------------------------------------------
        services.AddScoped<ITenancyRepository, TenancyRepository>();
        services.AddScoped<ISnapshotRunRepository, SnapshotRunRepository>();
        services.AddScoped<IResourceRepository, ResourceRepository>();
        // -----------------------------------------------------------------------
        // Time series (metrics and application log; TimescaleDB when available)
        // -----------------------------------------------------------------------
        services.AddSingleton(TimeSeriesOptions.FromConfiguration(configuration));
        var logConnectionString = configuration.GetConnectionString("CirrovaDb");
        if (!string.IsNullOrWhiteSpace(logConnectionString))
            services.AddSingleton(new PostgresLogSink(logConnectionString));
        services.AddScoped<IApplicationLogRepository, ApplicationLogRepository>();
        services.AddScoped<IResourceMetricDataPointRepository, PgResourceMetricDataPointRepository>();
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
        // Auth services
        // -----------------------------------------------------------------------
        services.AddScoped<ITokenService, JwtTokenService>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<ITotpService, TotpService>();

        // -----------------------------------------------------------------------
        // Email (SMTP, or Exchange Online via Microsoft Graph; off when neither is configured)
        // -----------------------------------------------------------------------
        var emailOptions = EmailOptions.FromConfiguration(configuration);
        services.AddSingleton(emailOptions);
        switch (emailOptions.ResolvedProvider)
        {
            case EmailProvider.Smtp:
                services.AddSingleton<IEmailService, SmtpEmailService>();
                services.AddSingleton(new EmailServiceInfo(EmailProvider.Smtp, $"{emailOptions.Smtp.Host}:{emailOptions.Smtp.Port}"));
                break;
            case EmailProvider.Graph:
                services.AddSingleton<IEmailService, GraphEmailService>();
                services.AddSingleton(new EmailServiceInfo(EmailProvider.Graph, $"tenant {emailOptions.TenantId}"));
                break;
            default:
                services.AddSingleton<IEmailService, NullEmailService>();
                services.AddSingleton(new EmailServiceInfo(EmailProvider.None, null));
                break;
        }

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
        // Report file storage (local disk by default, Azure Blob Storage optional)
        // -----------------------------------------------------------------------
        var storageOptions = StorageOptions.FromConfiguration(configuration);
        services.AddSingleton(storageOptions);
        if (storageOptions.UseBlobStorage)
            services.AddSingleton<IReportStorageService, BlobReportStorageService>();
        else
            services.AddSingleton<IReportStorageService, LocalReportStorageService>();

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
        services.AddScoped<ICollectionService, AzureCollectionService>();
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
