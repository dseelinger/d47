using D47.App.Panel;
using D47.Core.Checklists;
using D47.Core.Journal;
using D47.Core.Ships;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>The Say line on a ship slot's page names the slot as the page does and a blueprint it can take (#2870).</summary>
public class ASlotPageSuggestsAPhraseThatFitsTheSlotTests
{
    private const string Fitted =
        """[{"Slot":"MainEngines","Item":"int_engine_size5_class5","On":true},{"Slot":"FrameShiftDrive","Item":"int_hyperdrive_size5_class5","On":true},{"Slot":"CargoHatch","Item":"modularcargobaydoor","On":true}]""";

    private static (ShipsMode Mode, string Key) Fleet(SlotPlan? plan, string modules)
    {
        var paths = new D47.Core.AppPaths(TestSurface.MemoryFolder("d47-slot-say-tests"));
        var store = new GameStateStore();

        foreach (var line in new[]
                 {
                     """{"timestamp":"2026-08-19T09:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}""",
                     """{"timestamp":"2026-08-19T09:00:00Z","event":"Loadout","Ship":"cobramkv","ShipID":12,"ShipName":"Reaper","CargoCapacity":8,"Modules":"""
                         + modules + "}",
                 })
        {
            Assert.True(JournalEvent.TryParse(line, NullLogger.Instance, out var parsed));
            store.Apply(parsed!);
        }

        var live = store.Active!;
        var checklists = TestSurface.Checklists(paths.Data);
        var ships = TestSurface.ShipPlans(checklists, paths.Data, () => live);
        var build = ships.BuildFor(12, "cobramkv", "Reaper");

        if (plan is not null)
        {
            ships.Plan(build.Id, plan);
        }

        var mode = new ShipsMode(ships, checklists, () => live);

        return (mode, Assert.Single(mode.Items()).Key);
    }

    [Fact]
    public void APlannedSlotNamesItsBlueprintAtItsGradeAndItsOwnName()
    {
        var (mode, key) = Fleet(new SlotPlan("FrameShiftDrive", "Increased FSD Range", 5), Fitted);

        Assert.Equal("plan grade 5 increased fsd range on the frame shift drive", mode.SayAtSlot(key, "FrameShiftDrive"));
    }

    [Fact]
    public void AnUnplannedSlotNamesTheFirstBlueprintItsModuleCanTake()
    {
        var (mode, key) = Fleet(null, Fitted);

        var said = mode.SayAtSlot(key, "FrameShiftDrive");

        Assert.NotNull(said);
        Assert.EndsWith(" on the frame shift drive", said, StringComparison.Ordinal);
        Assert.StartsWith("plan grade ", said, StringComparison.Ordinal);
        Assert.DoesNotContain("dirty", said, StringComparison.Ordinal);
    }

    [Fact]
    public void ASlotWithNothingToEngineerDrawsNoSuggestion()
    {
        var (mode, key) = Fleet(null, Fitted);

        Assert.Null(mode.SayAtSlot(key, "CargoHatch"));
        Assert.Null(mode.SayAtSlot(key, "Slot01_Size4"));
    }

    [Fact]
    public void TheThrustersWithNoPlanStillSuggestDirtyDrives()
    {
        var (mode, key) = Fleet(null, Fitted);

        Assert.Equal("plan grade 5 dirty drives on the thrusters", mode.SayAtSlot(key, "MainEngines"));
    }
}
