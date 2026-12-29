using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using D47.Core.Capabilities;
using D47.Core.Modules;
using Xunit;

namespace D47.Modules.Tests;

/// <summary>
/// <c>notifications/d47/media</c> and the <c>d47/media</c> tools of the fake module exe built from
/// <c>tests/D47.Modules.FakeModule</c> (#3058).
/// </summary>
[Trait("Category", "Integration")]
public sealed class AModuleSaysWhatItHasToPlayTests : IDisposable
{
    private const string Method = "notifications/d47/media";

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly RecordingLoggers _logs = new();
    private readonly ModuleHost _host;
    private readonly ReadyModule _reader;
    private readonly ReadyModule _radio;

    public AModuleSaysWhatItHasToPlayTests()
    {
        _host = new ModuleHost(_logs, restartWaits: [TimeSpan.FromMinutes(10)]);

        var command = Path.GetFullPath(typeof(AModuleSaysWhatItHasToPlayTests).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "FakeModule").Value!);
        var folder = Path.GetDirectoryName(command)!;

        ReadyModule Module(string id, string name, string folder) => new(
            folder, new ModuleManifest(1, id, name, "Tests", "1.0.0", Path.GetFileName(command), [], 300, [], null), command);

        _reader = Module("reader", "The Reader", folder);
        _radio = Module("radio", "The Radio", Path.GetDirectoryName(folder)!);
    }

    public void Dispose() => _host.Dispose();

    private static string Has(string title, bool paused, string? subtitle = null) =>
        subtitle is null ? Notification(new { title, paused }) : Notification(new { title, subtitle, paused });

    private static string Notification(object parameters) =>
        JsonSerializer.Serialize(new Dictionary<string, object> { ["method"] = Method, ["params"] = parameters });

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
    public async Task EachChangeReplacesTheOneBeforeAndAnEmptyTitleSaysThereIsNothing()
    {
        await Start(_reader);
        Assert.Empty(_host.Media);

        await Send("reader", Has("Emma", paused: false, "Chapter 4"));
        var playing = Assert.Single(_host.Media);
        Assert.Equal(
            ("reader", "The Reader", "Emma", "Chapter 4", false),
            (playing.ModuleId, playing.ModuleName, playing.Title, playing.Subtitle, playing.Paused));

        await Send("reader", Has("Emma", paused: true));
        var paused = Assert.Single(_host.Media);
        Assert.Equal((null, true, playing.Played), (paused.Subtitle, paused.Paused, paused.Played));

        await Send("reader", Notification(new { title = string.Empty }));
        Assert.Empty(_host.Media);
    }

    [Fact]
    public async Task ChangesAreTakenInTheOrderSent()
    {
        await Start(_reader);

        await Send("reader", [.. Enumerable.Range(1, 400).Select(n => Has($"Track {n}", paused: n % 2 == 0))]);

        var last = Assert.Single(_host.Media);
        Assert.Equal(("Track 400", true), (last.Title, last.Paused));
    }

    [Fact]
    public async Task OneWithATitleOrPausedMissingOrOfTheWrongTypeIsIgnored()
    {
        await Start(_reader);
        await Send("reader", Has("Emma", paused: false));
        var before = Assert.Single(_host.Media);

        await Send(
            "reader",
            Notification(new { paused = true }),
            Notification(new { title = 7, paused = true }),
            Notification(new { title = "Persuasion" }),
            Notification(new { title = "Persuasion", paused = "yes" }),
            Notification(new[] { "Persuasion" }));

        Assert.Equal(before, Assert.Single(_host.Media));

        await Send("reader", Has(new string('t', 300), paused: true, new string('s', 300)));
        var cut = Assert.Single(_host.Media);
        Assert.Equal((200, 200), (cut.Title.Length, cut.Subtitle!.Length));
    }

    [Fact]
    public async Task TheModuleThatLastSaidItIsNotPausedCountsHighest()
    {
        await Start(_reader, _radio);

        await Send("reader", Has("Emma", paused: false));
        await Send("radio", Has("Jazz", paused: false));
        await Send("reader", Has("Emma", paused: true));

        Assert.Equal("radio", _host.Media.MaxBy(item => item.Played)!.ModuleId);
    }

    [Fact]
    public async Task ItIsClearedWhenTheModuleExitsOrIsTurnedOff()
    {
        await Start(_reader, _radio);
        await Send("reader", Has("Emma", paused: false));
        await Send("radio", Has("Jazz", paused: false));

        _host.Apply([_reader, _radio], id => id == "radio", _ => 1);
        Assert.Equal("radio", Assert.Single(_host.Media).ModuleId);

        var pid = await _host.CallToolAsync("radio", "pid", new Dictionary<string, object?>(), TestContext.Current.CancellationToken);
        using var process = Process.GetProcessById(int.Parse(pid.Text, CultureInfo.InvariantCulture));
        process.Kill();

        await Until(() => _host.Media.Count == 0);
    }

    [Fact]
    public async Task AToolGivesTheKeyItsMetaNamesAndAnyOtherValueIsIgnored()
    {
        await Start(_reader);

        var tools = (await _host.ListToolsAsync("reader", TestContext.Current.CancellationToken))
            .ToDictionary(tool => tool.Name, tool => tool.Media);

        Assert.Equal(MediaKey.Play, tools["resume"]);
        Assert.Equal(MediaKey.Pause, tools["hold"]);
        Assert.Equal(MediaKey.Next, tools["skip"]);
        Assert.Equal(MediaKey.Previous, tools["back"]);
        Assert.Null(tools["odd"]);
        Assert.Null(tools["pid"]);
    }
}
