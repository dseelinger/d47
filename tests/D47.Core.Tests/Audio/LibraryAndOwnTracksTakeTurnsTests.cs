using D47.Core.Audio;
using D47.Core.Journal;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Audio;

/// <summary>
/// A folder with library tracks and own tracks plays one of each in turn, however many of each it holds, and a
/// library track that has played is not drawn again while another track can play.
/// </summary>
public sealed class LibraryAndOwnTracksTakeTurnsTests : IDisposable
{
    private const string Pack = @"C:\data\music-pack";
    private const string Own = @"C:\data\audio";
    private const string Docked = Situations.Docked;

    private readonly MemoryFileSystem _files = new();
    private readonly RecordingAudioSink _sink = new();
    private readonly AudioArbiter _audio;

    public LibraryAndOwnTracksTakeTurnsTests() =>
        _audio = new AudioArbiter(_sink, NullLogger<AudioArbiter>.Instance).Start();

    public void Dispose() => _audio.Dispose();

    [Fact]
    public void TwoLibraryTracksAmongFortyOwnTracksPlayEveryOtherTrack()
    {
        var library = Load(pack: ["a", "b"], own: Names("mine", 40));
        var ambience = new Ambience(new Random(3));

        var drawn = Draw(ambience, library, 12);

        for (var i = 1; i < drawn.Count; i++)
        {
            Assert.NotEqual(FromLibrary(drawn[i - 1]), FromLibrary(drawn[i]));
        }
    }

    [Fact]
    public void ALibraryTrackThatHasPlayedIsNotDrawnAgainWhileOwnTracksCanPlay()
    {
        var library = Load(pack: ["a", "b"], own: Names("mine", 6));
        var ambience = new Ambience(new Random(3));

        var drawn = Draw(ambience, library, 12, played: ambience.Spend);

        Assert.Equal(["a", "b"], drawn.Where(FromLibrary).Select(track => track.Name).Order());
    }

    [Fact]
    public void ALibraryTrackThatWasDrawnButNotPlayedComesBack()
    {
        var library = Load(pack: ["a", "b"], own: Names("mine", 6));
        var ambience = new Ambience(new Random(3));

        var drawn = Draw(ambience, library, 12);

        Assert.Equal(6, drawn.Count(FromLibrary));
    }

    [Fact]
    public void ANewLibraryTrackTakesTheNextLibraryTurn()
    {
        var ambience = new Ambience(new Random(3));
        var first = Draw(ambience, Load(pack: ["a", "b"], own: Names("mine", 6)), 6, played: ambience.Spend);
        _files.Delete(Path.Combine(Pack, Docked, "a.mp3"));

        var next = Draw(ambience, Load(pack: ["c"], own: []), 2, played: ambience.Spend, after: first[^1]);

        Assert.Equal("c", Assert.Single(next, FromLibrary).Name);
    }

    [Fact]
    public void OwnTracksKeepTheirOrderWhenTheLibraryIsReadAgain()
    {
        var names = Names("mine", 8);
        var ambience = new Ambience(new Random(3));
        var own = new List<string>();
        MusicTrack? last = null;

        while (own.Count < names.Length)
        {
            last = ambience.Draw(Docked, Load(pack: ["a", "b"], own: names), last)!;

            if (!FromLibrary(last))
            {
                own.Add(last.Name);
            }
        }

        Assert.Equal(names, own.Order());
    }

    [Fact]
    public void AFolderWithOnlyLibraryTracksRepeatsThemOnceTheyHavePlayed()
    {
        var library = Load(pack: ["a", "b"], own: []);
        var ambience = new Ambience(new Random(3));

        var drawn = Draw(ambience, library, 6, played: ambience.Spend);

        Assert.Equal(6, drawn.Count);

        for (var i = 1; i < drawn.Count; i++)
        {
            Assert.NotEqual(drawn[i - 1].Name, drawn[i].Name);
        }
    }

    [Fact]
    public void ALibraryTrackThatEndedIsNotStartedAgainWhileOwnTracksCanPlay()
    {
        var library = Load(pack: ["a", "b"], own: Names("mine", 6));
        var music = new AmbientMusic(_audio, () => library, new Random(3));
        _audio.MusicFinished += music.TrackFinished;
        music.GameRunning(running: true);
        music.Follow(new GameStatus { Flags = StatusFlags.Docked, ReadAt = DateTimeOffset.UnixEpoch }, musicTrack: null);

        for (var i = 0; i < 9; i++)
        {
            _sink.CompletePlayback(_sink.Started[^1].Id);
            _sink.CompleteCurrent();
        }

        var started = _sink.Started.Select(request => request.Name).Where(name => name is "a" or "b").ToList();
        Assert.Equal(["a", "b"], started.Order());
    }

    private static bool FromLibrary(MusicTrack track) => track.PackFolder is not null;

    private static string[] Names(string stem, int count) =>
        [.. Enumerable.Range(1, count).Select(i => $"{stem}-{i:00}")];

    private static List<MusicTrack> Draw(
        Ambience ambience, CueLibrary library, int count, Action<MusicTrack>? played = null, MusicTrack? after = null)
    {
        var drawn = new List<MusicTrack>();

        for (var i = 0; i < count; i++)
        {
            after = ambience.Draw(Docked, library, after)!;
            drawn.Add(after);
            played?.Invoke(after);
        }

        return drawn;
    }

    /// <summary>Adds the named tracks to the docked folders and reads both into a new library.</summary>
    private CueLibrary Load(string[] pack, string[] own)
    {
        foreach (var name in pack)
        {
            Add(Path.Combine(Pack, Docked, name + ".mp3"));
        }

        foreach (var name in own)
        {
            Add(Path.Combine(Own, "music", Docked, name + ".wav"));
        }

        return CueLibrary.Load(
            null,
            new EmbeddedCueSource(typeof(CueLibrary).Assembly),
            new FolderAudioSource(Pack, _files, NullLogger<FolderAudioSource>.Instance, new StubDecoder(), musicPack: true),
            new FolderAudioSource(Own, _files, NullLogger<FolderAudioSource>.Instance));
    }

    private void Add(string path) => _files.WriteBytes(path, WavWriter.ToBytes(new byte[480], AudioFormat.Standard));

    private sealed class StubDecoder : IAudioDecoder
    {
        public IReadOnlySet<string> Extensions { get; } = new HashSet<string> { ".mp3" };

        public AudioClip Decode(string path, string clipName) => throw new NotSupportedException();

        public IPcmStream Open(string path) =>
            WavReader.OpenMusic(new MemoryStream(WavWriter.ToBytes(new byte[480], AudioFormat.Standard)), "stub");

        public IPcmStream Open(Stream source) => throw new NotSupportedException();
    }
}
