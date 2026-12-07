using Cirrova.Infrastructure.Tagging;

namespace Cirrova.Infrastructure.Tests;

public class TagSupportSeederTests
{
    [Fact]
    public void Embedded_seed_loads_with_lowercase_unique_types()
    {
        var seed = TagSupportSeeder.LoadSeed();

        Assert.True(seed.Count > 1000);
        Assert.All(seed, s => Assert.Equal(s.Type.ToLowerInvariant(), s.Type));
        Assert.Equal(seed.Count, seed.Select(s => s.Type).Distinct().Count());
    }

    [Theory]
    [InlineData("microsoft.compute/virtualmachines", true)]
    [InlineData("microsoft.storage/storageaccounts", true)]
    [InlineData("microsoft.compute/virtualmachinescalesets/virtualmachines", false)]
    public void Embedded_seed_matches_microsoft_list_for_known_types(string type, bool supportsTags)
    {
        var entry = TagSupportSeeder.LoadSeed().Single(s => s.Type == type);

        Assert.Equal(supportsTags, entry.SupportsTags);
    }

    [Fact]
    public void Parse_skips_comments_header_and_malformed_lines()
    {
        var parsed = TagSupportSeeder.Parse("# comment\ntype,supportsTags\nMicrosoft.A/B,true\r\nbroken\nmicrosoft.c/d,maybe\nmicrosoft.e/f,false\n");

        Assert.Equal(2, parsed.Count);
        Assert.Contains(("microsoft.a/b", true), parsed);
        Assert.Contains(("microsoft.e/f", false), parsed);
    }
}
