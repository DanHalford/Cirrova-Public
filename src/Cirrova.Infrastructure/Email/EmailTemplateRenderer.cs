using System.Net;
using System.Text.RegularExpressions;

namespace Cirrova.Infrastructure.Email;

public static partial class EmailTemplateRenderer
{
    private static readonly string TemplatesPath =
        Path.Combine(AppContext.BaseDirectory, "EmailTemplates");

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

            return tokens.TryGetValue(key, out var value)
                ? WebUtility.HtmlEncode(value)
                : match.Value;
        });
    }

    [GeneratedRegex(@"\{\{(&?)(\w+)\}\}")]
    private static partial Regex PlaceholderRegex();
}
