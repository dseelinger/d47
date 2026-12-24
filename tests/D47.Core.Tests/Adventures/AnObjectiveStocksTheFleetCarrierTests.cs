using D47.Core.Adventures;
using D47.Core.Journal;
using D47.Core.Stories;
using Xunit;
using static D47.Core.Tests.Adventures.AdventureFixtures;

namespace D47.Core.Tests.Adventures;

/// <summary>The four steps of an objective that stocks the Commander's fleet carrier, and the journal events that fire each one.</summary>
public sealed class AnObjectiveStocksTheFleetCarrierTests
{
    private const long Mine = 3700000001;

    private const long Squadron = 3700000002;

    private const long LaveStation = 128106744;

    private static readonly StockGood Brandy = CarrierStock.For("lavianbrandy")!;

    private static readonly StockGood Painite = CarrierStock.For("painite")!;

    private static readonly StockGood MetaAlloys = CarrierStock.For("metaalloys")!;

    private const string CarrierInLave =
        """{ "timestamp":"@", "event":"CarrierLocation", "CarrierType":"FleetCarrier", "CarrierID":3700000001, "StarSystem":"Lave", "SystemAddress":4, "BodyID":1 }""";

    private const string CarrierInLeesti =
        """{ "timestamp":"@", "event":"CarrierLocation", "CarrierType":"FleetCarrier", "CarrierID":3700000001, "StarSystem":"Leesti", "SystemAddress":5, "BodyID":1 }""";

    private static string Docks(long market) =>
        $$"""{ "timestamp":"@", "event":"Docked", "StationName":"Somewhere", "StationType":"FleetCarrier", "StarSystem":"Lave", "SystemAddress":4, "MarketID":{{market}} }""";

    private const string Undocks = """{ "timestamp":"@", "event":"Undocked", "StationName":"Somewhere", "MarketID":1 }""";

    private static string Transfers(string type, int count, string direction = "tocarrier") =>
        $$"""{ "timestamp":"@", "event":"CargoTransfer", "Transfers":[ { "Type":"{{type}}", "Count":{{count}}, "Direction":"{{direction}}" } ] }""";

    private static string Order(string what, string commodity = "lavianbrandy", long carrier = Mine, string type = "FleetCarrier") =>
        $$"""{ "timestamp":"@", "event":"CarrierTradeOrder", "CarrierID":{{carrier}}, "CarrierType":"{{type}}", "BlackMarket":false, "Commodity":"{{commodity}}", {{what}} }""";

    /// <summary>A one-objective story of <paramref name="steps"/>, folded with the Commander's world over <paramref name="events"/> (each `@` is a timestamp).</summary>
    private static AdventureStanding Fold(IReadOnlyList<AdventureTrigger> steps, params string[] events)
    {
        var adventure = LanternRoute(Accepted) with
        {
            Beats = [Beat("Stock the Carrier", "setup", steps[0], "Done.") with { Steps = [.. steps.Select(step => new BeatStep { Trigger = step })] }],
        };
        var standing = AdventureFold.Start(adventure);
        var world = AdventureWorld.Empty;

        foreach (var (json, index) in events.Select((json, index) => (json, index)))
        {
            var journalEvent = Event(json.Replace("@", Stamp(Accepted.AddMinutes(1 + index)), StringComparison.Ordinal));

            world = world.Apply(journalEvent);
            standing = AdventureFold.Apply(standing, journalEvent, world);
        }

        return standing;
    }

    private static AdventureTrigger Step(TriggerKind kind) => CarrierStock.Steps(Brandy, 12, null).Single(step => step.Kind == kind);

    [Fact]
    public void ARareGoodIsBoughtLoadedParkedAndPutOnSale()
    {
        var steps = CarrierStock.Steps(Brandy, 12, null);

        Assert.Equal([TriggerKind.Dock, TriggerKind.CarrierLoad, TriggerKind.CarrierPark, TriggerKind.CarrierSell], steps.Select(step => step.Kind));
        Assert.All(steps, step => Assert.True(step.IsResolved));

        string[] events = [CarrierInLave, Docks(LaveStation), Undocks, Docks(Mine), Transfers("lavianbrandy", 12), CarrierInLeesti, Order("\"SaleOrder\":12, \"Price\":9000")];

        for (var count = 0; count <= events.Length; count++)
        {
            var fired = count switch { < 2 => 0, < 5 => 1, 5 => 2, 6 => 3, _ => 4 };

            Assert.Equal(fired, Fold(steps, events[..count]).StepFires.Count);
        }

        Assert.True(Fold(steps, events).IsDone);
    }

    [Fact]
    public void PainiteIsRefinedInsteadOfBought()
    {
        var steps = CarrierStock.Steps(Painite, 2, null);

        Assert.Equal(TriggerKind.Mine, steps[0].Kind);
        Assert.Equal("Kuk", steps[2].System);

        const string refined = """{ "timestamp":"@", "event":"MiningRefined", "Type":"$painite_name;", "Type_Localised":"Painite" }""";

        Assert.Empty(Fold(steps, refined).StepFires);
        Assert.Single(Fold(steps, refined, refined).StepFires);
    }

    private static string Collects(string type) =>
        $$"""{ "timestamp":"@", "event":"CollectCargo", "Type":"{{type}}", "Stolen":false }""";

    [Fact]
    public void MetaAlloysAreCollectedATonAtATimeAndSoldAtDeciat()
    {
        var steps = CarrierStock.Steps(MetaAlloys, 4, null);

        Assert.Equal([TriggerKind.Salvage, TriggerKind.CarrierLoad, TriggerKind.CarrierPark, TriggerKind.CarrierSell], steps.Select(step => step.Kind));
        Assert.All(steps, step => Assert.True(step.IsResolved));
        Assert.Equal("Deciat", steps[2].System);

        string[] three = [CarrierInLave, Collects("MetaAlloys"), Collects("metaalloys"), Collects("$MetaAlloys_Name;"), Collects("Gold"), Collects("UnknownArtifact")];

        Assert.Equal(3, Fold(steps, three).Counted);
        Assert.Empty(Fold(steps, three).StepFires);

        string[] four = [.. three, Collects("MetaAlloys")];

        Assert.Single(Fold(steps, four).StepFires);
        Assert.Equal(2, Fold(steps, [.. four, Docks(Mine), Transfers("metaalloys", 4)]).StepFires.Count);
        Assert.Equal(2, Fold(steps, [.. four, Docks(Mine), Transfers("MetaAlloys", 4)]).StepFires.Count);

        AdventureTrigger[] sell = [steps[3]];

        Assert.Single(Fold(sell, CarrierInLeesti, Order("\"SaleOrder\":4, \"Price\":1", commodity: "metaalloys")).StepFires);
        Assert.Single(Fold(sell, CarrierInLeesti, Order("\"SaleOrder\":4, \"Price\":1", commodity: "MetaAlloys")).StepFires);
    }

    [Fact]
    public void TheMetaAlloysStepSaysWhereTheyAreAndHowToCollectThem()
    {
        var step = CarrierStock.Steps(MetaAlloys, 4, "Krait Phantom")[0];
        var how = CarrierStock.HowTo(step)!;

        Assert.All(
            ["Hyades Sector AQ-Y d81 C 2 in Hyades Sector AQ-Y d81,", "9.3, -153.9", "132,000 light seconds", "Break the spikes with lasers", "with the SRV", "Some barnacles have none"],
            said => Assert.Contains(said, how));
        Assert.Contains(how, step.HandOff());
        Assert.Equal("Hyades Sector AQ-Y d81", step.System);
        Assert.Equal("collect 4 t of Meta-Alloys at the barnacle forest on Hyades Sector AQ-Y d81 C 2", step.Describe());
        Assert.Equal("You collected 4 t of Meta-Alloys at the barnacle forest on Hyades Sector AQ-Y d81 C 2.", step.Done());
        Assert.Equal("Meta-Alloys collected: 1 of 4 t", step.Progress(1));
        Assert.Equal("1 of 4 t of Meta-Alloys collected.", step.Spoken(1));
        Assert.Equal("Your Krait Phantom has the SRV bay and cargo space for this.", step.ShipSaid());
    }

    [Fact]
    public void OnlyTonsOfTheGoodMovedToTheCarrierWhileDockedAtItCount()
    {
        AdventureTrigger[] load = [Step(TriggerKind.CarrierLoad)];

        Assert.Equal(5, Fold(load, CarrierInLave, Docks(Mine), Transfers("lavianbrandy", 5)).Counted);
        Assert.Equal(8, Fold(load, CarrierInLave, Docks(Mine), Transfers("lavianbrandy", 5), Undocks, Docks(Mine), Transfers("$LavianBrandy_Name;", 3)).Counted);
        Assert.Equal(0, Fold(load, CarrierInLave, Docks(Mine), Transfers("lavianbrandy", 5, "toship")).Counted);
        Assert.Equal(0, Fold(load, CarrierInLave, Docks(Mine), Transfers("tritium", 5)).Counted);
        Assert.Equal(0, Fold(load, CarrierInLave, Docks(Squadron), Transfers("lavianbrandy", 5)).Counted);
        Assert.Equal(0, Fold(load, CarrierInLave, Docks(Mine), Undocks, Transfers("lavianbrandy", 5)).Counted);
    }

    [Fact]
    public void ACommanderWhoStartsTheSessionDockedAtTheirCarrierCanLoadIt()
    {
        const string docked = """{ "timestamp":"@", "event":"Location", "Docked":true, "StationType":"FleetCarrier", "MarketID":3700000001, "StarSystem":"Lave", "SystemAddress":4 }""";

        Assert.Equal(5, Fold([Step(TriggerKind.CarrierLoad)], CarrierInLave, docked, Transfers("lavianbrandy", 5)).Counted);
    }

    [Fact]
    public void AParkStepIsDoneAtOnceWhenTheCarrierIsThereAlready()
    {
        var steps = CarrierStock.Steps(Brandy, 12, null);
        var standing = Fold([steps[1], steps[2], steps[3]], CarrierInLeesti, Docks(Mine), Transfers("lavianbrandy", 12));

        Assert.Equal(TriggerKind.CarrierSell, standing.CurrentTrigger?.Kind);
        Assert.Equal(2, standing.StepFires.Count);
    }

    [Fact]
    public void ASquadronCarrierInTheSystemDoesNotParkTheCommandersOwn()
    {
        AdventureTrigger[] park = [Step(TriggerKind.CarrierPark)];
        const string squadron = """{ "timestamp":"@", "event":"CarrierLocation", "CarrierType":"SquadronCarrier", "CarrierID":3700000002, "StarSystem":"Leesti", "SystemAddress":5 }""";

        Assert.Empty(Fold(park, CarrierInLave, squadron).StepFires);
        Assert.Empty(Fold(park, CarrierInLave).StepFires);
        Assert.Single(Fold(park, CarrierInLave, CarrierInLeesti).StepFires);
    }

    [Fact]
    public void OnlyASellOrderForTheGoodOnTheCommandersOwnCarrierCounts()
    {
        AdventureTrigger[] sell = [Step(TriggerKind.CarrierSell)];

        Assert.Single(Fold(sell, CarrierInLeesti, Order("\"SaleOrder\":1, \"Price\":1")).StepFires);
        Assert.Empty(Fold(sell, CarrierInLeesti, Order("\"SaleOrder\":0, \"Price\":1")).StepFires);
        Assert.Empty(Fold(sell, CarrierInLeesti, Order("\"PurchaseOrder\":10, \"Price\":1")).StepFires);
        Assert.Empty(Fold(sell, CarrierInLeesti, Order("\"CancelTrade\":true")).StepFires);
        Assert.Empty(Fold(sell, CarrierInLeesti, Order("\"SaleOrder\":10, \"Price\":1", commodity: "tritium")).StepFires);
        Assert.Empty(Fold(sell, CarrierInLeesti, Order("\"SaleOrder\":10, \"Price\":1", carrier: Squadron, type: "SquadronCarrier")).StepFires);
    }

    [Fact]
    public void EachStepSaysWhatToDoAndHow()
    {
        var steps = CarrierStock.Steps(Brandy, 12, null);

        Assert.Equal("dock at Lave Station in Lave and buy 12 t of Lavian Brandy", steps[0].Describe());
        Assert.Equal("load 12 t of Lavian Brandy on your fleet carrier", steps[1].Describe());
        Assert.Equal("park your fleet carrier in Leesti", steps[2].Describe());
        Assert.Equal("open a sell order for Lavian Brandy on your fleet carrier", steps[3].Describe());

        Assert.Contains("Lave Station in Lave", CarrierStock.HowTo(steps[0]));
        Assert.Contains("Transfer", CarrierStock.HowTo(steps[1]));
        Assert.Contains("Leesti", CarrierStock.HowTo(steps[2]));
        Assert.Contains("Commodity Trading", CarrierStock.HowTo(steps[3]));
        Assert.Contains("Metallic or Metal Rich rings", CarrierStock.HowTo(CarrierStock.Steps(Painite, 10, null)[0]));
        Assert.All(steps, step => Assert.Contains(CarrierStock.HowTo(step)!, step.HandOff()));

        foreach (var how in CarrierStock.Goods.SelectMany(good => CarrierStock.Steps(good, 10, null)).Select(step => CarrierStock.HowTo(step)))
        {
            Assert.DoesNotContain("price", how, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("profit", how, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("credit", how, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Theory]
    [InlineData("all", false)]
    [InlineData("none", true)]
    [InlineData("squadronfriends", true)]
    [InlineData(null, false)]
    public void TheSellStepSaysToOpenDockingWhenItIsNotOpenToAll(string? access, bool says)
    {
        var carrier = new CarrierState { DockingAccess = access };

        Assert.Equal(says, CarrierStock.HowTo(Step(TriggerKind.CarrierSell), carrier)!.Contains("docking access", StringComparison.Ordinal));
        Assert.DoesNotContain("docking access", CarrierStock.HowTo(Step(TriggerKind.CarrierPark), carrier));
    }

    [Fact]
    public void EveryStepIsRefusedAsTheWholeObjective()
    {
        Assert.All(CarrierStock.Goods.SelectMany(good => CarrierStock.Steps(good, 10, null)), step => Assert.Equal("carriersell", RefusedActivities.Key(step)));
        Assert.Equal("mine", RefusedActivities.Key(new AdventureTrigger { Kind = TriggerKind.Mine, Commodity = "painite", Count = 10 }));
        Assert.Null(RefusedActivities.Key(new AdventureTrigger { Kind = TriggerKind.Dock, MarketId = LaveStation }));
    }

    [Fact]
    public void AStepWithNoCommodityOrSystemIsAProblem()
    {
        var adventure = LanternRoute(Accepted) with
        {
            Beats =
            [
                Beat("Load", "setup", new AdventureTrigger { Kind = TriggerKind.CarrierLoad, Count = 5 }, "One."),
                Beat("Park", "turn", new AdventureTrigger { Kind = TriggerKind.CarrierPark }, "Two."),
                Beat("Sell", "resolution", new AdventureTrigger { Kind = TriggerKind.CarrierSell }, "Three."),
            ],
        };

        Assert.Equal(3, AdventureValidation.Problems(adventure).Count);
        Assert.All(["carrierload", "carrierpark", "carriersell"], word => Assert.Contains(word, AdventureValidation.Kinds));
    }

    [Fact]
    public void EveryGoodHasASourceAndAnEngineersSystem()
    {
        Assert.Equal(
            ["Painite:Kuk", "Kamitra Cigars:Kuwemaki", "Lavian Brandy:Leesti", "Fujin Tea:Muang", "Xihe Biomorphic Companions:Yoru", "Meta-Alloys:Deciat"],
            CarrierStock.Goods.Select(good => $"{good.Name}:{good.System}"));
    }
}
