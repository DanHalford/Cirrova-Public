using System.Net;
using System.Text.RegularExpressions;

namespace Cirrova.Infrastructure.Email;

public static partial class EmailTemplateRenderer
{
    private static readonly string TemplatesPath =
        Path.Combine(AppContext.BaseDirectory, "EmailTemplates");

    /// <summary>Placeholder for the base URL that template images are loaded from.</summary>
    public const string AssetBaseUrlToken = "asset_base_url";

    /// <summary>
    /// Base URL for template images (logos), normally <c>Cirrova:Platform:AppUrl</c>: the images
    /// are served from this install's <c>/images</c>. Set once at startup.
    /// </summary>
    public static string AssetBaseUrl { get; set; } = string.Empty;

    /// <summary>
    /// Renders an email template, substituting <c>{{Key}}</c> placeholders with HTML-encoded
    /// values from <paramref name="tokens"/>.
    /// </summary>
    /// <param name="rawTokens">
    /// Values for <c>{{&amp;Key}}</c> placeholders, substituted verbatim with no encoding.
    /// Only for markup the caller has built itself (repeating rows and the like) — every
    /// piece of data inside it must already have been encoded by the caller.
    /// </param>
    public static string Render(
        string templateName,
        Dictionary<string, string> tokens,
        Dictionary<string, string>? rawTokens = null)
    {
        var path = Path.Combine(TemplatesPath, templateName);
        var template = File.ReadAllText(path);

        return PlaceholderRegex().Replace(template, match =>
        {
            var isRaw = match.Groups[1].Value.Length > 0;
            var key = match.Groups[2].Value;

            if (isRaw)
                return rawTokens is not null && rawTokens.TryGetValue(key, out var raw)
                    ? raw
                    : match.Value;

            if (tokens.TryGetValue(key, out var value))
                return WebUtility.HtmlEncode(value);

            return key == AssetBaseUrlToken
                ? WebUtility.HtmlEncode(AssetBaseUrl)
                : match.Value;
        });
    }

    [GeneratedRegex(@"\{\{(&?)(\w+)\}\}")]
    private static partial Regex PlaceholderRegex();
}
