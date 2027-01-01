using D47.Core.Input;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Input;

/// <summary>The bindings watch reports Elite's own change to a shipped preset, and not one d47 made (#3077).</summary>
[Trait("Category", "Integration")]
public sealed class ElitesSwitchToADefaultPresetIsNoticedTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("d47-preset-fallback-");
    private readonly BindingProfiles _profiles;
    private readonly BindsWatch _watch;
    private int _minutes;

    private string Bindings => Path.Combine(_root.FullName, "Bindings");

    private string Game => Path.Combine(_root.FullName, "Game");

    public ElitesSwitchToADefaultPresetIsNoticedTests()
    {
        Directory.CreateDirectory(Bindings);
        Directory.CreateDirectory(Game);
        WriteBinds(Bindings, "Custom.4.2.binds");
        WriteBinds(Bindings, "Travel.4.2.binds");
        WriteBinds(Game, "KeyboardMouseOnly.binds");
        Activate("Custom");

        _profiles = new BindingProfiles(Bindings, Path.Combine(_root.FullName, "profiles"), () => true, NullLogger.Instance);
        _watch = new BindsWatch(new DiskFileSystem(), Bindings, [Game], NullLogger.Instance)
        {
            Dispatch = work => work(),
            ProfileLoads = () => _profiles.Loads,
            SavedProfiles = () => _profiles.Names,
            HoldsCurrentSet = _profiles.HoldsCurrentSet,
        };
    }

    public void Dispose() => _root.Delete(recursive: true);

    private static void WriteBinds(string folder, string name) =>
        File.WriteAllText(
            Path.Combine(folder, name),
            "<Root><YawLeftButton><Primary Device=\"Keyboard\" Key=\"Key_Q\" /></YawLeftButton></Root>");

    /// <summary>What Elite writes when a preset becomes active, with a write time no earlier call used.</summary>
    private void Activate(string preset) => ActivateLines(preset, preset);

    private void ActivateLines(params string[] lines)
    {
        var start = Path.Combine(Bindings, "StartPreset.4.start");

        File.WriteAllText(start, string.Join('\n', lines) + "\n");
        File.SetLastWriteTimeUtc(start, DateTime.UtcNow.AddMinutes(++_minutes));
    }

    [Fact]
    public void AChangeToAShippedPresetNamesTheOldOneAndTheSavedProfiles()
    {
        Assert.True(_profiles.Save("sim pit").Done);

        Activate("KeyboardMouseOnly");
        Assert.True(_watch.Poll());

        Assert.Equal("Custom", _watch.Fallback?.From);
        Assert.Equal(["sim pit"], _watch.Fallback?.Profiles);

        Activate("Custom");
        Assert.True(_watch.Poll());
        Assert.Null(_watch.Fallback);
    }

    [Theory]
    [InlineData(true, false, 1)]
    [InlineData(true, true, 1)]
    [InlineData(false, true, 0)]
    [InlineData(false, false, 0)]
    public void OnlyCopiesMadeBeforeTheSwitchAreCounted(bool copiedBefore, bool copiedAfter, int expected)
    {
        if (copiedBefore)
        {
            _profiles.KeepAutomaticCopy(DateTimeOffset.Now);
        }

        Activate("KeyboardMouseOnly");

        if (copiedAfter)
        {
            _profiles.KeepAutomaticCopy(DateTimeOffset.Now);
        }

        Assert.True(_watch.Poll());
        Assert.Equal(expected, _watch.Fallback?.Copies);
    }

    [Fact]
    public void AChangeOnTheShipLineAloneIsNoticedAndTheKeysStayOnTheGeneralPreset()
    {
        ActivateLines("Custom", "KeyboardMouseOnly", "Custom", "Custom");
        Assert.True(_watch.Poll());

        Assert.Equal("Custom", _watch.Fallback?.From);
        Assert.Equal("Custom", _watch.Current.PresetName);
    }

    [Fact]
    public void AChangeBetweenTwoCustomPresetsIsNotAFallback()
    {
        Activate("Travel");

        Assert.True(_watch.Poll());
        Assert.Null(_watch.Fallback);
    }

    [Fact]
    public void APollDuringALoadDoesNotTakeTheLoadForElites()
    {
        var loads = 1;
        var watch = new BindsWatch(new DiskFileSystem(), Bindings, [Game], NullLogger.Instance)
        {
            Dispatch = work => work(),
            ProfileLoads = () => loads,
        };

        Assert.False(watch.Poll(), "the load has written nothing yet");

        Activate("KeyboardMouseOnly");
        Assert.True(watch.Poll());
        Assert.Null(watch.Fallback);

        loads = 2;
        Assert.False(watch.Poll());

        Activate("Custom");
        Assert.True(watch.Poll());
        Activate("KeyboardMouseOnly");
        Assert.True(watch.Poll());
        Assert.NotNull(watch.Fallback);
    }

    [Fact]
    public void AProfileD47LoadsIsNotAFallbackButALaterSwitchIs()
    {
        Activate("KeyboardMouseOnly");
        Assert.True(_profiles.Save("default").Done);
        Activate("Custom");
        Assert.True(_watch.Poll());

        Assert.True(_profiles.Load("default").Done);
        Assert.True(_watch.Poll());
        Assert.Equal("KeyboardMouseOnly", _watch.Current.PresetName);
        Assert.Null(_watch.Fallback);

        Activate("Custom");
        Assert.True(_watch.Poll());
        Activate("KeyboardMouseOnly");
        Assert.True(_watch.Poll());
        Assert.Equal("Custom", _watch.Fallback?.From);
    }
}
