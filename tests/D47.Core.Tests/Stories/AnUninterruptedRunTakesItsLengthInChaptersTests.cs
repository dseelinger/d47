using D47.Core.Adventures;
using D47.Core.Stories;
using D47.Core.Tests.Adventures;
using D47.Core.Tests.Conversation;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>
/// A story played straight through, every clue given as it falls due, takes one chapter for act one, one for each clue and
/// the finale's, and every stage its length has hands its beats to a chapter.
/// </summary>
[Trait("Category", "Integration")]
public sealed class AnUninterruptedRunTakesItsLengthInChaptersTests
{
    [Theory]
    [InlineData("3-days", 3)]
    [InlineData("1-week", 5)]
    [InlineData("2-weeks", 7)]
    [InlineData("1-month", 9)]
    [InlineData("3-months", 11)]
    [InlineData("6-months", 13)]
    [InlineData("1-year", 19)]
    public async Task EachLengthTakesItsCount(string length, int chapters)
    {
        var pacing = StoryPacing.Find(length)!;
        using var fixtures = new StoryFixtures(new RoundScriptedLlmProvider(), card: Card with { Length = length })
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

            if (story.BeaconScanAt is null)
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
