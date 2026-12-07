namespace Cirrova.Infrastructure.Email;

public class EmailOptions
{
    public const string SectionName = "Cirrova:Email";

    public required string TenantId { get; init; }
    public required string ClientId { get; init; }
    public required string ClientSecret { get; init; }

}
