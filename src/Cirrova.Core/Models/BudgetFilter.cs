using Cirrova.Core.Enums;

namespace Cirrova.Core.Models;

public record BudgetFilter(
    BudgetScope? Scope = null,
    BudgetPeriod? Period = null,
    Guid? TenancyId = null,
    IReadOnlyList<Guid>? AllowedTenancyIds = null,
    Guid? OrganisationId = null);
