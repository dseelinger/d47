using D47.Core.Journal;
using D47.Core.Ships;
using D47.Core.Tests.Journal;
using Xunit;

namespace D47.Core.Tests.Ships;

/// <summary>The power gauge leaves out a fitted module that is switched off.</summary>
public sealed class ASwitchedOffModuleDrawsNothingTests
{
    private const string Cannon = "MediumHardpoint1";

    private const string CannonItem = "hpt_plasmaaccelerator_fixed_medium";

    private const string Boarded = """{"timestamp":"3311-01-01T00:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}""";

    /// <summary>A ship over its plant's output with the hardpoints out, by less than its cannon draws.</summary>
    private static string Loadout(bool cannonOn, int shipId = 1, string cannonPriority = "\"Priority\":2,") =>
        $$"""
        {"timestamp":"3311-01-01T00:00:01Z","event":"Loadout","Ship":"cobramkv","ShipID":{{shipId}},"UnladenMass":190.0,"CargoCapacity":0,"Modules":[
        {"Slot":"PowerPlant","Item":"int_powerplant_size3_class1","On":true,"Priority":0},
        {"Slot":"MainEngines","Item":"int_engine_size4_class5","On":true,"Priority":0},
        {"Slot":"FrameShiftDrive","Item":"int_hyperdrive_overcharge_size4_class5","On":true,"Priority":0},
        {"Slot":"Slot01_Size4","Item":"int_shieldgenerator_size4_class1","On":true,"Priority":1},
        {"Slot":"MediumHardpoint1","Item":"{{CannonItem}}",{{cannonPriority}}"On":{{(cannonOn ? "true" : "false")}}}]}
        """.ReplaceLineEndings(" ");

    private static ShipLoadout Flown(string loadout) => JournalScript.State([Boarded, loadout]).Ship;

    private static ShipBuild Build(ShipLoadout loadout, params SlotPlan[] plans) =>
        new("F1", "ship-1", loadout.Type!, loadout.ShipId, loadout.Name, plans);

    private static void AssertCannonLeftOut(PowerGauge power)
    {
        Assert.True(power.Fits);
        Assert.Equal(power.Retracted, power.Deployed, 6);
        Assert.False(power.Draw.ContainsKey(Cannon));
        Assert.DoesNotContain(power.Modules, module => module.Slot == Cannon);
        Assert.Equal([1, 2], power.Groups!.Keys.Order());
    }

    [Fact]
    public void AShipThatFitsOnlyWithAModuleOffFits()
    {
        var on = Flown(Loadout(cannonOn: true));
        var off = Flown(Loadout(cannonOn: false));

        Assert.False(ShipGauges.Read(Build(on), on).Power!.Fits);
        AssertCannonLeftOut(ShipGauges.Read(Build(off), off).Power!);
    }

    [Fact]
    public void AFigureFromModulesInfoDoesNotPutItBack()
    {
        var off = Flown(Loadout(cannonOn: false));
        var measured = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase) { [Cannon] = 9.99 };

        AssertCannonLeftOut(ShipGauges.Read(Build(off), off, measured).Power!);
    }

    [Fact]
    public void ARememberedShipLeavesItOutToo()
    {
        var state = JournalScript.State([Boarded, Loadout(cannonOn: false), Loadout(cannonOn: true, shipId: 2)]);
        var remembered = state.Loadouts.For(1)!.Loadout;

        Assert.Equal(2, state.Ship.ShipId);
        AssertCannonLeftOut(ShipGauges.Read(Build(remembered), remembered).Power!);
    }

    [Fact]
    public void AnUnknownPriorityOnItDoesNotHideTheGroups()
    {
        var off = Flown(Loadout(cannonOn: false, cannonPriority: string.Empty));

        Assert.NotNull(ShipGauges.Read(Build(off), off).Power!.Groups);
    }

    [Theory]
    [InlineData(CannonItem, null, null)]
    [InlineData(null, "Overcharged Weapon", null)]
    [InlineData(null, null, "Thermal Conduit")]
    public void APlannedChangeInItsSlotCountsAsSwitchedOn(string? variant, string? blueprint, string? experimental)
    {
        var on = Flown(Loadout(cannonOn: true));
        var off = Flown(Loadout(cannonOn: false));
        var plan = new SlotPlan(Cannon, blueprint, blueprint is null ? 0 : 5, experimental) { Variant = variant };

        AssertCountedAsOn(on, off, plan);
        Assert.True(ShipGauges.Read(Build(off, plan), off).Power!.Draw.ContainsKey(Cannon));
    }

    [Fact]
    public void APlannedModuleWithNoSizeCountsAsSwitchedOn() =>
        AssertCountedAsOn(
            Flown(Loadout(cannonOn: true)),
            Flown(Loadout(cannonOn: false)),
            new SlotPlan(Cannon, Module: "Plasma Accelerator"));

    private static void AssertCountedAsOn(ShipLoadout on, ShipLoadout off, SlotPlan plan)
    {
        var power = ShipGauges.Read(Build(off, plan), off).Power!;

        Assert.True(power.Deployed > power.Retracted);
        Assert.Equal(ShipGauges.Read(Build(on, plan), on).Power!.Deployed, power.Deployed, 6);
    }

    [Fact]
    public void MassJumpRangeAndCombatFiguresStillCountIt()
    {
        var on = Flown(Loadout(cannonOn: true));
        var off = Flown(Loadout(cannonOn: false));

        var with = ShipGauges.Read(Build(on), on);
        var without = ShipGauges.Read(Build(off), off);

        Assert.NotNull(with.Jump);
        Assert.Equal(with.Jump, without.Jump);
        Assert.Equal(with.Combat, without.Combat);
        Assert.Equal(ShipGauges.ReadForSearch(Build(on), on).Mass, ShipGauges.ReadForSearch(Build(off), off).Mass);
    }

    [Fact]
    public void ABuildSearchCountsEveryModule()
    {
        var on = Flown(Loadout(cannonOn: true));
        var off = Flown(Loadout(cannonOn: false));

        var power = ShipGauges.ReadForSearch(Build(off), off).Gauges.Power!;

        Assert.False(power.Fits);
        Assert.Equal(ShipGauges.Read(Build(on), on).Power!.Deployed, power.Deployed, 6);
        Assert.Contains(power.Modules, module => module.Slot == Cannon);
    }
}
