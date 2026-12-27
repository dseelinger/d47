using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Checklists;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Ships;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Ships;

/// <summary>
/// Standard Engineering plans the armour, thrusters and frame shift drive, keeps each slot's module, variant and
/// priority, and leaves every other slot alone (#3041).
/// </summary>
public class StandardEngineeringPlansThreeSlotsTests
{
    private const string AllAlready = "The armour, thrusters and frame shift drive already have Standard Engineering.";

    private static readonly string[] Slots = ["Armour", "MainEngines", "FrameShiftDrive"];

    private static readonly string EngineeredArmour =
        Module("Armour", "python_armour_grade1", "Armour_HeavyDuty", "special_armour_chunky");

    private static readonly string EngineeredDrive =
        Module("FrameShiftDrive", "int_hyperdrive_size5_class5", "FSD_LongRange", "special_fsd_heavy");

    private static readonly SlotPlan ThrustersPlanned = new("MainEngines", "Dirty Drive Tuning", 5, "Drag Drives");

    private static string Module(string slot, string item, string? blueprint = null, string? effect = null, int level = 5) =>
        blueprint is null
            ? $$"""{ "Slot":"{{slot}}", "Item":"{{item}}", "On":true }"""
            : $$"""{ "Slot":"{{slot}}", "Item":"{{item}}", "On":true, "Engineering":{ "BlueprintName":"{{blueprint}}", "Level":{{level}}, "Quality":1.0, "ExperimentalEffect":"{{effect}}" } }""";

    private static string EngineeredThrusters(string item) =>
        Module("MainEngines", item, "Engine_Dirty", "special_engine_overloaded");

    private static (ShipPlanService Ships, string BuildId) Owned(params string[] modules)
    {
        var ships = Service(
            $$"""
            { "timestamp":"2026-11-10T09:00:05Z", "event":"Loadout", "Ship":"python", "ShipID":21, "ShipName":"Reaper",
              "Modules":[ {{string.Join(",", modules)}} ] }
            """);

        return (ships, ships.BuildFor(21, "python", "Reaper").Id);
    }

    private static (ShipPlanService Ships, string BuildId) Intended()
    {
        var ships = Service(null);

        return (ships, ships.Intend("python")!.Id);
    }

    private static ShipPlanService Service(string? loadout)
    {
        var install = new MemoryInstall();
        var game = new GameStateStore();

        void Play(string line)
        {
            Assert.True(JournalEvent.TryParse(line, NullLogger.Instance, out var parsed));
            game.Apply(parsed!);
        }

        Play("""{ "timestamp":"2026-11-10T08:00:00Z", "event":"Commander", "FID":"F1", "Name":"Ada Quill" }""");

        if (loadout is not null)
        {
            Play(loadout);
        }

        var checklists = new ChecklistService(
            new ChecklistStore(
                Path.Combine(install.Root, "checklist.json"),
                new MemoryFileSystem(),
                NullLogger<ChecklistStore>.Instance),
            new ChecklistProposalStore(
                Path.Combine(install.Root, "checklist-proposals.json"),
                new MemoryFileSystem(),
                NullLogger<ChecklistProposalStore>.Instance),
            () => game.Active);

        return new ShipPlanService(
            new ShipBuildStore(Path.Combine(install.Root, "ships.json"), install.Files, NullLogger<ShipBuildStore>.Instance),
            checklists,
            () => game.Active);
    }

    private static SlotPlan? Plan(ShipPlanService ships, string buildId, string slot) =>
        ships.Store.Find(buildId)!.For(slot);

    private static List<SlotPlan> Plans(ShipPlanService ships, string buildId) =>
        [.. ships.Store.Find(buildId)!.Slots.OrderBy(slot => slot.Slot, StringComparer.Ordinal)];

    [Fact]
    public void AnIntendedHullWithNothingPlannedGetsThreePlansThatNameNoModule()
    {
        var (ships, id) = Intended();

        Assert.Equal("Planned engineering on 3 core internals.", ships.StandardEngineering(id));

        Assert.Equal(3, Plans(ships, id).Count);
        Assert.Equal(new SlotPlan("Armour", "Heavy Duty", 5, "Deep Plating"), Plan(ships, id, "Armour"));
        Assert.Equal(ThrustersPlanned, Plan(ships, id, "MainEngines"));
        Assert.Equal(new SlotPlan("FrameShiftDrive", "Increased FSD Range", 5, "Mass Manager"), Plan(ships, id, "FrameShiftDrive"));
    }

    [Theory]
    [InlineData("Heavy Duty", "python_armour_grade3", "Deep Plating")]
    [InlineData("Dirty Drive Tuning", "int_engine_size3_class5_fast", "Drag Drives")]
    [InlineData("Increased FSD Range", "int_hyperdrive_size5_class5", "Mass Manager")]
    [InlineData("Increased FSD Range", "int_hyperdrive_overcharge_size5_class5", "Mass Manager")]
    public void TheCatalogueOffersEachBlueprintAndEffect(string blueprint, string symbol, string experimental)
    {
        var module = EliteSpecifications.Module(symbol);

        Assert.NotNull(module);
        Assert.Contains(BlueprintCatalogue.Named(blueprint, module), recipe => recipe.Name == blueprint && recipe.Grade == 5);
        Assert.Contains(BlueprintCatalogue.Named(experimental, module), recipe => recipe.Name == experimental);
    }

    [Fact]
    public void OtherEngineeringIsReplacedAndTheModuleVariantAndPriorityAreKept()
    {
        var (ships, id) = Intended();

        SlotPlan[] before =
        [
            new("Armour", "Lightweight", 5, "Deep Plating", "Military Grade Composite") { Variant = "python_armour_grade3", Priority = 2 },
            new("MainEngines", "Dirty Drive Tuning", 3, "Drag Drives", "Thrusters") { Variant = "int_engine_size6_class5", Priority = 3 },
            new("FrameShiftDrive", "Increased FSD Range", 5, "Deep Charge", "Frame Shift Drive (SCO)")
            {
                Variant = "int_hyperdrive_overcharge_size5_class5",
                Priority = 4,
            },
        ];

        foreach (var plan in before)
        {
            ships.Plan(id, plan);
        }

        Assert.Equal("Planned engineering on 3 core internals.", ships.StandardEngineering(id));

        foreach (var (plan, target) in before.Zip(ShipPlanService.StandardEngineered))
        {
            Assert.Equal(
                target with { Module = plan.Module, Variant = plan.Variant, Priority = plan.Priority },
                Plan(ships, id, plan.Slot));
        }
    }

    [Fact]
    public void EveryOtherSlotPlanIsUnchanged()
    {
        var (ships, id) = Intended();

        SlotPlan[] others =
        [
            new("PowerPlant", "Overcharged", 3, "Monstered", "Power Plant"),
            new("PowerDistributor", "Charge Enhanced", 5),
            new("LargeHardpoint1", Module: "Beam Laser"),
            SlotPlan.ToLeaveEmpty("Slot01_Size6"),
        ];

        foreach (var plan in others)
        {
            ships.Plan(id, plan);
        }

        ships.StandardEngineering(id);

        Assert.Equal(others.Length + 3, Plans(ships, id).Count);
        Assert.All(others, plan => Assert.Equal(plan, Plan(ships, id, plan.Slot)));
    }

    [Fact]
    public void ASecondPressPlansNothing()
    {
        var (ships, id) = Intended();

        ships.StandardEngineering(id);
        var before = Plans(ships, id);

        Assert.Equal(AllAlready, ships.StandardEngineering(id));
        Assert.Equal(before, Plans(ships, id));
    }

    [Fact]
    public void AFittedModuleThatHasItIsCountedAndNotPlanned()
    {
        var (ships, id) = Owned(
            EngineeredArmour,
            Module("MainEngines", "int_engine_size6_class5"),
            Module("FrameShiftDrive", "int_hyperdrive_size5_class5"));

        Assert.Equal("Planned engineering on 2 core internals; 1 already had it.", ships.StandardEngineering(id));
        Assert.Null(Plan(ships, id, "Armour"));
    }

    [Fact]
    public void AShipFittedWithAllThreeIsLeftUnplanned()
    {
        var (ships, id) = Owned(EngineeredArmour, EngineeredThrusters("int_engine_size6_class5"), EngineeredDrive);

        Assert.Equal(AllAlready, ships.StandardEngineering(id));
        Assert.Empty(Plans(ships, id));
    }

    [Theory]
    [InlineData("special_engine_haulage", 5)]
    [InlineData("special_engine_overloaded", 4)]
    public void AFittedModuleWithAnotherEffectOrALowerGradeIsPlanned(string effect, int level)
    {
        var (ships, id) = Owned(Module("MainEngines", "int_engine_size6_class5", "Engine_Dirty", effect, level));

        ships.StandardEngineering(id);

        Assert.Equal(ThrustersPlanned, Plan(ships, id, "MainEngines"));
    }

    [Fact]
    public void AnotherPlannedBlueprintIsReplacedWhereTheFittedModuleAlreadyHasIt()
    {
        var (ships, id) = Owned(EngineeredThrusters("int_engine_size6_class5"));

        ships.Plan(id, new SlotPlan("MainEngines", "Clean Drive Tuning", 5));
        ships.StandardEngineering(id);

        Assert.Equal(ThrustersPlanned, Plan(ships, id, "MainEngines"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheTwoPressesGiveTheSamePlanInEitherOrder(bool owned)
    {
        (ShipPlanService Ships, string BuildId) Open() => owned
            ? Owned(
                Module("Armour", "python_armour_grade1"),
                Module("MainEngines", "int_engine_size6_class2"),
                Module("FrameShiftDrive", "int_hyperdrive_overcharge_size5_class5"))
            : Intended();

        var (first, firstId) = Open();
        first.StandardA(firstId);
        first.StandardEngineering(firstId);

        var (second, secondId) = Open();
        second.StandardEngineering(secondId);
        second.StandardA(secondId);

        Assert.Equal(Plans(first, firstId), Plans(second, secondId));
        Assert.All(Slots, slot => Assert.True(Plan(first, firstId, slot)!.HasEngineering));
    }

    [Fact]
    public void AnEngineeredModuleTheRatingReplacesIsEngineeredByASecondPress()
    {
        var (ships, id) = Owned(EngineeredThrusters("int_engine_size6_class2"));

        ships.StandardEngineering(id);
        Assert.Null(Plan(ships, id, "MainEngines"));

        ships.StandardA(id);
        Assert.Equal("int_engine_size6_class5", Plan(ships, id, "MainEngines")!.Variant);
        Assert.False(Plan(ships, id, "MainEngines")!.HasEngineering);

        Assert.Equal("Planned engineering on 1 core internal; 2 already had it.", ships.StandardEngineering(id));

        var rated = Plan(ships, id, "MainEngines")!;

        Assert.Equal(ThrustersPlanned with { Module = rated.Module, Variant = "int_engine_size6_class5" }, rated);
    }

    [Theory]
    [InlineData("standard engineer this ship")]
    [InlineData("standard engineer my core internals")]
    public async Task ASpokenPhraseReachesTheProtectedTool(string phrase)
    {
        var (ships, id) = Intended();
        var capability = ShipsCapability.Create(ships);
        var router = new KeywordRouter(CapabilityRegistry.Build([capability]));

        Assert.Equal("standard_engineering", router.MatchToolCommand(phrase)?.ToolName);

        var tool = capability.Tools.Single(candidate => candidate.Name == "standard_engineering");

        Assert.True(tool.Protected);
        Assert.NotEmpty(tool.Exercise!);

        var said = await tool.Handler(
            new ToolArguments(new Dictionary<string, string> { ["ship"] = "python" }),
            TestContext.Current.CancellationToken);

        Assert.Equal("Planned engineering on 3 core internals.", said.Content);
        Assert.Equal(3, Plans(ships, id).Count);
    }
}
