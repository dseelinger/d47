using D47.App.Panel;
using D47.App.Voice;
using D47.Core.Audio;
using D47.Core.Books;
using D47.Core.Storage;
using Xunit;

namespace D47.App.Tests.Books;

/// <summary>Media › Books raises a book put on the shelf, taken off it and paused by the Commander, and not a failed download or a pause d47 makes (#2981).</summary>
public sealed class TheBooksPageRaisesItsStoryActivitiesTests
{
    private const string Folder = @"C:\d47\data\books";

    private readonly List<ShelfBook> _added = [];

    private readonly List<ShelfBook> _removed = [];

    private int _paused;

    private BooksHost Host(BookRig rig)
    {
        var host = new BooksHost(
            rig.Shelf,
            rig.Player,
            () => rig.Settings,
            change => rig.Settings = change(rig.Settings),
            _ => true,
            (_, _) => Task.FromResult(VoiceCatalogue.Silent),
            rig.BookFiles,
            downloads: rig.Downloads);
        host.BookAdded += _added.Add;
        host.BookRemoved += _removed.Add;
        host.CommanderPaused += () => _paused++;
        return host;
    }

    [Fact]
    public void ABookNewToTheShelfIsAddedOnceAndTakingItOffRemovesIt()
    {
        var rig = BookRig.OnShelf(new MemoryFileSystem(), Folder);
        var host = Host(rig);
        var file = new BookFile("The Night Watch.txt", BookRig.Book);

        Assert.True(host.AddAndRead(file, out _));
        Assert.True(host.AddAndRead(file, out _));

        Assert.Equal("The Night Watch", Assert.Single(_added).Title);
        Assert.Empty(_removed);

        Assert.True(host.TakeOff(BookRig.Source));
        Assert.False(host.TakeOff(BookRig.Source));

        Assert.Equal("The Night Watch", Assert.Single(_removed).Title);
    }

    [Fact]
    public async Task AProjectGutenbergBookWhoseDownloadFailedIsNeitherAddedNorRemoved()
    {
        var rig = BookRig.OnShelf(new MemoryFileSystem(), Folder, mirror: new FakeGutenbergMirror());
        var host = Host(rig);
        var adding = host.AddAndReadAsync(new GutenbergBook(GutenbergText.Number, "The Night Watch", "Wellstone, H. G.", "en", [], 1, null), TestContext.Current.CancellationToken);

        rig.Settle();

        Assert.Null(await adding);
        Assert.Null(rig.Shelf.Find(BookSource.FromGutenberg(GutenbergText.Number)));
        Assert.Empty(_added);
        Assert.Empty(_removed);
    }

    [Fact]
    public void TheCommandersPauseIsRaisedAndAPushToTalkPauseIsNot()
    {
        var rig = BookRig.InMemory();
        var host = Host(rig);

        rig.Play();
        rig.Player.Pause(StoryRunPause.PushToTalk);
        Assert.Equal(0, _paused);

        rig.Player.Resume();
        rig.Settle();
        host.Pause();
        host.Pause();

        Assert.Equal(1, _paused);
        Assert.Equal(StoryRunPause.Commander, rig.Player.Now?.Pause);
    }
}
