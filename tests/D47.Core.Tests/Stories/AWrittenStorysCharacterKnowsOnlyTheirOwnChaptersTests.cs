using D47.Core.Adventures;
using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Configuration;
using D47.Core.Conversation;
using D47.Core.Interface;
using D47.Core.Persona;
using D47.Core.Stories;
using D47.Core.Tests.Conversation;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Stories;

/// <summary>
/// A character of a written story can be talked to once a line of theirs has played, and is told only what was said and done in the
/// chapters they were in.
/// </summary>
public class AWrittenStorysCharacterKnowsOnlyTheirOwnChaptersTests
{
    private const string Commander = WrittenStoryWorld.Commander;

    private const string ShipState = "Docked at Sample Port.";

    private const string NoModel = "No language model provider is configured.";

    /// <summary>The story with no line of the character's in its third chapter, which they are not aboard for either.</summary>
    private static readonly string WithoutPatInTheThirdChapter = WrittenStories.With("pat: B2 starts", "narrator: B2 starts");

    private static (TurnLoop Loop, CastLine Line) Talking(WrittenStoryWorld world, FakeLlmProvider? provider)
    {
        var surface = TestSurface.For(new MemoryInstall());

        var line = new CastLine(
            castId => world.Director.Answering(Commander, castId),
            castId => world.Director.KnownTo(Commander, castId),
            () => ShipFacts.Unknown,
            inCockpit: castId => world.Director.CastInCockpit(Commander, castId),
            system: () => "Oppi",
            ship: () => ShipState);

        var loop = new TurnLoop(
            surface.Registry,
            surface.Router,
            new LlmAvailabilityState(providerConfigured: provider is not null),
            new SpendTracker(),
            PriceTable.Default,
            NullLogger<TurnLoop>.Instance,
            provider)
        {
            Persona = "You are the ship's AI.",
            LiveGameState = () => AdventureContext.Describe(
                world.Book.Audible(Commander, world.Now), _ => null, world.Now, world.Director.Played(Commander)),
            CommsSelected = () => OnComms.Cast("pat", "Pat Sample"),
        };

        loop.Lines.Add(line);

        return (loop, line);
    }

    /// <summary>Everything the request for <paramref name="said"/> carries.</summary>
    private static async Task<string> RequestAsync(WrittenStoryWorld world, string said = "What happened?")
    {
        var provider = FakeLlmProvider.Answering("I fix things.");
        var (loop, _) = Talking(world, provider);

        Assert.Equal("Pat Sample", Assert.Single((await OnComms.SayAsync(loop, said)).OfType<TurnEvent.Addressed>()).Name);

        return Everything(provider);
    }

    private static string Everything(FakeLlmProvider provider)
    {
        var prompt = provider.LastRequest!.Prompt;

        Assert.Empty(prompt.Tools);

        return string.Join(
            '\n',
            [
                prompt.Persona, prompt.AboutMe, prompt.Scenario, prompt.Recall, prompt.Directions, prompt.LiveGameState,
                prompt.Humor, prompt.RecentDelivery, .. prompt.History.Select(message => message.Text),
            ]);
    }

    /// <summary>A story picked, with its first chapter's opening said.</summary>
    private static async Task<WrittenStoryWorld> StartedAsync(string? document = null)
    {
        var world = new WrittenStoryWorld(document);
        await world.PickAsync();

        while (world.Book.IsStirring(Commander, world.Current!.CurrentChapter!))
        {
            await world.TickAsync();
        }

        return world;
    }

    /// <summary>Plays to the objective titled <paramref name="title"/>, with every line before it said.</summary>
    private static async Task PlayToAsync(WrittenStoryWorld world, string title)
    {
        for (var step = 0; step < 30 && (world.Chapter.IsDone || world.Chapter.CurrentBeat!.Title != title); step++)
        {
            await (world.Chapter.IsDone ? world.TickAsync() : world.MarkDoneAsync());
        }

        Assert.Equal(title, world.Chapter.CurrentBeat!.Title);

        while (world.Book.IsStirring(Commander, world.Current!.CurrentChapter!))
        {
            await world.TickAsync();
        }
    }

    [Fact]
    public async Task TheyCanBeTalkedToOnceALineOfTheirsHasPlayedAndNotBefore()
    {
        var world = new WrittenStoryWorld { Records = false };
        await world.PickAsync();

        Assert.Null(world.Director.Answering(Commander, "pat"));
        Assert.Empty(world.Director.IntroducedCast(Commander));
        Assert.Empty(world.Director.CurrentCastToPair(Commander)!.Members);

        world.Records = true;

        while (world.Current!.Introduced.Count == 0)
        {
            await world.TickAsync();
        }

        Assert.Equal("Pat Sample", world.Director.Answering(Commander, "pat")!.Name);
        Assert.Equal("Pat Sample", Assert.Single(world.Director.IntroducedCast(Commander)).Shown.Name);
        Assert.Equal("pat", Assert.Single(world.Director.CurrentCastToPair(Commander)!.Members).Id);
    }

    [Fact]
    public async Task TheCommanderCannotBeTalkedToAndIsNamedInWhatIsKnown()
    {
        var world = new WrittenStoryWorld(WrittenStories.WithCommander("cmdr: B1 starts\n\npat: B1 goes on"));
        await world.PickAsync();

        while (world.Current!.Introduced.Count == 0)
        {
            await world.TickAsync();
        }

        Assert.Contains("B1 starts", world.Said);
        Assert.Equal(["pat"], world.Current!.Introduced);
        Assert.Null(world.Director.Answering(Commander, WrittenStory.CommanderSpeaker));
        Assert.Null(world.Director.ReplyVoice(Commander, WrittenStory.CommanderSpeaker));
        Assert.Null(world.Director.CastMember(SpeakerPictures.StoryCommander));
        Assert.Null(world.Director.CastMember($"{world.Written.Id}.{WrittenStory.CommanderSpeaker}"));
        Assert.Contains("Commander: B1 starts", world.Director.KnownTo(Commander, "pat")!);
        Assert.Contains(world.Director.Played(Commander).SelectMany(part => part.Lines), line => line is { Speaker: "Commander", Text: "B1 starts" });
    }

    [Theory]
    [InlineData("narrator")]
    [InlineData("core")]
    [InlineData("kex")]
    public async Task TheNarratorAndTheCoreAreNotAmongThem(string speaker)
    {
        var world = await StartedAsync();

        Assert.Null(world.Director.Answering(Commander, speaker));
        Assert.Null(world.Director.ReplyVoice(Commander, speaker));
        Assert.DoesNotContain(world.Director.IntroducedCast(Commander), member => member.Shown.Id == speaker);
    }

    [Fact]
    public async Task TheyAreToldWhoTheyAreAndWhatWasSaidAndDoneInTheirChapters()
    {
        var world = await StartedAsync();
        await world.MarkDoneAsync();

        var request = await RequestAsync(world);

        Assert.Contains("You are Pat Sample", request, StringComparison.Ordinal);
        Assert.Contains("sample mechanic", request, StringComparison.Ordinal);
        Assert.Contains("A sample person.", request, StringComparison.Ordinal);
        Assert.Contains("Narrator: story starts", request, StringComparison.Ordinal);
        Assert.Contains("Pat Sample: B1 starts", request, StringComparison.Ordinal);
        Assert.Contains("Kex: C1 starts", request, StringComparison.Ordinal);
        Assert.Contains("Objective completed by the Commander: O1", request, StringComparison.Ordinal);
        Assert.Contains("Commander: What happened?", request, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NothingNotYetReachedIsInTheRequest()
    {
        var world = await StartedAsync();
        await PlayToAsync(world, "O2");

        var request = await RequestAsync(world);

        Assert.DoesNotContain("O2 ends", request, StringComparison.Ordinal);
        Assert.DoesNotContain("O2", request.Replace("O2 starts", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.DoesNotContain("C1 ends", request, StringComparison.Ordinal);
        Assert.DoesNotContain("C2", request, StringComparison.Ordinal);
        Assert.DoesNotContain("B2", request, StringComparison.Ordinal);
        Assert.DoesNotContain(world.Written.Title, request, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AChapterTheyWereNotInIsNotInTheRequest()
    {
        var world = await StartedAsync(WithoutPatInTheThirdChapter);
        await PlayToAsync(world, "O5");

        Assert.Contains("B2 starts", world.Said);

        var request = await RequestAsync(world);

        Assert.Contains("Objective completed by the Commander: O4", request, StringComparison.Ordinal);
        Assert.Contains("Pat Sample: B1 ends", request, StringComparison.Ordinal);
        Assert.DoesNotContain("B2 starts", request, StringComparison.Ordinal);
        Assert.DoesNotContain("O5", request, StringComparison.Ordinal);
        Assert.DoesNotContain("O6", request, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AChapterSkippedOnTheBenchIsNotKnownAndItsCharactersAreNotMet()
    {
        var world = await StartedAsync(WithoutPatInTheThirdChapter);

        Assert.Null(await world.Director.JumpToChapterAsync(Commander, 2, world.Now, TestContext.Current.CancellationToken));

        Assert.Empty(world.Current!.Introduced);
        Assert.Null(world.Director.Answering(Commander, "pat"));
        Assert.Empty(world.Director.KnownTo(Commander, "pat")!);
    }

    [Fact]
    public async Task GoingBackToAChapterForgetsWhatWasSaidInAndAfterIt()
    {
        var world = await StartedAsync();
        await PlayToAsync(world, "O3");

        var provider = FakeLlmProvider.Answering("I fix things.");
        var (loop, _) = Talking(world, provider);
        await OnComms.SayAsync(loop, "Remember the gold?");
        await OnComms.SayAsync(loop, "And now?");
        Assert.Contains("Remember the gold?", Everything(provider), StringComparison.Ordinal);

        Assert.Null(await world.Director.JumpToChapterAsync(Commander, 1, world.Now, TestContext.Current.CancellationToken));
        Assert.Equal(["pat"], world.Current!.Introduced);

        await OnComms.SayAsync(loop, "And again?");
        Assert.DoesNotContain("C2 starts", Everything(provider), StringComparison.Ordinal);
        Assert.DoesNotContain("Remember the gold?", Everything(provider), StringComparison.Ordinal);
        Assert.Contains("Commander: And again?", Everything(provider), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AboardTheyReadTheShipsStateAndOffItOnlyWhereTheCommanderIs()
    {
        var world = await StartedAsync();
        Assert.Contains(ShipState, await RequestAsync(world), StringComparison.Ordinal);

        await PlayToAsync(world, "O5");

        var off = await RequestAsync(world);
        Assert.DoesNotContain(ShipState, off, StringComparison.Ordinal);
        Assert.Contains("Oppi", off, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheReplyIsInTheVoiceChosenOrPairedAndTheLinesStayRecordings()
    {
        var world = await StartedAsync();
        var choices = new Dictionary<string, StoryVoiceChoice>();
        world.Director.Ship = () => new ShipSpeech(
            "edge", new Dictionary<string, StoryVoiceChoice> { ["sample-title.pat"] = new("edge", "paired") });
        world.Director.Choices = () => choices;

        var recorded = world.Director.LineVoice(Commander, world.Chapter.Adventure, -1, 1)!;

        Assert.Equal(("edge", "paired"), (Reply(world).Pinned!.ProviderId, Reply(world).Pinned!.VoiceId));
        Assert.Equal("sample-title.pat", Reply(world).Cast!.Picture);

        choices["sample-title.pat"] = new StoryVoiceChoice(TtsProviderCatalog.ElevenLabsId, "chosen");

        Assert.Equal((TtsProviderCatalog.ElevenLabsId, "chosen"), (Reply(world).Pinned!.ProviderId, Reply(world).Pinned!.VoiceId));
        Assert.Null(Reply(world).Recording);
        Assert.Equal(recorded, world.Director.LineVoice(Commander, world.Chapter.Adventure, -1, 1));
        Assert.Null(recorded.Pinned);
        Assert.NotNull(recorded.Recording);
    }

    [Fact]
    public async Task TheirLinkIsOnTheReplyUnlessTheyAreAboard()
    {
        var world = await StartedAsync();
        world.Director.Ship = () => new ShipSpeech("edge");

        Assert.Null(Reply(world).Pinned!.Link);

        await PlayToAsync(world, "O5");

        Assert.Equal(0.6, Reply(world).Pinned!.Link);
    }

    [Fact]
    public async Task WithNoModelTheyGiveTheRefusalAndTheStoryPlaysOn()
    {
        var world = await StartedAsync();
        var (loop, _) = Talking(world, provider: null);

        Assert.Equal(NoModel, Assert.Single((await OnComms.SayAsync(loop, "What happened?")).OfType<TurnEvent.Completed>()).Result.Text);

        await world.PlayOutAsync();
        Assert.Contains("story ends", world.Said);
    }

    [Fact]
    public async Task MeetingThemIsRaisedOnce()
    {
        var raised = 0;
        var world = new WrittenStoryWorld();
        world.Director.CastIntroduced += () => raised++;
        await world.PickAsync();
        await PlayToAsync(world, "O3");

        Assert.Equal(1, raised);
    }

    private static StoryLineVoice Reply(WrittenStoryWorld world) => world.Director.ReplyVoice(Commander, "pat")!;
}
