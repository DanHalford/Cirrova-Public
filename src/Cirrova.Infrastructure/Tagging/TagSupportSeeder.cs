using System.Globalization;
using System.Reflection;
using Cirrova.Core.Models.Tagging;
using Cirrova.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Cirrova.Infrastructure.Tagging;

/// <summary>
/// Loads the embedded Microsoft tag-support reference list into <c>ResourceTypeTagSupport</c>.
/// Safe to run on every startup: missing types are inserted, Microsoft-sourced rows are updated
/// if the list has changed, and admin overrides are never touched.
/// </summary>
public static class TagSupportSeeder
{
    private const string ResourceName = "resource-type-tag-support.csv";

    /// <summary>Parses the embedded list into (lower-case type, supportsTags) pairs.</summary>
    public static IReadOnlyList<(string Type, bool SupportsTags)> LoadSeed()
    {
        using var stream = typeof(TagSupportSeeder).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{ResourceName}' not found.");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }

    public static IReadOnlyList<(string Type, bool SupportsTags)> Parse(string csv)
    {
        var result = new List<(string, bool)>();
        foreach (var raw in csv.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#' ||
                line.StartsWith("type,", StringComparison.OrdinalIgnoreCase)) continue;

            var comma = line.LastIndexOf(',');
            if (comma <= 0) continue;
            var type = line[..comma].Trim().ToLowerInvariant();
            if (!bool.TryParse(line[(comma + 1)..].Trim(), out var supports)) continue;
            result.Add((type, supports));
        }
        return result;
    }

    public static async Task SeedAsync(CirrovaDbContext db, ILogger logger, CancellationToken ct = default)
    {
        var seed = LoadSeed();
        var existing = await db.ResourceTypeTagSupport.ToDictionaryAsync(
            t => t.ArmResourceType, StringComparer.OrdinalIgnoreCase, ct);

        var now = DateTime.UtcNow;
        int added = 0, updated = 0;

        foreach (var (type, supports) in seed)
        {
            if (!existing.TryGetValue(type, out var row))
            {
                db.ResourceTypeTagSupport.Add(new ResourceTypeTagSupport
                {
                    ArmResourceType = type,
                    SupportsTags    = supports,
                    Source          = ResourceTypeTagSupport.SourceMicrosoft,
                    UpdatedAt       = now
                });
                added++;
            }
            else if (row.Source == ResourceTypeTagSupport.SourceMicrosoft && row.SupportsTags != supports)
            {
                row.SupportsTags = supports;
                row.UpdatedAt    = now;
                updated++;
            }
        }

        if (added + updated == 0) return;

        await db.SaveChangesAsync(ct);
        logger.LogInformation(
            "Tag support reference list seeded: {Added} added, {Updated} updated ({Total} entries in source).",
            added, updated, seed.Count);
    }
}
