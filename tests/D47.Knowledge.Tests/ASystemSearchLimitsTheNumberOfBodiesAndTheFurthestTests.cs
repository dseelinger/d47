using System.Text.Json;
using D47.Core.Knowledge;
using D47.Knowledge;
using Xunit;

namespace D47.Knowledge.Tests;

public class ASystemSearchLimitsTheNumberOfBodiesAndTheFurthestTests
{
    private static bool TryParse(string name, string value, out GalaxyQuery query, out string failure) =>
        GalaxyQuery.TryParse("Sol", new Dictionary<string, string> { [name] = value }, 5, out query, out failure);

    private static string Filter(string name, string value, string field)
    {
        Assert.True(TryParse(name, value, out var query, out var failure), failure);

        return JsonDocument.Parse(SpanshRequest.Search(query)).RootElement
            .GetProperty("filters").GetProperty(field).GetRawText();
    }

    /// <summary>The service answers HTTP 500 to a body_count above the 32-bit maximum.</summary>
    [Fact]
    public void TheNumberOfBodiesNeverExceedsWhatTheServiceAccepts()
    {
        Assert.Equal(
            """{"value":["2147483647","2147483647"],"comparison":"<=>"}""",
            Unescaped(Filter("bodies", "5000000000-9000000000", "body_count")));
    }

    [Fact]
    public void TheNumberOfBodiesIsAComparisonOnBodyCount()
    {
        Assert.Equal("""{"value":["10","2147483647"],"comparison":"<=>"}""", Unescaped(Filter("bodies", "10-", "body_count")));
        Assert.Equal("""{"value":["10","50"],"comparison":"<=>"}""", Unescaped(Filter("bodies", "10-50", "body_count")));
    }

    /// <summary>The service ignores the same comparison sent flat.</summary>
    [Fact]
    public void TheFurthestBodyIsAComparisonInsideBodies()
    {
        Assert.Equal(
            """{"distance_to_arrival":{"value":["20000","1000000000000"],"comparison":"<=>"}}""",
            Unescaped(Filter("furthest_body", "20000-", "bodies")));
    }

    [Theory]
    [InlineData("20000")]
    [InlineData("10-20000")]
    public void AMaximumForTheFurthestBodyIsRefusedWithTheReason(string range)
    {
        Assert.False(TryParse("furthest_body", range, out _, out var failure));
        Assert.Contains("only a minimum", failure, StringComparison.Ordinal);
        Assert.Contains("not rule out one further", failure, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(GalaxySearchKind.Stations)]
    [InlineData(GalaxySearchKind.Bodies)]
    public void OtherSearchesRefuseBoth(GalaxySearchKind kind)
    {
        foreach (var name in (string[])["bodies", "furthest_body"])
        {
            Assert.False(GalaxyCriteria.TryParse(kind, new Dictionary<string, string> { [name] = "10-" }, out _, out _));
        }
    }

    private static string Unescaped(string json) =>
        json.Replace("\\u003C", "<", StringComparison.Ordinal).Replace("\\u003E", ">", StringComparison.Ordinal);
}
