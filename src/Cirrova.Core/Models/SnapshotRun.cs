using Cirrova.Core.Enums;

namespace Cirrova.Core.Models;

public class SnapshotRun
{
    public Guid Id { get; set; }
    public Guid? OrganisationId { get; set; }
    public Guid? TenancyId { get; set; }
    public AzureTenancy? Tenancy { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public RunStatus Status { get; set; } = RunStatus.Pending;
    public TriggerSource TriggerSource { get; set; }
    public RunType RunType { get; set; } = RunType.Standard;
    public int ResourcesCollected { get; set; }
    public int CostRowsCollected { get; set; }
    public int UtilisationRowsCollected { get; set; }
    public string? ErrorMessage { get; set; }

    public ICollection<SnapshotRunSubscription> Subscriptions { get; set; } = [];
}
