using D47.Core.Checklists;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Ships;
using D47.Core.Storage;
using D47.Core.Tests.Conversation;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Ships;

public class WhatAShipPlanStillNeedsToBuyTests
{
    private const int ShipId = 21;
    private const string Scoop = "int_fuelscoop_size6_class5";
    private const string Drive = "int_hyperdrive_size5_class5";

    private sealed class Bench
    {
        public Bench(string? stored = null, bool fitted = true)
        {
            var install = new MemoryInstall();
            Game = new GameStateStore();

            Game.Apply(Event("""{"timestamp":"2026-09-10T09:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}"""));

            if (fitted)
            {
                Game.Apply(Event(
                    $$"""
                    {"timestamp":"2026-09-10T09:05:00Z","event":"Loadout","Ship":"python","ShipID":{{ShipId}},
                     "Modules":[{"Slot":"Slot01_Size6","Item":"{{Scoop}}","On":true},
                                {"Slot":"Slot02_Size5","Item":"int_cargorack_size5_class1","On":true}]}
                    """));
            }

            if (stored is not null)
            {
                Game.Apply(Event(
                    $$"""
                    {"timestamp":"2026-09-10T09:06:00Z","event":"StoredModules","StationName":"Fixture Outpost",
                     "StarSystem":"Fixture Point","Items":[{{stored}}]}
                    """));
            }

            var checklists = new ChecklistService(
                new ChecklistStore(Path.Combine(install.Root, "checklist.json"), new MemoryFileSystem(), NullLogger<ChecklistStore>.Instance),
                new ChecklistProposalStore(
                    Path.Combine(install.Root, "checklist-proposals.json"),
                    new MemoryFileSystem(),
                    NullLogger<ChecklistProposalStore>.Instance),
                () => Game.Active);

            Ships = new ShipPlanService(
                new ShipBuildStore(Path.Combine(install.Root, "ships.json"), new MemoryFileSystem(), NullLogger<ShipBuildStore>.Instance),
                checklists,
                () => Game.Active);
        }

        public GameStateStore Game { get; }

        public ShipPlanService Ships { get; }

        public ShipBuild Owned(params SlotPlan[] plans)
        {
            var build = Ships.BuildFor(ShipId, "python");

            foreach (var plan in plans)
            {
                Ships.Plan(build.Id, plan);
            }

            return Ships.ForShip(ShipId)!;
        }

        public ShipBuild Intended(params SlotPlan[] plans)
        {
            var build = Ships.Intend("python")!;

            foreach (var plan in plans)
            {
                Ships.Plan(build.Id, plan);
            }

            return Ships.Store.Find(build.Id)!;
        }
    }

    private static string StoredItem(string symbol, string localised) =>
        $$"""{"Name":"${{symbol}}_name;","Name_Localised":"{{localised}}","StarSystem":"Fixture Point","TransferCost":100}""";

    [Fact]
    public void AnArxHullIsLeftOutOfTheTotalUntilOneIsOwned()
    {
        var bench = new Bench(fitted: false);
        var build = bench.Ships.Intend("anacondamkii")!;

        var unowned = ShipPurchasePrice.Of(bench.Ships.ToBuy(build));

        Assert.Equal(0, unowned.Total);
        Assert.Equal("Anaconda Mk II", Assert.Single(unowned.ArxOnly));
        Assert.Equal(unowned.ArxOnly, unowned.Unpriced);

        bench.Game.Apply(Event(
            """
            {"timestamp":"2026-09-10T09:07:00Z","event":"StoredShips","StationName":"Fixture Outpost",
             "StarSystem":"Fixture Point",
             "ShipsHere":[{"ShipID":3,"ShipType":"anacondamkii"}],"ShipsRemote":[]}
            """));

        var owned = ShipPurchasePrice.Of(bench.Ships.ToBuy(build));
        var hull = EliteSpecifications.Ship("anacondamkii")!;

        Assert.Empty(owned.ArxOnly);
        Assert.Equal(hull.Cost!.Value + hull.Stock.Sum(symbol => EliteSpecifications.Module(symbol)!.Cost!.Value), owned.Total);
    }

    [Fact]
    public void AnUnownedHullIsPricedWithItsStockFittingAndThePlannedModules()
    {
        var bench = new Bench(fitted: false);
        var build = bench.Intended(new SlotPlan("Slot01_Size6", Module: "Fuel Scoop") { Variant = Scoop });

        var price = ShipPurchasePrice.Of(bench.Ships.ToBuy(build));
        var python = EliteSpecifications.Ship("python")!;
        var stock = python.Stock.Sum(symbol => EliteSpecifications.Module(symbol)!.Cost!.Value);

        Assert.NotEmpty(python.Stock);
        Assert.Equal(python.Cost!.Value + stock + EliteSpecifications.Module(Scoop)!.Cost!.Value, price.Total);
        Assert.Equal(2, price.Priced);
        Assert.True(price.AllPriced);
    }

    [Fact]
    public void AnOwnedShipIsPricedWithoutAHull()
    {
        var bench = new Bench();
        var build = bench.Owned(new SlotPlan("Slot02_Size5", Module: "Fuel Scoop") { Variant = Scoop });

        var price = ShipPurchasePrice.Of(bench.Ships.ToBuy(build));

        Assert.Equal(EliteSpecifications.Module(Scoop)!.Cost!.Value, price.Total);
        Assert.Equal(1, price.Priced);
    }

    [Fact]
    public void APlanItemWithOnlyAModuleNameIsNamedAndLeftOutOfTheTotal()
    {
        var bench = new Bench();
        var build = bench.Owned(
            new SlotPlan("Slot02_Size5", Module: "Fuel Scoop") { Variant = Scoop },
            new SlotPlan("Slot03_Size5", Module: "Shield Generator"));

        var price = ShipPurchasePrice.Of(bench.Ships.ToBuy(build));

        Assert.Equal(EliteSpecifications.Module(Scoop)!.Cost!.Value, price.Total);
        Assert.Equal(1, price.Priced);
        Assert.Single(price.Unpriced);
        Assert.Contains("Shield Generator", price.Unpriced[0], StringComparison.Ordinal);
        Assert.False(price.AllPriced);
    }

    [Fact]
    public void AStoredModuleComesOffTheTotalWithTheList()
    {
        var bench = new Bench(stored: StoredItem(Scoop, "Fuel Scoop"));
        var build = bench.Owned(
            new SlotPlan("Slot02_Size5", Module: "Fuel Scoop") { Variant = Scoop },
            new SlotPlan("Slot03_Size5", Module: "Frame Shift Drive") { Variant = Drive });

        var price = ShipPurchasePrice.Of(bench.Ships.ToBuy(build));

        Assert.Equal(EliteSpecifications.Module(Drive)!.Cost!.Value, price.Total);
        Assert.Equal(1, price.Priced);
    }

    [Fact]
    public void ASlotWithNoModuleInThePlanContributesNothing()
    {
        var bench = new Bench(stored: StoredItem("x_size1_class1", "Other"));
        var build = bench.Owned(new SlotPlan("Slot01_Size6", "Dirty Drive Tuning", 5));

        Assert.Empty(bench.Ships.ToBuy(build).Items);
    }

    [Fact]
    public void AFittedModuleThatMatchesThePlanContributesNothing()
    {
        var bench = new Bench(stored: StoredItem("other_size1_class1", "Other"));
        var build = bench.Owned(new SlotPlan("Slot01_Size6", Module: "Fuel Scoop") { Variant = Scoop });

        Assert.Empty(bench.Ships.ToBuy(build).Items);
    }

    [Fact]
    public void AModuleInStorageContributesNothingWhenThePlanNamesTheExactModule()
    {
        var bench = new Bench(stored: StoredItem(Drive, "Frame Shift Drive"));
        var build = bench.Owned(new SlotPlan("Slot03_Size5", Module: "Frame Shift Drive") { Variant = Drive });

        var result = bench.Ships.ToBuy(build);

        Assert.Empty(result.Items);
        Assert.True(result.StorageChecked);
    }

    [Fact]
    public void AStoredModuleOfAnotherSizeDoesNotCoverAnExactModule()
    {
        var bench = new Bench(stored: StoredItem("int_hyperdrive_size4_class5", "Frame Shift Drive"));
        var build = bench.Owned(new SlotPlan("Slot03_Size5", Module: "Frame Shift Drive") { Variant = Drive });

        var purchase = Assert.Single(bench.Ships.ToBuy(build).Items);

        Assert.Equal("5A Frame Shift Drive", purchase.Item.Display);
        Assert.Equal(Drive, purchase.Symbol);
        Assert.Equal("Slot03_Size5", purchase.Slot);
    }

    [Fact]
    public void AModuleInStorageInAnySizeCoversAPlanThatNamesOnlyTheModule()
    {
        var bench = new Bench(stored: StoredItem("int_fuelscoop_size3_class2", "Fuel Scoop"));
        var build = bench.Owned(new SlotPlan("Slot04_Size4", Module: "Fuel Scoop"));

        Assert.Empty(bench.Ships.ToBuy(build).Items);
    }

    [Fact]
    public void TwoSlotsPlanningTheSameModuleWithOneInStorageListOneToBuy()
    {
        var bench = new Bench(stored: StoredItem(Drive, "Frame Shift Drive"));
        var build = bench.Owned(
            new SlotPlan("Slot03_Size5", Module: "Frame Shift Drive") { Variant = Drive },
            new SlotPlan("Slot04_Size5", Module: "Frame Shift Drive") { Variant = Drive });

        var purchase = Assert.Single(bench.Ships.ToBuy(build).Items);

        Assert.Equal("5A Frame Shift Drive", purchase.Item.Display);
    }

    [Fact]
    public void AModuleNeitherFittedNorStoredIsListedWithItsSearchForm()
    {
        var bench = new Bench(stored: StoredItem("other_size1_class1", "Other"));
        var build = bench.Owned(new SlotPlan("Slot02_Size5", Module: "Fuel Scoop") { Variant = Scoop });

        var purchase = Assert.Single(bench.Ships.ToBuy(build).Items);

        Assert.Equal("6A Fuel Scoop", purchase.Item.Display);
        Assert.Equal(Scoop, purchase.Symbol);
    }

    [Fact]
    public void APlannedWeaponIsListedWithItsMount()
    {
        var bench = new Bench();
        var build = bench.Owned(
            new SlotPlan("MediumHardpoint1", Module: "Multi-Cannon") { Variant = "hpt_multicannon_gimbal_medium" });

        var purchase = Assert.Single(bench.Ships.ToBuy(build).Items);

        Assert.Equal("2F Multi-Cannon gimballed", purchase.Item.Display);
        Assert.True(purchase.Item.MountChecked);
    }

    [Fact]
    public void ABuildForAHullNotYetOwnedListsTheHull()
    {
        var bench = new Bench(fitted: false);
        var build = bench.Intended();

        var purchase = Assert.Single(bench.Ships.ToBuy(build).Items);

        Assert.True(purchase.Item.IsShip);
        Assert.Equal("Python", purchase.Item.Display);
        Assert.Null(purchase.Slot);
    }

    private static SlotPlan PlanFor(ModuleSpecification module) =>
        new("Slot03_Size5", Module: module.Name) { Variant = module.Symbol };

    [Fact]
    public void EveryModuleNotRemovedIsListedOrNamed()
    {
        var build = new Bench().Owned();
        var dropped = new List<string>();

        foreach (var module in EliteSpecifications.Modules.Where(module => !module.IsRemoved))
        {
            var result = ShipPlanService.ToBuy(build with { Slots = [PlanFor(module)] }, null);

            if (result.Items.Count + result.Unsearchable.Count != 1)
            {
                dropped.Add(module.Symbol);
            }
        }

        Assert.Empty(dropped);
    }

    [Fact]
    public void AFreeModuleIsSearchedForByItsStandardNameAtItsOwnPrice()
    {
        var bench = new Bench();
        var result = bench.Ships.ToBuy(bench.Owned(PlanFor(EliteSpecifications.Module("int_fighterbaymk2_size5_class1_free")!)));
        var purchase = Assert.Single(result.Items);
        var price = ShipPurchasePrice.Of(result);

        Assert.Equal("5D Mk II Vessel Hangar", purchase.Item.Display);
        Assert.Equal("5D Mk II Vessel Hangar (free)", purchase.Name);
        Assert.Empty(result.Unsearchable);
        Assert.Equal(0, price.Total);
        Assert.True(price.AllPriced);
    }

    [Fact]
    public void AFreeModuleInStorageIsNotListed()
    {
        const string Hangar = "int_fighterbaymk2_size5_class1_free";
        var bench = new Bench(stored: StoredItem(Hangar, "$Int_FighterBayMk2_Size5_Class1_Name; (Free)"));
        var result = bench.Ships.ToBuy(bench.Owned(PlanFor(EliteSpecifications.Module(Hangar)!)));

        Assert.Empty(result.Items);
        Assert.Empty(result.Unsearchable);
    }

    [Fact]
    public void AModuleNoSearchKnowsIsNamedAndPricedWhereTheTableHasAPrice()
    {
        var bench = new Bench();
        var armour = EliteSpecifications.Module("explorer_nx_armour_grade3")!;
        var result = bench.Ships.ToBuy(bench.Owned(
            PlanFor(armour) with { Slot = "Armour" },
            PlanFor(EliteSpecifications.Module("hpt_scanjammer")!) with { Slot = "TinyHardpoint1" }));
        var price = ShipPurchasePrice.Of(result);

        Assert.Empty(result.Items);
        Assert.Equal(["Caspian Explorer Mk II Ablative Military Grade Composite", "0F Scanner Scrambler"], result.CannotSearchFor);
        Assert.Equal(armour.Cost!.Value, price.Total);
        Assert.Equal(["0F Scanner Scrambler"], price.Unpriced);
    }

    [Fact]
    public async Task TheAdviserIsToldWhatCannotBeSearchedForAndNotThatNothingIsLeft()
    {
        var bench = new Bench();
        var build = bench.Owned(PlanFor(EliteSpecifications.Module("explorer_nx_armour_grade3")!) with { Slot = "Armour" });
        var model = new ScriptedReplies("""{"kind":"question","reply":"It is armour."}""");
        var advisor = new ShipPlanAdvisor(() => model, () => "high-model", () => null, () => null, () => null, null, null, NullLogger.Instance);

        await advisor.AdviseAsync(build, [], "what is left to buy", TestContext.Current.CancellationToken);

        Assert.Contains(
            "d47 cannot search for a station that sells it: Caspian Explorer Mk II Ablative Military Grade Composite.",
            model.Requests[0],
            StringComparison.Ordinal);
        Assert.Contains("The To buy list costs at most", model.Requests[0], StringComparison.Ordinal);
        Assert.DoesNotContain("Nothing is left to buy.", model.Requests[0], StringComparison.Ordinal);
    }

    [Fact]
    public void WithNoStoredModulesSnapshotStorageIsSaidNotToBeChecked()
    {
        var bench = new Bench();
        var build = bench.Owned(new SlotPlan("Slot02_Size5", Module: "Fuel Scoop") { Variant = Scoop });

        var result = bench.Ships.ToBuy(build);

        Assert.False(result.StorageChecked);
        Assert.Single(result.Items);
    }

    private static JournalEvent Event(string json)
    {
        Assert.True(JournalEvent.TryParse(json, NullLogger.Instance, out var parsed));
        return parsed!;
    }
}
