using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using D47.App.Media;
using D47.Core.Audio;
using D47.Core.Books;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Configuration;
using D47.Core.Conversation;
using D47.Core.Modules;
using D47.Core.Podcasts;
using D47.Core.Storage;
using D47.Core.Viewing;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>
/// The media keys, the flyout and the bare words against the fake module exe built from
/// <c>tests/D47.Modules.FakeModule</c>, run from the settings as the app does (#3058).
/// </summary>
[Trait("Category", "Integration")]
public sealed class TheMediaKeysReachARunningModuleTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly SettingsService _settings = TestSurface.Create().Settings;
    private readonly ModuleRunning _running;
    private readonly ModuleMedia _media;
    private readonly KeywordRouter _router;
    private readonly CapabilityRegistry _registry;
    private readonly Targets _targets;
    private readonly List<MusicAction> _music = [];

    public TheMediaKeysReachARunningModuleTests()
    {
        var command = Path.GetFullPath(typeof(TheMediaKeysReachARunningModuleTests).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "FakeModule").Value!);
        var folder = Path.GetDirectoryName(command)!;

        // The manifest exists only in memory; the exe it names is started from where it was built.
        var files = new MemoryFileSystem();
        files.WriteBytes(command, [1]);
        files.WriteText(Path.Combine(folder, ModuleCatalog.ManifestFile), $$"""
            {
              "contract": 1, "id": "fake", "name": "Fake", "author": "Tests", "version": "1.0.0",
              "command": "{{Path.GetFileName(command)}}", "minimumIntervalSeconds": 300
            }
            """);

        _running = new ModuleRunning(files, Path.GetDirectoryName(folder)!, _settings, NullLoggerFactory.Instance);
        _media = new ModuleMedia(() => _running.Host.Media);
        _registry = CapabilityRegistry.Build(
            [AudioCapability.Create(music: Music, podcastActive: () => Owner() != MediaOwner.Music)]);

        var tools = new ModuleTools(_running, _registry, NullLogger.Instance);
        _registry.Modules = tools;
        _router = new KeywordRouter(
            _registry, () => tools.Phrases([], Owner() == MediaOwner.Module ? _media.Now?.Item.ModuleId : null));
        _targets = new Targets(_media, tools, Music);
    }

    public void Dispose() => _running.Dispose();

    private MediaOwner Owner() => MediaOwners.Of(null, null, null, null, () => _media.Now);

    private string Music(MusicAction action)
    {
        _music.Add(action);
        return "The music.";
    }

    private void Set(Func<ModuleSettings, ModuleSettings> change) => ModulePlace.Set(_settings, "fake", "test", change);

    private async Task StartModule()
    {
        Set(m => m with { Enabled = true });
        _running.Start();
        await Until(() => _registry.Modules!.MediaTool("fake", MediaKey.Pause) is not null);
    }

    private async Task Send(object parameters)
    {
        var notification = JsonSerializer.Serialize(
            new Dictionary<string, object> { ["method"] = "notifications/d47/media", ["params"] = parameters });

        Assert.Equal("sent", await Call("send", ("notifications", new[] { notification })));
        _media.Tick(ownPlays: false);
    }

    private async Task<string> Call(string tool, params (string Name, object? Value)[] arguments) =>
        (await _running.Host.CallToolAsync(
            "fake", tool, arguments.ToDictionary(a => a.Name, a => a.Value), TestContext.Current.CancellationToken)).Text;

    private static async Task Until(Func<bool> met)
    {
        var deadline = Stopwatch.StartNew();

        while (!met())
        {
            Assert.True(deadline.Elapsed < Patience, "Not met in time.");
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
    }

    [Theory]
    [InlineData(MediaKey.Play, "resume")]
    [InlineData(MediaKey.Pause, "hold")]
    [InlineData(MediaKey.Next, "skip")]
    [InlineData(MediaKey.Previous, "back")]
    public async Task AKeyCallsTheModulesToolAndLeavesTheMusicAlone(MediaKey key, string tool)
    {
        await StartModule();
        Set(m => m with { Muted = true });
        await Send(new { title = "Emma", paused = false });

        var result = await MediaKeys.Press(Owner(), key, _targets)!;

        Assert.Equal($"mod_fake_{tool}: {tool} done", result);
        Assert.Equal(tool, await Call("keys"));
        Assert.Empty(_music);
    }

    [Fact]
    public async Task TheFlyoutFollowsWhatTheModuleSendsAndGoesBackToTheMusicWhenItIsTurnedOff()
    {
        var raised = 0;
        _media.Changed += () => raised++;
        await StartModule();

        await Send(new { title = "Emma", subtitle = "Chapter 4", paused = false });
        Assert.Equal(new MediaFlyout(MediaFlyoutStatus.Playing, "Emma", "Chapter 4"), MediaKeys.Flyout(Owner(), _targets));

        _running.Host.TellBusy(true);
        Assert.Equal(MediaFlyoutStatus.Playing, MediaKeys.Flyout(Owner(), _targets).Status);

        await Send(new { title = "Emma", paused = true });
        Assert.Equal(new MediaFlyout(MediaFlyoutStatus.Paused, "Emma", "Fake"), MediaKeys.Flyout(Owner(), _targets));

        var seen = raised;
        Set(m => m with { Enabled = false });
        await Until(() => _running.Host.Media.Count == 0);
        _media.Tick(ownPlays: false);

        Assert.Equal(seen + 1, raised);
        Assert.Equal(MediaOwner.Music, Owner());
        Assert.Equal(new MediaFlyout(MediaFlyoutStatus.Playing, "Cold Orbit", MediaKeys.MusicArtist), MediaKeys.Flyout(Owner(), _targets));
    }

    [Fact]
    public async Task TheBareWordsReachTheModuleOnlyWhileItHasSomethingToPlay()
    {
        await StartModule();
        Assert.Equal(AudioCapability.ManageMusicTool, _router.MatchToolCommand("pause")?.ToolName);

        await Send(new { title = "Emma", paused = false });
        Assert.Equal("mod_fake_hold", _router.MatchToolCommand("pause")?.ToolName);
        Assert.Equal("mod_fake_resume", _router.MatchToolCommand("play")?.ToolName);
        Assert.Equal(AudioCapability.ManageMusicTool, _router.MatchToolCommand("next track")?.ToolName);

        await Send(new { title = string.Empty });
        Assert.Equal(AudioCapability.ManageMusicTool, _router.MatchToolCommand("pause")?.ToolName);
    }

    /// <summary>What <see cref="MediaSession"/> does for a module and the music; nothing else is reached here.</summary>
    private sealed class Targets(ModuleMedia media, ModuleTools tools, Func<MusicAction, string> music) : IMediaKeyTargets, IMediaFlyoutSource
    {
        public string? StoryTitle => null;

        public bool StoryPaused => false;

        public BookNow? Book => null;

        public PodcastPlayerState? Podcast => null;

        public VideoTitle? Video => null;

        public bool VideoPlaying => false;

        public ModuleMediaItem? Module => media.Now?.Item;

        public MusicState Music => new("Cold Orbit.mp3", true, false);

        public void StoryResume() => throw new NotSupportedException();

        public void StoryPause() => throw new NotSupportedException();

        public void StorySkip() => throw new NotSupportedException();

        public string BookResume() => throw new NotSupportedException();

        public string BookPause() => throw new NotSupportedException();

        public string BookNextChapter() => throw new NotSupportedException();

        public string BookBackAParagraph() => throw new NotSupportedException();

        public string VideoResume() => throw new NotSupportedException();

        public string VideoPause() => throw new NotSupportedException();

        public string VideoSkip(int seconds) => throw new NotSupportedException();

        public string PodcastResume() => throw new NotSupportedException();

        public string PodcastPause() => throw new NotSupportedException();

        public string PodcastSkipBack() => throw new NotSupportedException();

        public Task<string> PodcastNext() => throw new NotSupportedException();

        public Task<string>? ModulePress(MediaKey key) => media.Now is { } now ? tools.Press(now.Item.ModuleId, key) : null;

        public string MusicControl(MusicAction action) => music(action);
    }
}
