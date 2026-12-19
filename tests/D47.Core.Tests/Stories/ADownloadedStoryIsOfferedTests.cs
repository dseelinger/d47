using D47.Core.Storage;
using D47.Core.Stories;
using Microsoft.Extensions.Logging;
using Xunit;

namespace D47.Core.Tests.Stories;

/// <summary>The Catalogue lists the cards of written stories in the downloaded list, and plays those whose text and media file are on disk (#2938, #2940).</summary>
public sealed class ADownloadedStoryIsOfferedTests
{
    private static readonly WrittenStory Story = StoryDocument.Parse(WrittenStories.Document).Story;

    private static readonly StoryCard Card = WrittenStoryWorld.CardOf(Story);

    [Fact]
    public void TheCardIsListedAndItsStoryIsRead()
    {
        var folder = new DownloadedStoryFolder();
        folder.WriteIndex(Card);
        folder.WriteStory(Story);

        var catalog = folder.Load();

        Assert.Equal(Card.Id, Assert.Single(catalog.Cards).Id);
        Assert.True(catalog.Holds(Card.Id));
        Assert.Equal(StoryDocument.StoryJson(Story), StoryDocument.StoryJson(catalog.Written(Card.Id)!));
    }

    [Fact]
    public void AStoryWhoseMediaFileIsNotOnDiskCannotBePicked()
    {
        var folder = new DownloadedStoryFolder();
        folder.WriteIndex(Card);
        folder.WriteSealed(Story);

        var catalog = folder.Load();

        Assert.NotNull(catalog.Find(Card.Id));
        Assert.False(catalog.Holds(Card.Id));
        Assert.Null(catalog.Written(Card.Id));
    }

    [Fact]
    public void ACardOfAnyOtherFormatIsIgnored()
    {
        var folder = new DownloadedStoryFolder();
        folder.WriteIndex(Card with { Id = "old-format", Format = 0 }, Card, Card with { Id = "later-format", Format = 3 });

        Assert.Equal([Card.Id], folder.Load().Cards.Select(card => card.Id));
    }

    [Fact]
    public void ACardThatIsNotReadableDoesNotHideTheOthers()
    {
        var folder = new DownloadedStoryFolder();
        folder.WriteIndex("""[{ "id": 4 }, "text", { "format": "2" }, { "format": 2, "id": "sample-title", "title": "Sample Title", "genre": "Whydunit", "blurb": "A blurb." }]""");

        Assert.Equal("Sample Title", Assert.Single(folder.Load().Cards).Title);
    }

    [Fact]
    public void AMissingEmptyOrBrokenListIsAnEmptyCatalogue()
    {
        Assert.Empty(StoryCatalog.Load(new MemoryFileSystem(), @"C:\d47-test\no-such-folder").Cards);

        var folder = new DownloadedStoryFolder();
        Assert.Empty(folder.Load().Cards);

        folder.WriteIndex();
        Assert.Empty(folder.Load().Cards);

        folder.WriteIndex("{ not json");
        Assert.Empty(folder.Load().Cards);
    }

    [Fact]
    public void ACardWhoseFileIsNotOnDiskIsListedWithNoStory()
    {
        var folder = new DownloadedStoryFolder();
        folder.WriteIndex(Card);

        var catalog = folder.Load();

        Assert.NotNull(catalog.Find(Card.Id));
        Assert.False(catalog.Holds(Card.Id));
    }

    [Theory]
    [InlineData("not base64!")]
    [InlineData("bm90IGRlZmxhdGU=")]
    [InlineData("other")]
    [InlineData("empty")]
    public void AFileThatDoesNotHoldItsStoryIsLoggedByIdAndNotPlayed(string text)
    {
        var folder = new DownloadedStoryFolder();
        folder.WriteIndex(Card);
        folder.WriteSealed(Card.Id, text switch
        {
            "other" => WrittenStoryWorld.Sealed(Story with { Id = "other" }),
            "empty" => WrittenStoryWorld.Sealed(Story with { Chapters = [] }),
            _ => text,
        });
        folder.WriteMedia(Card.Id);
        var log = new RecordingLogger();

        Assert.False(folder.Load(log).Holds(Card.Id));
        Assert.Contains(Card.Id, Assert.Single(log.Entries, entry => entry.Level == LogLevel.Warning).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AFileWithNoCardIsIgnored()
    {
        var folder = new DownloadedStoryFolder();
        folder.WriteIndex(Card);
        folder.WriteStory(Story with { Id = "orphan" });

        Assert.False(folder.Load().Holds("orphan"));
    }
}
