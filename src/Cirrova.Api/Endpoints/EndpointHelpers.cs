namespace Cirrova.Api.Endpoints;

internal static class EndpointHelpers
{
    internal static (string? first, string? last) SplitDisplayName(string? displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName)) return (null, null);
        var parts = displayName.Trim().Split(' ', 2);
        return parts.Length == 1 ? (parts[0], null) : (parts[0], parts[1]);
    }
}
