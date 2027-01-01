using D47.Core.Capabilities.Builtin;
using D47.Core.Input;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Input;

/// <summary>D47 keeps the last five different sets of bindings without being asked (#3078).</summary>
[Trait("Category", "Integration")]
public sealed class TheLastFiveBindingsAreCopiedAutomaticallyTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 12, 4, 18, 30, 0, TimeSpan.Zero);

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("d47-automatic-bindings-");
    private readonly BindingProfiles _store;

    private string Bindings => Path.Combine(_root.FullName, "Bindings");

    private string Profiles => Path.Combine(_root.FullName, "binding-profiles");

    private string Binds => Path.Combine(Bindings, "Custom.4.2.binds");

    public TheLastFiveBindingsAreCopiedAutomaticallyTests()
    {
        Directory.CreateDirectory(Bindings);
        File.WriteAllText(Path.Combine(Bindings, "StartPreset.4.start"), "Custom\nCustom\nCustom\nCustom");
        File.WriteAllText(Binds, "set 0");
        _store = new BindingProfiles(Bindings, Profiles, () => false, NullLogger.Instance);
    }

    public void Dispose() => _root.Delete(recursive: true);

    /// <summary>Writes a set of bindings and copies it, that many minutes after 18:30.</summary>
    private void Copy(string set, int minute)
    {
        File.WriteAllText(Binds, set);
        _store.KeepAutomaticCopy(Start.AddMinutes(minute));
    }

    private string[] Folders() =>
        [.. Directory.GetDirectories(Profiles).Select(path => Path.GetFileName(path)).Order(StringComparer.Ordinal)];

    [Fact]
    public void ACopyIsNamedByDateAndTimeAndLoadsLikeASavedProfile()
    {
        Copy("first", 0);
        Assert.Equal(["automatic 2026-12-04 1830"], _store.Names);
        Assert.True(BindingProfiles.IsValidName(_store.Names[0]));

        File.WriteAllText(Binds, "reset by Elite");
        var loaded = _store.Load("automatic 2026-12-04 1830");

        Assert.True(loaded.Done, loaded.Reply);
        Assert.Equal("first", File.ReadAllText(Binds));
    }

    [Fact]
    public void ASixthCopyRemovesTheOldestAndNothingTheCommanderSaved()
    {
        Assert.True(_store.Save("sim pit").Done);
        Assert.True(_store.Load("sim pit").Done);

        for (var minute = 0; minute < 6; minute++)
        {
            Copy($"set {minute}", minute);
        }

        Assert.Equal(
            [
                BindingProfiles.BeforeLastLoad,
                "sim pit",
                "automatic 2026-12-04 1835",
                "automatic 2026-12-04 1834",
                "automatic 2026-12-04 1833",
                "automatic 2026-12-04 1832",
                "automatic 2026-12-04 1831",
            ],
            _store.Names);
    }

    [Fact]
    public void ASetThatMatchesACopyMakesNoneAndBecomesTheNewest()
    {
        for (var minute = 0; minute < 5; minute++)
        {
            Copy($"set {minute}", minute);
        }

        Copy("set 0", 5);
        Assert.Equal(5, _store.Names.Count);
        Assert.Equal("automatic 2026-12-04 1830", _store.Names[0]);

        Copy("set 6", 6);
        Assert.Contains("automatic 2026-12-04 1830", _store.Names);
        Assert.DoesNotContain("automatic 2026-12-04 1831", _store.Names);
    }

    [Fact]
    public void TwoCopiesInOneMinuteAreBothKept()
    {
        Copy("first", 0);
        Copy("second", 0);

        Assert.Equal(["automatic 2026-12-04 1830 2", "automatic 2026-12-04 1830"], _store.Names);
    }

    [Fact]
    public void ACopyMadeAfterTheClockIsSetBackIsStillTheNewest()
    {
        for (var minute = 10; minute < 15; minute++)
        {
            Copy($"set {minute}", minute);
        }

        Copy("later", 0);

        Assert.Equal("automatic 2026-12-04 1830", _store.Names[0]);
        Assert.Equal(5, _store.Names.Count);
    }

    [Fact]
    public void ABindingsFileStillBeingWrittenMakesNoCopyUntilTheNextChange()
    {
        Copy("first", 0);

        using (var elite = new FileStream(Binds, FileMode.Create, FileAccess.Write, FileShare.ReadWrite))
        {
            elite.Write("half"u8);
            elite.Flush();
            _store.KeepAutomaticCopy(Start.AddMinutes(1));
        }

        Assert.Equal(["automatic 2026-12-04 1830"], Folders());

        Copy("whole", 2);
        Assert.Equal(["automatic 2026-12-04 1830", "automatic 2026-12-04 1832"], Folders());
    }

    [Fact]
    public void ACopyThatCannotBeWrittenLeavesNoFolder()
    {
        // A file where the copy's folder goes fails the move, after the copy is staged.
        Directory.CreateDirectory(Profiles);
        File.WriteAllText(Path.Combine(Profiles, "automatic 2026-12-04 1830"), "in the way");

        Copy("first", 0);

        Assert.Empty(Folders());
    }

    [Fact]
    public void NoBindingsMakeNoCopy()
    {
        Directory.Delete(Bindings, recursive: true);

        _store.KeepAutomaticCopy(Start);

        Assert.False(Directory.Exists(Profiles));
    }

    [Fact]
    public void TheCommanderCannotSaveUnderAnAutomaticName() =>
        Assert.False(_store.Save("Automatic 2026-12-04 1830").Done);

    [Fact]
    public async Task TheListNamesAutomaticCopiesAfterTheCommandersOwn()
    {
        Assert.True(_store.Save("sim pit").Done);
        Copy("first", 0);
        Copy("second", 1);

        var list = BindingProfilesCapability.Create(_store).Tools.Single(tool => tool.Name == "list_binding_profiles");
        var result = await list.Handler(BindingProfilesCapability.ArgumentsFor(string.Empty), CancellationToken.None);

        Assert.Equal(
            "1 saved: sim pit. 2 automatic copies: automatic 2026-12-04 1831, automatic 2026-12-04 1830.",
            result.Content);
    }

    [Fact]
    public void TheLostBindingsWarningDoesNotNameAutomaticCopies() =>
        Assert.Equal(["sim pit"], PresetFallback.Named(["sim pit", "automatic 2026-12-04 1830"]));
}
