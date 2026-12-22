using D47.Core.Persona;
using D47.Core.Stories;
using Xunit;

namespace D47.Core.Tests.Stories;

/// <summary>A shelved story comes back where it was: owed the same clue, however long it was away.</summary>
public sealed class AShelvedStoryKeepsItsPlaceTests
{
    private static readonly DateTimeOffset Scan = new(2026, 9, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly Story Running = new()
    {
        Id = "a-story",
        Title = "A Story",
        PublicLayer = "-",
        PickedAt = Scan.AddDays(-1),
        BeaconScanAt = Scan,
        CluesGiven = 1,
        ClueChapter = 2,
        Chapters = ["one", "two", "three"],
    };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItsNextClueWaitsForTheSameChapter(bool paused)
    {
        var shelved = (paused ? Running.Paused(Scan.AddDays(2)) : Running).Shelved(Scan.AddDays(3));

        Assert.Equal(StoryState.Shelved, shelved.State);
        Assert.True(shelved.IsOff);
        Assert.Null(shelved.PausedAt);

        var back = shelved.Unshelved(Scan.AddDays(400));

        Assert.Equal(StoryState.Paused, back.State);
        Assert.False(back.IsOff);

        var resumed = back.Resumed();

        Assert.Null(StoryClues.Due(resumed, chapterDone: false));
        Assert.Equal(new StoryClueDue("a-story", 1), StoryClues.Due(resumed, chapterDone: true));
    }

    [Fact]
    public void AShelvedStoryIsNeitherCurrentNorHoldingCores()
    {
        var shelved = Running with { BeaconScanAt = null };

        Assert.Equal(HeldCores.All, shelved.HeldCores);

        shelved = shelved.Shelved(Scan);

        Assert.False(shelved.IsCurrent);
        Assert.True(shelved.IsCurrentOrShelved);
        Assert.Equal(HeldCores.None, shelved.HeldCores);
    }
}
