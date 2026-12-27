using D47.Core.Audio;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Storage;
using D47.Core.Tests.Conversation;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.Core.Tests.Conversation.TurnRuns;

namespace D47.Core.Tests.Audio;

/// <summary>A thumbs down that deletes a sung song with a recorded genre asks whether to remove the genre (#3049).</summary>
public sealed class DeletingASungSongAsksAboutItsGenreTests : IDisposable
{
    private const string Own = @"C:\data\audio";
    private const string Source = @"C:\music-source";
    private const string Ledger = Source + @"\with-lyrics.tsv";
    private const string Removed = Source + @"\genres-removed.txt";
    private const string Header = "theme\tfolder\tfile\ttitle\tchorus\tvocal\tmood\tseed\tlyrics\tstyle\r\n";
    private const string Question = "Remove cowpunk from the genres?";
    private const string Deleted = "Deleted mine and moved it to the Recycle Bin.";

    private readonly LockableFiles _files = new();
    private readonly RecordingAudioSink _sink = new();
    private readonly AudioArbiter _audio;
    private readonly AmbientMusic _music;
    private readonly TurnLoop _loop;
    private readonly FakeLlmProvider _model = FakeLlmProvider.Answering("From the model.");
    private readonly SungGenres _genres;
    private string? _source = Source;
    private bool _deleteWorks = true;

    public DeletingASungSongAsksAboutItsGenreTests()
    {
        _audio = new AudioArbiter(_sink, NullLogger<AudioArbiter>.Instance).Start();
        _files.WriteBytes(
            Path.Combine(Own, "music", Situations.Supercruise, "mine.wav"), WavWriter.ToBytes(new byte[480], AudioFormat.Standard));
        _files.WriteText(Ledger, Header + Row());

        var library = CueLibrary.Load(
            null,
            new EmbeddedCueSource(typeof(CueLibrary).Assembly),
            new FolderAudioSource(Own, _files, NullLogger<FolderAudioSource>.Instance));

        _music = new AmbientMusic(_audio, () => library, new Random(7), rejects: null, _ => _deleteWorks);
        _audio.MusicFinished += _music.TrackFinished;
        _music.GameRunning(running: true);
        _music.Follow(
            new GameStatus { Flags = StatusFlags.Supercruise | StatusFlags.InMainShip, ReadAt = DateTimeOffset.UnixEpoch },
            musicTrack: null);

        _genres = new SungGenres(() => _source, _files, NullLogger<SungGenres>.Instance);
        _loop = TurnLoops.Build(
            CapabilityRegistry.Build([AudioCapability.Create(thumbsDown: () => ThumbsDown())]), _model);
    }

    public void Dispose() => _audio.Dispose();

    [Fact]
    public async Task ThePhraseEndsItsReplyWithTheQuestion()
    {
        var reply = await Say("thumbs down this track");

        Assert.StartsWith(Deleted, reply, StringComparison.Ordinal);
        Assert.EndsWith(" " + Question, reply, StringComparison.Ordinal);
        Assert.Null(_files.ReadText(Removed));
    }

    [Fact]
    public async Task YesAfterThePageButtonAddsTheGenreToTheRemovedList()
    {
        Assert.EndsWith(Question, await ThumbsDown(), StringComparison.Ordinal);

        Assert.Equal("Removed cowpunk. No new songs will use it.", await Say("yes"));
        Assert.Equal("cowpunk\n", _files.ReadText(Removed));
        Assert.Equal(0, _model.CallCount);
    }

    [Fact]
    public async Task TheGenreGoesOnALineOfItsOwn()
    {
        _files.WriteText(Removed, "sea shanty\r\nska");

        await ThumbsDown();
        await Say("yes");

        Assert.Equal("sea shanty\r\nska\ncowpunk\n", _files.ReadText(Removed));
    }

    [Fact]
    public async Task NoWritesNothingAndSaysTheGenreWasKept()
    {
        await ThumbsDown();

        Assert.Equal("Kept cowpunk.", await Say("no"));
        Assert.Null(_files.ReadText(Removed));
        Assert.Equal(0, _model.CallCount);
    }

    [Fact]
    public async Task AnythingElseClosesTheQuestionAndIsHandledAsUsual()
    {
        await ThumbsDown();

        Assert.Equal("From the model.", await Say("how far is it to Colonia"));

        await Say("yes");

        Assert.Null(_files.ReadText(Removed));
    }

    [Fact]
    public async Task AFileThatCannotBeWrittenIsSaidSo()
    {
        await ThumbsDown();
        _files.Locked = true;

        Assert.Equal("The genre cowpunk was not removed, because genres-removed.txt could not be written.", await Say("yes"));
        Assert.Null(_files.ReadText(Removed));
    }

    [Fact]
    public async Task ARunFromANearMissAsksOnlyAboutTheGenre()
    {
        _loop.CommanderId = () => "F1";
        _loop.Offers.Open(new Offer(
        [
            new OfferChoice(
                "thumbs down this track",
                new OfferTarget.RoutePhrase("thumbs down this track", Guarded: false, Said: "thumbs down that song")),
        ]));

        Assert.EndsWith(Question, await Say("yes"), StringComparison.Ordinal);
        Assert.StartsWith("Removed cowpunk.", await Say("yes"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task QuotedFieldsAndOtherColumnOrdersAreRead()
    {
        _files.WriteText(
            Ledger,
            "style\tlyrics\tfile\tfolder\ttheme\r\n"
            + "ska\t\"a \"\"quoted\"\"\tline\r\nand another\"\tother.wav\t" + Situations.Supercruise + "\tjournals\r\n"
            + "\"cowpunk\"\tla\tmine.wav\t" + Situations.Supercruise + "\tjournals\r\n");

        Assert.EndsWith(Question, await ThumbsDown(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task WithNoMusicSourceNothingIsAsked(string? source)
    {
        _source = source;

        await NothingIsAsked();
    }

    [Fact]
    public async Task WithNoLedgerNothingIsAsked()
    {
        _files.Delete(Ledger);

        await NothingIsAsked();
    }

    [Fact]
    public async Task WithALedgerThatCannotBeReadNothingIsAsked()
    {
        _files.Locked = true;

        await NothingIsAsked();
    }

    [Theory]
    [InlineData("")]
    [InlineData("theme\tfolder\tfile\r\njournals\tsupercruise\tmine.wav\r\n")]
    public async Task WithALedgerWithoutTheColumnsNothingIsAsked(string ledger)
    {
        _files.WriteText(Ledger, ledger);

        await NothingIsAsked();
    }

    [Theory]
    [InlineData("journals", Situations.Supercruise, "other.wav", "cowpunk")]
    [InlineData("journals", Situations.Docked, "mine.wav", "cowpunk")]
    [InlineData("christmas", Situations.Supercruise, "mine.wav", "carol")]
    [InlineData("journals", Situations.Supercruise, "mine.wav", "")]
    public async Task ASongWithNoRecordedGenreIsNotAskedAbout(string theme, string folder, string file, string style)
    {
        _files.WriteText(Ledger, Header + Row(theme, folder, file, style));

        await NothingIsAsked();
    }

    [Fact]
    public async Task AGenreAlreadyRemovedIsNotAskedAbout()
    {
        _files.WriteText(Removed, "ska\r\nCowpunk\r\n");

        await NothingIsAsked();
    }

    [Fact]
    public async Task ASongThatCouldNotBeDeletedIsNotAskedAbout()
    {
        _deleteWorks = false;

        Assert.StartsWith("Could not delete mine", await ThumbsDown(), StringComparison.Ordinal);
        Assert.False(_loop.Offers.IsStanding);
    }

    private async Task NothingIsAsked()
    {
        var reply = await ThumbsDown();

        Assert.StartsWith(Deleted, reply, StringComparison.Ordinal);
        Assert.DoesNotContain("genres", reply, StringComparison.Ordinal);
        Assert.False(_loop.Offers.IsStanding);
    }

    private Task<string> ThumbsDown() => _genres.ThumbsDownAsync(_music, queueLibrary: false, _loop.Offers);

    private async Task<string> Say(string input) => (await RunAsync(_loop, input)).Text;

    private static string Row(
        string theme = "journals", string folder = Situations.Supercruise, string file = "mine.wav", string style = "cowpunk") =>
        $"{theme}\t{folder}\t{file}\tMine\tla\twarm male vocal\tcalm\t1\tla\\nla\t{style}\r\n";

    /// <summary>A memory file system in which nothing can be opened or appended to while <see cref="Locked"/> is true.</summary>
    private sealed class LockableFiles : IFileSystem
    {
        private readonly MemoryFileSystem _inner = new();

        public bool Locked { get; set; }

        public FileState? Stat(string path) => _inner.Stat(path);

        public DateTime? FolderWritten(string folder) => _inner.FolderWritten(folder);

        public string? ReadText(string path) => _inner.ReadText(path);

        public byte[]? ReadBytes(string path) => _inner.ReadBytes(path);

        public Stream? OpenRead(string path) => Locked ? throw new IOException("locked") : _inner.OpenRead(path);

        public void WriteText(string path, string contents) => _inner.WriteText(path, contents);

        public void WriteBytes(string path, byte[] contents) => _inner.WriteBytes(path, contents);

        public void AppendText(string path, string contents)
        {
            if (Locked)
            {
                throw new IOException("locked");
            }

            _inner.AppendText(path, contents);
        }

        public void CreateFolder(string folder) => _inner.CreateFolder(folder);

        public void DeleteFolder(string folder) => _inner.DeleteFolder(folder);

        public void Delete(string path) => _inner.Delete(path);

        public void Copy(string from, string to) => _inner.Copy(from, to);

        public IReadOnlyList<string> Enumerate(string folder, string pattern, bool recursive = false) =>
            _inner.Enumerate(folder, pattern, recursive);
    }
}
