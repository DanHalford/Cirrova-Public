using Cirrova.Core.Helpers;
using Cirrova.Core.Models.Resources;
using Cirrova.Core.Models.Tagging;
using Cirrova.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Cirrova.Infrastructure.Tests;

/// <summary>
/// Checks that the LINQ shapes used by tag reporting, resource search and the cost summary
/// translate to PostgreSQL. No database is needed: <c>ToQueryString</c> only compiles the query.
/// </summary>
public class TagQueryTranslationTests
{
    private static CirrovaDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<CirrovaDbContext>()
            .UseNpgsql("Host=localhost;Database=cirrova;Username=cirrova;Password=cirrova")
            .Options);

    [Fact]
    public void Resource_tag_exists_filter_translates()
    {
        using var db = CreateContext();
        var key = "platform";
        var value = "payments";

        var sql = db.AllResources
            .Where(r => db.ResourceTags.Any(t => t.ArmResourceId == r.ArmResourceId && t.Key == key && t.Value == value))
            .Select(r => r.Name)
            .ToQueryString();

        Assert.Contains("ResourceTags", sql);
        Assert.Contains("EXISTS", sql);
    }

    [Fact]
    public void Untagged_filter_translates()
    {
        using var db = CreateContext();

        var sql = db.AllResources
            .Where(r => !db.ResourceTags.Any(t =>
                t.ArmResourceId == r.ArmResourceId && !t.Key.StartsWith(ResourceTagParser.HiddenTagPrefix)))
            .Select(r => r.Name)
            .ToQueryString();

        Assert.Contains("NOT EXISTS", sql);
        Assert.Contains("LIKE", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Budget_tag_scope_query_translates()
    {
        using var db = CreateContext();
        var tagKey = "costcentre";
        string? tagValue = null;

        var armIds = db.ResourceTags
            .Where(t => t.Key == tagKey && (tagValue == null || t.Value == tagValue) &&
                        db.AllResources.Any(r => r.ArmResourceId == t.ArmResourceId))
            .Select(t => t.ArmResourceId);
        var sql = db.ResourceDailyCosts
            .Where(c => armIds.Contains(c.ResourceArmId))
            .Select(c => c.Cost)
            .ToQueryString();

        Assert.Contains("ResourceTags", sql);
    }

    [Fact]
    public void Resource_tables_have_no_tags_column()
    {
        using var db = CreateContext();

        foreach (var entityType in db.Model.GetEntityTypes().Where(e => typeof(AzureResourceBase).IsAssignableFrom(e.ClrType)))
        {
            Assert.Null(entityType.FindProperty("Tags"));
            Assert.Null(entityType.FindProperty(nameof(AzureResourceBase.CollectedTags)));
        }
    }

    [Fact]
    public void Mandatory_tag_presence_query_with_resource_subquery_translates()
    {
        using var db = CreateContext();
        string[] keys = ["owner", "platform"];
        var resources = db.AllResources.Where(r => r.DeletedAt == null);
        var ids = resources.Select(r => r.ArmResourceId);

        var sql = db.ResourceTags
            .Where(t => keys.Contains(t.Key) && ids.Contains(t.ArmResourceId))
            .Select(t => new { t.ArmResourceId, t.Key, t.Value })
            .ToQueryString();

        Assert.Contains("ResourceTags", sql);
    }

    [Fact]
    public void Resources_by_tag_join_with_optional_cost_translates()
    {
        using var db = CreateContext();
        string[] values = ["payments"];
        var tags = db.ResourceTags.Where(t => t.Key == "platform" && values.Contains(t.Value));

        var sql = (
            from r in db.AllResources.Where(r => r.DeletedAt == null)
            join t in tags on r.ArmResourceId equals t.ArmResourceId
            join c in db.ResourceCostSummaries on r.ArmResourceId equals c.ResourceArmId into costs
            from c in costs.DefaultIfEmpty()
            select new { r.Name, t.Value, Cost = (decimal?)c.EstimatedMonthlyCost })
            .ToQueryString();

        Assert.Contains("LEFT JOIN", sql);
    }

    [Fact]
    public void Distinct_tags_for_visible_resources_translates()
    {
        using var db = CreateContext();
        var resources = db.AllResources.Where(r => r.SubscriptionId == "x");

        var sql = db.ResourceTags
            .Where(t => resources.Select(r => r.ArmResourceId).Contains(t.ArmResourceId))
            .Select(t => new { t.Key, t.Value })
            .Distinct()
            .ToQueryString();

        Assert.Contains("DISTINCT", sql);
    }

    [Fact]
    public void Missing_tag_filter_excluding_non_taggable_types_translates()
    {
        using var db = CreateContext();
        var key = "owner";

        var sql = db.AllResources
            .Where(r =>
                !db.ResourceTypeTagSupport.Any(s => !s.SupportsTags && s.ArmResourceType == r.ArmResourceType.ToLower()) &&
                !db.ResourceTags.Any(t => t.ArmResourceId == r.ArmResourceId && t.Key == key && t.Value.Trim() != ""))
            .Select(r => r.Name)
            .ToQueryString();

        Assert.Contains("ResourceTypeTagSupport", sql);
        Assert.Contains("lower(", sql, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Compliance_satisfied_pairs_query_translates()
    {
        using var db = CreateContext();
        string[] keys = ["owner"];
        string[] subs = ["s1"];
        var resources = db.AllResources.Where(r => subs.Contains(r.SubscriptionId));

        var sql = db.ResourceTags
            .Where(t => keys.Contains(t.Key) && t.Value.Trim() != "")
            .Join(resources, t => t.ArmResourceId, r => r.ArmResourceId,
                (t, r) => new { r.SubscriptionId, r.ArmResourceType, r.ArmResourceId, t.Key })
            .Distinct()
            .ToQueryString();

        Assert.Contains("DISTINCT", sql);
    }

    [Fact]
    public void Name_search_uses_ilike()
    {
        using var db = CreateContext();
        var pattern = "%web%";

        var sql = db.AllResources
            .Where(r => EF.Functions.ILike(r.Name, pattern))
            .Select(r => r.Name)
            .ToQueryString();

        Assert.Contains("ILIKE", sql);
    }

    [Fact]
    public void Cost_summary_query_covers_every_resource_table()
    {
        using var db = CreateContext();

        var sql = db.ResourceCostSummaries.Select(c => c.EstimatedMonthlyCost).ToQueryString();

        Assert.Contains("\"ResourceDailyCosts\"", sql);
        var tables = db.Model.GetEntityTypes()
            .Where(e => !e.ClrType.IsAbstract && typeof(AzureResourceBase).IsAssignableFrom(e.ClrType))
            .Select(e => e.GetTableName()!)
            .ToList();
        Assert.NotEmpty(tables);
        foreach (var table in tables)
            Assert.Contains($"FROM \"{table}\" WHERE \"DeletedAt\" IS NULL", sql);
    }

    [Fact]
    public void Tag_columns_are_case_insensitive()
    {
        using var db = CreateContext();
        var tag = db.Model.FindEntityType(typeof(ResourceTag))!;

        Assert.Equal("citext", tag.FindProperty(nameof(ResourceTag.Key))!.GetColumnType());
        Assert.Equal("citext", tag.FindProperty(nameof(ResourceTag.Value))!.GetColumnType());
    }
}
