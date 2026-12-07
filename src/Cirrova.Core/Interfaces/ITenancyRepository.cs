using Cirrova.Core.Enums;
using Cirrova.Core.Models;

namespace Cirrova.Core.Interfaces;

public interface ITenancyRepository
{
    Task<IReadOnlyList<AzureTenancy>> GetAllAsync(IReadOnlyList<Guid>? allowedTenancyIds = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AzureTenancy>> GetAllEnabledAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AzureTenancy>> GetAllEnabledByOrgAsync(Guid organisationId, CancellationToken cancellationToken = default);
    Task<AzureTenancy?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<AzureTenancy> AddAsync(AzureTenancy tenancy, CancellationToken cancellationToken = default);
    Task UpdateAsync(AzureTenancy tenancy, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns all known subscriptions across all tenancies, ordered by tenancy name then subscription name.
    /// When <paramref name="allowedTenancyIds"/> is non-null, results are restricted to those tenancies.
    /// </summary>
    Task<IReadOnlyList<AzureSubscription>> GetSubscriptionsAsync(IReadOnlyList<Guid>? allowedTenancyIds = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Retires all existing credentials for the tenancy and persists <paramref name="newCredential"/>
    /// as the sole active credential.
    /// </summary>
    Task ReplaceCredentialAsync(Guid tenancyId, TenancyCredential newCredential, CancellationToken cancellationToken = default);

    /// <summary>
    /// Inserts newly-discovered subscriptions for a tenancy and updates <c>LastSeenAt</c>
    /// on ones that already exist.  <c>IsEnabled</c> is only set on first insert; subsequent
    /// discoveries leave the flag untouched so manual enable/disable is preserved.
    /// </summary>
    Task UpsertSubscriptionsAsync(
        Guid tenancyId,
        IReadOnlyList<(string SubscriptionId, string Name)> discovered,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns counts of all data that would be permanently deleted when the tenancy is removed.
    /// </summary>
    Task<TenancyDeletionSummary> GetDeletionSummaryAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates credential health fields without loading the full entity or its navigation properties.
    /// Pass <paramref name="failureNotifiedAt"/> only when an alert email has just been sent.
    /// </summary>
    Task UpdateCredentialStatusAsync(
        Guid tenancyId,
        CredentialStatus status,
        DateTime lastChecked,
        string? lastError,
        DateTime? failureNotifiedAt = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns all tenancies (across all orgs) that have <see cref="CredentialStatus.Invalid"/> status,
    /// with their active credential included.
    /// </summary>
    Task<IReadOnlyList<AzureTenancy>> GetAllWithInvalidCredentialsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns tenancies in a specific org that have <see cref="CredentialStatus.Invalid"/> status.
    /// </summary>
    Task<IReadOnlyList<AzureTenancy>> GetInvalidCredentialsByOrgAsync(Guid organisationId, CancellationToken cancellationToken = default);
}

public record TenancyDeletionSummary(
    int SubscriptionCount,
    int ResourceCount,
    int CostRowCount,
    int AnomalyCount,
    int RecommendationCount,
    int BudgetCount);
