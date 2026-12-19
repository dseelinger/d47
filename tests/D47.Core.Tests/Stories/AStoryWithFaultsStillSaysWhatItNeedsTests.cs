using System.Text.Json;
using D47.Core.Stories;
using Xunit;

namespace D47.Core.Tests.Stories;

public class AStoryWithFaultsStillSaysWhatItNeedsTests
{
    private static JsonElement Report(string document) =>
        JsonDocument.Parse(StoryDocument.Parse(document).ToReportJson()).RootElement;

    private static IEnumerable<string> Values(JsonElement list, string name) =>
        list.EnumerateArray().Select(item => item.GetProperty(name).GetString()!);

    [Fact]
    public void TheReportHasEachFaultsLineAndText()
    {
        var document = WrittenStories.With("genre: Whydunit", "genre: Western");
        var fault = Assert.Single(Report(document).GetProperty("faults").EnumerateArray());

        Assert.Equal(WrittenStories.LineOf(document, "genre: Western"), fault.GetProperty("line").GetInt32());
        Assert.StartsWith("\"Western\" is not a genre", fault.GetProperty("text").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public void TheReportHasTheStorysId() =>
        Assert.Equal(StoryDocument.Parse(WrittenStories.Document).Story.Id, Report(WrittenStories.Document).GetProperty("id").GetString());

    [Fact]
    public void TheReportHasTheFilesAndLinesOfAStoryWithAFault()
    {
        var report = Report(WrittenStories.With("genre: Whydunit", "genre: Western"));
        var built = JsonDocument.Parse(StoryDocument.AssetsJson(StoryDocument.Parse(WrittenStories.Document).Story)).RootElement;

        Assert.True(JsonElement.DeepEquals(built, report.GetProperty("assets")));

        var chapters = report.GetProperty("chapters").EnumerateArray().ToList();

        Assert.Equal(["C1", "C2", "C3", "C4"], chapters.Select(chapter => chapter.GetProperty("title").GetString()));
        Assert.Equal(
            ["story starts", "B1 starts", "C1 starts", "O1 starts", "O1 ends", "O2 starts", "O2 ends", "C1 ends"],
            Values(chapters[0].GetProperty("lines"), "text"));
        Assert.Equal(["narrator", "pat", "core"], Values(chapters[0].GetProperty("lines"), "speaker").Take(3));
        Assert.Contains("a sample door", chapters[3].ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void ALineSaidTwiceIsInTheReportTwice()
    {
        var report = Report(WrittenStories.With("core: C2 ends", "core: C2 starts"));

        Assert.Equal(2, Values(report.GetProperty("chapters")[1].GetProperty("lines"), "text").Count(text => text == "C2 starts"));
    }

    [Fact]
    public void NotesAndCommentsAreNotInTheReport() =>
        Assert.DoesNotContain("PRIVATE", StoryDocument.Parse(WrittenStories.Document).ToReportJson(), StringComparison.Ordinal);

    [Theory]
    [InlineData("a sample\n  coat", "two sample\nships", "a sample coat", "two sample ships")]
    [InlineData("<what they look like; optional>", "<what the cover shows; optional>", null, null)]
    public void TheReportSaysWhatTheCastAndTheCoverLookLikeOnceFilledIn(string looks, string cover, string? looksSaid, string? coverSaid)
    {
        var report = Report(WrittenStories.With("genre: Whydunit", $"genre: Whydunit\ncover: {cover}")
            .Replace("link: 0.6", $"looks: {looks}\nlink: 0.6", StringComparison.Ordinal));

        Assert.Equal(coverSaid, report.TryGetProperty("cover", out var words) ? words.GetString() : null);
        Assert.Equal(looksSaid, report.GetProperty("cast")[0].TryGetProperty("looks", out words) ? words.GetString() : null);
    }

    [Fact]
    public void ACharacterWithNoIdYetIsNotAskedForAPortrait()
    {
        var report = Report(WrittenStories.With("### pat", "### <cast-id>"));

        Assert.Empty(report.GetProperty("cast").EnumerateArray());
        Assert.Empty(report.GetProperty("assets").GetProperty("portraits").EnumerateArray());
    }
}
