namespace Cirrova.Core.Models.Resources;

public class PublicIpAddressResource : AzureResourceBase
{
    public string? IpAddress { get; init; }

    /// <summary>
    /// True when this public IP is associated with a NIC IP configuration or load balancer rule.
    /// Unattached public IPs accrue charges without providing value.
    /// </summary>
    public bool? IsAttached { get; init; }
}
