using D47.Core.Adventures;
using D47.Core.Audio;
using D47.Core.Podcasts;
using D47.Core.Storage;
using D47.Core.Tests.Audio;
using D47.Core.Tests.Podcasts;
using D47.Core.Viewing;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Adventures;

/// <summary>A Commander's pause and a podcast or video added or removed are raised from the Commander's own entry points, and a pause d47 makes is not (#2981).</summary>
public sealed class AMediaChangeRaisesItsActivityTests
{
    private static readonly Uri Feed = new("https://example.test/feed.xml");

    private static readonly Uri Other = new("https://other.example.test/rss");

    private static readonly Lazy<CueLibrary> NoMusic = new(() => CueLibrary.Load(null, new EmbeddedCueSource(typeof(CueLibrary).Assembly)));

    private static readonly PodcastEpisode Episode = new(
        "e1",
        "Episode one",
        new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
        new Uri("https://cdn.example.test/e1.mp3"),
        "audio/mpeg",
        null,
        TimeSpan.FromHours(1));

    private static readonly PodcastShow Show = new("Deep Space Hour", [Episode]);

    private readonly AudioArbiter _audio = new AudioArbiter(new RecordingAudioSink(), NullLogger<AudioArbiter>.Instance).Start();

    private PodcastDesk Desk() => new(
        new PodcastPlayer(
            _audio,
            new AmbientMusic(_audio, () => NoMusic.Value),
            episode => new MusicTrack(episode.Id, () => new MemoryPcm(canSeek: true)),
            new MemoryFileSystem(),
            @"C:\d47\data\podcasts\listening.json",
            NullLogger<PodcastPlayer>.Instance,
            work => work(),
            new ManualTime()),
        () => [new CachedShow(Feed, Show)],
        () => Task.FromResult<IReadOnlyList<PodcastRefresh>>([]),
        _ => Task.FromResult(new PodcastSearchOutcome([], null)),
        feed => Task.FromResult(new PodcastRefresh(feed, Show, null)));

    [Fact]
    public void ThePodcastDesksPauseIsRaisedAndThePlayersOwnIsNot()
    {
        var desk = Desk();
        var paused = 0;
        desk.CommanderPaused += () => paused++;

        _ = desk.Play(null);
        desk.Player.Pause();
        Assert.Equal(0, paused);

        desk.Resume();
        Assert.Equal("Podcast paused.", desk.Pause());
        Assert.Equal(1, paused);

        desk.Pause();
        Assert.Equal(1, paused);

        desk.Stop();
    }

    /// <summary>Ambient music with one docked track, following the game.</summary>
    private AmbientMusic Berth()
    {
        var root = Path.Combine("C:" + Path.DirectorySeparatorChar, "d47-music");
        var files = new MemoryFileSystem();
        files.WriteBytes(
            Path.Combine(root, FolderAudioSource.MusicFolder, Situations.Docked, "berth.wav"),
            WavWriter.ToBytes(new byte[480], AudioFormat.Standard));

        var library = CueLibrary.Load(
            null,
            new EmbeddedCueSource(typeof(CueLibrary).Assembly),
            new FolderAudioSource(root, files, NullLogger<FolderAudioSource>.Instance));

        var music = new AmbientMusic(_audio, () => library, new Random(7));
        music.GameRunning(running: true);
        music.Follow(new D47.Core.Journal.GameStatus { Flags = D47.Core.Journal.StatusFlags.Docked, ReadAt = DateTimeOffset.UnixEpoch }, musicTrack: null);
        return music;
    }

    [Fact]
    public void TheMusicsPauseIsRaisedOnceAndNotWhileItWaitsForAnotherMediumOrNothingPlays()
    {
        var music = Berth();
        var paused = 0;
        music.CommanderPaused += () => paused++;

        Assert.True(music.State.Playing);
        Assert.Equal("Music paused.", music.Control(MusicAction.Pause));
        music.Control(MusicAction.Pause);
        Assert.Equal(1, paused);

        music.Control(MusicAction.Resume);
        music.Yield(MusicYield.Podcast, yielding: true);
        music.Control(MusicAction.Pause);
        Assert.Equal(1, paused);

        var silent = new AmbientMusic(_audio, () => NoMusic.Value);
        silent.CommanderPaused += () => paused++;
        silent.Control(MusicAction.Pause);

        Assert.Equal(1, paused);
    }

    [Fact]
    public void AVideoNewOnYourListIsRaisedAndOneAlreadyThereIsNot()
    {
        var files = new MemoryFileSystem();
        var store = new WatchStore(@"C:\d47\data\watch.json", files, NullLogger<WatchStore>.Instance);
        var title = new VideoTitle("blender", "sintel", "Sintel", VideoKind.ShortFilm, "CC BY 3.0", null, null, null);
        var added = new List<WatchEntry>();
        store.Added += added.Add;

        store.SavePlace("blender", "sintel", TimeSpan.FromMinutes(3), finished: false, DateTimeOffset.UnixEpoch, title);
        store.Add("blender", "sintel", DateTimeOffset.UnixEpoch, title);
        store.Add("blender", "sintel", DateTimeOffset.UnixEpoch, title);

        Assert.Equal("Sintel", Assert.Single(added).Video?.Title);

        var reloaded = new WatchStore(@"C:\d47\data\watch.json", files, NullLogger<WatchStore>.Instance);
        reloaded.Added += added.Add;
        reloaded.Load();

        Assert.Single(added);
    }

    [Fact]
    public void APodcastFeedAddedOrRemovedIsToldByItsShow()
    {
        var titles = new Dictionary<string, string> { [Feed.AbsoluteUri] = "Deep Space Hour" };
        var told = new List<(StoryActivity, string?)>();
        var feeds = new PodcastFeedActivities([Feed], feed => titles.GetValueOrDefault(feed.AbsoluteUri), (activity, show) => told.Add((activity, show)));

        feeds.FeedsAre([Feed]);
        Assert.Empty(told);

        feeds.FeedsAre([Feed, Other]);
        Assert.Empty(told);

        titles[Other.AbsoluteUri] = "Other show";
        feeds.ShowsRead();
        feeds.ShowsRead();
        feeds.FeedsAre([Other]);

        Assert.Equal([(StoryActivities.PodcastAdded, "Other show"), (StoryActivities.PodcastRemoved, "Deep Space Hour")], told);
    }

    [Fact]
    public void AFeedRemovedBeforeItsShowWasReadIsToldNeitherWay()
    {
        var told = new List<(StoryActivity, string?)>();
        var feeds = new PodcastFeedActivities([], _ => null, (activity, show) => told.Add((activity, show)));

        feeds.FeedsAre([Other]);
        feeds.FeedsAre([]);
        feeds.ShowsRead();

        Assert.Empty(told);
    }
}
