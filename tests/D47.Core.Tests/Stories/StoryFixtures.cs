using D47.Core.Adventures;
using D47.Core.Journal;
using D47.Core.Storage;
using D47.Core.Stories;
using D47.Core.Tests.Adventures;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Stories;

/// <summary>Two written stories with the same chapters, and a director over a book and story files in memory.</summary>
internal sealed class StoryFixtures : IDisposable
{
    public const string Id = "the-test-story";

    /// <summary>A character with no line in any chapter.</summary>
    public const string DockHand = "dock-hand";

    public static readonly DateTimeOffset Now = new(2026, 9, 30, 12, 0, 0, TimeSpan.Zero);

    public static readonly WrittenStory Written = Story(Id, "The Test Story");

    public static readonly StoryCard Card = WrittenStoryWorld.CardOf(Written);

    private static readonly WrittenStory OtherWritten = Story("the-other-story", "The Other Story");

    public static readonly StoryCard Other = WrittenStoryWorld.CardOf(OtherWritten);

    public static readonly AdventureSpine DebtSpine = new() { Premise = "A debt.", Want = "To pay it.", Stake = "Whether it can be.", Turn = "It is owed to you.", Ending = "It is forgiven." };

    private readonly string _folder = Path.Combine(MemoryInstall.FakeRoot, "d47-stories", Guid.NewGuid().ToString("N"));

    public StoryFixtures(StoryCard? card = null)
    {
        Book = new AdventureBook(
            new AdventureStore(AdventuresPath, Files, NullLogger<AdventureStore>.Instance),
            NullLogger<AdventureBook>.Instance);
        Book.CatchUp([]);
        Stories = StoryStore.Open(StoryPath, Files, NullLogger<StoryStore>.Instance);
        Book.Silenced = (commander, id, at) => Stories.Find(commander, id)?.WasOffAt(at) == true;

        var catalog = card is null ? Catalog : new StoryCatalog([card, Other], [Written, OtherWritten]);

        Director = new StoryDirector(Stories, Book, () => catalog, (frontierId, text) => Backstories.Add((frontierId, text)), NullLogger.Instance)
        {
            Archive = StoryChapterArchive.Open(Files, ArchivePath, NullLogger<StoryChapterArchive>.Instance),
            Galaxy = () => new StoryGalaxy { Positioned = true },
            Game = () => Loaded(1_000),
            Clock = () => Clock,
        };
    }

    /// <summary>A catalog of both stories.</summary>
    public static StoryCatalog Catalog => new([Card, Other], [Written, OtherWritten]);

    public IFileSystem Files { get; } = new MemoryFileSystem();

    public AdventureBook Book { get; }

    public StoryStore Stories { get; }

    public StoryDirector Director { get; }

    /// <summary>The time the director reads when it starts a chapter.</summary>
    public DateTimeOffset Clock { get; set; } = Now;

    /// <summary>Every Backstory the director set, with the Commander it set it for.</summary>
    public List<(string FrontierId, string Text)> Backstories { get; } = [];

    public string StoryPath => Path.Combine(_folder, "story.json");

    public string AdventuresPath => Path.Combine(_folder, "adventures.json");

    public string ArchivePath => Path.Combine(_folder, "story-chapters.jsonl");

    private static WrittenStory Story(string id, string title)
    {
        var sample = StoryDocument.Parse(WrittenStories.Document).Story;

        return sample with
        {
            Id = id,
            Title = title,
            Cast = [.. sample.Cast, new WrittenMember { Id = DockHand, Name = "Ren", Role = "the dock hand who signs the Commander's berth", Who = "A tired dock hand, short words." }],
        };
    }

    /// <summary>
    /// A Commander in Oppi, in a ship of this type, who loaded the game with these credits, after a <c>Statistics</c> event carrying
    /// <paramref name="statistics"/> as its sections, when given.
    /// </summary>
    public static CommanderGameState Loaded(long credits, string ship = "sidewinder", string? statistics = null, string modules = "", int cargo = 0)
    {
        var state = new CommanderGameState(new CommanderIdentity("F1", "Test"));

        state.Apply(AdventureFixtures.Event(
            $$"""{ "timestamp":"{{AdventureFixtures.Stamp(Now)}}", "event":"LoadGame", "FID":"F1", "Commander":"Test", "Odyssey":true, "Ship":"{{ship}}", "ShipID":1, "Credits":{{credits}} }"""));
        state.Apply(AdventureFixtures.Event(
            $$"""{ "timestamp":"{{AdventureFixtures.Stamp(Now)}}", "event":"Loadout", "Ship":"{{ship}}", "ShipID":1, "MaxJumpRange":30.5, "CargoCapacity":{{cargo}}, "Modules":[{{modules}}] }"""));

        state.Apply(AdventureFixtures.Event(
            $$"""{ "timestamp":"{{AdventureFixtures.Stamp(Now)}}", "event":"Location", "StarSystem":"Oppi", "StarPos":[3.7,-44.6,131], "SystemAddress":3382387380970, "Docked":false }"""));

        if (statistics is not null)
        {
            state.Apply(AdventureFixtures.Event(
                $$"""{ "timestamp":"{{AdventureFixtures.Stamp(Now)}}", "event":"Statistics", {{statistics}} }"""));
        }

        return state;
    }

    /// <summary>Saves a running story picked thirty days before <see cref="Now"/> on these chapters.</summary>
    public void SaveRunning(string[] chapters, string frontierId = "F1") =>
        Stories.Save(frontierId, new Story
        {
            Id = Id,
            Title = Card.Title,
            PublicLayer = Card.Blurb,
            Format = StoryCard.WrittenFormat,
            PickedAt = Now.AddDays(-30),
            Chapters = chapters,
        });

    /// <summary>A generated chapter written at <see cref="Now"/> with the opening "Go.".</summary>
    public static Adventure GeneratedChapter(string key, string name, string? storyId, AdventureSpine? spine, params AdventureBeat[] beats) => new()
    {
        Key = key,
        Name = name,
        Source = AdventureSource.Generated,
        Written = Now,
        Spine = spine,
        Opening = "Go.",
        StoryId = storyId,
        Beats = beats,
    };

    /// <summary>Records every line owed as said, so the next objective can be reached.</summary>
    public void Settle(string frontierId, DateTimeOffset at)
    {
        foreach (var moment in Book.Drain())
        {
            Book.Told(frontierId, moment.Adventure.Key, new AdventureTold { Kind = AdventureToldKind.Beat, Text = "Told.", At = at, Beat = moment.Beat });
        }

        foreach (var key in Book.Store.For(frontierId).Select(adventure => adventure.Key).ToList())
        {
            foreach (var (beat, line) in Book.Standing(frontierId, key)?.Unsaid() ?? [])
            {
                Book.Told(frontierId, key, new AdventureTold { Kind = AdventureToldKind.Beat, Text = "Told.", At = at, Beat = beat, Line = line });
            }
        }
    }

    /// <summary>Marks every objective of a begun chapter done, a minute apart, with each line owed said.</summary>
    public void Finish(string frontierId, string key, DateTimeOffset from)
    {
        var at = from;
        Settle(frontierId, at);

        while (!Book.Standing(frontierId, key)!.IsDone)
        {
            at = at.AddMinutes(1);
            Assert.Null(Book.Step(frontierId, key, at));
            Settle(frontierId, at);
        }
    }

    public void Dispose()
    {
    }
}
