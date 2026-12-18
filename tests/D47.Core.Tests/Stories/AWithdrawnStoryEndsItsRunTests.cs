using D47.Core.Persona;
using D47.Core.Stories;
using D47.Core.Tests.Conversation;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>A run whose story is no longer published ends, says so once, and keeps its record.</summary>
public sealed class AWithdrawnStoryEndsItsRunTests
{
    private static StoryFixtures Fixtures(StoryCard? card = null) => new(new RoundScriptedLlmProvider([]), card: card);

    private static Story Run(string id, StoryState state = StoryState.Running, int format = 0) => new()
    {
        Id = id,
        Title = id == Id ? Card.Title : Other.Title,
        PublicLayer = Card.Describe(),
        Format = format,
        State = state,
        PickedAt = Now.AddDays(-30),
        Chapters = ["chapter-one"],
    };

    [Fact]
    public void EveryOldFormatRunThatCanStillBePlayedIsEnded()
    {
        using var fixtures = Fixtures();
        fixtures.Stories.Save("F1", Run(Id));
        fixtures.Stories.Save("F1", Run(Other.Id, StoryState.Shelved));
        fixtures.Stories.Save("F2", Run(Id, StoryState.Paused));
        fixtures.Stories.Save("F3", Run(Id) with { OffSpans = [new StoryOffSpan(Now.AddDays(-5), null)] });

        Assert.Equal(4, fixtures.Director.EndUnwritten(Now));

        foreach (var (_, run) in fixtures.Stories.All())
        {
            Assert.Equal(StoryState.Ended, run.State);
            Assert.True(run.Withdrawn);
            Assert.Equal(Now, run.StoppedAt);
            Assert.Equal(["chapter-one"], run.Chapters);
        }

        Assert.Equal(0, fixtures.Director.EndUnwritten(Now));
    }

    [Fact]
    public void AWrittenRunAndAFinishedRunAreLeftAlone()
    {
        using var fixtures = Fixtures();
        fixtures.Stories.Save("F1", Run(Id, format: StoryCard.WrittenFormat));
        fixtures.Stories.Save("F2", Run(Id, StoryState.Finished));

        Assert.Equal(0, fixtures.Director.EndUnwritten(Now));
        Assert.Equal(StoryState.Running, fixtures.Stories.Current("F1")!.State);
        Assert.Equal(StoryState.Finished, fixtures.Stories.Find("F2", Id)!.State);
    }

    [Fact]
    public void ItsGuardianCoresAreAvailableAgain()
    {
        using var fixtures = Fixtures();
        fixtures.Stories.Save("F1", Run(Id));

        Assert.Equal(HeldCores.All, fixtures.Stories.Current("F1")!.HeldCores);

        fixtures.Director.EndUnwritten(Now);

        Assert.Null(fixtures.Stories.Current("F1"));
        Assert.Equal(HeldCores.None, fixtures.Stories.Find("F1", Id)!.HeldCores);
    }

    [Fact]
    public void TheBackstoryFromBeforeThePickComesBack()
    {
        using var fixtures = Fixtures();
        fixtures.Stories.SetDefaultBackstory("F1", "Before");
        fixtures.Backstory = Card.InYourWords;
        fixtures.Stories.Save("F1", Run(Id));

        fixtures.Director.EndUnwritten(Now);

        Assert.Equal("Before", fixtures.Backstory);
    }

    [Fact]
    public void OnlyTheCurrentStoryIsPostedAsAMessage()
    {
        using var fixtures = Fixtures();
        var posted = new List<(string Title, string Message)>();
        fixtures.Director.Withdrew += (title, message) => posted.Add((title, message));
        fixtures.Stories.Save("F1", Run(Id));
        fixtures.Stories.Save("F1", Run(Other.Id, StoryState.Shelved));

        fixtures.Director.EndUnwritten(Now);
        fixtures.Director.EndUnwritten(Now);

        Assert.Equal([(Card.Title, "This story was withdrawn, so it has ended.")], posted);
    }

    [Fact]
    public void ARunWhoseStoryIsNotOnTheFetchedListIsEnded()
    {
        using var fixtures = Fixtures();
        fixtures.Stories.Save("F1", Run(Id, format: StoryCard.WrittenFormat));
        fixtures.Stories.Save("F1", Run(Other.Id, StoryState.Shelved, StoryCard.WrittenFormat));

        Assert.Equal(1, fixtures.Director.EndUnlisted([Id], Now));
        Assert.Equal(StoryState.Running, fixtures.Stories.Current("F1")!.State);
        Assert.Equal(StoryState.Ended, fixtures.Stories.Find("F1", Other.Id)!.State);
        Assert.True(fixtures.Stories.Find("F1", Other.Id)!.Withdrawn);
    }

    [Fact]
    public void AnUnpublishedStoryIsNeverEndedByTheList()
    {
        using var fixtures = Fixtures(Card with { Unpublished = true });
        fixtures.Stories.Save("F1", Run(Id, format: StoryCard.WrittenFormat));

        Assert.Equal(0, fixtures.Director.EndUnlisted([], Now));
        Assert.Equal(StoryState.Running, fixtures.Stories.Current("F1")!.State);
    }
}
