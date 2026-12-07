namespace Cirrova.Core.Models.Resources;

public class PrivateEndpointResource : AzureResourceBase
{
    public string? PrivateIpAddress { get; init; }
}
