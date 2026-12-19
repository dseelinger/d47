using D47.Core.Adventures;
using D47.Core.Journal;
using D47.Core.Persona;
using D47.Core.Stories;
using D47.Core.Tests.Adventures;
using Xunit;

namespace D47.Core.Tests.Stories;

/// <summary>A written story's chapters are played in order from its file, with no language model (#2938).</summary>
public sealed class AWrittenStoryPlaysFromItsFileTests
{
    private const string Commander = WrittenStoryWorld.Commander;

    [Fact]
    public async Task EveryLineIsSaidOnceInTheOrderTheFileHasThem()
    {
        var world = new WrittenStoryWorld();

        Assert.Null(await world.PickAsync());
        await world.TickAsync();
        Assert.Equal(["story starts", "B1 starts", "C1 starts", "O1 starts"], world.Said);

        await world.PlayOutAsync();

        Assert.Equal(StoryDocument.LinesOf(world.Written).Select(line => line.Text), world.Said);
        Assert.All(world.Announced, line => Assert.True(line.AsWritten));
        Assert.Equal(StoryState.Finished, world.Stories.Runs(Commander).Single().State);
        Assert.Equal(4, world.Stories.Runs(Commander).Single().Chapters.Count);
    }

    [Fact]
    public async Task TheNextChapterStartsAsSoonAsTheOneBeforeItIsDone()
    {
        var world = new WrittenStoryWorld();
        await world.PickAsync();
        await world.TickAsync();
        await world.MarkDoneAsync();
        Assert.Equal("C1", world.Chapter.Adventure.Name);

        Assert.Null(world.Director.MarkObjectiveDone(Commander, world.Now));
        await world.TickAsync(TimeSpan.FromMilliseconds(100));

        Assert.Equal("C2", world.Chapter.Adventure.Name);
        Assert.True(world.Chapter.Adventure.IsActive);
    }

    [Fact]
    public async Task AChapterWithNoLinesSaysNothing()
    {
        var world = new WrittenStoryWorld();
        await world.PickAsync();

        while (world.Current is not { Chapters.Count: 4 })
        {
            await world.MarkDoneAsync();
        }

        var before = world.Said.Count;
        await world.TickAsync();

        Assert.Equal("C4", world.Chapter.Adventure.Name);
        Assert.Equal(before, world.Said.Count);
        Assert.DoesNotContain(world.Said, line => line.Contains("begins", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AChaptersLinesWaitForTheLastOfTheChapterBeforeIt()
    {
        var world = new WrittenStoryWorld(WrittenStories.With("do: footfall\ncount: 1\nwhy: O2", "do: bounty\ncount: 1\nwhy: O2")) { Records = false };
        await world.PickAsync();

        await world.TickAsync(TimeSpan.FromSeconds(6), world.Bounties(4));
        Assert.Equal(["story starts", "B1 starts", "C1 starts", "O1 starts"], world.Said);

        await world.TickAsync();
        await world.TickAsync();

        Assert.Equal(["story starts", "B1 starts", "C1 starts", "O1 starts", "O1 ends", "O2 starts", "O2 ends", "C1 ends", "C2 starts"], world.Said);
    }

    [Fact]
    public async Task ALineWaitsOutDanger()
    {
        var world = new WrittenStoryWorld();
        await world.PickAsync();
        world.Status = new GameStatus { ReadAt = world.Now, Flags = StatusFlags.InDanger };
        await world.TickAsync();
        Assert.Empty(world.Said);

        world.Status = new GameStatus { ReadAt = world.Now };
        await world.TickAsync();
        Assert.Equal(4, world.Said.Count);
    }

    [Fact]
    public async Task AfterARestartTheFirstLineNotYetSaidIsNext()
    {
        var world = new WrittenStoryWorld();
        await world.PickAsync();
        await world.TickAsync();
        world.Records = false;
        Assert.Null(world.Director.MarkObjectiveDone(Commander, world.Now));
        await world.TickAsync();
        Assert.Equal(6, world.Said.Count);

        var again = new WrittenStoryWorld(reopening: world);
        await again.TickAsync();

        Assert.Equal(["O1 ends", "O2 starts"], again.Said);
    }

    [Fact]
    public async Task ALineThatIsNeverRecordedIsSaidThreeTimesAndDoesNotBlockMarkDone()
    {
        var world = new WrittenStoryWorld { Records = false };
        await world.PickAsync();

        for (var minute = 0; minute < 60; minute++)
        {
            await world.TickAsync(TimeSpan.FromMinutes(1));
        }

        Assert.Equal(3, world.Said.Count(line => line == "story starts"));
        Assert.Null(world.Director.MarkObjectiveDone(Commander, world.Now));
    }

    [Fact]
    public async Task TheStoryFinishesOnlyOnceItsLastLinesAreSaid()
    {
        var world = new WrittenStoryWorld();
        await world.PickAsync();

        while (world.Current is not { Chapters.Count: 4 })
        {
            await world.MarkDoneAsync();
        }

        world.Records = false;
        await world.MarkDoneAsync();
        Assert.Equal(StoryState.Running, world.Current!.State);

        var again = new WrittenStoryWorld(reopening: world);
        await again.TickAsync();
        Assert.Equal(["O6 ends", "B2 ends", "story ends"], again.Said);
        await again.TickAsync();
        Assert.Null(again.Current);
    }

    [Fact]
    public async Task TheObjectivesAreTheFilesWhateverTheCommanderFlies()
    {
        var world = new WrittenStoryWorld();
        await world.PickAsync();

        var beats = world.Chapter.Adventure.Beats;

        Assert.Equal(["O1", "O2"], beats.Select(beat => beat.Title));
        Assert.Equal(3, beats[0].Steps.Single().Trigger.Count);
        Assert.Equal("O1 why", beats[0].Steps.Single().Reason);
    }

    [Fact]
    public async Task AStationIsFoundWhenItsChapterStarts()
    {
        var world = new WrittenStoryWorld();
        await world.PickAsync();
        await world.MarkDoneAsync();
        await world.MarkDoneAsync();

        var dock = world.Chapter.Adventure.Beats[1].Steps[1].Trigger;

        Assert.Equal(TriggerKind.Dock, dock.Kind);
        Assert.Equal("Lantern Dock", dock.Station);
        Assert.Equal(1001, dock.MarketId);
    }

    [Fact]
    public async Task AFailedStationSearchStopsTheChapterSaysWhyAndIsTriedAgainOnRequest()
    {
        var galaxy = new AdventureGeneratorTests.Galaxy { Positioned = true, WideStationsUnavailable = true };
        var world = new WrittenStoryWorld { Galaxy = galaxy };
        await world.PickAsync();
        await world.MarkDoneAsync();
        await world.MarkDoneAsync();
        await world.TickAsync();

        Assert.Single(world.Current!.Chapters);
        Assert.True(world.Director.WriteFailed(Commander));
        Assert.Equal("The search for a station near Oppi failed: The station search reported a server error.", world.Director.NotStarted(Commander));
        Assert.Single(galaxy.StationQueries);

        galaxy.WideStationsUnavailable = false;
        Assert.Null(await world.Director.WriteNextAsync(Commander, world.Now, CancellationToken.None));

        Assert.Equal("C2", world.Chapter.Adventure.Name);
        Assert.Null(world.Director.NotStarted(Commander));
    }

    [Fact]
    public async Task OnlyAChapterThatFindsAStationNeedsTheGalaxySearch()
    {
        var world = new WrittenStoryWorld { Galaxy = null };

        Assert.Null(await world.PickAsync());
        await world.MarkDoneAsync();
        await world.MarkDoneAsync();

        Assert.Equal(StoryDirector.NoStationSearch, world.Director.NotStarted(Commander));
    }

    [Fact]
    public async Task AStoryWhoseFileIsMissingWaitsAndGoesOnOnceItLands()
    {
        var world = new WrittenStoryWorld();
        await world.PickAsync();
        var whole = world.Catalog;
        world.Catalog = new StoryCatalog([world.Card], () => []);
        await world.MarkDoneAsync();
        await world.MarkDoneAsync();

        Assert.Equal(StoryDirector.NoStoryFile, world.Director.NotStarted(Commander));
        Assert.Equal(4, world.Current!.ChapterCount);

        world.Catalog = whole;
        await world.TickAsync();
        Assert.Equal("C2", world.Chapter.Adventure.Name);
    }

    [Fact]
    public async Task AStoryWithNoFileCannotBePicked()
    {
        var world = new WrittenStoryWorld();
        world.Catalog = new StoryCatalog([world.Card], () => []);

        Assert.Equal(StoryDirector.NoStoryFile, await world.PickAsync());
        Assert.Null(world.Current);
    }

    [Fact]
    public async Task TheBackstoryIsNeitherReadNorWritten()
    {
        var world = new WrittenStoryWorld();
        await world.PickAsync();
        await world.TickAsync();
        Assert.Null(world.Director.SetOn(Commander, on: false, world.Now));
        Assert.Null(world.Director.SetOn(Commander, on: true, world.Now));
        Assert.Null(world.Director.ShelveCurrent(Commander, world.Now));
        Assert.Null(await world.PickAsync());
        Assert.Null(world.Director.Abandon(Commander, world.Now));
        Assert.Null(await world.PickAsync());
        await world.PlayOutAsync();

        Assert.Equal(0, world.BackstoryReads);
        Assert.Empty(world.BackstoryWrites);
    }

    [Fact]
    public async Task AShelvedStoryGoesOnFromWhereItWas()
    {
        var world = new WrittenStoryWorld();
        await world.PickAsync();
        await world.TickAsync();
        await world.MarkDoneAsync();
        Assert.Null(world.Director.ShelveCurrent(Commander, world.Now));
        var said = world.Said.Count;
        await world.TickAsync();
        Assert.Equal(said, world.Said.Count);

        Assert.Null(await world.PickAsync());
        await world.TickAsync();

        Assert.Equal(StoryState.Running, world.Current!.State);
        Assert.Equal("O2", world.Chapter.CurrentBeat!.Title);
        Assert.Equal(said, world.Said.Count);
    }

    [Fact]
    public async Task AVoiceThatIsNotReadyNeverStopsItBeingPickedOrResumed()
    {
        var world = new WrittenStoryWorld();
        world.Director.VoicesHere = () => new CastVoicesHere(Kokoro: false, Chatterbox: false, OwnRecording: false) { HasKey = _ => false };
        world.Director.Ship = () => new ShipSpeech("edge");
        world.Director.VoicesNotReady += (_, message) => Assert.Fail(message);

        Assert.Empty(world.Director.VoicesMissing(world.Written.Id));
        Assert.Null(await world.PickAsync());
        await world.TickAsync(TimeSpan.FromMinutes(5));
        Assert.Equal(StoryState.Running, world.Current!.State);

        Assert.Null(world.Director.ShelveCurrent(Commander, world.Now));
        Assert.Null(await world.PickAsync());
        await world.TickAsync(TimeSpan.FromMinutes(5));
        Assert.Equal(StoryState.Running, world.Current!.State);
    }

    [Fact]
    public async Task NoGuardianCoreIsKeptFromTheCommander()
    {
        var world = new WrittenStoryWorld();
        await world.PickAsync();

        while (world.Current is { } story)
        {
            Assert.Equal(HeldCores.None, story.HeldCores);
            await (world.Chapter.IsDone ? world.TickAsync() : world.MarkDoneAsync());
        }
    }

    [Fact]
    public async Task EveryRequestToChangeAnObjectiveIsAnsweredThatTheyAreFixed()
    {
        const string Fixed = "This story's objectives are fixed. Say mark this objective done to move on.";
        var world = new WrittenStoryWorld();
        await world.PickAsync();

        Assert.Equal(Fixed, await world.Director.RefuseBeatAsync(Commander, CancellationToken.None));
        Assert.Equal(Fixed, world.Director.RewriteChapter(Commander, world.Now));
        Assert.Equal(Fixed, (await world.Director.ProposeDetourAsync(Commander, "a bounty instead", null, CancellationToken.None)).Refusal);
        Assert.Equal(Fixed, world.Director.SetDetour(Commander, new AdventureTrigger { Kind = TriggerKind.Bounty, Count = 1 }, "A bounty", "a bounty", world.Now));
        Assert.Null(world.Director.RefusableBeat(Commander));
        Assert.Null(world.Director.ChangeableBeat(Commander));
        Assert.Equal("O1", world.Chapter.CurrentBeat!.Title);
    }

    [Fact]
    public async Task ItOwesNoClueReactionNudgeOrConversation()
    {
        var world = new WrittenStoryWorld();
        await world.PickAsync();
        await world.TickAsync();
        world.Director.Introduced(Commander, world.Written.Id, "pat");
        world.Now += TimeSpan.FromDays(400);

        Assert.Null(world.Director.ClueDue(Commander, world.Now));
        Assert.Null(world.Director.ReactionWindow(Commander));
        Assert.Empty(world.Director.IntroducedCast(Commander));
        Assert.Null(world.Director.Answering(Commander, "pat"));

        var said = world.Said.Count;
        await world.TickAsync();
        Assert.Equal(said, world.Said.Count);
    }

    [Fact]
    public async Task ThePublicLayerIsTheTitleGenreTaglineAndBlurb()
    {
        var world = new WrittenStoryWorld();
        await world.PickAsync();

        Assert.Equal(
            "Sample Title\nWhydunit\nOne sample sentence.\n\nThe sample blurb runs on.\n\nIts second paragraph.",
            world.Current!.PublicLayer);
        Assert.Null(world.Director.HiddenBrief(Commander));
        Assert.Null(world.Director.MissionExcerpt(Commander));
    }

    [Fact]
    public async Task TheRecapHoldsOnlyWhatWasSaidAndTheObjective()
    {
        var world = new WrittenStoryWorld();
        await world.PickAsync();
        await world.TickAsync();
        await world.MarkDoneAsync();

        var played = world.Director.Played(Commander);

        Assert.Equal(
            [(null, "story starts"), ("Pat Sample", "B1 starts"), ("Kex", "C1 starts"), (null, "O1 starts"), (null, "O1 ends"), (null, "O2 starts")],
            played.SelectMany(part => part.Lines).Select(line => (line.Speaker, line.Text)));

        var recap = world.Director.Recap(Commander)!;
        Assert.Equal("Sample Title", recap.Title);
        Assert.Null(recap.Backstory);
        Assert.Equal(["Chapter 1, C1", "O1"], recap.Fired.Select(part => part.Title));
    }

    [Fact]
    public async Task TheGoalSaysTheChapterAndTheObjective()
    {
        var world = new WrittenStoryWorld();
        await world.PickAsync();
        await world.MarkDoneAsync();
        await world.MarkDoneAsync();

        var goal = D47.Core.Goals.StoryGoal.Of(world.Stories.Runs(Commander), key => world.Book.Standing(Commander, key))!;

        Assert.StartsWith("Chapter 2 of 4. ", goal.Note, StringComparison.Ordinal);
        Assert.Equal((1, 4), ((int)goal.Have!, (int)goal.Need!));
    }
}
