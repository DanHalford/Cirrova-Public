namespace Cirrova.Core.Collection;

public record PostProcessingRequest
{
    public Guid RunId { get; init; }
    public Guid? OrganisationId { get; init; }
    public IReadOnlyList<string> SubscriptionIds { get; init; } = [];
    public int ResourcesCollected { get; init; }
    public int CostRowsCollected { get; init; }
    public int UtilisationRowsCollected { get; init; }
}
