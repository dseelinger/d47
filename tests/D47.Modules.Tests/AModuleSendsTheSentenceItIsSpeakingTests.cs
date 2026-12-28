using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using D47.Core.Modules;
using D47.Core.Vr;
using Xunit;

namespace D47.Modules.Tests;

/// <summary>
/// <c>notifications/d47/caption</c> sent by the fake module exe built from <c>tests/D47.Modules.FakeModule</c>, as far as
/// the headset caption band (#3053).
/// </summary>
[Trait("Category", "Integration")]
public sealed class AModuleSendsTheSentenceItIsSpeakingTests : IDisposable
{
    private const string Best = "It was the best of times.";
    private const string Worst = "It was the worst of times.";

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly RecordingLoggers _logs = new();
    private readonly ModuleHost _host;
    private readonly ReadyModule _reader;
    private readonly ReadyModule _radio;
    private readonly CaptionLayer _layer = new();
    private readonly HashSet<string> _muted = [];
    private readonly ModuleCaptions _captions;
    private DateTimeOffset _now = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);
    private bool _speaking;

    public AModuleSendsTheSentenceItIsSpeakingTests()
    {
        _host = new ModuleHost(_logs, restartWaits: [TimeSpan.FromMinutes(10)]);
        _captions = new ModuleCaptions(_layer, () => _host.Captions, _muted.Contains, () => _speaking);

        var command = Path.GetFullPath(typeof(AModuleSendsTheSentenceItIsSpeakingTests).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "FakeModule").Value!);
        var folder = Path.GetDirectoryName(command)!;

        ReadyModule Module(string id, string folder) => new(
            folder, new ModuleManifest(1, id, id, "Tests", "1.0.0", Path.GetFileName(command), [], 300, [], null), command);

        _reader = Module("reader", folder);
        _radio = Module("radio", Path.GetDirectoryName(folder)!);
    }

    public void Dispose() => _host.Dispose();

    private static string Playing(bool playing) => Notification("notifications/d47/playing", new { playing });

    private static string Says(string text) => Notification("notifications/d47/caption", new { text });

    private static string Notification(string method, object parameters) =>
        JsonSerializer.Serialize(new Dictionary<string, object> { ["method"] = method, ["params"] = parameters });

    private async Task Start(params ReadyModule[] modules)
    {
        _host.Apply(modules, _ => true, _ => 1);
        await Until(() => _host.Statuses.Count(report => report.Status == ModuleStatus.Running) == modules.Length);
    }

    /// <summary>Sends the notifications in order; d47 has read them all once the tool has answered.</summary>
    private async Task Send(string id, params string[] notifications)
    {
        var arguments = new Dictionary<string, object?> { ["notifications"] = notifications };
        var result = await _host.CallToolAsync(id, "send", arguments, TestContext.Current.CancellationToken);

        Assert.Equal(new ModuleToolResult(false, "sent"), result);
        Serve(0);
    }

    /// <summary>Runs the band for this long at the headset tick's rate.</summary>
    private void Serve(double seconds)
    {
        for (var elapsed = 0.0; elapsed <= seconds; elapsed += 0.1)
        {
            _captions.Serve(_now);
            _layer.Tick(_now);
            _now += TimeSpan.FromSeconds(0.1);
        }
    }

    private async Task Until(Func<bool> met)
    {
        var deadline = Stopwatch.StartNew();

        while (!met())
        {
            Assert.True(deadline.Elapsed < Patience, "Not met in time.\n" + string.Join("\n", _logs.Lines));
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task ASentenceIsShownUntilTheNextAnEmptyOneOrTheEndOfPlaying()
    {
        await Start(_reader);

        await Send("reader", Playing(true), Says(Best));
        Serve(30);
        Assert.Equal([Best], _layer.Lines);

        await Send("reader", Says(Worst));
        Assert.Equal([Best, Worst], _layer.Lines);

        await Send("reader", Says(string.Empty));
        Assert.NotEmpty(_layer.Lines);
        Serve(10);
        Assert.Empty(_layer.Lines);

        await Send("reader", Says(Best));
        Assert.Equal([Best], _layer.Lines);

        await Send("reader", Playing(false));
        Assert.NotEmpty(_layer.Lines);
        Serve(10);
        Assert.Empty(_layer.Lines);
    }

    [Fact]
    public async Task ACaptionIsIgnoredUnlessTheModuleIsPlaying()
    {
        await Start(_reader);

        await Send("reader", Says(Best));
        await Send("reader", Playing(true));
        await Send("reader", Playing(false), Says(Best));
        await Send("reader", Playing(true));

        Assert.Empty(_layer.Lines);
    }

    [Fact]
    public async Task CaptionsAndPlayingAreTakenInTheOrderSent()
    {
        await Start(_reader);

        for (var round = 0; round < 5; round++)
        {
            var sent = Enumerable.Range(1, 100)
                .SelectMany(n => new[] { Playing(true), Says($"Sentence {round}-{n}."), Playing(false), Says("Never shown.") });

            await Send("reader", [.. sent, Playing(true), Says($"Last of {round}.")]);

            var caption = Assert.Single(_host.Captions);
            Assert.Equal($"Last of {round}.", caption.Text);
            Assert.False(caption.Ended);

            await Send("reader", [.. sent]);
            caption = Assert.Single(_host.Captions);
            Assert.Equal($"Sentence {round}-100.", caption.Text);
            Assert.True(caption.Ended);
        }
    }

    [Fact]
    public async Task ATextThatIsMissingOrNotAStringIsIgnoredAndALongOneIsCut()
    {
        await Start(_reader);
        await Send("reader", Playing(true), Says(Best));

        await Send(
            "reader",
            Notification("notifications/d47/caption", new { }),
            Notification("notifications/d47/caption", new { text = 7 }),
            Notification("notifications/d47/caption", new { text = (string?)null }),
            Notification("notifications/d47/caption", new[] { Worst }));
        Serve(20);
        Assert.Equal([Best], _layer.Lines);
        Assert.False(Assert.Single(_host.Captions).Ended);

        await Send("reader", Says(string.Concat(Enumerable.Repeat("word ", 1000))));
        Assert.Equal(2000, Assert.Single(_host.Captions).Text.Length);
    }

    [Fact]
    public async Task MutingClearsItAndD47SpeakingKeepsItOut()
    {
        await Start(_reader);
        await Send("reader", Playing(true), Says(Best));

        _muted.Add("reader");
        Serve(0);
        Assert.Empty(_layer.Lines);
        await Send("reader", Says(Best));
        Assert.Empty(_layer.Lines);

        _muted.Clear();
        _speaking = true;
        _layer.Say("Fuel is low.", _now, utterance: 1);
        await Send("reader", Says(Worst));
        Assert.Equal(["Fuel is low."], _layer.Lines);

        _speaking = false;
        _layer.Quiet(_now);
        await Send("reader", Says(Worst));
        Assert.Equal(["Fuel is low.", Worst], _layer.Lines);
    }

    [Fact]
    public async Task OneModuleStoppingOrExitingLeavesAnothersCaptionUp()
    {
        await Start(_reader, _radio);
        await Send("reader", Playing(true), Says(Best));
        await Send("radio", Playing(true), Says(Worst));

        await Send("reader", Says(string.Empty), Playing(false));
        Serve(10);
        Assert.Equal([Worst], _layer.Lines);

        _host.Apply([_reader, _radio], id => id == "radio", _ => 1);
        Serve(10);
        Assert.Equal([Worst], _layer.Lines);

        await Kill("radio");
        await Until(() => _host.Captions.Count == 0);
        Serve(10);
        Assert.Empty(_layer.Lines);
    }

    [Fact]
    public async Task TurningTheModuleOffEndsItsCaptionAtOnce()
    {
        await Start(_reader);
        await Send("reader", Playing(true), Says(Best));

        _host.Apply([_reader], _ => false, _ => 1);
        Assert.Empty(_host.Captions);

        Serve(10);
        Assert.Empty(_layer.Lines);
    }

    [Fact]
    public async Task ACaptionReachesNothingTheTickSpeaksOrShows()
    {
        await Start(_reader);
        await Send("reader", Playing(true), Says(Best));

        Assert.Empty(_host.Inbox.Drain<ModuleNotice>());
    }

    private async Task Kill(string id)
    {
        var pid = await _host.CallToolAsync(id, "pid", new Dictionary<string, object?>(), TestContext.Current.CancellationToken);

        using var process = Process.GetProcessById(int.Parse(pid.Text, CultureInfo.InvariantCulture));
        process.Kill();
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
    }
}
