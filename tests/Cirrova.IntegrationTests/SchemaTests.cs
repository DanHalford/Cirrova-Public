using Cirrova.Core.Models;
using Cirrova.Core.Models.Tagging;
using Microsoft.EntityFrameworkCore;

namespace Cirrova.IntegrationTests;

[Collection(PostgresCollection.Name)]
public class SchemaTests(PostgresFixture fixture)
{
    [IntegrationFact]
    public async Task Tag_keys_and_values_compare_case_insensitively()
    {
        var armId = $"/subscriptions/test/{Guid.NewGuid():N}";
        await using (var db = fixture.CreateContext())
        {
            db.ResourceTags.Add(new ResourceTag { ArmResourceId = armId, Key = "CostCentre", Value = "Payments" });
            await db.SaveChangesAsync();
        }

        await using (var db = fixture.CreateContext())
        {
            Assert.True(await db.ResourceTags.AnyAsync(t =>
                t.ArmResourceId == armId && t.Key == "costcentre" && t.Value == "PAYMENTS"));
        }
    }

    [IntegrationFact]
    public async Task Cost_summary_query_runs()
    {
        await using var db = fixture.CreateContext();
        db.ResourceDailyCosts.Add(new ResourceDailyCost
        {
            ResourceArmId = $"/subscriptions/test/{Guid.NewGuid():N}",
            Date          = DateOnly.FromDateTime(DateTime.UtcNow),
            Cost          = 1.5m,
            Currency      = "USD",
        });
        await db.SaveChangesAsync();

        // The cost row belongs to no tracked resource, so it is excluded; the point is that the
        // generated SQL (a UNION over every resource table) is valid PostgreSQL.
        var summaries = await db.ResourceCostSummaries.ToListAsync();
        Assert.NotNull(summaries);
    }

    [IntegrationFact]
    public async Task Data_protection_keys_table_exists()
    {
        await using var db = fixture.CreateContext();
        Assert.Equal(0, await db.DataProtectionKeys.CountAsync(k => k.FriendlyName == "missing"));
    }
}
