namespace Cirrova.Core.Enums;

/// <summary>
/// The level at which a budget is applied.
/// </summary>
public enum BudgetScope
{
    Subscription,
    ResourceGroup,
    Tenancy,
    TagCollection,
}
