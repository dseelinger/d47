using D47.Core.Audio;
using D47.Core.Interface;
using D47.Core.Persona;
using D47.Core.Stories;
using Xunit;

namespace D47.Core.Tests.Stories;

/// <summary>The narrator, the story's core and each cast member are separate speakers of a written story, each heard in the line's recording (#2938, #2940).</summary>
public sealed class AWrittenLineIsHeardInItsSpeakersVoiceTests
{
    private const string Commander = WrittenStoryWorld.Commander;

    private static async Task<WrittenStoryWorld> PickedAsync()
    {
        var world = new WrittenStoryWorld();
        Assert.Null(await world.PickAsync());
        return world;
    }

    private static StoryLineVoice Voice(WrittenStoryWorld world, int beat, int line) =>
        world.Director.LineVoice(Commander, world.Chapter.Adventure, beat, line)!;

    [Fact]
    public async Task TheNarratorSpeaksTheNarratorsLines()
    {
        var world = await PickedAsync();
        world.Director.Aboard = () => PersonaCatalog.Kex;

        var voice = Voice(world, -1, 0);

        Assert.Equal(VoiceRole.Narrator, voice.Role);
        Assert.Equal(new StoryRecording(world.Written.Id, world.Written.Chapters[0].OpeningLines[0].Id), voice.Recording);
    }

    [Theory]
    [InlineData("kex", VoiceRole.ShipAi)]
    [InlineData("covas", VoiceRole.Crew)]
    public async Task TheCoresLineIsItsRecordingUnderItsNameWhicheverCoreIsAboard(string aboard, VoiceRole role)
    {
        var world = await PickedAsync();
        world.Director.Aboard = () => PersonaCatalog.Resolve(aboard);

        var voice = Voice(world, -1, 2);

        Assert.Equal(role, voice.Role);
        Assert.Equal("Kex", voice.Name);
        Assert.Equal("kex", voice.Core!.Id);
        Assert.Equal(new StoryRecording(world.Written.Id, world.Written.Chapters[0].OpeningLines[2].Id), voice.Recording);
        Assert.Null(voice.Cast);
        Assert.Null(voice.Pinned);
    }

    [Fact]
    public async Task ACharacterIsOnTheCommsUntilTheirChapterBoardsThem()
    {
        var world = await PickedAsync();
        world.Director.Ship = () => new ShipSpeech("edge");

        var radio = Voice(world, -1, 1);

        Assert.Equal("Pat Sample", radio.Name);
        Assert.Equal(0.6, radio.Recording!.Link);
        Assert.Null(radio.Pinned);

        var boarded = new WrittenStoryWorld(WrittenStories.With("core: C1 starts", "pat: C1 starts"));
        Assert.Null(await boarded.PickAsync());

        Assert.Equal("Pat Sample", Voice(boarded, -1, 2).Name);
        Assert.Null(Voice(boarded, -1, 2).Recording!.Link);
    }

    [Fact]
    public async Task TheCommanderIsHeardInPersonAndIsNotACastMember()
    {
        var world = new WrittenStoryWorld(WrittenStories.WithCommander());
        Assert.Null(await world.PickAsync());

        var voice = Voice(world, -1, 1);

        Assert.Equal((VoiceRole.Crew, "Commander", "Commander"), (voice.Role, voice.Name, voice.From));
        Assert.Equal(SpeakerPictures.StoryCommander, voice.Portrait);
        Assert.Equal(new StoryRecording(world.Written.Id, world.Written.Chapters[0].OpeningLines[1].Id), voice.Recording);
        Assert.Null(voice.Picture);
        Assert.Null(voice.Cast);
        Assert.Null(voice.Pinned);
    }

    [Fact]
    public async Task TheCommandersLineMayHaveAPictureOfItsOwn()
    {
        var world = new WrittenStoryWorld(WrittenStories.WithCommander("cmdr: B1 starts\nimage: a gate"));
        Assert.Null(await world.PickAsync());

        Assert.Equal(StoryMedia.PictureName(world.Written.Id, world.Written.Chapters[0].OpeningLines[1].Picture!), Voice(world, -1, 1).Picture);
    }

    [Fact]
    public async Task ALineWithAPictureIsShownWithItsOwn()
    {
        var world = new WrittenStoryWorld(WrittenStories.With("narrator: story starts", "narrator: story starts\nimage: a gate"));
        Assert.Null(await world.PickAsync());

        Assert.Equal(StoryMedia.PictureName(world.Written.Id, world.Written.Chapters[0].OpeningLines[0].Picture!), Voice(world, -1, 0).Picture);
        Assert.Null(Voice(world, -1, 1).Picture);
    }

    [Fact]
    public async Task ALineTheStoryNoLongerHasNamesNoRecording()
    {
        var world = await PickedAsync();
        var rewritten = StoryDocument.Parse(WrittenStories.With("narrator: story starts", "narrator: story begins")).Story;
        world.Catalog = new StoryCatalog([world.Card], [rewritten]);

        Assert.Equal(string.Empty, Voice(world, -1, 0).Recording!.Line);
        Assert.Equal(rewritten.Chapters[0].OpeningLines[1].Id, Voice(world, -1, 1).Recording!.Line);
    }

    [Fact]
    public async Task ALineThatMovedInItsChapterKeepsItsRecording()
    {
        var world = await PickedAsync();
        var moved = StoryDocument.Parse(WrittenStories.With("narrator: story starts", "narrator: story begins\n\nnarrator: story starts")).Story;
        world.Catalog = new StoryCatalog([world.Card], [moved]);

        Assert.Equal(moved.Chapters[0].OpeningLines[1].Id, Voice(world, -1, 0).Recording!.Line);
    }

    [Fact]
    public void AChaptersBoardingComesAfterTheStorysAndTheBeatsOwnLines()
    {
        var story = StoryDocument.Parse(WrittenStories.Document).Story;

        Assert.Equal(2, story.Chapters[0].LinesBeforeBoarding);
        Assert.Empty(story.AboardAt(0, -1, 1));
        Assert.Equal(["pat"], story.AboardAt(0, -1, 2));
        Assert.Equal(["pat"], story.AboardAt(1, 0, 0));
        Assert.Empty(story.AboardAt(1, 1, 0));
        Assert.Empty(story.AboardAt(3, 0, 0));
    }
}
