using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using D47.Core.Modules;
using Xunit;

namespace D47.Modules.Tests;

/// <summary>Runs the fake module exe built from <c>tests/D47.Modules.FakeModule</c>.</summary>
[Trait("Category", "Integration")]
public sealed class AModuleRunsAndIsRestartedAfterACrashTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan[] ShortWaits =
        [TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(50)];

    private readonly RecordingLoggers _logs = new();
    private readonly ModuleHost _host;
    private readonly List<ModuleStatusReport> _reports = [];
    private readonly ReadyModule _module;

    public AModuleRunsAndIsRestartedAfterACrashTests()
    {
        _host = new ModuleHost(_logs, restartWaits: ShortWaits);
        var command = typeof(AModuleRunsAndIsRestartedAfterACrashTests).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "FakeModule").Value!;
        command = Path.GetFullPath(command);

        _module = new ReadyModule(
            Path.GetDirectoryName(command)!,
            new ModuleManifest(1, "fake", "Fake", "Tests", "1.0.0", Path.GetFileName(command), [], 300, [], null),
            command);

        _host.StatusChanged += report =>
        {
            lock (_reports)
            {
                _reports.Add(report);
            }
        };
    }

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task ItRunsAnswersSpeaksAndIsRestartedUntilItKeepsCrashing()
    {
        var cancellation = TestContext.Current.CancellationToken;

        _host.Apply([_module], _ => true, _ => 1);
        await Until(ModuleStatus.Running, from: 0);

        Assert.Equal(new ModuleToolResult(false, "hello"), await _host.CallToolAsync("fake", "echo", Args(("text", "hello")), cancellation));

        var tools = await _host.ListToolsAsync("fake", cancellation);
        Assert.Equal(["which process is the fake"], tools.Single(tool => tool.Name == "pid").Phrases);
        Assert.Empty(tools.Single(tool => tool.Name == "echo").Phrases);

        await _host.CallToolAsync("fake", "say", Args(("key", "tally"), ("text", "Three bounties open.")), cancellation);
        Assert.Equal(new ModuleLine("fake", "tally", "Three bounties open."), await NextNotice());

        for (var crash = 1; crash <= 3; crash++)
        {
            var seen = Count();
            await Kill(cancellation);
            await Until(ModuleStatus.Running, from: seen);
        }

        var before = Count();
        await Kill(cancellation);
        await Until(ModuleStatus.StoppedAfterRepeatedCrashes, from: before);
    }

    [Fact]
    public async Task ASamplingRequestFromTheModuleIsAnsweredWithAnError()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var older = _module with { Manifest = _module.Manifest with { Args = ["--protocol", "2025-06-18"] } };

        _host.Apply([older], _ => true, _ => 1);
        await Until(ModuleStatus.Running, from: 0);

        var result = await _host.CallToolAsync("fake", "sample", Args(), cancellation);

        Assert.True(result.Text.StartsWith("refused: McpProtocolException", StringComparison.Ordinal), result.Text);
    }

    [Fact]
    public async Task ASamplingInputRequestInAToolResultIsNotMet()
    {
        var cancellation = TestContext.Current.CancellationToken;

        _host.Apply([_module], _ => true, _ => 1);
        await Until(ModuleStatus.Running, from: 0);

        var result = await _host.CallToolAsync("fake", "sample", Args(), cancellation);

        Assert.True(result.IsError, result.Text);
        Assert.DoesNotContain("answered", result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TurningItOffIsNotACrash()
    {
        var cancellation = TestContext.Current.CancellationToken;

        _host.Apply([_module], _ => true, _ => 1);
        await Until(ModuleStatus.Running, from: 0);
        var pid = await Pid(cancellation);

        var seen = Count();
        _host.Apply([_module], _ => false, _ => 1);
        await Until(ModuleStatus.Off, from: seen);

        await WaitForExit(pid);
        await Task.Delay(TimeSpan.FromMilliseconds(500), cancellation);

        lock (_reports)
        {
            Assert.Equal([ModuleStatus.Off], _reports.Skip(seen).Select(report => report.Status));
        }
    }

    [Fact]
    public async Task TurningItBackOnWaitsForTheOldProcessToEnd()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var lingering = _module with { Manifest = _module.Manifest with { Args = ["--linger"] } };

        _host.Apply([lingering], _ => true, _ => 1);
        await Until(ModuleStatus.Running, from: 0);
        var old = await Pid(cancellation);

        var seen = Count();
        _host.Apply([lingering], _ => false, _ => 1);
        _host.Apply([lingering], _ => true, _ => 1);
        await Until(ModuleStatus.Running, from: seen);

        Assert.False(Alive(old), $"Process {old} was still running when its replacement started.");
    }

    [Fact]
    public async Task RestartStartsAModuleThatStoppedAfterRepeatedCrashes()
    {
        var cancellation = TestContext.Current.CancellationToken;

        _host.Apply([_module], _ => true, _ => 1);
        await Until(ModuleStatus.Running, from: 0);

        for (var crash = 1; crash <= 4; crash++)
        {
            var seen = Count();
            await Kill(cancellation);
            await Until(crash < 4 ? ModuleStatus.Running : ModuleStatus.StoppedAfterRepeatedCrashes, from: seen);
        }

        var before = Count();
        _host.Restart("fake");
        await Until(ModuleStatus.Running, from: before);

        Assert.Equal(new ModuleToolResult(false, "again"), await _host.CallToolAsync("fake", "echo", Args(("text", "again")), cancellation));
    }

    [Fact]
    public async Task APageIsReadAndAnUpdateTheModuleSendsReachesTheInbox()
    {
        var cancellation = TestContext.Current.CancellationToken;

        _host.Apply([_module], _ => true, _ => 1);
        await Until(ModuleStatus.Running, from: 0);

        var page = await _host.ReadResourceAsync("fake", "d47://pages/main", cancellation);
        Assert.Equal("""{"parts":[{"type":"DataBlock","prose":"Fake page."}]}""", page?.Text);
        Assert.Null(ModulePageParser.Parse(page!.Text, new HashSet<string>(), new HashSet<string> { "main" }).Refusal);

        Assert.Equal("sent", (await _host.CallToolAsync("fake", "touch", Args(), cancellation)).Text);
        Assert.Equal(new ModuleResourceUpdated("fake", "d47://pages/main"), await NextNotice());
    }

    [Fact]
    public async Task ItIsToldTheBusyStateWhenItStartsAndThenOnlyChanges()
    {
        var cancellation = TestContext.Current.CancellationToken;

        _host.TellBusy(true);
        _host.TellBusy(false);
        _host.TellBusy(true);
        _host.Apply([_module], _ => true, _ => 1);
        await Until(ModuleStatus.Running, from: 0);
        await UntilHeard("busy", "true", cancellation);

        _host.TellBusy(true);
        _host.TellBusy(false);
        await UntilHeard("busy", "true false", cancellation);

        _host.TellBusy(false);
        _host.TellBusy(true);
        await UntilHeard("busy", "true false true", cancellation);
    }

    [Fact]
    public async Task AModuleThatStartsWhileD47IsQuietIsToldSo()
    {
        _host.Apply([_module], _ => true, _ => 1);
        await Until(ModuleStatus.Running, from: 0);

        await UntilHeard("busy", "false", TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task AModuleThatIgnoresBusyRunsAsBefore()
    {
        var cancellation = TestContext.Current.CancellationToken;

        _host.Apply([_module with { Manifest = _module.Manifest with { Args = ["--deaf"] } }], _ => true, _ => 1);
        await Until(ModuleStatus.Running, from: 0);

        _host.TellBusy(true);
        _host.TellBusy(false);

        Assert.Equal(new ModuleToolResult(false, "hello"), await _host.CallToolAsync("fake", "echo", Args(("text", "hello")), cancellation));
        Assert.Equal(string.Empty, (await _host.CallToolAsync("fake", "busy", Args(), cancellation)).Text);
        Assert.Equal(ModuleStatus.Running, Assert.Single(_host.Statuses).Status);
    }

    [Fact]
    public async Task ItIsPlayingFromWhenItSaysSoUntilItSaysItIsNot()
    {
        var cancellation = TestContext.Current.CancellationToken;

        _host.Apply([_module], _ => true, _ => 1);
        await Until(ModuleStatus.Running, from: 0);
        Assert.False(_host.AnyPlaying);

        await Play(cancellation, true);
        await UntilPlaying(true);

        await Play(cancellation, [.. Enumerable.Range(0, 101).Select(i => i % 2 == 1)]);
        await UntilPlaying(false);
    }

    [Fact]
    public async Task ACrashOrBeingTurnedOffClearsPlaying()
    {
        var cancellation = TestContext.Current.CancellationToken;

        _host.Apply([_module], _ => true, _ => 1);
        await Until(ModuleStatus.Running, from: 0);
        await Play(cancellation, true);
        await UntilPlaying(true);

        var seen = Count();
        await Kill(cancellation);
        await UntilPlaying(false);
        await Until(ModuleStatus.Running, from: seen);
        Assert.False(_host.AnyPlaying);

        await Play(cancellation, true);
        await UntilPlaying(true);
        _host.Apply([_module], _ => false, _ => 1);
        Assert.False(_host.AnyPlaying);
    }

    [Fact]
    public async Task AModuleWithAVolumeIsToldItsLevelWhenItStartsAndThenOnlyChanges()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var loud = WithVolume();

        _host.Apply([loud], _ => true, _ => 0.6);
        await Until(ModuleStatus.Running, from: 0);
        await UntilHeard("volume", "0.6", cancellation);

        _host.Apply([loud], _ => true, _ => 0.6);
        _host.Apply([loud], _ => true, _ => 0);
        await UntilHeard("volume", "0.6 0", cancellation);

        _host.Apply([loud], _ => true, _ => 0.35);
        await UntilHeard("volume", "0.6 0 0.35", cancellation);
    }

    [Fact]
    public async Task AModuleStartedAgainIsToldTheLevelThen()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var loud = WithVolume();

        _host.Apply([loud], _ => true, _ => 0.6);
        await Until(ModuleStatus.Running, from: 0);

        _host.Apply([loud], _ => true, _ => 0.2);
        await UntilHeardLast("0.2", cancellation);

        var seen = Count();
        await Kill(cancellation);
        await Until(ModuleStatus.Running, from: seen);
        await UntilHeard("volume", "0.2", cancellation);

        seen = Count();
        _host.Restart("fake");
        await Until(ModuleStatus.Running, from: seen);
        await UntilHeard("volume", "0.2", cancellation);
    }

    [Fact]
    public async Task AModuleWithoutAVolumeIsToldNoLevel()
    {
        var cancellation = TestContext.Current.CancellationToken;

        _host.Apply([_module], _ => true, _ => 0.6);
        await Until(ModuleStatus.Running, from: 0);
        await UntilHeard("busy", "false", cancellation);
        _host.Apply([_module], _ => true, _ => 0.2);

        // Time for a level to be sent, had there been one.
        _host.TellBusy(true);
        await UntilHeard("busy", "false true", cancellation);

        Assert.Equal(string.Empty, (await _host.CallToolAsync("fake", "volume", Args(), cancellation)).Text);
    }

    [Fact]
    public async Task AModuleAtLevelZeroIsStillPlaying()
    {
        var cancellation = TestContext.Current.CancellationToken;

        _host.Apply([WithVolume()], _ => true, _ => 0);
        await Until(ModuleStatus.Running, from: 0);
        await UntilHeard("volume", "0", cancellation);

        await Play(cancellation, true);
        await UntilPlaying(true);
    }

    private ReadyModule WithVolume() => _module with { Manifest = _module.Manifest with { Volume = true } };

    private async Task Play(CancellationToken cancellation, params bool[] states) =>
        Assert.Equal("sent", (await _host.CallToolAsync("fake", "play", Args(("states", states)), cancellation)).Text);

    private async Task UntilPlaying(bool playing)
    {
        var deadline = Stopwatch.StartNew();

        while (_host.AnyPlaying != playing)
        {
            Assert.True(deadline.Elapsed < Patience, $"AnyPlaying stayed {!playing}.");
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Waits for the module to have heard exactly <paramref name="states"/>, in order, as <paramref name="tool"/> lists them.</summary>
    private async Task UntilHeard(string tool, string states, CancellationToken cancellation)
    {
        var deadline = Stopwatch.StartNew();
        string heard;

        while ((heard = (await _host.CallToolAsync("fake", tool, Args(), cancellation)).Text) != states)
        {
            Assert.True(deadline.Elapsed < Patience, $"The module heard '{heard}', not '{states}'.");
            await Task.Delay(20, cancellation);
        }
    }

    /// <summary>Waits for the last level the module heard to be <paramref name="level"/>.</summary>
    private async Task UntilHeardLast(string level, CancellationToken cancellation)
    {
        var deadline = Stopwatch.StartNew();
        string heard;

        while ((heard = (await _host.CallToolAsync("fake", "volume", Args(), cancellation)).Text).Split(' ')[^1] != level)
        {
            Assert.True(deadline.Elapsed < Patience, $"The module heard '{heard}', not '{level}' last.");
            await Task.Delay(20, cancellation);
        }
    }

    private static Dictionary<string, object?> Args(params (string Name, object? Value)[] pairs) =>
        pairs.ToDictionary(pair => pair.Name, pair => pair.Value);

    private static bool Alive(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static async Task WaitForExit(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            using var patience = new CancellationTokenSource(Patience);
            await process.WaitForExitAsync(patience.Token);
        }
        catch (ArgumentException)
        {
        }
    }

    private int Count()
    {
        lock (_reports)
        {
            return _reports.Count;
        }
    }

    private async Task<int> Pid(CancellationToken cancellation) =>
        int.Parse((await _host.CallToolAsync("fake", "pid", Args(), cancellation)).Text, CultureInfo.InvariantCulture);

    private async Task Kill(CancellationToken cancellation)
    {
        var pid = await Pid(cancellation);

        using (var process = Process.GetProcessById(pid))
        {
            process.Kill();
        }

        await WaitForExit(pid);
    }

    private async Task Until(ModuleStatus status, int from)
    {
        var deadline = Stopwatch.StartNew();

        while (deadline.Elapsed < Patience)
        {
            lock (_reports)
            {
                if (_reports.Skip(from).Any(report => report.Status == status))
                {
                    return;
                }
            }

            await Task.Delay(20, TestContext.Current.CancellationToken);
        }

        lock (_reports)
        {
            Assert.Fail($"No {status} report after #{from}; saw {string.Join(", ", _reports.Select(report => report.Status))}.\n{string.Join("\n", _logs.Lines)}");
        }
    }

    private async Task<ModuleNotice> NextNotice()
    {
        var deadline = Stopwatch.StartNew();

        while (deadline.Elapsed < Patience)
        {
            if (_host.Inbox.Drain() is [var first, ..])
            {
                return first;
            }

            await Task.Delay(20, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException("No notice arrived.");
    }
}
