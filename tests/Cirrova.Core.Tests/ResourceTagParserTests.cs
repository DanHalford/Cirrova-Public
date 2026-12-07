using Cirrova.Core.Helpers;

namespace Cirrova.Core.Tests;

public class ResourceTagParserTests
{
    private static KeyValuePair<string, string> Tag(string key, string value) => new(key, value);

    [Fact]
    public void Normalise_returns_empty_for_null_or_empty()
    {
        Assert.Empty(ResourceTagParser.Normalise(null));
        Assert.Empty(ResourceTagParser.Normalise([]));
    }

    [Fact]
    public void Normalise_returns_key_value_pairs()
    {
        var tags = ResourceTagParser.Normalise([Tag("owner", "dan@example.com"), Tag("platform", "payments")]);

        Assert.Equal(2, tags.Count);
        Assert.Contains(Tag("owner", "dan@example.com"), tags);
        Assert.Contains(Tag("platform", "payments"), tags);
    }

    [Fact]
    public void Normalise_keeps_hidden_link_tags()
    {
        var tags = ResourceTagParser.Normalise([Tag("hidden-link:/app-insights-resource-id", "x"), Tag("env", "prod")]);

        Assert.Equal(2, tags.Count);
        Assert.Contains(tags, t => t.Key == "hidden-link:/app-insights-resource-id");
    }

    [Fact]
    public void Normalise_keeps_first_of_case_insensitive_duplicate_keys()
    {
        var tags = ResourceTagParser.Normalise([Tag("Env", "prod"), Tag("env", "dev")]);

        var only = Assert.Single(tags);
        Assert.Equal("Env", only.Key);
        Assert.Equal("prod", only.Value);
    }

    [Fact]
    public void Normalise_turns_null_values_into_empty_strings_and_drops_blank_keys()
    {
        var tags = ResourceTagParser.Normalise([Tag("owner", null!), Tag("  ", "x")]);

        var only = Assert.Single(tags);
        Assert.Equal("owner", only.Key);
        Assert.Equal(string.Empty, only.Value);
    }

    [Fact]
    public void Normalise_truncates_to_column_lengths()
    {
        var only = Assert.Single(ResourceTagParser.Normalise([Tag(new string('k', 600), new string('v', 300))]));

        Assert.Equal(ResourceTagParser.MaxKeyLength, only.Key.Length);
        Assert.Equal(ResourceTagParser.MaxValueLength, only.Value.Length);
    }

    [Theory]
    [InlineData("hidden-link:/app-insights-resource-id", true)]
    [InlineData("Hidden-Link: /a", true)]
    [InlineData("env", false)]
    [InlineData("link", false)]
    public void IsHidden_matches_hidden_link_prefix_case_insensitively(string key, bool expected) =>
        Assert.Equal(expected, ResourceTagParser.IsHidden(key));

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("  ", false)]
    [InlineData("x", true)]
    public void HasValue_treats_blank_as_missing(string? value, bool expected) =>
        Assert.Equal(expected, ResourceTagParser.HasValue(value));
}
