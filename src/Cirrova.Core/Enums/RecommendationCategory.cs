namespace Cirrova.Core.Enums;

public enum RecommendationCategory
{
    /// <summary>Unattached / orphaned resources (disks, IPs, snapshots) incurring cost with no active use.</summary>
    OrphanedResource,

    /// <summary>VM in Stopped (non-deallocated) state — still incurring compute charges.</summary>
    StoppedVm,

    /// <summary>Resource is consistently under-utilised and could be right-sized to a smaller SKU.</summary>
    OverProvisioned,

    /// <summary>Resource is idle outside business hours and is a candidate for a scheduled shutdown.</summary>
    ScheduleOpportunity,

    /// <summary>Resource has run continuously with a stable SKU for 30+ days — eligible for Reserved Instance or Savings Plan pricing.</summary>
    ReservedInstanceOpportunity,

    /// <summary>Resource is online but shows zero activity metrics over the last 7 days — paying for unused capacity.</summary>
    UnusedResource,

    /// <summary>Windows VM is not using Azure Hybrid Benefit — the Windows Server licence is being charged at PAYG rates.</summary>
    HybridBenefitOpportunity,

    /// <summary>Resource has passed its intended expiry date as signalled by the tenancy's configured expiry tag.</summary>
    ExpiredResource,
}
