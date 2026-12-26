using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Checklists;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Loadout;
using D47.Core.Ships;
using D47.Core.Storage;
using D47.Core.Tests.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Ships;

/// <summary>
/// A slot can be planned to be left empty: the figures drop the module, the plan is met once the journal shows the slot
/// empty, and the checklist gets one line for it (#3036).
/// </summary>
public class ASlotCanBePlannedEmptyTests
{
    private const int ShipId = 7;
    private const string Gun = "MediumHardpoint1";
    private const string OtherGun = "MediumHardpoint2";
    private const string Shield = "Slot03_Size5";
    private const string Rack = "Slot05_Size4";
    private const string EmptyCompartment = "Slot06_Size3";

    private static readonly (string Slot, string Item)[] Stock =
    [
        ("Armour", "krait_mkii_armour_grade1"),
        ("PowerPlant", "int_powerplant_size7_class1"),
        ("MainEngines", "int_engine_size6_class1"),
        ("FrameShiftDrive", "int_hyperdrive_size5_class1"),
        ("LifeSupport", "int_lifesupport_size4_class1"),
        ("PowerDistributor", "int_powerdistributor_size7_class1"),
        ("Radar", "int_sensors_size6_class1"),
        ("FuelTank", "int_fueltank_size5_class3"),
        (Shield, "int_shieldgenerator_size5_class1"),
        (Rack, "int_cargorack_size4_class1"),
        (Gun, "hpt_pulselaser_fixed_medium"),
        (OtherGun, "hpt_pulselaser_fixed_medium"),
        ("CargoHatch", "modularcargobaydoor"),
    ];

    private static JournalEvent Loadout(params string[] without) => JournalScript.Parse(
        $$"""
        {"timestamp":"2026-12-20T09:05:00Z","event":"Loadout","Ship":"krait_mkii","ShipID":{{ShipId}},"UnladenMass":500.0,
         "MaxJumpRange":12.0,"CargoCapacity":16,"FuelCapacity":{"Main":32.0,"Reserve":0.63},
         "Modules":[{{string.Join(",", Stock.Where(module => !without.Contains(module.Slot))
             .Select(module => $$"""{"Slot":"{{module.Slot}}","Item":"{{module.Item}}","On":true,"Priority":0}"""))}}]}
        """);

    private sealed class Bench
    {
        private readonly MemoryFileSystem _files = new();
        private readonly string _path;

        public Bench(bool seen = true, bool removeFulfilled = false)
        {
            var root = new MemoryInstall().Root;

            _path = Path.Combine(root, "ships.json");

            Game.Apply(JournalScript.Parse("""{"timestamp":"2026-12-20T09:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}"""));

            if (seen)
            {
                Game.Apply(Loadout());
            }

            Checklists = TestSurface.EmptyChecklists(root, () => Game.Active, () => removeFulfilled);
            Ships = new ShipPlanService(Store(), Checklists, () => Game.Active);
            Id = Ships.BuildFor(ShipId, "krait_mkii", "Fixture").Id;
        }

        public GameStateStore Game { get; } = new();

        public ChecklistService Checklists { get; }

        public ShipPlanService Ships { get; }

        public string Id { get; }

        public ShipBuild Build => Ships.Store.Find(Id)!;

        public string Text => _files.ReadText(_path)!;

        public ShipBuildStore Store() => new(_path, _files, NullLogger<ShipBuildStore>.Instance);

        /// <summary>The checklist lines, after a poll of the state as it is now.</summary>
        public IReadOnlyList<ChecklistItem> Polled()
        {
            Checklists.Poll();
            return Checklists.Document.Items;
        }

        public async Task<string> Say(params (string Name, string Value)[] arguments) =>
            (await ChecklistCapability.Create(Checklists, Ships).Tools.Single(tool => tool.Name == "plan_ship_build").Handler(
                new ToolArguments(arguments.ToDictionary(pair => pair.Name, pair => pair.Value)),
                TestContext.Current.CancellationToken)).Content;
    }

    private static readonly SlotPlan Engineered = new(Gun, "Overcharged Weapon", 5, "Scramble Spectrum");

    [Fact]
    public void ItReplacesThePlanThereAndClearingUndoesIt()
    {
        var bench = new Bench();
        bench.Ships.Plan(bench.Id, Engineered);

        Assert.Null(bench.Ships.LeaveEmpty(bench.Id, Gun));

        var plan = bench.Build.For(Gun)!;

        Assert.Equal(SlotPlan.ToLeaveEmpty(Gun), plan);
        Assert.False(plan.IsEmpty);
        Assert.False(plan.HasEngineering);
        Assert.Equal("leave empty", plan.Describe());

        Assert.True(bench.Ships.Clear(bench.Id, Gun));
        Assert.Null(bench.Build.For(Gun));
    }

    [Theory]
    [InlineData(Gun, null)]
    [InlineData(Shield, null)]
    [InlineData("PowerPlant", ShipPlanService.CoreNotEmpty)]
    [InlineData("Armour", ShipPlanService.CoreNotEmpty)]
    [InlineData(EmptyCompartment, ShipPlanService.NothingFitted)]
    [InlineData("CargoHatch", ShipPlanService.NotEmptiable)]
    public void ASlotIsRefusedWithItsReason(string slot, string? reason)
    {
        var bench = new Bench();

        Assert.Equal(reason, bench.Ships.LeaveEmpty(bench.Id, slot));
        Assert.Equal(reason is null, bench.Build.For(slot) is { LeaveEmpty: true });
    }

    [Fact]
    public void ASlotAlreadyPlannedEmptyAndAShipNeverSeenAreRefused()
    {
        var bench = new Bench();
        bench.Ships.LeaveEmpty(bench.Id, Gun);

        Assert.Equal(ShipPlanService.AlreadyEmpty, bench.Ships.WhyNotEmpty(bench.Build, Gun));
        Assert.Equal(ShipPlanService.NothingFitted, bench.Ships.WhyNotEmpty(bench.Ships.Intend("krait_mkii")!, Gun));

        var unseen = new Bench(seen: false);

        Assert.Equal(ShipPlanService.NothingFitted, unseen.Ships.WhyNotEmpty(unseen.Build, Gun));
        Assert.Equal(ShipPlanService.CoreNotEmpty, unseen.Ships.WhyNotEmpty(unseen.Build, "PowerPlant"));
    }

    [Theory]
    [InlineData(Gun)]
    [InlineData(Shield)]
    [InlineData(Rack)]
    public void EveryFigureIsWorkedOutWithoutTheModule(string slot)
    {
        var bench = new Bench();
        var loadout = bench.Game.Active!.Ship;
        var before = ShipGauges.Read(bench.Build, loadout);

        bench.Ships.LeaveEmpty(bench.Id, slot);

        var after = ShipGauges.Read(bench.Build, loadout);

        Assert.Equal(FigureKind.Measured, before.Power!.Kind);
        Assert.All([after.Power!.Kind, after.Jump!.Kind, after.Combat!.Kind], kind => Assert.Equal(FigureKind.Modelled, kind));

        Assert.False(after.Power.Draw.ContainsKey(slot));

        var module = EliteSpecifications.Module(Stock.Single(fitted => fitted.Slot == slot).Item)!;

        Assert.Equal(before.Power.Deployed - (module.Power ?? 0), after.Power.Deployed, 6);

        var mass = ShipGauges.ReadForSearch(bench.Build, loadout).Mass!.Value;

        Assert.Equal(500.0 - (module.Mass ?? 0), mass, 3);

        if (module.Mass > 0)
        {
            Assert.True(after.Jump.Best > before.Jump!.Best);
        }

        Assert.Equal(slot == Rack ? 0 : 16, after.Combat.Cargo);
        Assert.Equal(slot == Shield, after.Combat.Shields is null);
        Assert.Equal(slot == Gun ? before.Combat!.RawDps / 2 : before.Combat!.RawDps, after.Combat.RawDps, 6);
    }

    [Fact]
    public void AMetEmptyPlanLeavesTheFiguresMeasured()
    {
        var bench = new Bench();
        bench.Ships.LeaveEmpty(bench.Id, Gun);
        bench.Game.Apply(Loadout(without: Gun));

        Assert.Equal(FigureKind.Measured, ShipGauges.Read(bench.Build, bench.Game.Active!.Ship).Jump!.Kind);
    }

    [Fact]
    public void ItIsOutstandingWhileAModuleIsFittedAndMetOnceTheSlotIsEmpty()
    {
        var bench = new Bench();
        bench.Ships.LeaveEmpty(bench.Id, Gun);

        Assert.Empty(bench.Ships.MetSlots(bench.Build));
        Assert.Equal(1, bench.Ships.Entry(bench.Id)!.Planned);
        Assert.Equal(0, bench.Ships.DropMetSlots(bench.Id));

        bench.Game.Apply(Loadout(without: Gun));

        Assert.Equal([Gun], bench.Ships.MetSlots(bench.Build));
        Assert.Equal(0, bench.Ships.Entry(bench.Id)!.Planned);

        bench.Ships.DropMetSlots();

        Assert.Null(bench.Build.For(Gun));
    }

    [Fact]
    public void OnAShipWithNoLoadoutItIsNeverMet()
    {
        var bench = new Bench(seen: false);
        bench.Ships.Plan(bench.Id, SlotPlan.ToLeaveEmpty(Gun));

        Assert.Empty(bench.Ships.MetSlots(bench.Build));
        bench.Ships.DropMetSlots();
        Assert.NotNull(bench.Build.For(Gun));
        Assert.Equal(1, bench.Ships.Entry(bench.Id)!.Planned);

        bench.Ships.Promote(bench.Id);

        Assert.False(Assert.Single(bench.Polled()).IsComplete);
    }

    [Fact]
    public void ItBuysNothingAndEngineersNothing()
    {
        var bench = new Bench();
        bench.Ships.LeaveEmpty(bench.Id, Gun);

        var purchases = bench.Ships.ToBuy(bench.Build);

        Assert.Empty(purchases.Items);
        Assert.Empty(purchases.Unsearchable);
        Assert.Empty(purchases.Removed);
        Assert.Empty(bench.Ships.StillToDo(bench.Build));
        Assert.Equal(0, PlanGap.Of([bench.Build], [], bench.Game.Active).Plans);
    }

    [Fact]
    public void PromotingAddsOneLineThatTicksWhenTheSlotIsEmpty()
    {
        var bench = new Bench();
        bench.Ships.LeaveEmpty(bench.Id, Gun);
        bench.Ships.Promote(bench.Id);

        var line = Assert.Single(bench.Polled());

        Assert.False(line.IsComplete);
        Assert.Equal("Remove the module from Medium Hardpoint 1", ChecklistWording.Said(line, bench.Game.Active));
        Assert.Equal("Medium Hardpoint 1", ChecklistWording.Subject(line, bench.Game.Active));
        Assert.Contains("Pulse Laser is fitted in Medium Hardpoint 1.", bench.Checklists.Verdict(line)!.Value.Says, StringComparison.Ordinal);

        var cost = EngineeringPlan.Cost([line], bench.Game.Active);

        Assert.Empty(cost.Ingredients);
        Assert.Empty(cost.Uncovered);

        // The other gun is still a pulse laser, and only the exact slot counts.
        bench.Game.Apply(Loadout(without: Gun));
        Assert.True(Assert.Single(bench.Polled()).IsComplete);

        bench.Game.Apply(Loadout());
        Assert.False(Assert.Single(bench.Polled()).IsComplete);
    }

    [Fact]
    public void WithRemoveFulfilledOnTheTickedLineGoes()
    {
        var bench = new Bench(removeFulfilled: true);
        bench.Ships.LeaveEmpty(bench.Id, Gun);
        bench.Ships.Promote(bench.Id);
        bench.Game.Apply(Loadout(without: Gun));

        Assert.Empty(bench.Polled());
    }

    [Fact]
    public void PlanningAModuleAfterwardsReplacesTheLine()
    {
        var bench = new Bench();
        bench.Ships.LeaveEmpty(bench.Id, Gun);
        bench.Ships.Promote(bench.Id);

        bench.Ships.Plan(bench.Id, new SlotPlan(Gun, Module: "Beam Laser") { Variant = "hpt_beamlaser_fixed_medium" });
        bench.Ships.Promote(bench.Id);

        Assert.Equal(ChecklistIntentKind.Module, Assert.Single(bench.Checklists.Document.Items).Intent!.Kind);
    }

    [Fact]
    public void ItSurvivesARestartAndOtherPlansAreWrittenAsBefore()
    {
        var bench = new Bench();
        bench.Ships.Plan(bench.Id, Engineered);

        Assert.DoesNotContain("LeaveEmpty", bench.Text, StringComparison.OrdinalIgnoreCase);

        bench.Ships.LeaveEmpty(bench.Id, OtherGun);

        var restarted = bench.Store();
        restarted.Poll();

        Assert.Equal([Engineered, SlotPlan.ToLeaveEmpty(OtherGun)], restarted.Find(bench.Id)!.Slots);
    }

    [Fact]
    public void ACoreInternalMarkedEmptyInTheFileIsNotReadAsAPlan()
    {
        var bench = new Bench();
        bench.Ships.Plan(bench.Id, SlotPlan.ToLeaveEmpty("PowerPlant"));

        Assert.Null(bench.Build.For("PowerPlant"));
    }

    [Fact]
    public void ItIsNotCopiedToAnotherSlot()
    {
        Assert.Null(SlotCopy.Resolve(
            SlotPlan.ToLeaveEmpty(Gun),
            EliteSpecifications.Slot("krait_mkii", Gun)!,
            EliteSpecifications.Slot("krait_mkii", OtherGun)!));
    }

    [Fact]
    public void ABuildSearchReadsTheSlotAsEmpty()
    {
        var bench = new Bench();
        bench.Ships.LeaveEmpty(bench.Id, Rack);

        var goal = new BuildGoal(
            new Dictionary<BuildRole, double>(), CombatProfile.Bounty, [], [], null, Engineering: false, GoalMode.KeepRest, BuildRole.Exploration);

        var result = BuildSearch.Find(bench.Build, bench.Game.Active!.Ship, goal, CancellationToken.None);

        Assert.Equal(0, result.StartGauges.Combat!.Cargo);
        Assert.Empty(result.Missing);
        Assert.True(result.Plan.For(Rack) is { LeaveEmpty: true } or { Module: not "Cargo Rack" });
    }

    [Theory]
    [InlineData("MediumHardpoint1", Gun)]
    [InlineData("medium hardpoint 1", Gun)]
    [InlineData("compartment 5", Rack)]
    [InlineData("shield generator", Shield)]
    public async Task ItIsPlannedByVoice(string said, string slot)
    {
        var bench = new Bench();

        var answer = await bench.Say(("slot", said), ("empty", "true"));

        Assert.True(bench.Build.For(slot)!.LeaveEmpty);
        Assert.Contains("is planned to be left empty", answer, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ByVoiceARefusalGivesTheSameReason()
    {
        var bench = new Bench();

        Assert.Equal(ShipPlanService.CoreNotEmpty, await bench.Say(("slot", "thrusters"), ("empty", "true")));
        Assert.Equal(ShipPlanService.NothingFitted, await bench.Say(("slot", EmptyCompartment), ("empty", "true")));

        await bench.Say(("slot", Gun), ("empty", "true"));
        Assert.Equal(ShipPlanService.AlreadyEmpty, await bench.Say(("slot", Gun), ("empty", "true")));

        Assert.Contains("nothing to engineer", await bench.Say(("slot", OtherGun), ("empty", "true"), ("blueprint", "Overcharged Weapon")), StringComparison.Ordinal);
        Assert.Null(bench.Build.For(OtherGun));
    }
}
