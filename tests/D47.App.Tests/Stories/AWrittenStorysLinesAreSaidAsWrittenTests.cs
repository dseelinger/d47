using D47.App.Voice;
using D47.Core;
using D47.Core.Adventures;
using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Conversation;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Messages;
using D47.Core.Persona;
using D47.Core.Storage;
using D47.Core.Stories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests.Stories;

/// <summary>No line of a written story is reworded, each is kept under its speaker, and a character is introduced by their own first line (#2938).</summary>
[Trait("Category", "Integration")]
public sealed class AWrittenStorysLinesAreSaidAsWrittenTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 14, 12, 0, 0, TimeSpan.Zero);

    private static readonly WrittenStory Written = StoryReleaseFixture.Written with
    {
        Core = "kex",
        Cast = [new WrittenMember { Id = "pat", Name = "Pat Sample", Role = "sample mechanic", Who = "A sample person." }],
        Chapters =
        [
            StoryReleaseFixture.Written.Chapters[0] with
            {
                OpeningLines =
                [
                    new WrittenLine { Id = "a", Speaker = WrittenStory.Narrator, Text = "Narrator line." },
                    new WrittenLine { Id = "b", Speaker = WrittenStory.CoreSpeaker, Text = "Core line." },
                    new WrittenLine { Id = "c", Speaker = "pat", Text = "Cast line." },
                    new WrittenLine { Id = "d", Speaker = WrittenStory.CommanderSpeaker, Text = "Commander line." },
                ],
            },
        ],
    };

    private sealed record Built(LineWriter Writer, StoryRecords Records, StoryDirector Director, AdventureBook Book, ScriptedReplies Model, string Chapter, MessageStore Messages);

    private static async Task<Built> BuildAsync(Persona aboard)
    {
        var paths = new AppPaths(TestSurface.MemoryFolder("d47-written-lines"));
        var surface = AdventureFixture.Surface(paths);
        var stories = StoryStore.Open(Path.Combine(paths.Data, "story.json"), TestSurface.FilesFor(paths), NullLogger<StoryStore>.Instance);
        var catalog = new StoryCatalog([StoryReleaseFixture.Card], [Written]);
        var director = new StoryDirector(
            stories, surface.Book, () => catalog, (_, _) => { }, NullLogger.Instance)
        {
            Aboard = () => aboard,
            Clock = () => Now,
        };
        Assert.Null(await director.PickAsync(null, Written.Id, Now, CancellationToken.None));

        var (settings, _, _, registry, _) = TestSurface.CreateFull();
        var spend = new SpendTracker();
        var model = new ScriptedReplies("Reworded.");
        var turns = new TurnLoop(
            registry, new KeywordRouter(registry), new LlmAvailabilityState(providerConfigured: true), spend, PriceTable.Default, NullLogger<TurnLoop>.Instance, model);
        var personas = new PersonaHost();
        var gameState = new GameStateStore();
        var messages = new MessageStore(Path.Combine(paths.Data, "messages.json"), new MemoryFileSystem(), NullLogger<MessageStore>.Instance);

        static string? PictureOf(StorySpeakerShown? cast) => cast is null ? null : $"pictures/{cast.Picture}.jpg";

        var writer = new LineWriter(
            settings,
            personas,
            gameState,
            turns,
            spend,
            NullLogger.Instance,
            director,
            surface.Book,
            new NearbyFight(),
            new SceneTracker(),
            () => GameStatus.Unknown,
            _ => false,
            _ => throw new InvalidOperationException("No crew are looked up for a story line."),
            () => false,
            PictureOf);
        var records = new StoryRecords(messages, director, surface.Book, personas, gameState, PictureOf);

        return new Built(writer, records, director, surface.Book, model, stories.Current(null)!.CurrentChapter!, messages);
    }

    private static List<Announcement> Opening(Built built) =>
        [.. new AdventureCallout(built.Book) { Settle = TimeSpan.Zero }
            .Examine(new CalloutContext(Now.AddMinutes(1), false, null, GameStatus.Unknown, NavRoute.None, []))];

    [Fact]
    public async Task EveryLineIsSaidWordForWordInItsSpeakersVoice()
    {
        var built = await BuildAsync(PersonaCatalog.Covas);
        var said = new List<Announcement>();

        foreach (var line in Opening(built))
        {
            said.Add(Assert.Single(await built.Writer.WriteAsync(line)));
        }

        Assert.Equal(["Narrator line.", "Core line.", "Cast line.", "Commander line."], said.Select(line => line.Text));
        Assert.Equal([VoiceRole.Narrator, VoiceRole.Crew, VoiceRole.Crew, VoiceRole.Crew], said.Select(line => line.Voice));
        Assert.Equal([null, PersonaCatalog.Kex.Name, "Pat Sample", "Commander"], said.Select(line => line.Speaker));
        Assert.Equal([null, SpeakerPictures.Core("kex"), "pictures/the-test-story.pat.jpg", SpeakerPictures.StoryCommander], said.Select(line => line.Picture));
        Assert.Equal(["a", "b", "c", "d"], said.Select(line => line.Recording!.Line));
        Assert.All(said, line => Assert.Null(line.Pinned));
        Assert.Empty(built.Model.Requests);
    }

    [Fact]
    public async Task TheCoreAboardSaysItsLineWordForWord()
    {
        var built = await BuildAsync(PersonaCatalog.Kex);

        var said = Assert.Single(await built.Writer.WriteAsync(Opening(built)[1]));

        Assert.Equal("Core line.", said.Text);
        Assert.Equal(VoiceRole.ShipAi, said.Voice);
        Assert.Equal(new StoryRecording(Written.Id, "b"), said.Recording);
        Assert.Empty(built.Model.Requests);
    }

    [Fact]
    public async Task ACharacterIsIntroducedOnceTheirLineIsSaid()
    {
        var built = await BuildAsync(PersonaCatalog.Kex);
        var lines = Opening(built);

        built.Records.RecordAdventure(lines[0], null);
        built.Records.RecordAdventure(lines[1], null);
        Assert.DoesNotContain("pat", built.Director.Stories.Current(null)!.Introduced);

        built.Records.RecordAdventure(lines[2], null);
        Assert.Contains("pat", built.Director.Stories.Current(null)!.Introduced);

        built.Records.RecordAdventure(lines[3], null);

        var told = built.Book.Store.Find(null, built.Chapter)!.Told;
        Assert.Equal(["Narrator line.", "Core line.", "Cast line.", "Commander line."], told.Select(line => line.Text));
        Assert.Equal("Pat Sample", told[2].Speaker);
        Assert.Empty(built.Book.Standing(null, built.Chapter)!.Unsaid());
    }

    [Fact]
    public async Task TheCommandersLineIsKeptUnderTheirNameAndPutsNobodyOnTheChannel()
    {
        var built = await BuildAsync(PersonaCatalog.Kex);
        var line = Opening(built)[3];
        var said = Assert.Single(await built.Writer.WriteAsync(line));

        Assert.False(Announcer.IsChatter(said));
        Assert.Null(said.Cast);
        Assert.Null(said.Recording!.Link);

        built.Records.RecordAdventure(line, null);

        Assert.Empty(built.Director.Stories.Current(null)!.Introduced);

        var told = Assert.Single(built.Book.Store.Find(null, built.Chapter)!.Told);
        Assert.Equal(("Commander", SpeakerPictures.StoryCommander), (told.Speaker, told.Picture));

        var posted = Assert.Single(built.Messages.All);
        Assert.Equal(("Commander", SpeakerPictures.StoryCommander, null), (posted.From, posted.Picture, posted.Cast));
    }

    [Fact]
    public async Task ACharactersAnswerIsPostedToTheStoryUnderTheirNameAndPicture()
    {
        var built = await BuildAsync(PersonaCatalog.Kex);

        foreach (var line in Opening(built))
        {
            built.Records.RecordAdventure(line, null);
        }

        built.Records.RecordCastReply("pat", "Who are you?", "Pat. I fix things.", null);

        var posted = Assert.Single(built.Messages.All, message => message.Body.Contains("I fix things.", StringComparison.Ordinal));
        Assert.Equal("You: Who are you?\n\nPat. I fix things.", posted.Body);
        Assert.Equal("Pat Sample", posted.From);
        Assert.Equal("pictures/the-test-story.pat.jpg", posted.Picture);
        Assert.Equal("the-test-story.pat", posted.Cast);
        Assert.Null(posted.Recording);
    }

    [Fact]
    public async Task ANarratorsLineIsNotChatter()
    {
        var built = await BuildAsync(PersonaCatalog.Kex);
        var line = Assert.Single(await built.Writer.WriteAsync(Opening(built)[0]));

        Assert.False(Announcer.IsChatter(line));
        Assert.True(Announcer.IsChatter(line with { AsWritten = false }));
        Assert.False(Announcer.TakesPronouns(line));
    }
}
