using System.Diagnostics;
using System.Reflection;
using D47.Core.Configuration;
using D47.Core.Modules;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>Runs the fake module exe built from <c>tests/D47.Modules.FakeModule</c> from the settings, as the app does.</summary>
[Trait("Category", "Integration")]
public sealed class TheLastLevelSentToAModuleIsTheOneStoredTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly SettingsService _settings = TestSurface.Create().Settings;
    private readonly ModuleRunning _running;

    public TheLastLevelSentToAModuleIsTheOneStoredTests()
    {
        var command = Path.GetFullPath(typeof(TheLastLevelSentToAModuleIsTheOneStoredTests).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "FakeModule").Value!);
        var folder = Path.GetDirectoryName(command)!;

        // The manifest exists only in memory; the exe it names is started from where it was built.
        var files = new MemoryFileSystem();
        files.WriteBytes(command, [1]);
        files.WriteText(Path.Combine(folder, ModuleCatalog.ManifestFile), $$"""
            {
              "contract": 1, "id": "fake", "name": "Fake", "author": "Tests", "version": "1.0.0",
              "command": "{{Path.GetFileName(command)}}", "minimumIntervalSeconds": 300, "volume": true
            }
            """);

        _running = new ModuleRunning(files, Path.GetDirectoryName(folder)!, _settings, NullLoggerFactory.Instance);
    }

    public void Dispose() => _running.Dispose();

    private void Set(Func<ModuleSettings, ModuleSettings> change) => ModulePlace.Set(_settings, "fake", "test", change);

    private async Task<string[]> Heard() =>
        (await _running.Host.CallToolAsync("fake", "volume", new Dictionary<string, object?>(), TestContext.Current.CancellationToken)).Text.Split(' ');

    private async Task UntilLast(string level)
    {
        var deadline = Stopwatch.StartNew();

        while ((await Heard())[^1] != level)
        {
            Assert.True(deadline.Elapsed < Patience, $"The module heard {string.Join(' ', await Heard())}, not {level} last.");
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task ADragEndsOnTheStoredLevelAndMuteSendsZeroUntilItIsCleared()
    {
        var cancellation = TestContext.Current.CancellationToken;

        Set(m => m with { Enabled = true, Level = 0.6 });
        _running.Start();
        await UntilLast("0.6");

        for (var drag = 0; drag < 5; drag++)
        {
            for (var segment = 1; segment <= 20; segment++)
            {
                Set(m => m with { Level = Math.Round(segment * 0.05, 6) });
            }

            Set(m => m with { Level = 0.35 });
            await UntilLast("0.35");

            // Long enough for a change still being applied to be sent.
            await Task.Delay(100, cancellation);
            Assert.Equal("0.35", (await Heard())[^1]);
        }

        Set(m => m with { Muted = true });
        await UntilLast("0");
        var heard = (await Heard()).Length;

        Set(m => m with { Level = 0.8 });
        Set(m => m with { Muted = false });
        await UntilLast("0.8");

        Assert.Equal(heard + 1, (await Heard()).Length);
        Assert.Equal(0.8, _settings.Current.ModuleFor("fake").Level);
    }
}
