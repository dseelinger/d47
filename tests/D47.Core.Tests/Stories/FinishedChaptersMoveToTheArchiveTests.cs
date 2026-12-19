using D47.Core.Adventures;
using D47.Core.Stories;
using D47.Core.Tests.Adventures;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>
/// A story keeps its current chapter and the one before it in the adventure file; the rest move to the archive with
/// when their beats fired, and story chapters do not count toward the Commander's own adventures.
/// </summary>
public sealed class FinishedChaptersMoveToTheArchiveTests
{
    /// <summary>Picks the story at <see cref="StoryFixtures.Now"/> and flies it until chapter <paramref name="chapters"/> has begun, a day a chapter.</summary>
    private static async Task FlyTo(StoryFixtures fixtures, int chapters, DateTimeOffset? from = null, string id = Id)
    {
        var start = from ?? Now;

        fixtures.Clock = start;
        Assert.Null(await fixtures.Director.PickAsync("F1", id, start, CancellationToken.None));
        await Continue(fixtures, 2, chapters, start);
    }

    private static async Task Continue(StoryFixtures fixtures, int next, int last, DateTimeOffset start)
    {
        for (var number = next; number <= last; number++)
        {
            var day = start.AddDays(number - 1);

            fixtures.Finish("F1", fixtures.Stories.Current("F1")!.CurrentChapter!, day);

            fixtures.Clock = day;

            var writing = fixtures.Director.Tick("F1", day.AddHours(1));
            Assert.NotNull(writing);
            Assert.Null(await writing);
            Assert.Equal(number, fixtures.Stories.Current("F1")!.Chapters.Count);
        }
    }

    private static IReadOnlyList<string> StoryChaptersOnFile(StoryFixtures fixtures) =>
        [.. fixtures.Book.Store.For("F1").Where(adventure => adventure.StoryId is not null).Select(adventure => adventure.Key)];

    [Fact]
    public async Task WhenChapterFourBeginsTheFileHoldsThreeAndFour()
    {
        using var fixtures = new StoryFixtures();
        await FlyTo(fixtures, 4);

        var chapters = fixtures.Stories.Current("F1")!.Chapters;

        Assert.Equal([chapters[2], chapters[3]], StoryChaptersOnFile(fixtures));

        var reread = StoryChapterArchive.Open(fixtures.Files, fixtures.ArchivePath, NullLogger<StoryChapterArchive>.Instance).For("F1");

        Assert.Equal([chapters[0], chapters[1]], reread.Select(chapter => chapter.Adventure.Key));
        Assert.All(reread, chapter =>
        {
            Assert.Equal(Id, chapter.StoryId);
            Assert.Equal(Now, chapter.PickedAt);
            Assert.Equal(chapter.Adventure.Beats.Count, chapter.Fired.Count);
            Assert.Equal(chapter.Fired.Count, chapter.FiredBy.Count);
        });

        Assert.Equal(fixtures.Book.Store.Find("F1", chapters[2])!.AcceptedAt, fixtures.Book.EarliestAcceptance());
    }

    [Fact]
    public async Task AbandoningLeavesNoChapterOnFile()
    {
        using var fixtures = new StoryFixtures();
        await FlyTo(fixtures, 3);

        Assert.Null(fixtures.Director.Abandon("F1", Now.AddDays(5)));

        Assert.Empty(StoryChaptersOnFile(fixtures));
        Assert.Equal(3, fixtures.Director.Archive.For("F1").Count);
    }

    [Fact]
    public async Task AStoryPickedAgainKeepsItsChaptersApartFromTheEarlierRuns()
    {
        using var fixtures = new StoryFixtures();

        await FlyTo(fixtures, 3);

        Assert.Null(fixtures.Director.Abandon("F1", Now.AddDays(10)));
        Assert.DoesNotContain(fixtures.Book.Store.For("F1"), adventure => adventure.StoryId == Id);
        Assert.Null(await fixtures.Director.PickAsync("F1", Other.Id, Now.AddDays(10), CancellationToken.None));

        var again = Now.AddDays(20);

        fixtures.Clock = again;
        Assert.Null(await fixtures.Director.SwitchAsync("F1", Id, again, CancellationToken.None));
        await Continue(fixtures, 2, 4, again);

        var story = fixtures.Stories.Current("F1")!;

        var onFile = StoryChaptersOnFile(fixtures)
            .GroupBy(key => fixtures.Book.Store.Find("F1", key)!.StoryId!)
            .ToDictionary(group => group.Key, group => group.ToList());

        Assert.Equal(new[] { Id, Other.Id }.Order(), onFile.Keys.Order());
        Assert.Equal(story.Chapters.TakeLast(2), onFile[Id]);
        Assert.Equal(fixtures.Stories.Find("F1", Other.Id)!.Chapters, onFile[Other.Id]);
    }

    [Fact]
    public async Task ALineThatDoesNotParseIsSkipped()
    {
        using var fixtures = new StoryFixtures();
        await FlyTo(fixtures, 4);

        var lines = fixtures.Files.ReadText(fixtures.ArchivePath)!.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Equal(2, lines.Length);

        fixtures.Files.WriteLines(fixtures.ArchivePath, [lines[0], "{ not json", """{"storyId":"x"}""", lines[1]]);

        var reread = StoryChapterArchive.Open(fixtures.Files, fixtures.ArchivePath, NullLogger<StoryChapterArchive>.Instance).For("F1");

        Assert.Equal(fixtures.Stories.Current("F1")!.Chapters.Take(2), reread.Select(chapter => chapter.Adventure.Key));
    }

    [Fact]
    public void ChaptersOfAnEndedStoryLeftOnFileAreMovedAtStartup()
    {
        using var fixtures = new StoryFixtures();

        for (var number = 1; number <= 4; number++)
        {
            var key = $"first-light-{number}";

            Assert.Null(fixtures.Book.Write("F1", AdventureFixtures.LanternRoute(Now.AddDays(number)) with { Key = key, StoryId = Id }));
            Assert.Null(fixtures.Book.Abandon("F1", key, Now.AddDays(number).AddHours(1)));
        }

        fixtures.Stories.Save("F1", new Story
        {
            Id = Id,
            Title = Card.Title,
            PublicLayer = "A public card.",
            Chapters = ["first-light-4"],
            PickedAt = Now.AddDays(4),
            State = StoryState.Ended,
        });

        fixtures.Director.ArchiveChapters();

        Assert.Empty(fixtures.Book.Store.For("F1"));
        Assert.Empty(fixtures.Book.Standings("F1"));
        Assert.Equal(4, fixtures.Director.Archive.For("F1").Count);
        Assert.Equal(Now.AddDays(4), fixtures.Director.Archive.For("F1")[^1].PickedAt);
        Assert.Null(fixtures.Director.Archive.For("F1")[0].PickedAt);
    }
}
