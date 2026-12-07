namespace Cirrova.Core.Models;

public class SnapshotRunSubscription
{
    public Guid Id { get; set; }
    public Guid SnapshotRunId { get; set; }
    public SnapshotRun SnapshotRun { get; set; } = null!;
    public string SubscriptionId { get; set; } = string.Empty;
    public string SubscriptionName { get; set; } = string.Empty;
    public int ResourcesCollected { get; set; }
    public int CostRowsCollected { get; set; }
    public int UtilisationRowsCollected { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? ErrorMessage { get; set; }
}
