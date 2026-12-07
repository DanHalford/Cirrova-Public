namespace Cirrova.Core.Models.Resources;

/// <summary>
/// Catch-all for resource types with no dedicated enricher.
/// Type-specific properties serialised to the Properties JSON column.
/// </summary>
public class GenericAzureResource : AzureResourceBase
{
}
