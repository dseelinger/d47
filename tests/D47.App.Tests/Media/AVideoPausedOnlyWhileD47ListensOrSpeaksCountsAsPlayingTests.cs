using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Media;
using D47.App.Panel;
using D47.Core.Audio;
using D47.Core.Books;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Conversation;
using D47.Core.Interface;
using D47.Core.Modules;
using D47.Core.Podcasts;
using D47.Core.Storage;
using D47.Core.Viewing;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests.Media;

/// <summary>
/// A video paused only while D47 listens or speaks counts as playing for the voice commands, the media keys, the flyout
/// and the player's button, so a pause asked for then outlasts it (#3062).
/// </summary>
[Trait("Category", "Integration")]
public sealed class AVideoPausedOnlyWhileD47ListensOrSpeaksCountsAsPlayingTests : IDisposable
{
    private static readonly string Clip = Path.Combine(AppContext.BaseDirectory, "Fixtures", "video", "clip.mp4");

    private static readonly VideoTitle Title =
        new(WatchHost.FileSource, Clip, "clip.mp4", VideoKind.Other, string.Empty, null, new Uri(Clip, UriKind.Absolute), null);

    private static readonly Lazy<bool> Decodes = new(() =>
    {
        using var frames = VideoFrames.Open(Clip);
        return frames is not null;
    });

    private readonly PulledSink _sink = new();
    private readonly AudioArbiter _audio;
    private readonly WatchHost _host;
    private readonly WatchDesk _desk;
    private ModuleMediaNow? _module;

    public AVideoPausedOnlyWhileD47ListensOrSpeaksCountsAsPlayingTests()
    {
        var (settings, _, _) = TestSurface.Create();
        var files = new MemoryFileSystem();
        _audio = new AudioArbiter(_sink, NullLogger<AudioArbiter>.Instance).Start();
        _host = new WatchHost(
            new VideoPlayback(_audio, background: work => work()),
            new WatchStore("data/watch.json", files, NullLogger<WatchStore>.Instance),
            settings,
            files,
            readSubtitles: (_, _) => Task.FromResult<string?>(null),
            background: work => work());
        _desk = new WatchDesk(
            () => [],
            () => [],
            (_, _) => Task.FromResult(VideoPage.Empty),
            title => _host.Play(title),
            () => _host.Now,
            _host.Pause,
            _host.Resume,
            by => _host.Video.Skip(by),
            _ => { });
    }

    public void Dispose()
    {
        _host.Video.Stop();
        _host.Dispose();
        _sink.Dispose();
    }

    private void Play()
    {
        if (!Decodes.Value)
        {
            Assert.Skip("Media Foundation cannot decode the fixture here.");
        }

        Assert.True(_host.Play(Title));

        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);

        while (_host.Video.State is null or VideoState.Opening)
        {
            Assert.True(DateTime.UtcNow < deadline, "Timed out waiting until the clip opened.");
            Thread.Sleep(10);
        }

        Assert.NotEqual(VideoState.Failed, _host.Video.State);
    }

    /// <summary>Pauses the video as D47 does when it starts to listen or speak.</summary>
    private void D47Starts(VideoPause reason)
    {
        if (reason == VideoPause.PushToTalk)
        {
            _audio.TurnInFlight = true;
            _host.Video.Pause(VideoPause.PushToTalk);
        }
        else
        {
            _audio.Enqueue(new AudioRequest { Channel = AudioChannel.Speech, Clip = new AudioClip("reply", new byte[960], AudioFormat.Standard) });
        }

        Assert.Equal(reason, _host.Video.PausedFor);
    }

    private void D47Finishes(VideoPause reason)
    {
        if (reason == VideoPause.PushToTalk)
        {
            _audio.TurnInFlight = false;
            _host.Video.Settled();
        }
        else
        {
            _sink.Finish(_sink.Started.Last().Id);
        }
    }

    private MediaOwner Owner() => MediaOwners.Of(null, null, null, () => _desk, () => _module);

    /// <summary>Says <paramref name="phrase"/> through the keyword router and returns the reply.</summary>
    private async Task<string> Say(string phrase)
    {
        var registry = CapabilityRegistry.Build([WatchCapability.Create(() => _desk, takesBare: () => Owner() == MediaOwner.Video)]);
        var match = new KeywordRouter(registry).MatchToolCommand(phrase);
        Assert.NotNull(match);

        return (await registry.InvokeAsync(match.ToolName, match.Arguments, TestContext.Current.CancellationToken, ToolCaller.Commander)).Content;
    }

    [Theory]
    [InlineData("pause the video")]
    [InlineData("pause")]
    public async Task APauseSaidOverPushToTalkOutlastsTheTurn(string phrase)
    {
        Play();
        D47Starts(VideoPause.PushToTalk);

        Assert.Equal("Paused.", await Say(phrase));

        D47Finishes(VideoPause.PushToTalk);

        Assert.Equal(VideoPause.Commander, _host.Video.PausedFor);
        Assert.Equal(VideoState.Paused, _host.Video.State);
        Assert.Equal("The video is already paused.", await Say(phrase));
    }

    [Fact]
    public async Task TheMediaPauseKeyWhileD47SpeaksOutlastsTheLine()
    {
        Play();
        D47Starts(VideoPause.Speaking);
        var targets = new Targets(_host, _desk);

        Assert.Equal("Paused.", await MediaKeys.Press(Owner(), MediaKey.Pause, targets)!);

        D47Finishes(VideoPause.Speaking);

        Assert.Equal(VideoPause.Commander, _host.Video.PausedFor);
        Assert.Equal(MediaFlyoutStatus.Paused, MediaKeys.Flyout(Owner(), targets).Status);
    }

    [Theory]
    [InlineData(VideoPause.PushToTalk)]
    [InlineData(VideoPause.Speaking)]
    public async Task TheFlyoutShowsPlayingAndTheVideoPlaysOnByItself(VideoPause reason)
    {
        Play();
        D47Starts(reason);

        Assert.Equal(MediaFlyoutStatus.Playing, MediaKeys.Flyout(Owner(), new Targets(_host, _desk)).Status);
        Assert.Equal("The video is already playing.", await Say("resume the video"));

        D47Finishes(reason);

        Assert.Equal(VideoPause.None, _host.Video.PausedFor);
        Assert.NotEqual(VideoState.Paused, _host.Video.State);
    }

    [Theory]
    [InlineData(VideoPause.PushToTalk)]
    [InlineData(VideoPause.Speaking)]
    public void ItTakesTheKeysBeforeAModule(VideoPause reason)
    {
        Play();
        _module = new ModuleMediaNow(new ModuleMediaItem("reader", "Reader", "Emma", null, false, 1), false);
        D47Starts(reason);

        Assert.Equal(MediaOwner.Video, Owner());
    }

    [Fact]
    public async Task AfterStopTheVideoIsAlreadyPaused()
    {
        Play();
        _audio.Silence();
        _audio.TurnInFlight = true;
        _host.Video.Pause(VideoPause.PushToTalk);

        Assert.Equal(VideoPause.Interrupted, _host.Video.PausedFor);
        Assert.Equal("The video is already paused.", await Say("pause the video"));
    }

    [AvaloniaTheory]
    [InlineData(VideoPause.PushToTalk, false)]
    [InlineData(VideoPause.PushToTalk, true)]
    [InlineData(VideoPause.Speaking, false)]
    [InlineData(VideoPause.Speaking, true)]
    public void ThePlayersButtonReadsPauseAndPausesTheVideo(VideoPause reason, bool fullScreen)
    {
        Play();
        var panel = new PanelView { DataContext = new PanelViewModel() };
        panel.EnableMedia(watch: _host);
        var window = new Window { Content = panel, Width = 1280, Height = 810 };
        window.Show();

        void Tick()
        {
            Dispatcher.UIThread.RunJobs();
            panel.TickMedia();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
        }

        try
        {
            panel.Tab = PanelTab.Media;
            Assert.True(WatchPage.OpenPlayer(panel.Nav, _host, Title, false));
            Tick();

            if (fullScreen)
            {
                _host.SetFullScreen(true);
                Tick();
            }

            D47Starts(reason);
            Tick();

            var button = panel.GetVisualDescendants().OfType<Button>()
                .Single(found => found.Name == (fullScreen ? "VideoFullPlay" : VideoPlayerPage.PlayName));
            Assert.Equal("PAUSE", button.Content);

            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            D47Finishes(reason);
            Tick();

            Assert.Equal(VideoPause.Commander, _host.Video.PausedFor);
            Assert.Equal("PLAY", button.Content);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>The video's keys and flyout as <see cref="MediaSession"/> fills them.</summary>
    private sealed class Targets(WatchHost host, WatchDesk desk) : IMediaKeyTargets, IMediaFlyoutSource
    {
        public VideoTitle? Video => host.Current;

        public bool VideoPlaying => desk.Playing;

        public string? StoryTitle => null;

        public bool StoryPaused => false;

        public BookNow? Book => null;

        public PodcastPlayerState? Podcast => null;

        public ModuleMediaItem? Module => null;

        public MusicState Music => new(null, false, false);

        public string VideoResume() => desk.Resume();

        public string VideoPause() => desk.Pause();

        public string VideoSkip(int seconds) => desk.Skip(seconds);

        public void StoryResume() => throw new NotSupportedException();

        public void StoryPause() => throw new NotSupportedException();

        public void StorySkip() => throw new NotSupportedException();

        public string BookResume() => throw new NotSupportedException();

        public string BookPause() => throw new NotSupportedException();

        public string BookNextChapter() => throw new NotSupportedException();

        public string BookBackAParagraph() => throw new NotSupportedException();

        public string PodcastResume() => throw new NotSupportedException();

        public string PodcastPause() => throw new NotSupportedException();

        public string PodcastSkipBack() => throw new NotSupportedException();

        public Task<string> PodcastNext() => throw new NotSupportedException();

        public Task<string>? ModulePress(MediaKey key) => throw new NotSupportedException();

        public string MusicControl(MusicAction action) => throw new NotSupportedException();
    }
}
