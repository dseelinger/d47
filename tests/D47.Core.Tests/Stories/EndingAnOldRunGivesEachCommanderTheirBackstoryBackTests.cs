using D47.Core.Adventures;
using D47.Core.Storage;
using D47.Core.Stories;
using D47.Core.Tests.Adventures;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>A run of the old form had replaced its Commander's Backstory; ending it puts back the one kept beside their stories.</summary>
public sealed class EndingAnOldRunGivesEachCommanderTheirBackstoryBackTests
{
    private const string Path = "/stories/story.json";

    private readonly MemoryFileSystem _files = new();
    private readonly List<(string FrontierId, string Text)> _set = [];

    private StoryDirector Director()
    {
        var book = new AdventureBook(
            new AdventureStore("/stories/adventures.json", _files, NullLogger<AdventureStore>.Instance),
            NullLogger<AdventureBook>.Instance);

        return new StoryDirector(
            StoryStore.Open(Path, _files, NullLogger<StoryStore>.Instance),
            book,
            () => StoryFixtures.Catalog,
            (frontierId, text) => _set.Add((frontierId, text)),
            NullLogger.Instance);
    }

    private static string Run(string state = "running", string extra = "") =>
        $$"""{ "id": "the-old-story", "title": "The Old Story", "publicLayer": "-", "state": "{{state}}", "pickedAt": "2026-09-01T12:00:00+00:00"{{extra}} }""";

    private static string Commander(string frontierId, string story, string? backstory) =>
        $$"""{ "frontierId": "{{frontierId}}", {{(backstory is null ? "" : $"\"defaultBackstory\": \"{backstory}\", ")}}"stories": [ {{story}} ] }""";

    private void OnFile(params string[] commanders) =>
        _files.WriteText(Path, $$"""{ "commanders": [ {{string.Join(", ", commanders)}} ] }""");

    [Fact]
    public void EveryCommanderGetsTheirOwnBackOnce()
    {
        OnFile(Commander("F1", Run(), "I haul freight."), Commander("F2", Run("paused"), "I map the black."));

        Assert.Equal(2, Director().EndUnwritten(Now));
        Assert.Equal([("F1", "I haul freight."), ("F2", "I map the black.")], _set.Order());

        // The next start reads the file the first one wrote.
        Assert.Equal(0, Director().EndUnwritten(Now));
        Assert.Equal(2, _set.Count);
    }

    [Fact]
    public void ACommanderWhoHadNoneIsLeftWithNone()
    {
        OnFile(Commander("F1", Run(), null));

        Director().EndUnwritten(Now);

        Assert.Equal([("F1", "")], _set);
    }

    [Fact]
    public void TheBackstoryAnEarlierVersionKeptOnTheRunIsGivenBack()
    {
        OnFile(Commander("F1", Run(extra: """, "backstoryBefore": "I haul freight." """), null));

        Director().EndUnwritten(Now);

        Assert.Equal([("F1", "I haul freight.")], _set);
    }

    /// <summary>Switching a run off, shelving it or finishing it gave the Commander's own Backstory back at the time.</summary>
    [Theory]
    [InlineData("shelved", "")]
    [InlineData("finished", "")]
    [InlineData("abandoned", "")]
    [InlineData("running", """, "offSpans": [ { "from": "2026-09-05T12:00:00+00:00" } ]""")]
    [InlineData("running", """, "format": 2""")]
    public void ARunThatNoLongerHasTheBackstoryChangesNothing(string state, string extra)
    {
        OnFile(Commander("F1", Run(state, extra), "I haul freight."));

        Director().EndUnwritten(Now);

        Assert.Empty(_set);
    }

    [Fact]
    public void ErasingAnOldRunGivesTheBackstoryBack()
    {
        OnFile(Commander("F1", Run(), "I haul freight."), Commander("F2", Run(), "I map the black."));

        Director().ForgetErased("F1", Now);

        Assert.Equal([("F1", "I haul freight.")], _set);
    }
}
