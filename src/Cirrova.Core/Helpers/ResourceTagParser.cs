namespace Cirrova.Core.Helpers;

/// <summary>
/// Normalises the tags read from Azure into the key/value pairs stored in the
/// <c>ResourceTags</c> table, and identifies tags that are hidden from display.
/// </summary>
public static class ResourceTagParser
{
    /// <summary>Maximum lengths, matching the <c>ResourceTags</c> columns (and Azure's own limits).</summary>
    public const int MaxKeyLength = 512;
    public const int MaxValueLength = 256;

    /// <summary>
    /// Prefix of Azure-internal tags (e.g. <c>hidden-link: /app-insights-resource-id</c>). They are
    /// stored like any other tag so the raw data is preserved, but are stripped from every display
    /// surface — see <see cref="IsHidden"/>.
    /// </summary>
    public const string HiddenTagPrefix = "hidden-link:";

    /// <summary>
    /// Normalises a tag dictionary. Returns an empty list for null or empty input. Keys are
    /// trimmed, duplicates (case-insensitive) keep the first occurrence, blank keys are dropped,
    /// null values become empty strings, and over-long keys/values are truncated to the column sizes.
    /// </summary>
    public static IReadOnlyList<KeyValuePair<string, string>> Normalise(IEnumerable<KeyValuePair<string, string>>? tags)
    {
        if (tags is null) return [];

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<KeyValuePair<string, string>>();

        foreach (var (rawKey, rawValue) in tags)
        {
            var key = rawKey?.Trim();
            if (string.IsNullOrEmpty(key)) continue;
            if (key.Length > MaxKeyLength) key = key[..MaxKeyLength];
            if (!seen.Add(key)) continue;

            var value = rawValue ?? string.Empty;
            if (value.Length > MaxValueLength) value = value[..MaxValueLength];
            result.Add(new KeyValuePair<string, string>(key, value));
        }

        return result;
    }

    /// <summary>True for Azure-internal tags that are stored but never displayed.</summary>
    public static bool IsHidden(string key) =>
        key.StartsWith(HiddenTagPrefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>True when a value counts as "present" for tag policy purposes (not null/blank).</summary>
    public static bool HasValue(string? value) => !string.IsNullOrWhiteSpace(value);
}
