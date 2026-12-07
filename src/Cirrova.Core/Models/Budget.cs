using Cirrova.Core.Enums;

namespace Cirrova.Core.Models;

/// <summary>
/// A spending budget applied to one or more Azure resources.
/// Budgets can target a tenancy, one or more subscriptions, one or more resource groups
/// (across subscriptions), or a virtual collection of resources identified by a tag.
/// </summary>
public class Budget
{
    public Guid Id { get; set; }

    /// <summary>
    /// The tenancy this budget is scoped to.
    /// Populated for <see cref="BudgetScope.Tenancy"/>, <see cref="BudgetScope.Subscription"/>,
    /// and <see cref="BudgetScope.ResourceGroup"/> scopes. Null for <see cref="BudgetScope.TagCollection"/>.
    /// </summary>
    public Guid? TenancyId { get; set; }

    /// <summary>Display name of the tenancy.</summary>
    public string? TenancyName { get; set; }

    /// <summary>
    /// The organisation this budget belongs to.
    /// Always populated; used as the primary scope key for <see cref="BudgetScope.TagCollection"/> budgets.
    /// </summary>
    public Guid? OrganisationId { get; set; }

    /// <summary>
    /// JSON array of <see cref="BudgetSubscriptionTarget"/> objects.
    /// Populated for <see cref="BudgetScope.Subscription"/> and <see cref="BudgetScope.ResourceGroup"/> scopes.
    /// </summary>
    public string? SubscriptionTargetsJson { get; set; }

    /// <summary>
    /// JSON array of <see cref="BudgetResourceGroupTarget"/> objects.
    /// Populated for <see cref="BudgetScope.ResourceGroup"/> scope only.
    /// </summary>
    public string? ResourceGroupTargetsJson { get; set; }

    /// <summary>
    /// Tag key to match against resource tags.
    /// Required for <see cref="BudgetScope.TagCollection"/>.
    /// </summary>
    public string? TagKey { get; set; }

    /// <summary>
    /// Tag value to match. When null, any resource carrying <see cref="TagKey"/> is included.
    /// </summary>
    public string? TagValue { get; set; }

    public BudgetScope Scope { get; set; }
    public BudgetPeriod Period { get; set; }

    /// <summary>The budget amount in <see cref="Currency"/>.</summary>
    public decimal Amount { get; set; }

    public string Currency { get; set; } = string.Empty;

    /// <summary>Optional friendly name for the budget (e.g. "Production monthly cap").</summary>
    public string? Name { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public Guid CreatedByUserId { get; set; }

    // ── Alert configuration ───────────────────────────────────────────────

    /// <summary>
    /// JSON array of integer threshold percentages at which to fire alerts,
    /// e.g. <c>[75,90,100]</c>. Null means no alerts configured.
    /// </summary>
    public string? AlertThresholdsJson { get; set; }

    /// <summary>
    /// JSON array of user ID strings to notify when a threshold is crossed.
    /// </summary>
    public string? AlertRecipientUserIdsJson { get; set; }

    // ── Alert deduplication state ─────────────────────────────────────────

    /// <summary>
    /// The highest threshold (%) that an alert has already been sent for in the
    /// current budget period. Null when no alert has been sent yet this period.
    /// </summary>
    public int? LastAlertedThreshold { get; set; }

    /// <summary>
    /// The start of the period during which <see cref="LastAlertedThreshold"/> was set.
    /// When the current period start differs from this value, alert state is reset.
    /// </summary>
    public DateOnly? LastAlertedPeriodStart { get; set; }
}
