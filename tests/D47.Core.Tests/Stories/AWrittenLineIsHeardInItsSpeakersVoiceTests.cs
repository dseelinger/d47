using D47.Core.Audio;
using D47.Core.Interface;
using D47.Core.Persona;
using D47.Core.Stories;
using Xunit;

namespace D47.Core.Tests.Stories;

/// <summary>The narrator, the story's core and each cast member are separate speakers of a written story (#2938).</summary>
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

        Assert.Equal(VoiceRole.Narrator, Voice(world, -1, 0).Role);
    }

    [Fact]
    public async Task TheCoreSpeaksAsTheShipWhileItIsAboard()
    {
        var world = await PickedAsync();
        world.Director.Aboard = () => PersonaCatalog.Kex;

        Assert.Equal(VoiceRole.ShipAi, Voice(world, -1, 2).Role);
    }

    [Fact]
    public async Task TheCoreSpeaksInItsOwnVoiceWhileAnotherIsAboard()
    {
        var world = await PickedAsync();
        world.Director.Aboard = () => PersonaCatalog.Covas;
        world.Director.CoreVoice = core => new PinnedVoice("edge", "voice of " + core);

        var voice = Voice(world, -1, 2);

        Assert.Equal(VoiceRole.Crew, voice.Role);
        Assert.Equal("voice of kex", voice.Pinned!.VoiceId);
        Assert.Equal("Kex", voice.Name);
        Assert.Null(voice.Cast);
    }

    [Fact]
    public async Task ACharacterIsOnTheCommsUntilTheirChapterBoardsThem()
    {
        var world = await PickedAsync();
        world.Director.Ship = () => new ShipSpeech("edge");

        var radio = Voice(world, -1, 1);

        Assert.Equal("Pat Sample", radio.Name);
        Assert.Equal(0.6, radio.Pinned!.Link);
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

    [Fact]
    public async Task NobodyIntroducesACharacter()
    {
        var world = await PickedAsync();
        await world.PlayOutAsync();

        Assert.DoesNotContain(world.Said, line => line.Contains("sample mechanic", StringComparison.Ordinal));
        Assert.Null(world.Director.Introduction(Commander, "pat"));
    }
}
