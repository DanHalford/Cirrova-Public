namespace Cirrova.Api.Auth;

/// <summary>
/// WebAuthn relying-party settings. The RP ID is the domain passkeys are bound to — changing
/// it later invalidates every registered passkey, so it is set explicitly in production via
/// <c>Cirrova:Passkeys:RpId</c>. When unset it falls back to the host of
/// <c>Cirrova:Platform:AppUrl</c>. Passkeys are disabled when neither is configured.
/// </summary>
public sealed class PasskeyConfiguration
{
    public string RpId { get; private init; } = string.Empty;
    public IReadOnlySet<string> Origins { get; private init; } = new HashSet<string>();
    public bool IsEnabled => RpId.Length > 0 && Origins.Count > 0;

    public static PasskeyConfiguration FromConfiguration(IConfiguration configuration)
    {
        var appUrl = configuration["Cirrova:Platform:AppUrl"];
        Uri.TryCreate(appUrl, UriKind.Absolute, out var appUri);

        var rpId = configuration["Cirrova:Passkeys:RpId"];
        if (string.IsNullOrWhiteSpace(rpId))
            rpId = appUri?.Host;

        var origins = configuration.GetSection("Cirrova:Passkeys:Origins").Get<string[]>()?
            .Where(o => !string.IsNullOrWhiteSpace(o))
            .Select(o => o.Trim().TrimEnd('/'))
            .ToHashSet(StringComparer.OrdinalIgnoreCase)
            ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (origins.Count == 0 && appUri is not null)
            origins.Add(appUri.GetLeftPart(UriPartial.Authority));

        return new PasskeyConfiguration
        {
            RpId = rpId?.Trim() ?? string.Empty,
            Origins = origins
        };
    }
}
