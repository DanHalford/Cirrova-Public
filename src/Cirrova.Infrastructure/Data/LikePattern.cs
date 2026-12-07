namespace Cirrova.Infrastructure.Data;

/// <summary>
/// Builds LIKE / ILIKE patterns from user input.
/// </summary>
internal static class LikePattern
{
    /// <summary>
    /// Returns a <c>%term%</c> pattern with the LIKE wildcards in <paramref name="term"/>
    /// escaped, so the term matches literally. PostgreSQL's default LIKE escape character
    /// is a backslash.
    /// </summary>
    public static string Contains(string term) => $"%{Escape(term)}%";

    private static string Escape(string term) => term
        .Replace(@"\", @"\\")
        .Replace("%", @"\%")
        .Replace("_", @"\_");
}
