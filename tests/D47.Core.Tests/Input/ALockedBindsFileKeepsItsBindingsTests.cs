using System.IO;
using D47.Core.Input;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Input;

/// <summary>Elite holding a bindings file open does not cost the Commander their bindings.</summary>
[Trait("Category", "Integration")]
public class ALockedBindsFileKeepsItsBindingsTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(), "d47-locked-binds-tests", Guid.NewGuid().ToString("N"));

    private string Bindings => Path.Combine(_root, "Options", "Bindings");

    private string Game => Path.Combine(_root, "Game");

    public void Dispose() => GC.SuppressFinalize(this);

    private void StartPreset(string name) =>
        File.WriteAllText(Path.Combine(Bindings, name), "Custom\nCustom\n");

    private void Binds(string key)
    {
        var body =
            "<Root PresetName=\"Custom\">"
            + "<YawLeftButton>"
            + $"<Primary Device=\"Keyboard\" Key=\"{key}\" />"
            + "<Secondary Device=\"{NoDevice}\" Key=\"\" />"
            + "</YawLeftButton>"
            + "</Root>";

        File.WriteAllText(Path.Combine(Bindings, "Custom.4.2.binds"), body);
    }

    private BindsWatch Watch() => new(new DiskFileSystem(), Bindings, [Game], NullLogger.Instance) { Dispatch = work => work() };

    /// <summary>Holds the preset file exactly as Elite does while it writes one.</summary>
    private FileStream Lock() =>
        new(Path.Combine(Bindings, "StartPreset.4.start"), FileMode.Open, FileAccess.Read, FileShare.None);

    [Fact]
    public void AFileLockedWhileItIsPolledDoesNotCostTheBindingsAlreadyLoaded()
    {
        Directory.CreateDirectory(Bindings);
        StartPreset("StartPreset.4.start");
        Binds("Key_Q");

        var watch = Watch();

        Assert.Single(watch.Current.Bindings);
        Assert.Equal("Custom", watch.Current.PresetName);

        // Elite rewrites the preset file and holds it while it does.
        File.SetLastWriteTimeUtc(
            Path.Combine(Bindings, "StartPreset.4.start"),
            DateTime.UtcNow.AddMinutes(1));

        using (Lock())
        {
            Assert.False(watch.Poll(), "a read that could not be made is not a reload");

            Assert.Single(watch.Current.Bindings);
            Assert.Equal(
                "Custom",
                watch.Current.PresetName);
        }
    }

    [Fact]
    public void TheReadIsTriedAgainOnceTheFileIsLetGoOf()
    {
        Directory.CreateDirectory(Bindings);
        StartPreset("StartPreset.4.start");
        Binds("Key_Q");

        var watch = Watch();

        // A rebind: the file moves and its content changes, so a successful read must land on the new key
        // rather than on the one already held.
        Binds("Key_Z");

        File.SetLastWriteTimeUtc(
            Path.Combine(Bindings, "StartPreset.4.start"),
            DateTime.UtcNow.AddMinutes(1));

        using (Lock())
        {
            Assert.False(watch.Poll(), "locked");
            Assert.False(watch.Poll(), "still locked");
        }

        // The lock is a moment and the file never moves again, so the next read has to come from the watcher
        // trying rather than from another change notification — which is the half of #24 that made a
        // transient fault permanent.
        Assert.True(watch.Poll(), "the read is tried again once the file is readable");

        Assert.Equal("Key_Z", watch.Current.Bindings[0].Key);
    }

    /// <summary>Each of the four lines names a preset of its own, and any of their files can be the locked one.</summary>
    [Theory]
    [InlineData("General")]
    [InlineData("Ship")]
    [InlineData("Buggy")]
    [InlineData("Feet")]
    public void OnePresetFileLockedKeepsTheBindingsOfAllFour(string locked)
    {
        Directory.CreateDirectory(Bindings);
        File.WriteAllText(Path.Combine(Bindings, "StartPreset.4.start"), "General\nShip\nBuggy\nFeet\n");

        foreach (var preset in (string[])["General", "Ship", "Buggy", "Feet"])
        {
            Write(preset, "Key_Q");
        }

        var watch = Watch();
        var loaded = watch.Current;

        Write(locked, "Key_Z");
        File.SetLastWriteTimeUtc(FileOf(locked), DateTime.UtcNow.AddMinutes(1));

        using (new FileStream(FileOf(locked), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            for (var poll = 0; poll < 40; poll++)
            {
                Assert.False(watch.Poll());
            }

            Assert.Same(loaded, watch.Current);
        }

        File.SetLastWriteTimeUtc(FileOf(locked), DateTime.UtcNow.AddMinutes(2));

        Assert.True(watch.Poll());
        Assert.NotEmpty(watch.Current.Using("Z"));

        string FileOf(string preset) => Path.Combine(Bindings, preset + ".4.2.binds");

        void Write(string preset, string key) => File.WriteAllText(
            FileOf(preset),
            "<Root>"
            + string.Concat(((string[])["UI_Up", "LandingGearToggle", "HeadlightsBuggyButton", "HumanoidBattery"])
                .Select(action => $"<{action}><Primary Device=\"Keyboard\" Key=\"{key}\" /></{action}>"))
            + "</Root>");
    }

    [Fact]
    public void ALockedFileIsNotReportedAsAMissingOne()
    {
        Directory.CreateDirectory(Bindings);
        StartPreset("StartPreset.4.start");
        Binds("Key_Q");

        using (Lock())
        {
            Assert.Empty(BindsResolver.ActivePresetNames(new DiskFileSystem(), Bindings, NullLogger.Instance, out var locked));
            Assert.True(locked, "a file something else has open is not a file that is absent");
        }

        Assert.Equal(
            ["Custom", "Custom", "Custom", "Custom"],
            BindsResolver.ActivePresetNames(new DiskFileSystem(), Bindings, NullLogger.Instance, out var free));
        Assert.False(free);
    }

    /// <summary>
    /// The other half of the rule: a Commander who genuinely has no bindings still gets the correct
    /// answer, and a fix that kept stale bindings for ever would be its own defect.
    /// </summary>
    [Fact]
    public void NoStartPresetAtAllIsStillAnsweredAsNoBindings()
    {
        Directory.CreateDirectory(Bindings);

        var watch = Watch();

        Assert.Empty(watch.Current.Bindings);
        Assert.False(watch.Current.IsKnown);
    }
}
