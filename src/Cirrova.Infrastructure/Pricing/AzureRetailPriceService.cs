using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Cirrova.Core.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Cirrova.Infrastructure.Pricing;

/// <summary>
/// Queries the Azure Retail Prices public API for live VM and SQL Database pricing.
/// Responses are cached in memory for 24 hours — prices rarely change, and the evaluator
/// may call these methods many times for different SKU/region combinations per run.
/// </summary>
public sealed class AzureRetailPriceService(
    IHttpClientFactory httpClientFactory,
    IMemoryCache cache,
    ILogger<AzureRetailPriceService> logger) : IAzureRetailPriceService
{
    private const string BaseUrl      = "https://prices.azure.com/api/retail/prices";
    private static readonly TimeSpan  CacheDuration = TimeSpan.FromHours(24);

    /// <inheritdoc />
    public Task<double?> GetReservedInstanceSavingsRateAsync(
        string armSkuName, string armRegionName, CancellationToken ct = default) =>
        GetReservedInstanceSavingsRateForServiceAsync(armSkuName, armRegionName, "Virtual Machines", ct);

    /// <inheritdoc />
    public async Task<double?> GetReservedInstanceSavingsRateForServiceAsync(
        string armSkuName, string armRegionName, string azureServiceName, CancellationToken ct = default)
    {
        var cacheKey = $"ri:{azureServiceName}:{armSkuName}:{armRegionName}";
        if (cache.TryGetValue(cacheKey, out double? cached))
            return cached;

        try
        {
            var items = await FetchItemsAsync(
                $"armSkuName eq '{armSkuName}' and armRegionName eq '{armRegionName}' and serviceName eq '{azureServiceName}'", ct);

            // For VMs prefer Windows pricing (higher baseline = more accurate RI saving for Windows VMs).
            // For all other services take the highest-priced Consumption item (e.g. LicenseIncluded for SQL).
            // This ensures the savings rate reflects the full PAYG cost being compared to the RI price.
            var paygItem = items
                .Where(i => i.Type == "Consumption"
                         && i.IsPrimaryMeterRegion
                         && !i.SkuName.Contains("Spot",         StringComparison.OrdinalIgnoreCase)
                         && !i.SkuName.Contains("Low Priority", StringComparison.OrdinalIgnoreCase))
                .OrderBy(i => i.SkuName.Contains("Windows", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenByDescending(i => i.RetailPrice)
                .FirstOrDefault();

            var reservationItem = items
                .Where(i => i.Type == "Reservation"
                         && i.ReservationTerm == "1 Year"
                         && i.IsPrimaryMeterRegion
                         && !i.SkuName.Contains("Spot", StringComparison.OrdinalIgnoreCase))
                .OrderBy(i => i.SkuName.Contains("Windows", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenByDescending(i => i.RetailPrice)
                .FirstOrDefault();

            double? rate = null;
            if (paygItem is not null && reservationItem is not null && paygItem.RetailPrice > 0)
            {
                var raw = (double)((paygItem.RetailPrice - reservationItem.RetailPrice) / paygItem.RetailPrice);
                rate    = Math.Clamp(raw, 0.0, 1.0);
            }

            cache.Set(cacheKey, rate, CacheDuration);
            return rate;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "Failed to fetch RI pricing from Azure Retail Prices API for {Service}/{Sku} in {Region}",
                azureServiceName, armSkuName, armRegionName);
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<double?> GetHybridBenefitSavingsFractionAsync(
        string armSkuName, string armRegionName, CancellationToken ct = default)
    {
        var cacheKey = $"ahub-vm:{armSkuName}:{armRegionName}";
        if (cache.TryGetValue(cacheKey, out double? cached))
            return cached;

        try
        {
            var items = await FetchItemsAsync(
                $"armSkuName eq '{armSkuName}' and armRegionName eq '{armRegionName}' and serviceName eq 'Virtual Machines'", ct);

            var windowsItem = items
                .Where(i => i.Type == "Consumption"
                         && i.IsPrimaryMeterRegion
                         && i.SkuName.Contains("Windows",      StringComparison.OrdinalIgnoreCase)
                         && !i.SkuName.Contains("Spot",        StringComparison.OrdinalIgnoreCase))
                .FirstOrDefault();

            var linuxItem = items
                .Where(i => i.Type == "Consumption"
                         && i.IsPrimaryMeterRegion
                         && !i.SkuName.Contains("Windows",      StringComparison.OrdinalIgnoreCase)
                         && !i.SkuName.Contains("Spot",         StringComparison.OrdinalIgnoreCase)
                         && !i.SkuName.Contains("Low Priority", StringComparison.OrdinalIgnoreCase))
                .FirstOrDefault();

            double? fraction = null;
            if (windowsItem is not null && linuxItem is not null && windowsItem.RetailPrice > 0)
            {
                var licensePortion = windowsItem.RetailPrice - linuxItem.RetailPrice;
                if (licensePortion > 0)
                    fraction = Math.Clamp((double)(licensePortion / windowsItem.RetailPrice), 0.0, 1.0);
            }

            cache.Set(cacheKey, fraction, CacheDuration);
            return fraction;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "Failed to fetch VM AHUB pricing from Azure Retail Prices API for {Sku} in {Region}",
                armSkuName, armRegionName);
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<double?> GetSqlHybridBenefitSavingsFractionAsync(
        string armSkuName, string armRegionName, CancellationToken ct = default)
    {
        var cacheKey = $"ahub-sql:{armSkuName}:{armRegionName}";
        if (cache.TryGetValue(cacheKey, out double? cached))
            return cached;

        try
        {
            // The SQL Database retail prices API returns separate items for compute and licence costs.
            // Product names containing "License" are the SQL Server licence add-on;
            // those containing "Compute" (without "License") are the compute-only (BasePrice/AHUB) cost.
            // Total LicenseIncluded cost = compute + licence; saving from AHUB = licence / total.
            var items = await FetchItemsAsync(
                $"armSkuName eq '{armSkuName}' and armRegionName eq '{armRegionName}' and serviceName eq 'SQL Database' and priceType eq 'Consumption'", ct);

            var licenceItem = items
                .Where(i => i.IsPrimaryMeterRegion
                         && i.ProductName.Contains("License", StringComparison.OrdinalIgnoreCase))
                .FirstOrDefault();

            var computeItem = items
                .Where(i => i.IsPrimaryMeterRegion
                         && i.ProductName.Contains("Compute", StringComparison.OrdinalIgnoreCase)
                         && !i.ProductName.Contains("License", StringComparison.OrdinalIgnoreCase))
                .FirstOrDefault();

            double? fraction = null;
            if (licenceItem is not null && computeItem is not null)
            {
                var total = licenceItem.RetailPrice + computeItem.RetailPrice;
                if (total > 0)
                    fraction = Math.Clamp((double)(licenceItem.RetailPrice / total), 0.0, 1.0);
            }

            cache.Set(cacheKey, fraction, CacheDuration);
            return fraction;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "Failed to fetch SQL AHUB pricing from Azure Retail Prices API for {Sku} in {Region}",
                armSkuName, armRegionName);
            return null;
        }
    }

    // -----------------------------------------------------------------------
    // Internal helpers
    // -----------------------------------------------------------------------

    private async Task<List<RetailPriceItem>> FetchItemsAsync(string filter, CancellationToken ct)
    {
        var url    = $"{BaseUrl}?$filter={Uri.EscapeDataString(filter)}";
        var client = httpClientFactory.CreateClient("AzureRetailPrices");

        var results = new List<RetailPriceItem>();
        string? next = url;

        while (next is not null)
        {
            var page = await client.GetFromJsonAsync<RetailPricesResponse>(next, ct);
            if (page?.Items is null) break;
            results.AddRange(page.Items);
            next = page.NextPageLink;
        }

        return results;
    }

    // -----------------------------------------------------------------------
    // JSON response models (private — no need to expose these)
    // -----------------------------------------------------------------------

    private sealed record RetailPricesResponse(
        [property: JsonPropertyName("Items")]        List<RetailPriceItem>? Items,
        [property: JsonPropertyName("NextPageLink")] string?               NextPageLink);

    private sealed record RetailPriceItem(
        [property: JsonPropertyName("retailPrice")]          decimal RetailPrice,
        [property: JsonPropertyName("skuName")]              string  SkuName,
        [property: JsonPropertyName("productName")]          string  ProductName,
        [property: JsonPropertyName("type")]                 string  Type,
        [property: JsonPropertyName("isPrimaryMeterRegion")] bool    IsPrimaryMeterRegion,
        [property: JsonPropertyName("reservationTerm")]      string? ReservationTerm);
}
