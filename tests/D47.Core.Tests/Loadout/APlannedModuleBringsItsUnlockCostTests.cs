using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Loadout;
using D47.Core.Ships;
using D47.Core.Tests.Journal;
using Xunit;

namespace D47.Core.Tests.Loadout;

/// <summary>A planned module not known to be unlocked adds its technology broker cost (#3039).</summary>
public class APlannedModuleBringsItsUnlockCostTests
{
    private const string Booster = "int_guardianfsdbooster_size5";

    private const string BoosterUnlocked =
        """{"timestamp":"2026-10-01T00:00:00Z","event":"TechnologyBroker","BrokerType":"guardian","ItemsUnlocked":[{"Name":"Int_GuardianFSDBooster_Size1"}]}""";

    private static readonly (string, int)[] BoosterCost =
    [
        ("focuscrystals", 24),
        ("guardian_moduleblueprint", 1),
        ("guardian_powercell", 21),
        ("guardian_techcomponent", 21),
        ("hnshockmount", 8),
    ];

    private static CommanderGameState State(params string[] lines) => JournalScript.Commander("F1", "Jameson", lines);

    private static SlotPlan Fit(string slot, string variant) =>
        new(slot, Module: EliteSpecifications.Module(variant)!.Name) { Variant = variant };

    private static ShipBuild Ship(string id, params SlotPlan[] slots) => new("F1", id, "anaconda", Slots: slots);

    private static (string, int)[] Needs(GapBuild build) =>
        [.. build.Lines.Select(line => (line.Material.Symbol, line.Needed)).OrderBy(line => line.Symbol, StringComparer.Ordinal)];

    private static GapLine Line(GapReport report, string symbol) =>
        report.Ledgers.SelectMany(ledger => ledger.Lines).Single(line => line.Material.Symbol == symbol);

    [Fact]
    public void AModuleNotKnownUnlockedAddsItsFiveLines()
    {
        var report = PlanGap.Of([Ship("a", Fit("Slot01_Size7", Booster))], [], State());

        Assert.Equal(BoosterCost, Needs(Assert.Single(report.Builds)));
        Assert.Equal(75, report.UnitsToFind);
        Assert.All(
            report.Ledgers.SelectMany(ledger => ledger.Lines),
            line => Assert.Equal("unlocking Guardian FSD Booster", Assert.Single(line.Wanted).What));
    }

    [Fact]
    public void AModuleKnownUnlockedAddsNothing()
    {
        var report = PlanGap.Of([Ship("a", Fit("Slot01_Size7", Booster))], [], State(BoosterUnlocked));

        Assert.Empty(report.Builds);
        Assert.True(report.IsEmpty);
    }

    [Fact]
    public void WithoutAGameStateNoUnlockIsCounted()
    {
        var report = PlanGap.Of(
            [Ship("a", Fit("Slot01_Size7", Booster), new SlotPlan("MediumHardpoint1", Module: "Guardian Gauss Cannon"))],
            [],
            null);

        Assert.Empty(report.Builds);
        Assert.Empty(report.Uncovered);
    }

    [Fact]
    public void AMaterialTheUnlockAndTheEngineeringBothNeedIsOneLine()
    {
        var engineered = new SlotPlan("MainEngines", "Dirty Drive Tuning", 5);
        var alone = PlanGap.Of([Ship("a", engineered)], [], State()).Builds.Single().Lines
            .ToDictionary(line => line.Material.Symbol, line => line.Needed);

        var (row, shared) = TechBrokerCatalogue.Joined
            .SelectMany(candidate => candidate.Blueprint.Ingredients.Select(ingredient => (candidate, ingredient)))
            .First(pair => alone.ContainsKey(pair.ingredient.Symbol));

        var report = PlanGap.Of([Ship("a", engineered, Fit("Slot01_Size7", row.Symbols[0]))], [], State());
        var expected = alone[shared.Symbol] + shared.Size;

        Assert.Equal(
            expected,
            Assert.Single(report.Builds.Single().Lines, line => line.Material.Symbol == shared.Symbol).Needed);
        Assert.Equal(expected, Line(report, shared.Symbol).Needed);
        Assert.Equal(2, Line(report, shared.Symbol).Wanted.Count);
    }

    [Fact]
    public void TwoSlotsOnOneShipPayForOneUnlock()
    {
        var report = PlanGap.Of(
            [Ship("a", Fit("Slot01_Size7", Booster), Fit("Slot02_Size6", "int_guardianfsdbooster_size4"))], [], State());

        Assert.Equal(BoosterCost, Needs(Assert.Single(report.Builds)));
        Assert.Equal(75, report.UnitsToFind);
    }

    [Fact]
    public void TwoShipsEachShowTheUnlockAndTheTotalsCountItOnce()
    {
        var state = State();
        var report = PlanGap.Of(
            [Ship("a", Fit("Slot01_Size7", Booster)), Ship("b", Fit("Slot01_Size7", Booster))], [], state);

        Assert.Equal(2, report.Builds.Count);
        Assert.All(report.Builds, build => Assert.Equal(BoosterCost, Needs(build)));
        Assert.Equal(75, report.UnitsToFind);
        Assert.Equal(21, Line(report, "guardian_powercell").Needed);

        var rows = MaterialTracker.Of(state, report).Ship.SelectMany(card => card.Rows).ToList();

        Assert.Equal(21, rows.Single(row => row.Material.Symbol == "guardian_powercell").Needed);
        Assert.Equal(24, rows.Single(row => row.Material.Symbol == "focuscrystals").Needed);
    }

    [Fact]
    public void EachWeaponSizeIsItsOwnUnlock()
    {
        var small = Fit("SmallHardpoint1", "hpt_guardian_gausscannon_fixed_small");
        var medium = Fit("MediumHardpoint1", "hpt_guardian_gausscannon_fixed_medium");

        var segment = Line(PlanGap.Of([Ship("a", small, medium)], [], State()), "guardian_weaponblueprint");

        Assert.Equal(2, segment.Needed);
        Assert.Equal(
            ["unlocking Guardian Gauss Cannon (Fixed, Medium)", "unlocking Guardian Gauss Cannon (Fixed, Small)"],
            segment.Wanted.Select(demand => demand.What));
    }

    [Theory]
    [InlineData("Ship", 5)]
    [InlineData("SRV", 0)]
    public void ACommodityIsCountedFromTheShipsHold(string vessel, int held)
    {
        var state = State();
        state.Hold = new CargoHold
        {
            Vessel = vessel,
            Items = [new CargoItem("hnshockmount", 5)],
            ReadAt = DateTimeOffset.UnixEpoch,
        };

        var report = PlanGap.Of([Ship("a", Fit("Slot01_Size7", Booster))], [], state);

        Assert.Equal(held, Line(report, "hnshockmount").Held);
        Assert.Equal(held, report.Builds.Single().Lines.Single(line => line.Material.Symbol == "hnshockmount").Held);
    }

    [Fact]
    public void AModuleNameWithOneUnlockNeedsNoVariant()
    {
        var report = PlanGap.Of([Ship("a", new SlotPlan("Slot01_Size7", Module: "Guardian FSD Booster"))], [], State());

        Assert.Equal(BoosterCost, Needs(Assert.Single(report.Builds)));
        Assert.Empty(report.Uncovered);
    }

    [Theory]
    [InlineData("Guardian Gauss Cannon")]
    [InlineData("Corrosion Resistant Cargo Rack")]
    public void AModuleNameWhoseVariantsDifferIsUncovered(string module)
    {
        var report = PlanGap.Of([Ship("a", new SlotPlan("Slot01_Size7", Module: module))], [], State());

        Assert.Empty(report.Builds);
        Assert.Contains($"{module} — I need its size or mount", Assert.Single(report.Uncovered), StringComparison.Ordinal);
    }

    [Fact]
    public void AModuleNameWhoseEveryUnlockIsKnownIsNotUncovered()
    {
        var state = State(
            """{"timestamp":"2026-10-01T00:00:00Z","event":"TechnologyBroker","BrokerType":"guardian","ItemsUnlocked":[{"Name":"Hpt_Guardian_GaussCannon_Fixed_Small"},{"Name":"Hpt_Guardian_GaussCannon_Fixed_Medium"}]}""");

        var report = PlanGap.Of([Ship("a", new SlotPlan("MediumHardpoint1", Module: "Guardian Gauss Cannon"))], [], state);

        Assert.Empty(report.Uncovered);
    }

    [Fact]
    public void AModuleNoBrokerUnlocksAddsNothing()
    {
        var report = PlanGap.Of([Ship("a", new SlotPlan("PowerPlant", Module: "Power Plant"))], [], State());

        Assert.Empty(report.Builds);
        Assert.Empty(report.Uncovered);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(8)]
    public void TheHybridPowerDistributorIsCosted(int size)
    {
        var symbol = $"int_guardianpowerdistributor_size{size}";
        var report = PlanGap.Of([Ship("a", Fit("PowerDistributor", symbol))], [], State());

        Assert.Equal("Guardian Power Distributor", TechBrokerCatalogue.ForSymbol(symbol)?.Name);
        Assert.Contains(("phasealloys", 18), Needs(report.Builds.Single()));
    }
}
