using D47.Core.Audio;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Conversation;
using D47.Core.Modules;
using D47.Core.Tests.Conversation;
using Microsoft.Extensions.Logging;
using Xunit;
using static D47.Core.Tests.Conversation.TurnRuns;
using static D47.Core.Tests.Modules.FakeModuleTools;

namespace D47.Core.Tests.Modules;

/// <summary>Which module's audio takes the media keys and the bare words, and the tool each reaches (#3058).</summary>
public sealed class AModulesAudioTakesTheMediaKeysTests
{
    private readonly List<ModuleMediaItem> _items = [];
    private readonly List<MusicAction> _music = [];
    private readonly ModuleMedia _media;
    private long _played;

    public AModulesAudioTakesTheMediaKeysTests() => _media = new ModuleMedia(() => [.. _items]);

    private void Sends(string id, bool paused, string title = "Emma")
    {
        var before = _items.Find(item => item.ModuleId == id);

        Ends(id);
        _items.Add(new ModuleMediaItem(id, id, title, null, paused, paused ? before?.Played ?? 0 : ++_played));
    }

    private void Ends(string id) => _items.RemoveAll(item => item.ModuleId == id);

    private static ModuleToolOffer Keyed(string tool, MediaKey key) => Tool("reader", tool) with { Media = key };

    private CapabilityRegistry Registry() => CapabilityRegistry.Build(
        [AudioCapability.Create(
            music: action =>
            {
                _music.Add(action);
                return "The music.";
            },
            podcastActive: () => _media.Now is not null)]);

    [Fact]
    public void AModulePausedAfterD47LastPlayedPlayedLast()
    {
        _media.Tick(ownPlays: true);
        Sends("reader", paused: false);
        _media.Tick(ownPlays: true);
        Assert.False(_media.Now!.PlayedLast);

        _media.Tick(ownPlays: false);
        Sends("reader", paused: true);
        _media.Tick(ownPlays: false);
        Assert.True(_media.Now!.PlayedLast);

        _media.Tick(ownPlays: true);
        _media.Tick(ownPlays: false);
        Assert.False(_media.Now!.PlayedLast);
    }

    [Fact]
    public void AModuleThatPlayedOnlyBetweenTwoTicksPlayed()
    {
        _media.Tick(ownPlays: true);
        _media.Tick(ownPlays: false);

        Sends("reader", paused: false);
        Sends("reader", paused: true);
        _media.Tick(ownPlays: false);

        Assert.True(_media.Now!.PlayedLast);
    }

    [Fact]
    public void AModuleThatHasOnlySaidItIsPausedHasNotPlayed()
    {
        Sends("reader", paused: true);
        _media.Tick(ownPlays: false);

        Assert.False(_media.Now!.PlayedLast);
    }

    [Fact]
    public void OfTwoModulesTheLastToSayItIsNotPausedIsUsedAndOnePausedComesAfterOneThatIsNot()
    {
        Sends("reader", paused: false);
        Sends("radio", paused: false);
        Assert.Equal("radio", _media.Now!.Item.ModuleId);

        Sends("reader", paused: false);
        Assert.Equal("reader", _media.Now!.Item.ModuleId);

        Sends("reader", paused: true);
        Assert.Equal("radio", _media.Now!.Item.ModuleId);

        Sends("radio", paused: true);
        Assert.Equal("reader", _media.Now!.Item.ModuleId);

        Ends("reader");
        Assert.Equal("radio", _media.Now!.Item.ModuleId);

        Ends("radio");
        Assert.Null(_media.Now);
    }

    [Fact]
    public void EachChangeIsRaisedOnceOnTheNextTick()
    {
        var raised = 0;
        _media.Changed += () => raised++;

        _media.Tick(ownPlays: false);
        Assert.Equal(0, raised);

        Sends("reader", paused: false);
        _media.Tick(ownPlays: false);
        _media.Tick(ownPlays: false);
        var started = raised;
        Assert.True(started > 0);

        Sends("reader", paused: true);
        _media.Tick(ownPlays: false);
        _media.Tick(ownPlays: false);
        Assert.Equal(started + 1, raised);

        Ends("reader");
        _media.Tick(ownPlays: false);
        _media.Tick(ownPlays: false);
        Assert.Equal(started + 2, raised);
    }

    [Fact]
    public void ALongTitleAndSubtitleAreCutAndABlankSubtitleIsNone()
    {
        var item = new ModuleMediaItem("reader", "Reader", new string('t', 300), new string('s', 300), false, 1);

        Assert.Equal(200, item.Title.Length);
        Assert.Equal(200, item.Subtitle!.Length);
        Assert.Null(new ModuleMediaItem("reader", "Reader", "Emma", " ", false, 1).Subtitle);
    }

    [Fact]
    public async Task AKeyCallsTheModulesToolWithNoArgumentsAndGivesItsAnswerOnOneLine()
    {
        var registry = Registry();
        var modules = new FakeModuleTools { Answer = new ModuleCallResult(false, "Paused\nat chapter 4.") }
            .Offering("reader", "Reader", Keyed("hold", MediaKey.Pause));
        modules.AttachTo(registry);

        var pressed = registry.Modules!.Press("reader", MediaKey.Pause);

        Assert.Equal("mod_reader_hold: Paused at chapter 4.", await pressed!);
        var call = Assert.Single(modules.Calls);
        Assert.Equal(("reader", "hold"), (call.ModuleId, call.Tool));
        Assert.Empty(call.Arguments);

        Assert.Null(registry.Modules.Press("reader", MediaKey.Next));
        Assert.Null(registry.Modules.Press("radio", MediaKey.Pause));
        Assert.Single(modules.Calls);
    }

    [Fact]
    public void OfTwoToolsForOneKeyTheFirstListedIsUsedAndTheSecondIsLogged()
    {
        var registry = Registry();
        var log = new Warnings();
        var modules = new FakeModuleTools()
            .Offering("reader", "Reader", Keyed("stop", MediaKey.Pause), Keyed("hold", MediaKey.Pause));

        Assert.Equal("mod_reader_stop", new ModuleTools(modules, registry, log).MediaTool("reader", MediaKey.Pause));
        Assert.Contains("hold", Assert.Single(log.Lines), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("play", "resume")]
    [InlineData("pause", "hold")]
    [InlineData("Pause.", "hold")]
    public async Task ABareWordCallsTheModulesToolWithNoModelWhileItIsTheOwner(string said, string tool)
    {
        var registry = Registry();
        var modules = new FakeModuleTools()
            .Offering("reader", "Reader", Keyed("resume", MediaKey.Play), Keyed("hold", MediaKey.Pause));
        var router = modules.AttachTo(registry, mediaOwner: () => _media.Now?.Item.ModuleId);
        var loop = TurnLoops.Build(registry, new ThrowingLlmProvider(), router);

        Sends("reader", paused: false);
        var (result, _) = await RunWithTextAsync(loop, said);

        Assert.Equal(TurnRoute.ActionCommand, result.Route);
        Assert.Equal(tool, Assert.Single(modules.Calls).Tool);
        Assert.Empty(_music);

        Ends("reader");
        await RunWithTextAsync(loop, said);

        Assert.Single(modules.Calls);
        Assert.Single(_music);
    }

    [Theory]
    [InlineData("next track", MusicAction.Next)]
    [InlineData("pause the music", MusicAction.Pause)]
    public async Task ThePhrasesThatNameTheMusicStillActOnIt(string said, MusicAction action)
    {
        var registry = Registry();
        var modules = new FakeModuleTools()
            .Offering("reader", "Reader", Keyed("skip", MediaKey.Next), Keyed("hold", MediaKey.Pause));
        var router = modules.AttachTo(registry, mediaOwner: () => _media.Now?.Item.ModuleId);
        Sends("reader", paused: false);

        await RunWithTextAsync(TurnLoops.Build(registry, new ThrowingLlmProvider(), router), said);

        Assert.Equal([action], _music);
        Assert.Empty(modules.Calls);
    }

    private sealed class Warnings : ILogger
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                Lines.Add(formatter(state, exception));
            }
        }
    }
}
