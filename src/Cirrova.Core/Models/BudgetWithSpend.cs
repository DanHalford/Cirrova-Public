namespace Cirrova.Core.Models;

/// <summary>
/// A budget combined with its current-period actual spend, calculated from ResourceDailyCost data.
/// </summary>
public class BudgetWithSpend
{
    public Budget Budget { get; set; } = null!;

    /// <summary>Total spend in the current budget period.</summary>
    public decimal CurrentSpend { get; set; }

    /// <summary>First day of the current budget period.</summary>
    public DateOnly PeriodStart { get; set; }

    /// <summary>Last day of the current budget period.</summary>
    public DateOnly PeriodEnd { get; set; }

    /// <summary>Spend as a percentage of the budget amount (0–100+).</summary>
    public decimal PercentUsed => Budget.Amount > 0 ? CurrentSpend / Budget.Amount * 100m : 0m;
}
