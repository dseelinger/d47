using System.Globalization;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Knowledge;

public class GalNetIsSearchedByDateTests
{
    private static GalNetArticle Dated(string title, string gameDate, string published, string body = "Nothing of note.") =>
        new(title, title, [body], DateTimeOffset.Parse(published, CultureInfo.InvariantCulture), gameDate);

    private static GalNetArticle[] Years() =>
    [
        Dated("Winter", "31 DEC 3309", "2023-12-31T12:00:00Z"),
        Dated("Leap", "29 FEB 3310", "2024-02-29T12:00:00Z"),
        Dated("Early March", "01 MAR 3310", "2024-03-01T12:00:00Z", "Thargoids seen."),
        Dated("Late March", "31 MAR 3310", "2024-03-31T13:00:00Z"),
        Dated("Thargoid April", "01 APR 3310", "2024-03-31T14:00:00Z"),
        Dated("Next year", "05 JAN 3311", "2025-01-05T12:00:00Z"),
    ];

    private static Task<ToolResult> Search(GalNetArticle[] articles, string? from, string? to, string? query = null)
    {
        var archive = new GalNetArchive(@"C:\d47\data\galnet.json", new MemoryFileSystem(), NullLogger<GalNetArchive>.Instance);
        archive.Merge(articles);

        var values = new Dictionary<string, string>();

        foreach (var (name, value) in new[] { ("from", from), ("to", to), ("query", query) })
        {
            if (value is not null)
            {
                values[name] = value;
            }
        }

        return CapabilityRegistry.Build([GalNetCapability.Create(() => archive)])
            .InvokeAsync("search_galnet", new ToolArguments(values));
    }

    [Theory]
    [InlineData("3310-03", "3310-03", "Late March, 31 MAR 3310; and Early March, 01 MAR 3310")]
    [InlineData("2024-03", "2024-03", "Late March, 31 MAR 3310; and Early March, 01 MAR 3310")]
    [InlineData("3310-02-29", "3310-02", "Leap, 29 FEB 3310")]
    [InlineData("3310-04", "3310", "Thargoid April, 01 APR 3310")]
    [InlineData("3311", null, "Next year, 05 JAN 3311")]
    [InlineData(null, "2023", "Winter, 31 DEC 3309")]
    public async Task DatesAloneNameTheArticlesInTheRangeNewestFirst(string? from, string? to, string named)
    {
        var result = await Search(Years(), from, to);

        Assert.False(result.IsError);
        Assert.Equal($"On GalNet in that date range: {named}.", result.Content);
    }

    [Fact]
    public async Task ALongRangeNamesTenAndSaysTheTotal()
    {
        var articles = Enumerable.Range(1, 14)
            .Select(day => Dated($"Title{day}", $"{day:00} OCT 3312", $"2026-10-{day:00}T12:00:00Z"))
            .ToArray();

        var said = (await Search(articles, "3312-10", "3312-10")).Content;

        Assert.StartsWith("GalNet has 14 articles in that date range. The 10 newest: Title14, 14 OCT 3312; ", said);
        Assert.EndsWith("; and Title5, 05 OCT 3312.", said);
    }

    [Fact]
    public async Task WordsAndDatesRankOnlyTheArticlesInTheRange()
    {
        var said = (await Search(Years(), "3310-03", "3310-03", "thargoid")).Content;

        Assert.StartsWith("Early March, 01 MAR 3310", said);
        Assert.DoesNotContain("Thargoid April", said);
    }

    [Fact]
    public async Task WordsThatMatchNothingInTheRangeAreSaidSo() =>
        Assert.Equal(
            "No kept GalNet article in that date range matches \"anaconda\".",
            (await Search(Years(), "3310-03", "3310-03", "anaconda")).Content);

    [Theory]
    [InlineData(null)]
    [InlineData("thargoid")]
    public async Task AnEmptyRangeGivesTheOldestAndNewestDates(string? query)
    {
        var result = await Search(Years(), "3305", "3306", query);

        Assert.False(result.IsError);
        Assert.Equal(
            "No kept GalNet article falls in that date range. The oldest kept is dated 31 DEC 3309 and the newest 05 JAN 3311.",
            result.Content);
    }

    [Theory]
    [InlineData("last week")]
    [InlineData("3310-13")]
    [InlineData("3310-02-30")]
    [InlineData("0000")]
    [InlineData("3310-03-01-02")]
    public async Task ADateThatCannotBeReadIsSaidSo(string date)
    {
        var expected = $"I can't read \"{date}\" as a date. Give a year, a month as YYYY-MM or a day as YYYY-MM-DD.";

        Assert.Equal(expected, (await Search(Years(), date, null)).Content);
        Assert.Equal(expected, (await Search(Years(), null, date)).Content);
    }

    [Fact]
    public async Task ARangeThatEndsBeforeItStartsIsSaidSo() =>
        Assert.Equal("That date range ends before it starts.", (await Search(Years(), "3310-04", "2024-03")).Content);

    [Fact]
    public async Task AnArticleWithNoReadableGameDateIsPlacedByItsPublishedDay() =>
        Assert.Contains(
            "Undated",
            (await Search([Dated("Undated", "", "2024-03-10T12:00:00Z")], "3310-03-10", "3310-03-10")).Content);
}
