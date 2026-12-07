namespace Cirrova.Core.Interfaces;

/// <summary>
/// Queries the Azure Retail Prices API for live VM pricing data used in recommendation savings estimates.
/// Results are cached for 24 hours to avoid excessive API calls during evaluation runs.
/// </summary>
public interface IAzureRetailPriceService
{
    /// <summary>
    /// Returns the savings rate (0–1) for a 1-year Reserved Instance vs PAYG pricing
    /// for the given VM SKU and Azure region.
    /// Returns <c>null</c> if pricing data is unavailable (e.g. API unreachable, SKU not found).
    /// </summary>
    Task<double?> GetReservedInstanceSavingsRateAsync(
        string armSkuName, string armRegionName, CancellationToken ct = default);

    /// <summary>
    /// Returns the savings rate (0–1) for a 1-year Reserved Instance / Reserved Capacity vs PAYG
    /// for the given SKU, region, and Azure service name (e.g. <c>"SQL Database"</c>,
    /// <c>"Azure Data Explorer"</c>, <c>"Azure Cache for Redis"</c>).
    /// Returns <c>null</c> if pricing data is unavailable.
    /// </summary>
    Task<double?> GetReservedInstanceSavingsRateForServiceAsync(
        string armSkuName, string armRegionName, string azureServiceName, CancellationToken ct = default);

    /// <summary>
    /// Returns the Windows license fraction (0–1) of the total Windows PAYG price for the
    /// given VM SKU and region, computed as (Windows price − Linux price) / Windows price.
    /// This fraction applied to actual billing cost gives the estimated Azure Hybrid Benefit saving.
    /// Returns <c>null</c> if pricing data is unavailable.
    /// </summary>
    Task<double?> GetHybridBenefitSavingsFractionAsync(
        string armSkuName, string armRegionName, CancellationToken ct = default);

    /// <summary>
    /// Returns the SQL Server licence fraction (0–1) of the total vCore PAYG price for the
    /// given SQL Database SKU and region, computed as licence price / (compute + licence price).
    /// This fraction applied to actual billing cost gives the estimated Azure Hybrid Benefit saving
    /// for a SQL Database currently using <c>LicenseIncluded</c> pricing.
    /// Returns <c>null</c> if pricing data is unavailable.
    /// </summary>
    Task<double?> GetSqlHybridBenefitSavingsFractionAsync(
        string armSkuName, string armRegionName, CancellationToken ct = default);
}
