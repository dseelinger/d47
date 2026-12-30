using System.Text.Json;
using D47.Core.Callouts;
using D47.Core.Journal;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Callouts;

/// <summary>The limpet reminder.</summary>
public class LimpetCalloutTests
{
    private static JournalEvent Event(string kind, params (string Key, object? Value)[] fields)
    {
        var payload = new Dictionary<string, object?>
        {
            ["timestamp"] = "2026-08-21T17:00:00Z",
            ["event"] = kind,
        };

        foreach (var (key, value) in fields)
        {
            payload[key] = value;
        }

        Assert.True(JournalEvent.TryParse(JsonSerializer.Serialize(payload), NullLogger.Instance, out var parsed));
        return parsed!;
    }

    /// <summary>A docking, with or without the service that gates Advanced Maintenance.</summary>
    private static JournalEvent Docked(bool sellsLimpets = true) =>
        Event(
            "Docked",
            ("StationName", "Reiter City"),
            ("StarSystem", "Oppi"),
            ("StationType", "Coriolis"),
            ("StationServices", sellsLimpets
                ? new[] { "dock", "refuel", "repair", "rearm", "commodities" }
                : new[] { "dock", "refuel", "commodities" }));

    /// <summary>
    /// A Commander in a ship of <paramref name="capacity"/> tonnes carrying <paramref name="limpets"/>.
    /// </summary>
    private static CommanderGameState Commander(
        int capacity, int? limpets, string vessel = "Ship", params string[] fitted)
    {
        var modules = string.Join(
            ',',
            fitted.Select((item, index) => $$"""{"Slot":"Slot{{index:00}}","Item":"{{item}}","On":true}"""));

        var files = new MemoryFileSystem();
        const string root = @"C:\d47-test";

        files.WriteText(
            Path.Combine(root, "Journal.2026-08-21T170000.01.log"),
            string.Join(
                '\n',
                """{"timestamp":"2026-08-21T17:00:00Z","event":"Commander","FID":"F1","Name":"Fixture"}""",
                $$"""{"timestamp":"2026-08-21T17:00:01Z","event":"Loadout","Ship":"python","ShipID":7,"CargoCapacity":{{capacity}},"Modules":[{{modules}}]}""")
            + "\n");

        if (limpets is { } aboard)
        {
            var inventory = aboard == 0
                ? ""
                : $$"""{ "Name":"drones", "Name_Localised":"Limpet", "Count":{{aboard}}, "Stolen":0 }""";

            files.WriteText(
                Path.Combine(root, CargoManifestReader.ManifestFile),
                $$"""{ "timestamp":"2026-08-21T17:00:11Z", "event":"Cargo", "Vessel":"{{vessel}}", "Count":{{aboard}}, "Inventory":[ {{inventory}} ] }""");
        }

        var store = new GameStateStore();
        new JournalSpine(root, files, store, NullLoggerFactory.Instance).Poll();

        return store.Active!;
    }

    private static CalloutContext Context(CommanderGameState state, bool priming = false) =>
        new(DateTimeOffset.UnixEpoch, priming, state, GameStatus.Unknown, NavRoute.None, [Docked()]);

    private static LimpetCallout Callout() => new() { Floor = () => 64, Percent = () => 5 };

    [Fact]
    public void ABigHoldWithNoLimpetsIsReminded()
    {
        var said = Assert.Single(Callout().Examine(Context(Commander(256, 0))));

        Assert.Equal(LimpetCallout.Key, said.Key);
        Assert.Contains("No limpets aboard", said.Text, StringComparison.Ordinal);
        Assert.Contains("this station sells them", said.Text, StringComparison.Ordinal);
    }

    /// <summary>
    /// Percent of cargo capacity — the Commander's ruling, 2026-08-21, and the one thing a test has to
    /// name rather than merely exercise.
    /// </summary>
    [Theory]
    [InlineData(12, true)]
    [InlineData(13, false)]
    public void TheThresholdIsAPercentageOfCargoCapacity(int limpets, bool reminded)
    {
        var said = Callout().Examine(Context(Commander(256, limpets))).ToList();

        Assert.Equal(reminded, said.Count == 1);
    }

    [Fact]
    public void AShipWithNoLimpetControllerIsNotReminded()
    {
        Assert.Empty(Callout().Examine(Context(
            Commander(256, 0, "Ship", "int_hyperdrive_size5_class5", "int_cargorack_size6_class1"))));
    }

    [Theory]
    [InlineData("int_dronecontrol_collection_size3_class5")]
    [InlineData("int_dronecontrol_repair_size1_class5")]
    [InlineData("int_multidronecontrol_mining_size3_class3")]
    public void AShipWithAnyLimpetControllerIsReminded(string controller)
    {
        Assert.Single(Callout().Examine(Context(
            Commander(256, 0, "Ship", "int_hyperdrive_size5_class5", controller))));
    }

    [Fact]
    public void AShipWhoseLoadoutIsUnknownIsStillReminded()
    {
        Assert.Single(Callout().Examine(Context(Commander(256, 0))));
    }

    /// <summary>And the same count is fine in a small hold and low in a large one.</summary>
    [Fact]
    public void TheSameCountReadsDifferentlyAgainstADifferentHold()
    {
        Assert.Empty(Callout().Examine(Context(Commander(128, 8))));
        Assert.Single(Callout().Examine(Context(Commander(512, 8))));
    }

    [Fact]
    public void ASmallHoldIsNeverReminded()
    {
        // 64 is the floor and the comparison is strictly greater, so 64 itself says nothing.
        Assert.Empty(Callout().Examine(Context(Commander(64, 0))));
        Assert.Empty(Callout().Examine(Context(Commander(16, 0))));
    }

    /// <summary>The `rearm` service is the signal.</summary>
    [Fact]
    public void AStationWithoutAdvancedMaintenanceSaysNothing()
    {
        var state = Commander(256, 0);

        Assert.Empty(Callout().Examine(new CalloutContext(
            DateTimeOffset.UnixEpoch, false, state, GameStatus.Unknown, NavRoute.None, [Docked(sellsLimpets: false)])));
    }

    /// <summary>An unread hold is not an empty one.</summary>
    [Fact]
    public void AHoldThatHasNeverBeenReadSaysNothing()
    {
        Assert.Empty(Callout().Examine(Context(Commander(256, limpets: null))));
    }

    /// <summary>An SRV's hold is not the ship's, and the file says which it is describing.</summary>
    [Fact]
    public void AnSrvHoldIsNotTheShipsHold()
    {
        Assert.Empty(Callout().Examine(Context(Commander(256, 0, vessel: "SRV"))));
    }

    /// <summary>
    /// Priming replays the session's dockings, and a reminder for a station left an hour ago is one the
    /// Commander cannot act on.
    /// </summary>
    [Fact]
    public void PrimingSaysNothing()
    {
        Assert.Empty(Callout().Examine(Context(Commander(256, 0), priming: true)));
    }

    /// <summary>No price is quoted.</summary>
    [Fact]
    public void TheReminderQuotesNoPrice()
    {
        var said = Assert.Single(Callout().Examine(Context(Commander(256, 0)))).Text;

        Assert.DoesNotContain("credit", said, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("101", said, StringComparison.Ordinal);
    }

 // ------------------------------------------------- the number that silences it

    /// <summary>
 /// The line names the total that silences it, in both wordings: "doesn't actually tell me
    /// how many limpets to put in the hold (total) to get it to stop complaining".
    /// </summary>
    [Fact]
    public void BothWordingsNameTheTotalThatSilencesTheCallout()
    {
        var empty = Assert.Single(Callout().Examine(Context(Commander(256, 0)))).Text;
        var partial = Assert.Single(Callout().Examine(Context(Commander(256, 12)))).Text;

        Assert.Contains("Buy 13", empty, StringComparison.Ordinal);
        Assert.Contains("13 aboard silences me", partial, StringComparison.Ordinal);

        // And the shortfall beside it, because that is the number typed into the purchase screen.
        Assert.Contains("1 more", partial, StringComparison.Ordinal);
    }

    /// <summary>
    /// Asserted at the boundary, and against the number the line itself named rather than against one
    /// written down here twice.
    /// </summary>
    [Theory]
    [InlineData(256, 5)]
    [InlineData(128, 5)]
    [InlineData(512, 10)]
    [InlineData(300, 7)]
    public void BuyingTheNumberItNamesIsExactlyWhatSilencesIt(int capacity, int percent)
    {
        LimpetCallout Sized() => new() { Floor = () => 64, Percent = () => percent };

        var said = Assert.Single(Sized().Examine(Context(Commander(capacity, 0)))).Text;
        var target = int.Parse(
            System.Text.RegularExpressions.Regex.Match(said, @"Buy (\d+)").Groups[1].Value,
            System.Globalization.CultureInfo.InvariantCulture);

        Assert.Empty(Sized().Examine(Context(Commander(capacity, target))));
        Assert.Single(Sized().Examine(Context(Commander(capacity, target - 1))));
    }

    /// <summary>There is no second place to update.</summary>
    [Fact]
    public void ChangingTheThresholdChangesTheSpokenNumber()
    {
        var percent = 5;
        var callout = new LimpetCallout { Floor = () => 64, Percent = () => percent };

        Assert.Contains(
            "Buy 13",
            Assert.Single(callout.Examine(Context(Commander(256, 0)))).Text,
            StringComparison.Ordinal);

        percent = 25;

        Assert.Contains(
            "Buy 64",
            Assert.Single(callout.Examine(Context(Commander(256, 0)))).Text,
            StringComparison.Ordinal);
    }

    /// <summary>
    /// A 256 tonne ship with a limpet controller and no limpets, carrying <paramref name="silver"/>, after a
    /// run that refined <paramref name="refined"/> tonnes of it and was closed by <paramref name="closing"/>.
    /// </summary>
    private static CommanderGameState Hauler(int silver, int refined = 0, JournalEvent? closing = null)
    {
        var state = Commander(256, 0, "Ship", "int_dronecontrol_collection_size3_class5");

        for (var tonne = 0; tonne < refined; tonne++)
        {
            state.Apply(Event("MiningRefined", ("Type", "$silver_name;"), ("Type_Localised", "Silver")));
        }

        state.Apply(closing ?? Docked());
        state.Hold = state.Hold with { Items = [new CargoItem("silver", silver)], Count = silver };

        return state;
    }

    [Theory]
    [InlineData(200, false)]
    [InlineData(128, false)]
    [InlineData(127, true)]
    public void CargoFillingHalfTheHoldIsHaulingAndSaysNothing(int silver, bool reminded)
    {
        Assert.Equal(reminded, Callout().Examine(Context(Hauler(silver))).Any());
    }

    [Theory]
    [InlineData(200, 200, true)]
    [InlineData(200, 20, false)]
    public void CargoRefinedInTheRunThisDockingClosedIsNotHauling(int silver, int refined, bool reminded)
    {
        Assert.Equal(reminded, Callout().Examine(Context(Hauler(silver, refined))).Any());
    }

    [Fact]
    public void RefiningMoreThanIsAboardDoesNotOffsetOtherCargo()
    {
        var state = Hauler(silver: 20, refined: 200);
        state.Hold = state.Hold with { Items = [.. state.Hold.Items, new CargoItem("gold", 150)], Count = 170 };

        Assert.Empty(Callout().Examine(Context(state)));
    }

    [Fact]
    public void ARunClosedByAnEarlierDockingDoesNotCountAsJustMined()
    {
        var earlier = Event("Docked", ("timestamp", "2026-08-21T16:00:00Z"));

        Assert.Empty(Callout().Examine(Context(Hauler(200, refined: 200, closing: earlier))));
    }

    [Fact]
    public void LimpetsAreNotCountedAsCargoBeingHauled()
    {
        var callout = new LimpetCallout { Floor = () => 64, Percent = () => 80 };

        Assert.Single(callout.Examine(Context(Commander(256, 200))));
    }

    /// <summary>The thresholds are read through, so moving a slider takes effect at once.</summary>
    [Fact]
    public void TheThresholdsAreReadEveryTimeRatherThanCaptured()
    {
        var percent = 5;
        var callout = new LimpetCallout { Floor = () => 64, Percent = () => percent };

        Assert.Empty(callout.Examine(Context(Commander(256, 20))));

        percent = 50;

        Assert.Single(callout.Examine(Context(Commander(256, 20))));
    }
}
