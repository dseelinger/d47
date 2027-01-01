using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Knowledge;

public class ASavedRouteIsFollowedByVoiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 18, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset Earlier = Now.AddDays(-12);

    private sealed class Bench
    {
        public Bench()
        {
            var files = new MemoryFileSystem();

            Plans = new RoutePlanBook("route-plans.json", files, NullLogger<RoutePlanBook>.Instance, () => Shown);
            Saved = new SavedRouteBook("saved-routes.json", files, NullLogger<SavedRouteBook>.Instance, () => Shown);
            Registry = CapabilityRegistry.Build(
            [
                RouteCapability.Create(
                    null,
                    null,
                    () => null,
                    TestSurface.For(new MemoryInstall()).Settings,
                    Plans,
                    () => Now,
                    NavigationSurface.Inert,
                    savedRoutes: Saved),
            ]);
        }

        public string Shown { get; set; } = "F1";

        public RoutePlanBook Plans { get; }

        public SavedRouteBook Saved { get; }

        public CapabilityRegistry Registry { get; }

        public Task<ToolResult> Ask(string tool, params (string Name, string Value)[] values) =>
            Registry.InvokeAsync(
                tool,
                new ToolArguments(values.ToDictionary(v => v.Name, v => v.Value, StringComparer.Ordinal)),
                TestContext.Current.CancellationToken);
    }

    private static StoredRoutePlan Trade(DateTimeOffset at) => new()
    {
        Kind = RoutePlanKind.Trade,
        PlottedAt = at,
        Headline = "2 stops from Abraham Lincoln",
        Trade = new TradeRoute([new TradeStop("Sol", "Abraham Lincoln"), new TradeStop("RR Caeli", "Diaz Chemical Holdings")]),
        Reached = 1,
    };

    private static StoredRoutePlan Jump(DateTimeOffset at) => new()
    {
        Kind = RoutePlanKind.Jump,
        PlottedAt = at,
        Headline = "Sol to Colonia",
        Jump = new PlottedRoute(
            "Sol", "Colonia", 100, 5, [new RouteWaypoint("Wolf 359", 8, 50, true), new RouteWaypoint("Colonia", 8, 0, false)]),
    };

    private static CarrierWaypoint Waypoint(string system) =>
        new(system, 0, 0, 1000, 0, false, 0, 0, false, false, false);

    private static StoredRoutePlan Carrier(DateTimeOffset at) => new()
    {
        Kind = RoutePlanKind.Carrier,
        PlottedAt = at,
        Headline = "Sol to Achenar",
        Carrier = new CarrierRoute([Waypoint("Sol"), Waypoint("Achenar")]),
    };

    private static StoredRoutePlan Outfitting(DateTimeOffset at) => new()
    {
        Kind = RoutePlanKind.Outfitting,
        PlottedAt = at,
        Headline = "1 stop from Sol",
        Outfitting = new OutfittingRoute([new OutfittingStop("Achenar", "Dawes Hub", 120, ["6A Fuel Scoop"])], []),
        Bought = ["6A Fuel Scoop"],
    };

    private static JournalEvent Arrival(string system, DateTimeOffset at) =>
        JournalEvent.TryParse(
            $$"""{"timestamp":"{{at:O}}","event":"FSDJump","StarSystem":"{{system}}"}""",
            NullLogger.Instance,
            out var parsed)
            ? parsed!
            : throw new InvalidOperationException("bad journal fixture");

    [Fact]
    public async Task SavingWithNoKindKeepsTheNewestPlot()
    {
        var bench = new Bench();
        bench.Plans.Record(Jump(Earlier).Jump!, "Sol to Colonia", Now.AddHours(-1));
        bench.Plans.Record(Trade(Earlier).Trade!, "2 stops", Now.AddHours(-2));

        var result = await bench.Ask("save_route", ("name", "the long way"));

        Assert.Equal("Saved the neutron route as \"the long way\".", result.Content);
        Assert.Equal(RoutePlanKind.Jump, Assert.Single(bench.Saved.For()).Kind);
    }

    [Fact]
    public async Task SavingAKindKeepsThatPlan()
    {
        var bench = new Bench();
        bench.Plans.Record(Jump(Earlier).Jump!, "Sol to Colonia", Now.AddHours(-1));
        bench.Plans.Record(Trade(Earlier).Trade!, "2 stops", Now.AddHours(-2));

        await bench.Ask("save_route", ("name", "tritium loop"), ("kind", "trade"));

        var route = Assert.Single(bench.Saved.For());

        Assert.Equal(("tritium loop", RoutePlanKind.Trade), (route.Name, route.Kind));
    }

    [Fact]
    public async Task SavingWithNothingPlottedSaysSo()
    {
        var bench = new Bench();

        Assert.Contains("No route is plotted", (await bench.Ask("save_route", ("name", "x"))).Content, StringComparison.Ordinal);
        Assert.Contains(
            "No trade route is plotted",
            (await bench.Ask("save_route", ("name", "x"), ("kind", "trade"))).Content,
            StringComparison.Ordinal);
        Assert.Empty(bench.Saved.For());
    }

    [Fact]
    public async Task ASpokenListNamesThreeAndCountsTheRest()
    {
        var bench = new Bench();

        for (var i = 1; i <= 5; i++)
        {
            bench.Saved.Save(Trade(Now.AddDays(-i)), $"Loop {i}", Now);
        }

        var result = await bench.Ask("list_saved_routes");

        Assert.Equal("5 saved routes: Loop 1, trade; Loop 2, trade; Loop 3, trade; and 2 more.", result.Spoken);
        Assert.Contains("Loop 5", result.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OpeningNamesTheSavedRoutesPageAndLeavesTheLivePlanAlone()
    {
        var bench = new Bench();
        var route = bench.Saved.Save(Trade(Earlier), "Tritium loop", Earlier);

        var result = await bench.Ask("open_saved_route", ("name", "TRITIUM LOOP"));

        Assert.Equal(PageRef.SavedRoute(route.Id, "Tritium loop"), result.Page);
        Assert.Null(bench.Plans.Last(RoutePlanKind.Trade));
    }

    [Fact]
    public async Task FollowingMakesACopyTheLivePlanFromItsFirstStop()
    {
        var bench = new Bench();
        var route = bench.Saved.Save(Trade(Earlier), "Tritium loop", Earlier);

        var result = await bench.Ask("follow_saved_route", ("name", "tritium loop"));
        var live = bench.Plans.Last(RoutePlanKind.Trade)!;

        Assert.Contains("\"Tritium loop\"", result.Content, StringComparison.Ordinal);
        Assert.Contains("The first stop is Sol, Abraham Lincoln.", result.Content, StringComparison.Ordinal);
        Assert.Contains("12 days ago", result.Content, StringComparison.Ordinal);
        Assert.Contains("plot next trade stop", result.Content, StringComparison.Ordinal);
        Assert.Null(live.Reached);
        Assert.Equal(Now, live.LiveSince);

        bench.Plans.Apply([Arrival("Sol", Now.AddMinutes(5))], "F1");

        Assert.Equal(0, bench.Plans.Last(RoutePlanKind.Trade)!.Reached);
        Assert.Null(bench.Saved.Get(route.Id)!.Plan.Reached);
    }

    [Fact]
    public async Task FollowingAnOutfittingRouteStartsWithNothingBought()
    {
        var bench = new Bench();
        bench.Saved.Save(Outfitting(Earlier), "Refit", Earlier);

        await bench.Ask("follow_saved_route", ("name", "refit"));

        Assert.Empty(bench.Plans.Last(RoutePlanKind.Outfitting)!.Bought);
    }

    /// <summary>The journal is read again at a restart, arrivals from before the route was followed included.</summary>
    [Fact]
    public async Task AnArrivalBeforeTheRouteWasFollowedDoesNotMoveIt()
    {
        var bench = new Bench();
        bench.Saved.Save(Trade(Earlier), "Tritium loop", Earlier);
        await bench.Ask("follow_saved_route", ("name", "tritium loop"));

        bench.Plans.Apply([Arrival("RR Caeli", Now.AddHours(-1))], "F1");

        Assert.Null(bench.Plans.Last(RoutePlanKind.Trade)!.Reached);
    }

    [Fact]
    public async Task SavingAFollowedRouteKeepsItsPlotDateOnly()
    {
        var bench = new Bench();
        bench.Saved.Save(Trade(Earlier), "Tritium loop", Earlier);
        await bench.Ask("follow_saved_route", ("name", "tritium loop"));
        await bench.Ask("save_route", ("name", "Again"));

        var again = bench.Saved.For().Single(route => route.Name == "Again");

        Assert.Equal(Earlier, again.PlottedAt);
        Assert.Null(again.Plan.FollowedAt);
    }

    [Fact]
    public async Task APlotFromTodayIsNotCalledOld()
    {
        var bench = new Bench();
        bench.Saved.Save(Trade(Now.AddHours(-3)), "Tritium loop", Now);

        var result = await bench.Ask("follow_saved_route", ("name", "tritium loop"));

        Assert.DoesNotContain("plotted", result.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ACarrierRouteIsFollowedWithNoOfferToPlotItsNextStop()
    {
        var bench = new Bench();
        bench.Saved.Save(Carrier(Earlier), "Carrier run", Earlier);

        var result = await bench.Ask("follow_saved_route", ("name", "carrier run"));

        Assert.NotNull(bench.Plans.Last(RoutePlanKind.Carrier));
        Assert.Equal("Following the saved carrier route \"Carrier run\". The first stop is Sol.", result.Content);
    }

    [Fact]
    public async Task TwoRoutesOfOneNameAreToldApartByKindThenByPlotDate()
    {
        var bench = new Bench();
        bench.Saved.Save(Trade(Earlier), "Loop", Now);
        bench.Saved.Save(Trade(Earlier.AddDays(3)), "loop", Now);
        bench.Saved.Save(Jump(Earlier), "LOOP", Now);

        var asked = await bench.Ask("follow_saved_route", ("name", "loop"));

        Assert.Contains("which one", asked.Content, StringComparison.Ordinal);
        Assert.Contains("neutron", asked.Content, StringComparison.Ordinal);
        Assert.Null(bench.Plans.Last(RoutePlanKind.Trade));
        Assert.Null(bench.Plans.Last(RoutePlanKind.Jump));

        var still = await bench.Ask("follow_saved_route", ("name", "loop"), ("kind", "trade"));

        Assert.Contains("which one", still.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("neutron", still.Content, StringComparison.Ordinal);
        Assert.Null(bench.Plans.Last(RoutePlanKind.Trade));

        var date = Earlier.ToLocalTime().ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        await bench.Ask("follow_saved_route", ("name", "loop"), ("kind", "trade"), ("plotted", date));

        Assert.Equal(Earlier, bench.Plans.Last(RoutePlanKind.Trade)!.PlottedAt);
    }

    [Fact]
    public async Task AnUnknownNameListsWhatIsSavedAndFollowsNothing()
    {
        var bench = new Bench();
        bench.Saved.Save(Trade(Earlier), "Tritium loop", Earlier);

        var result = await bench.Ask("follow_saved_route", ("name", "tritium lop"));

        Assert.Contains("No saved route is called \"tritium lop\"", result.Content, StringComparison.Ordinal);
        Assert.Contains("\"Tritium loop\", trade", result.Content, StringComparison.Ordinal);
        Assert.Null(bench.Plans.Last(RoutePlanKind.Trade));
    }

    [Fact]
    public async Task AnotherCommandersSavedRoutesAreNotListed()
    {
        var bench = new Bench();
        bench.Saved.Save(Trade(Earlier), "Tritium loop", Earlier);
        bench.Shown = "F2";

        Assert.Equal(SavedRouteTools.NoneSaved, (await bench.Ask("list_saved_routes")).Content);
    }

    [Theory]
    [InlineData("open_saved_route")]
    [InlineData("follow_saved_route")]
    public async Task AnotherCommandersSavedRouteIsNeverReached(string tool)
    {
        var bench = new Bench();
        bench.Saved.Save(Trade(Earlier), "Tritium loop", Earlier);
        bench.Shown = "F2";

        var result = await bench.Ask(tool, ("name", "tritium loop"));

        Assert.Equal(SavedRouteTools.NoneSaved, result.Content);
        Assert.Null(result.Page);
        Assert.Null(bench.Plans.Last(RoutePlanKind.Trade));
    }

    [Fact]
    public void ListingIsReachedWithoutTheModel() =>
        Assert.Equal(
            "list_saved_routes",
            TestSurface.For(new MemoryInstall()).Router.MatchToolCommand("list my saved routes")?.ToolName);
}
