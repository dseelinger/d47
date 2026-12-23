using D47.Core.Adventures;
using D47.Core.Stories;
using D47.Core.Tests.Adventures;
using D47.Core.Tests.Conversation;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>
/// A story played straight through, every clue given as it falls due, takes one chapter for act one, one for each clue and
/// the finale's, and every stage its pacing has hands its beats to a chapter.
/// </summary>
[Trait("Category", "Integration")]
public sealed class AnUninterruptedRunTakesItsLengthInChaptersTests
{
    [Theory]
    [InlineData(1, 3, true)]
    [InlineData(2, 5, true)]
    [InlineData(4, 7, true)]
    [InlineData(5, 9, true)]
    [InlineData(7, 11, true)]
    [InlineData(8, 13, true)]
    [InlineData(14, 19, true)]
    [InlineData(1, 3, false)]
    [InlineData(2, 5, false)]
    [InlineData(4, 7, false)]
    [InlineData(5, 9, false)]
    [InlineData(7, 11, false)]
    [InlineData(8, 13, false)]
    [InlineData(14, 19, false)]
    public async Task EachClueCountTakesItsChapters(int clues, int chapters, bool beacon)
    {
        var pacing = StoryPacing.ForClues(clues)!;
        using var fixtures = new StoryFixtures(new RoundScriptedLlmProvider(), Paced(pacing), beacon ? null : Card with { Beacon = null })
        {
            Answers = ask => new AdventureOutcome(
                GeneratedChapter(
                    $"chapter-{ask.Story!.Chapter}",
                    "A Chapter",
                    Id,
                    DebtSpine,
                    AdventureFixtures.Beat("Arrive", "setup", new AdventureTrigger { Kind = TriggerKind.Arrive, System = "Sol", SystemAddress = 10477373803 }, "You arrive.")),
                null,
                null,
                []),
        };

        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));

        var given = 0;

        for (var step = 0; step < 200 && fixtures.Stories.Current("F1") is { } story; step++)
        {
            var key = story.CurrentChapter!;

            if (story.AwaitsBeacon)
            {
                fixtures.ScanBeacon("F1", BeaconAddress, Now);
            }

            if (fixtures.Book.Standing("F1", key) is { IsDone: false })
            {
                fixtures.Book.Quiet("F1", key);
                Assert.Null(fixtures.Book.Step("F1", key, Now));
            }

            if (fixtures.Director.ClueDue("F1") is { } due)
            {
                if (!due.Finale)
                {
                    Assert.Null(fixtures.Director.Tick("F1", Now));
                }

                Assert.Equal(given++, due.Index);
                fixtures.Director.ClueGiven("F1", due);
            }

            if (fixtures.Director.Tick("F1", Now) is { } work)
            {
                Assert.Null(await work);
            }
        }

        var finished = fixtures.Stories.Find("F1", Id)!;

        Assert.Equal(StoryState.Finished, finished.State);
        Assert.Equal(chapters, finished.Chapters.Count);
        Assert.Equal(chapters, fixtures.Asks.Count);
        Assert.Equal(chapters, pacing.Chapters);
        Assert.Equal(pacing.Lines, given);

        var handed = fixtures.Asks.SelectMany(ask => ask.Story!.StageBeats!).Select(beat => beat.Key).ToHashSet(StringComparer.Ordinal);

        Assert.Empty(pacing.BeatKeys.Except(handed));
    }
}
