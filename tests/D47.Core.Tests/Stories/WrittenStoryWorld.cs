using System.IO.Compression;
using System.Text;
using System.Text.Json;
using D47.Core.Adventures;
using D47.Core.Callouts;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using D47.Core.Stories;
using D47.Core.Tests.Adventures;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Stories;

/// <summary>
/// A written story played through a book, a callout and a director over files in memory, with no language model: asking for one
/// fails the test. <see cref="TickAsync"/> is one turn of the app's loop, and records each line as said as the app does.
/// </summary>
internal sealed class WrittenStoryWorld
{
    public const string Commander = "F1";

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private readonly AdventureCallout _callout;

    /// <summary>With <paramref name="reopening"/>, opens that world's files as a restart would.</summary>
    public WrittenStoryWorld(string? document = null, WrittenStoryWorld? reopening = null)
    {
        Files = reopening?.Files ?? new MemoryFileSystem();
        Folder = reopening?.Folder ?? Path.Combine(MemoryInstall.FakeRoot, "d47-written", Guid.NewGuid().ToString("N"));
        Now = reopening?.Now ?? StoryFixtures.Now;
        Written = reopening?.Written ?? StoryDocument.Parse(document ?? WrittenStories.Document).Story;
        Card = CardOf(Written);
        Catalog = reopening?.Catalog ?? new StoryCatalog([Card], () => [], [Written]);

        Book = new AdventureBook(
            new AdventureStore(Path.Combine(Folder, "adventures.json"), Files, NullLogger<AdventureStore>.Instance), NullLogger<AdventureBook>.Instance);
        Stories = StoryStore.Open(Path.Combine(Folder, "story.json"), Files, NullLogger<StoryStore>.Instance);
        Book.Silenced = (commander, id, at) => Stories.Find(commander, id)?.WasOffAt(at) == true;

        if (reopening is not null)
        {
            Assert.True(Book.Store.Poll());
        }

        Book.CatchUp([]);

        Director = new StoryDirector(
            Stories,
            Book,
            () => Catalog,
            (_, _, _) => throw new InvalidOperationException("A written story asked for a chapter to be written."),
            () => null,
            text => BackstoryWrites.Add(text),
            NullLogger.Instance)
        {
            Backstory = () =>
            {
                BackstoryReads++;
                return "The Commander's own words.";
            },
            Archive = StoryChapterArchive.Open(Files, Path.Combine(Folder, "story-chapters.jsonl"), NullLogger<StoryChapterArchive>.Instance),
            Game = () => State,
            Galaxy = () => Galaxy,
            Clock = () => Now,
        };

        _callout = new AdventureCallout(Book) { Settle = TimeSpan.FromSeconds(5) };
        State.Apply(AdventureFixtures.Event(
            $$"""{ "timestamp":"{{AdventureFixtures.Stamp(Now)}}", "event":"Location", "StarSystem":"Oppi", "StarPos":[3.7,-44.6,131], "SystemAddress":3382387380970, "Docked":false }"""));
    }

    public MemoryFileSystem Files { get; }

    public string Folder { get; }

    public DateTimeOffset Now { get; set; }

    public WrittenStory Written { get; }

    public StoryCard Card { get; }

    /// <summary>What the Stories folder holds; a test replaces it as a download would.</summary>
    public StoryCatalog Catalog { get; set; }

    public AdventureBook Book { get; }

    public StoryStore Stories { get; }

    public StoryDirector Director { get; }

    public CommanderGameState State { get; } = StoryFixtures.Loaded(1_000);

    /// <summary>The galaxy search, or null for none.</summary>
    public IGalaxyService? Galaxy { get; set; } = new AdventureGeneratorTests.Galaxy { Positioned = true };

    public GameStatus Status { get; set; } = GameStatus.Unknown;

    public bool GameRunning { get; set; } = true;

    /// <summary>Whether a line yielded is recorded as said, as it is once the voice has finished with it.</summary>
    public bool Records { get; set; } = true;

    public List<Announcement> Announced { get; } = [];

    /// <summary>Every line yielded, in order.</summary>
    public IReadOnlyList<string> Said => [.. Announced.Select(line => line.Text)];

    /// <summary>Everything the director gave the Commander as a Backstory.</summary>
    public List<string> BackstoryWrites { get; } = [];

    public int BackstoryReads { get; private set; }

    public Story? Current => Stories.Current(Commander);

    public AdventureStanding Chapter => Book.Standing(Commander, Current!.CurrentChapter!)!;

    /// <summary>The card the release lists for <paramref name="story"/>.</summary>
    public static StoryCard CardOf(WrittenStory story) => JsonSerializer.Deserialize<StoryCard>(StoryDocument.CardJson(story), Web)!;

    /// <summary>The text of <paramref name="story"/>'s <c>.sealed</c> file.</summary>
    public static string Sealed(WrittenStory story)
    {
        using var packed = new MemoryStream();

        using (var deflate = new DeflateStream(packed, CompressionLevel.Optimal, leaveOpen: true))
        {
            deflate.Write(Encoding.UTF8.GetBytes(StoryDocument.StoryJson(story)));
        }

        return Convert.ToBase64String(packed.ToArray());
    }

    public Task<string?> PickAsync() => Director.PickAsync(Commander, Written.Id, Now, CancellationToken.None);

    /// <summary>Moves the clock on and runs the callouts and the director once each.</summary>
    public async Task TickAsync(TimeSpan? after = null, params JournalEvent[] events)
    {
        Now += after ?? TimeSpan.FromSeconds(10);

        foreach (var line in _callout.Examine(new CalloutContext(Now, false, State, Status, NavRoute.None, events) { GameRunning = GameRunning }).ToList())
        {
            Announced.Add(line);

            if (Records && AdventureCallout.Spoken(line.Key) is var (key, beat, index))
            {
                if (Director.LineVoice(Commander, Book.Store.Find(Commander, key)!, beat, index)?.Cast is { } cast)
                {
                    Director.Introduced(Commander, Written.Id, cast.Id);
                }

                Book.Told(Commander, key, new AdventureTold { Kind = AdventureToldKind.Beat, Text = line.Text, At = Now, Beat = beat, Line = index });
            }
        }

        if (Director.Tick(Commander, Now) is { } work)
        {
            await work;
        }
    }

    /// <summary>Lets every line owed be said, marks the objective's current step done and lets the app catch up.</summary>
    public async Task MarkDoneAsync()
    {
        while (Records && Book.IsStirring(Commander, Current!.CurrentChapter!))
        {
            await TickAsync();
        }

        Assert.Null(Director.MarkObjectiveDone(Commander, Now));
        await TickAsync();
        await TickAsync();
    }

    /// <summary>This many bounties in the journal, a second apart from now.</summary>
    public JournalEvent[] Bounties(int count) =>
    [
        .. Enumerable.Range(1, count).Select(at => AdventureFixtures.Event(
            $$"""{ "timestamp":"{{AdventureFixtures.Stamp(Now.AddSeconds(at))}}", "event":"Bounty", "Target":"sidewinder", "TotalReward":1000, "VictimFaction":"A Faction", "Rewards":[{ "Faction":"A Faction", "Reward":1000 }] }""")),
    ];

    /// <summary>Marks every step done until the story has no more.</summary>
    public async Task PlayOutAsync()
    {
        for (var step = 0; step < 50 && Current is not null; step++)
        {
            if (Chapter.IsDone)
            {
                await TickAsync();
            }
            else
            {
                await MarkDoneAsync();
            }
        }
    }
}
