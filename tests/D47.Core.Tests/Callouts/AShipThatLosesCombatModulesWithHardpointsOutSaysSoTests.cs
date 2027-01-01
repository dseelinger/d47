using System.Globalization;
using D47.Core.Callouts;
using D47.Core.Capabilities.Builtin;
using D47.Core.Configuration;
using D47.Core.Journal;
using D47.Core.Storage;
using D47.Core.Tests.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Callouts;

/// <summary><see cref="PowerOverdrawCallout"/>.</summary>
public sealed class AShipThatLosesCombatModulesWithHardpointsOutSaysSoTests
{
    private const string Engines = "int_engine_size4_class5";
    private const string Shield = "int_shieldgenerator_size4_class5";
    private const string Cannon = "hpt_multicannon_gimbal_medium";
    private const string Scoop = "int_fuelscoop_size4_class5";
    private const string Hatch = "modularcargobaydoor";
    private const string Assist = "int_supercruiseassist";
    private const string Booster = "hpt_shieldbooster_size0_class5";

    private readonly Dictionary<string, string> _said = [];

    private PowerOverdrawCallout _callout;

    public AShipThatLosesCombatModulesWithHardpointsOutSaysSoTests() => _callout = Callout();

    private PowerOverdrawCallout Callout() => new()
    {
        SaidFor = ship => _said.GetValueOrDefault(ship),
        RememberSaid = (ship, loadout) => _said[ship] = loadout,
    };

    /// <summary>One module drawing exactly <paramref name="draw"/>, in the game's priority 1 to 5.</summary>
    private static string Module(string slot, string item, double draw, int? priority, bool on = true) =>
        $$$"""{"Slot":"{{{slot}}}","Item":"{{{item}}}","On":{{{(on ? "true" : "false")}}},"""
        + (priority is { } group ? $"\"Priority\":{group - 1}," : string.Empty)
        + $$$"""
          "Engineering":{"BlueprintName":"Test","Modifiers":[{"Label":"PowerDraw","Value":{{{draw.ToString(CultureInfo.InvariantCulture)}}}}]}}
          """;

    /// <summary>A ship whose plant makes 10 megawatts.</summary>
    private static string Loadout(int shipId, params string[] modules) =>
        ($$$"""
         {"timestamp":"3311-01-01T00:00:01Z","event":"Loadout","Ship":"cobramkv","ShipID":{{{shipId}}},"Modules":[
         {"Slot":"PowerPlant","Item":"int_powerplant_size4_class5","On":true,"Priority":0,"Engineering":{"BlueprintName":"Test","Modifiers":[{"Label":"PowerCapacity","Value":10.0}]}},
         """ + string.Join(",", modules) + "]}").ReplaceLineEndings(" ");

    private static readonly string Overdrawn = Loadout(
        1,
        Module("MainEngines", Engines, 5, 1),
        Module("MediumHardpoint1", Cannon, 4.4, 2),
        Module("Slot01_Size4", Shield, 2, 3));

    private string[] Board(string loadout, bool priming = false, string commander = "F1")
    {
        var state = JournalScript.State(
            [$$"""{"timestamp":"3311-01-01T00:00:00Z","event":"Commander","FID":"{{commander}}","Name":"Jameson"}""", loadout]);

        return [.. _callout.Examine(JournalScript.Context(state, priming, loadout)).Select(a => a.Text)];
    }

    [Fact]
    public void TheOverdrawAndTheModuleThatShutsDownAreSaid() =>
        Assert.Equal(
            ["With hardpoints out this ship draws 1.4 megawatts more than its plant makes. The shield generator will shut down."],
            Board(Overdrawn));

    [Fact]
    public void ABuildThatFitsSaysNothing() =>
        Assert.Empty(Board(Loadout(
            1,
            Module("MainEngines", Engines, 5, 1),
            Module("MediumHardpoint1", Cannon, 3, 2),
            Module("Slot01_Size4", Shield, 2, 3))));

    [Fact]
    public void ABuildOverInEveryGroupNamesThreeAndCountsTheRest()
    {
        var said = Assert.Single(Board(Loadout(
            1,
            Module("MainEngines", Engines, 11, 1),
            Module("MediumHardpoint1", Cannon, 1, 2),
            Module("Slot01_Size4", Shield, 2, 3),
            Module("Slot02_Size4", Scoop, 0.5, 4),
            Module("CargoHatch", Hatch, 0.6, 5))));

        Assert.Equal(
            "With hardpoints out this ship draws 5.1 megawatts more than its plant makes. "
            + "The thrusters, the shield generator, the multi-cannon and two more will shut down.",
            said);
    }

    [Fact]
    public void ModulesOfOneNameAreSaidTogether()
    {
        var said = Assert.Single(Board(Loadout(
            1,
            Module("MainEngines", Engines, 9, 1),
            Module("TinyHardpoint1", Booster, 1.2, 2),
            Module("TinyHardpoint2", Booster, 1.2, 2))));

        Assert.EndsWith("Two shield boosters will shut down.", said, StringComparison.Ordinal);
    }

    [Fact]
    public void OnlyShedModulesGoingOffIsSilent() =>
        Assert.Empty(Board(Loadout(
            1,
            Module("MainEngines", Engines, 5, 1),
            Module("MediumHardpoint1", Cannon, 4.8, 2),
            Module("Slot02_Size4", Scoop, 0.5, 5),
            Module("CargoHatch", Hatch, 0.6, 5))));

    [Fact]
    public void AModuleNotUsedInAFightGoingOffIsSilent() =>
        Assert.Empty(Board(Loadout(
            1,
            Module("MainEngines", Engines, 5, 1),
            Module("MediumHardpoint1", Cannon, 4.9, 2),
            Module("Slot03_Size1", Assist, 0.3, 5))));

    [Fact]
    public void AnUnknownPriorityIsSilent() =>
        Assert.Empty(Board(Loadout(
            1,
            Module("MainEngines", Engines, 5, 1),
            Module("MediumHardpoint1", Cannon, 4.4, null),
            Module("Slot01_Size4", Shield, 2, 3))));

    [Theory]
    [InlineData("""{"Slot":"MediumHardpoint2","Item":"hpt_newerthanthetable_fixed_medium","On":true,"Priority":0}""")]
    [InlineData("""{"Slot":"PowerDistributor","Item":"int_powerdistributor_size4_class5","On":true,"Priority":0,"Engineering":{"BlueprintName":"PowerDistributor_PrioritySystems","Modifiers":[]}}""")]
    public void AModuleWithNoKnownFigureIsSilent(string module) =>
        Assert.Empty(Board(Loadout(
            1,
            module,
            Module("MainEngines", Engines, 5, 1),
            Module("MediumHardpoint1", Cannon, 4.4, 2),
            Module("Slot01_Size4", Shield, 2, 3))));

    [Fact]
    public void AModuleSwitchedOffIsNotCounted() =>
        Assert.Empty(Board(Loadout(
            1,
            Module("MainEngines", Engines, 5, 1),
            Module("MediumHardpoint1", Cannon, 4.4, 2, on: false),
            Module("Slot01_Size4", Shield, 2, 3))));

    [Fact]
    public void ItIsSaidOncePerShipAndLoadout()
    {
        Assert.Single(Board(Overdrawn));
        Assert.Empty(Board(Overdrawn));

        _callout = Callout();
        Assert.Empty(Board(Overdrawn));

        Assert.Single(Board(Overdrawn.Replace("\"ShipID\":1", "\"ShipID\":2", StringComparison.Ordinal)));
        Assert.Single(Board(Overdrawn, commander: "F2"));

        Assert.Single(Board(Loadout(
            1,
            Module("MainEngines", Engines, 5, 1),
            Module("MediumHardpoint1", Cannon, 4.5, 2),
            Module("Slot01_Size4", Shield, 2, 3))));
    }

    [Fact]
    public void AShipBoardedBeforeD47StartedIsJudgedOnTheFirstLiveTick()
    {
        Assert.Empty(Board(Overdrawn, priming: true));

        var state = JournalScript.State("""{"timestamp":"3311-01-01T00:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}""", Overdrawn);
        Assert.Single(_callout.Examine(JournalScript.Context(state, false)));
        Assert.Empty(_callout.Examine(JournalScript.Context(state, false)));
    }

    [Fact]
    public void TheShippedCalloutIsOnAndItsSettingTurnsItOff()
    {
        var (engine, settings) = ShippedCatalogue.Build();
        Assert.True(engine.IsEnabled(PowerOverdrawCallout.CalloutId));

        settings.Replace("test", current => current with { Callouts = current.Callouts with { PowerOverdraw = false } });
        ShippedCallouts.Apply(engine, settings, DateTimeOffset.UnixEpoch);

        Assert.False(engine.IsEnabled(PowerOverdrawCallout.CalloutId));
    }

    [Fact]
    public void WhatWasSaidIsReadBackAfterARestart()
    {
        var shipped = ShippedCatalogue.Build().Item1.Callouts.OfType<PowerOverdrawCallout>().Single();
        shipped.RememberSaid("F1:1", "A");
        shipped.RememberSaid("F1:2", "B");

        Assert.Equal("A", shipped.SaidFor("F1:1"));
        Assert.Null(shipped.SaidFor("F1:3"));

        var install = new MemoryInstall();
        new ViewStateStore(install.Paths, install.Files, NullLogger<ViewStateStore>.Instance)
            .Save(new ViewState { PowerOverdrawSaid = new Dictionary<string, string> { ["F1:1"] = "A" } });

        Assert.Equal(
            "A",
            new ViewStateStore(install.Paths, install.Files, NullLogger<ViewStateStore>.Instance).Load().PowerOverdrawSaid["F1:1"]);
    }

    [Theory]
    [InlineData("stop calling out power overdraw", false)]
    [InlineData("start calling out power overdraw", true)]
    public void TheCalloutIsSwitchedByVoice(string said, bool on)
    {
        var matched = TestSurface.For(new MemoryInstall()).Router.MatchSetting(said);

        Assert.NotNull(matched);
        Assert.Contains(CalloutCapability.PowerOverdrawKey, matched!.ToString(), StringComparison.Ordinal);
        Assert.Contains(on.ToString(), matched.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}
