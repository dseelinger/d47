using D47.Core.Input;
using D47.Core.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Input;

/// <summary>Elite keeps a preset each for general, ship, SRV and on-foot controls, and each action is read from its own (#3114).</summary>
public class EachActionUsesTheKeysOfItsOwnPresetTests
{
    private static readonly string Bindings = Path.GetFullPath("bindings");

    /// <summary>Every action the tests look at; each preset binds them all to one key.</summary>
    private static readonly string[] Actions =
    [
        "LandingGearToggle", "ShipSpotLightToggle", "HeadlightsBuggyButton", "HumanoidToggleFlashlightButton",
        "GalaxyMapHome", "UI_Select", "YawLeftButton",
    ];

    private readonly MemoryFileSystem _files = new();

    private readonly RecordingLogger _log = new();

    private void StartPreset(string contents) =>
        _files.WriteText(Path.Combine(Bindings, "StartPreset.4.start"), contents);

    private static string FileOf(string preset) => Path.Combine(Bindings, preset + ".4.2.binds");

    private void Preset(string name, string key, int button) =>
        _files.WriteText(FileOf(name), Body(key, button));

    private static string Body(string key, int button) =>
        "<Root>"
        + string.Concat(Actions.Select(action =>
            $"<{action}><Primary Device=\"Keyboard\" Key=\"{key}\" />"
            + $"<Secondary Device=\"231D0200\" Key=\"Joy_{button}\" /></{action}>"))
        + "</Root>";

    private void FourPresets()
    {
        StartPreset("General\nShip\nBuggy\nFeet");
        Preset("General", "Key_G", 1);
        Preset("Ship", "Key_S", 2);
        Preset("Buggy", "Key_B", 3);
        Preset("Feet", "Key_F", 4);
    }

    private ResolvedBinds Resolve() => BindsResolver.Resolve(_files, Bindings, [], _log);

    private static string? KeyFor(string action, EliteBinds binds, ControlContext context) =>
        ActionReachability.Resolve(GameActions.Find(action)!, binds, context).Binding?.Key;

    [Theory]
    [InlineData("landing_gear", ControlContext.NormalSpace, "Key_S")]
    [InlineData("lights", ControlContext.NormalSpace, "Key_S")]
    [InlineData("lights", ControlContext.Fighter, "Key_S")]
    [InlineData("lights", ControlContext.Nomad, "Key_S")]
    [InlineData("lights", ControlContext.Srv, "Key_B")]
    [InlineData("lights", ControlContext.OnFoot, "Key_F")]
    [InlineData("galaxy_map_home", ControlContext.Srv, "Key_G")]
    [InlineData("ui_select", ControlContext.NormalSpace, "Key_G")]
    public void WithFourPresetsAnActionPressesTheKeyOfItsOwn(string action, ControlContext context, string key)
    {
        FourPresets();

        Assert.Equal(key, KeyFor(action, Resolve().Binds, context));
    }

    [Theory]
    [InlineData("BuggyPrimaryFireButton", PresetLine.Srv)]
    [InlineData("ToggleDriveAssist", PresetLine.Srv)]
    [InlineData("HumanoidJumpButton", PresetLine.OnFoot)]
    [InlineData("GalaxyMapOpen_Humanoid", PresetLine.OnFoot)]
    [InlineData("LandingGearToggle", PresetLine.Ship)]
    [InlineData("ToggleFlightAssist", PresetLine.Ship)]
    [InlineData("NightVisionToggle", PresetLine.General)]
    [InlineData("RecallDismissShip", PresetLine.General)]
    [InlineData("UI_Up", PresetLine.General)]
    [InlineData("UI_Toggle", PresetLine.General)]
    [InlineData("YawLeftButton", PresetLine.General, PresetLine.Ship)]
    public void AnActionBelongsToThePresetItsNameOrItsModesSay(string action, params PresetLine[] lines) =>
        Assert.Equal(lines, PresetLines.Of(action));

    [Fact]
    public void WithOnePresetOnEveryLineTheBindingsAreTheFilesOwn()
    {
        StartPreset("Ship\nship\nSHIP\nShip");
        Preset("Ship", "Key_S", 2);

        var binds = Resolve().Binds;
        var file = EliteBinds.Parse(_files, FileOf("Ship"), "Ship", NullLogger.Instance);

        Assert.Equal(file.Bindings.Select(Shown), binds.Bindings.Select(Shown));
        Assert.Equal("Ship", binds.PresetsInUse);
        Assert.DoesNotContain(_log.Lines, line => line.Contains("presets differ", StringComparison.Ordinal));

        static string Shown(EliteBinding binding) => $"{binding.Action} {binding.Slot} {binding.Device} {binding.Key}";
    }

    [Theory]
    [InlineData("General\nShip", "Key_G")]
    [InlineData("General\nShip\n\nFeet", "Key_G")]
    [InlineData("General\nShip\nBuggy\nFeet", "Key_B")]
    public void AMissingOrEmptyLineUsesTheGeneralPreset(string contents, string srvKey)
    {
        FourPresets();
        StartPreset(contents);

        Assert.Equal(srvKey, KeyFor("lights", Resolve().Binds, ControlContext.Srv));
    }

    [Theory]
    [InlineData("G", 0, "GalaxyMapHome,UI_Select,YawLeftButton")]
    [InlineData("S", 1, "LandingGearToggle,ShipSpotLightToggle,YawLeftButton")]
    [InlineData("B", 2, "HeadlightsBuggyButton")]
    [InlineData("F", 3, "HumanoidToggleFlashlightButton")]
    public void AKeyOrButtonInUseIsFoundInEveryPreset(string key, int button, string actions)
    {
        FourPresets();
        var binds = Resolve().Binds;

        Assert.Equal(actions, string.Join(",", binds.Using(key).Select(binding => binding.Action)));
        Assert.Equal(actions, string.Join(",", binds.UsingJoystickButton(button).Select(binding => binding.Action)));
    }

    [Fact]
    public void AnActionTakenFromTwoLinesOnOnePresetIsThereOnce()
    {
        FourPresets();
        StartPreset("General\nGeneral\nBuggy\nGeneral");

        Assert.Single(Resolve().Binds.Using("G"), binding => binding.Action == "YawLeftButton");
    }

    [Fact]
    public void TheNameAndFileStayTheGeneralPresetsAndTheLogNamesEveryOne()
    {
        FourPresets();

        var binds = Resolve().Binds;

        Assert.Equal("General", binds.PresetName);
        Assert.Equal(FileOf("General"), binds.SourceFile);
        Assert.Equal("General, Ship, Buggy, Feet", binds.PresetsInUse);
        Assert.Contains("Elite's active presets differ: general General, ship Ship, SRV Buggy, on foot Feet", _log.Lines);
    }

    [Fact]
    public void AnActionWhosePresetHasNoFileIsNotSaidToBeUnbound()
    {
        FourPresets();
        StartPreset("General\nGone\nBuggy\nFeet");

        var resolved = Resolve();
        var gear = ActionReachability.Resolve(
            GameActions.Find("landing_gear")!, resolved.Binds, ControlContext.NormalSpace);

        Assert.False(resolved.Unreadable);
        Assert.Equal(ActionAvailability.BindsUnknown, gear.Availability);
        Assert.Equal("Key_B", KeyFor("lights", resolved.Binds, ControlContext.Srv));
    }

    [Theory]
    [InlineData("General")]
    [InlineData("Ship")]
    [InlineData("Buggy")]
    [InlineData("Feet")]
    public void APresetFileThatCannotBeReadMakesTheWholeReadUnreadable(string preset)
    {
        FourPresets();
        Assert.False(Resolve().Unreadable);

        _files.WriteText(FileOf(preset), "<Root><LandingGear");

        Assert.True(Resolve().Unreadable);
    }

    [Fact]
    public void APresetThatCannotBeReadAtStartIsReadAgainOnTheNextPoll()
    {
        FourPresets();
        _files.WriteText(FileOf("Ship"), "<Root><LandingGear");

        var watch = new BindsWatch(_files, Bindings, [], _log) { Dispatch = work => work() };
        Assert.Null(KeyFor("landing_gear", watch.Current, ControlContext.NormalSpace));

        Assert.False(watch.Poll(), "still cut short");
        Assert.Equal("Key_B", KeyFor("lights", watch.Current, ControlContext.Srv));

        Preset("Ship", "Key_S", 2);

        Assert.True(watch.Poll());
        Assert.Equal("Key_S", KeyFor("landing_gear", watch.Current, ControlContext.NormalSpace));
        Assert.Contains(_log.Entries, entry =>
            entry.Level == LogLevel.Information
            && entry.Message.EndsWith("from preset General, Ship, Buggy, Feet", StringComparison.Ordinal));
    }
}
