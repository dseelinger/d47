using D47.Core.Stories;
using D47.Core.Storage;
using Xunit;

namespace D47.Core.Tests.Stories;

public sealed class ADownloadedStoryIsOfferedTests
{
    [Fact]
    public void TheCardIsListedAndItsHiddenEntryIsRead()
    {
        var folder = new DownloadedStoryFolder();
        folder.WriteIndex(StoryFixtures.Card);
        folder.WriteSealed(StoryFixtures.Secret);

        var catalog = StoryCatalog.Load(folder.Files, folder.Path);

        Assert.Equal(StoryFixtures.Card.Id, Assert.Single(catalog.Cards).Id);
        Assert.Equal(StoryFixtures.Secret.Secret, catalog.Secret(StoryFixtures.Card.Id)?.Secret);
    }

    [Theory]
    [InlineData("")]
    [InlineData(""" "format": 2,""")]
    [InlineData(""" "format": 4,""")]
    public void ACardInAnotherFormatIsNotListed(string format)
    {
        var folder = new DownloadedStoryFolder();
        folder.Files.WriteText(
            Path.Combine(folder.Path, StoryCatalog.IndexFile),
            $$"""
            [
              {{{format}} "id": "{{StoryFixtures.Id}}", "title": "Old", "genre": "Whydunit", "level": "new", "core": "kex", "blurb": "b", "inYourWords": "w" },
              { "format": 3, "id": "converted", "title": "New", "genre": "Whydunit", "level": "new", "core": "kex", "blurb": "b", "inYourWords": "w" }
            ]
            """);
        folder.WriteSealed(StoryFixtures.Secret);

        var catalog = StoryCatalog.Load(folder.Files, folder.Path);

        Assert.Equal("converted", Assert.Single(catalog.Cards).Id);
        Assert.Null(catalog.Secret(StoryFixtures.Id));
    }

    [Fact]
    public void AMissingFolderOrIndexMeansNoStories()
    {
        Assert.Empty(StoryCatalog.Load(new MemoryFileSystem(), @"C:\d47-test\no-such-folder").Cards);

        var folder = new DownloadedStoryFolder();
        Assert.Empty(StoryCatalog.Load(folder.Files, folder.Path).Cards);

        folder.Files.WriteText(Path.Combine(folder.Path, StoryCatalog.IndexFile), "{ not json");
        Assert.Empty(StoryCatalog.Load(folder.Files, folder.Path).Cards);
    }

    [Fact]
    public void ASealedFileWithNoCardIsIgnored()
    {
        var folder = new DownloadedStoryFolder();
        folder.WriteIndex(StoryFixtures.Card);
        folder.WriteSealed(StoryFixtures.Secret with { Id = "orphan" });

        var catalog = StoryCatalog.Load(folder.Files, folder.Path);

        Assert.Null(catalog.Secret("orphan"));
        Assert.Empty(catalog.Secrets);
    }
}
