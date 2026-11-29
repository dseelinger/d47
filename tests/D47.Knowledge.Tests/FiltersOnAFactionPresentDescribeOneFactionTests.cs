using System.Text.Json;
using D47.Core.Knowledge;
using D47.Knowledge;
using Xunit;

namespace D47.Knowledge.Tests;

/// <summary>The faction filter is one name in one presence element.</summary>
public class FiltersOnAFactionPresentDescribeOneFactionTests
{
    private static JsonElement Systems(params (string Filter, string Value)[] filters)
    {
        Assert.True(GalaxyQuery.TryParse(
            "Sol",
            filters.ToDictionary(f => f.Filter, f => f.Value, StringComparer.Ordinal),
            size: 5,
            out var query,
            out var failure), failure);

        return JsonDocument.Parse(SpanshRequest.Search(query)).RootElement.GetProperty("filters");
    }

    private static string[] Values(JsonElement filter) =>
        [.. filter.GetProperty("value").EnumerateArray().Select(value => value.GetString()!)];

    private static int Count(JsonElement filters, string key) =>
        filters.EnumerateObject().Count(property => property.Name == key);

    [Fact]
    public void AFactionWithOtherFiltersIsOneElementWithNameOnly()
    {
        var filters = Systems(("faction", "Sol Nationalists"), ("allegiance", "Federation"));

        Assert.Equal(1, Count(filters, "minor_faction_presences"));

        var element = Assert.Single(filters.GetProperty("minor_faction_presences").EnumerateArray());

        Assert.Equal(["name"], element.EnumerateObject().Select(property => property.Name));
        Assert.Equal(["Sol Nationalists"], Values(element.GetProperty("name")));
        Assert.Equal(["Federation"], Values(filters.GetProperty("allegiance")));
    }

    [Fact]
    public void AFactionAloneIsANameInTheArrayShape()
    {
        var presences = Systems(("faction", "Eurybia Blue Mafia")).GetProperty("minor_faction_presences");

        Assert.Equal(JsonValueKind.Array, presences.ValueKind);
        Assert.Equal(["Eurybia Blue Mafia"], Values(Assert.Single(presences.EnumerateArray()).GetProperty("name")));
    }
}
