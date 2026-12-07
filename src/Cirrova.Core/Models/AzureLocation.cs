namespace Cirrova.Core.Models;

public class AzureLocation
{
    public string Name { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? RegionalDisplayName { get; set; }
    public DateTime LastRefreshedAt { get; set; }
}
