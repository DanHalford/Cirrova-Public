using Cirrova.Core.Enums;

namespace Cirrova.Api.Models.Requests;

public sealed class GrantTenancyAccessRequest
{
    public required Guid UserId { get; init; }
    public required TenancyRole Role { get; init; }
}
