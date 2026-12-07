namespace Cirrova.Core.Models;

/// <summary>A subscription target within a multi-subscription or resource-group budget.</summary>
public record BudgetSubscriptionTarget(string Id, string Name);

/// <summary>A resource group target within a multi-resource-group budget.</summary>
public record BudgetResourceGroupTarget(string SubscriptionId, string SubscriptionName, string Name);
