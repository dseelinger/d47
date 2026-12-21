using D47.Core.Adventures;
using D47.Core.Capabilities;
using D47.Core.Journal;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.Core.Tests.Adventures.AdventureFixtures;

namespace D47.Core.Tests.Adventures;

/// <summary>An activity objective is met by a clean run of its tool, whoever called it, after the objective appeared (#2979).</summary>
public sealed class AnActivityObjectiveCountsWhoeverDidItTests
{
    private const string Key = "the-lantern-route";

    private const string StationSearch = "search_stations";

    private const string SearchForAStation = "search for a station";

    private static readonly string Folder = Path.Combine(MemoryInstall.FakeRoot, "activities");
    private static readonly string AdventuresFile = Path.Combine(Folder, "adventures.json");

    private readonly MemoryFileSystem _files = new();
    private AdventureStore _store;
    private AdventureBook _book;

    public AnActivityObjectiveCountsWhoeverDidItTests()
    {
        (_store, _book) = Open();
    }

    private (AdventureStore, AdventureBook) Open()
    {
        var store = new AdventureStore(AdventuresFile, _files, NullLogger<AdventureStore>.Instance);
        store.Poll();
        return (store, new AdventureBook(store, NullLogger<AdventureBook>.Instance));
    }

    private static DateTimeOffset At(int minutes) => Accepted.AddMinutes(minutes);

    private static AdventureTrigger Searches(int count = 1) => new()
    {
        Kind = TriggerKind.Activity,
        Activity = SearchForAStation,
        Count = count,
    };

    /// <summary>Arrive at the Lantern; then the activity; then fly home.</summary>
    private static Adventure Waiting(AdventureTrigger trigger)
    {
        var route = LanternRoute(Accepted);

        return route with { Beats = [route.Beats[0], Beat("The Search", "catalyst", trigger, "Found."), route.Beats[4]] };
    }

    private static D47Event Searched(int minutes) => D47Event.Did(StoryActivities.Find(SearchForAStation)!, At(minutes));

    private void Written(Adventure adventure)
    {
        Assert.Null(_book.Write("F1", adventure));
        _book.CatchUp([]);
    }

    private AdventureStanding AtTheStep(Adventure adventure)
    {
        Written(adventure);
        _book.Observe(Jump(Lantern, At(1)), "F1");
        return Standing();
    }

    private AdventureStanding Standing() => _book.Standing("F1", Key)!;

    private string Journal(params JournalEvent[] events)
    {
        var path = Path.Combine(Folder, "Journal.2026-08-22T190000.01.log");
        _files.WriteText(path, string.Join('\n', events.Select(e => e.Raw.GetRawText())) + "\n");
        return path;
    }

    private static ToolArguments Text(string text) => new(new Dictionary<string, string>(StringComparer.Ordinal) { ["text"] = text });

    /// <summary>A registry with a stand-in for <c>search_stations</c> that needs a text and fails on "fail".</summary>
    private CapabilityRegistry Registry(DateTimeOffset at)
    {
        var registry = CapabilityRegistry.Build(
        [
            new CapabilityDescriptor
            {
                Id = "station-search-test",
                Group = "Test",
                Name = "Stations",
                Summary = "Stations.",
                Tools =
                [
                    new ToolDefinition
                    {
                        Name = StationSearch,
                        Description = "Finds stations.",
                        Parameters = [new ToolParameter { Name = "text", Type = ToolParameterType.String, Description = "What to find.", Required = true }],
                        Handler = (arguments, _) => Task.FromResult(arguments.Text("text") == "fail" ? ToolResult.Error("No galaxy.") : ToolResult.Ok("Found.")),
                    },
                ],
            },
        ]);

        registry.ToolInvoked += invocation =>
        {
            foreach (var made in D47Event.Did(invocation, at))
            {
                _book.Record("F1", made);
            }

            if (D47Event.Ran(invocation, at) is { } ran)
            {
                _book.Record("F1", ran);
            }
        };

        return registry;
    }

    [Theory]
    [InlineData(ToolCaller.Commander)]
    [InlineData(ToolCaller.Model)]
    public async Task ACleanRunOfTheToolCountsWhoeverCalledIt(ToolCaller caller)
    {
        AtTheStep(Waiting(Searches()));

        await Registry(At(2)).InvokeAsync(StationSearch, Text("Sol"), TestContext.Current.CancellationToken, caller);

        Assert.Equal(2, Standing().Current);
        Assert.Equal(D47Event.Activity, Standing().FiredBy[^1]);
        Assert.Equal([D47Event.Activity], _store.Find("F1", Key)!.Events.Select(made => made.Name));
    }

    [Fact]
    public async Task ARefusedOrFailedRunDoesNotCount()
    {
        AtTheStep(Waiting(Searches()));
        var registry = Registry(At(2));
        var cancel = TestContext.Current.CancellationToken;

        await registry.InvokeAsync(StationSearch, ToolArguments.Empty, cancel, ToolCaller.Commander);
        await registry.InvokeAsync(StationSearch, Text("fail"), cancel, ToolCaller.Commander);

        Assert.Equal(1, Standing().Current);
        Assert.Empty(_store.Find("F1", Key)!.Events);
    }

    [Fact]
    public void AToolRunEventStillLeavesOutTheModel()
    {
        Assert.Null(D47Event.Ran(new ToolInvocation(StationSearch, Succeeded: true, ToolCaller.Model, Ran: true), At(2)));
        Assert.Single(D47Event.Did(new ToolInvocation(StationSearch, Succeeded: true, ToolCaller.Model, Ran: true), At(2)));
    }

    [Fact]
    public void ARunOfAToolNoActivityNamesMakesNoActivity() =>
        Assert.Empty(D47Event.Did(new ToolInvocation("get_app_status", Succeeded: true, ToolCaller.Commander, Ran: true), At(2)));

    [Fact]
    public void ASearchBeforeTheObjectiveAppearedDoesNotCount()
    {
        Written(Waiting(Searches()));

        _book.Record("F1", Searched(1));
        _book.Observe(Jump(Lantern, At(2)), "F1");

        Assert.Equal(1, Standing().Current);
        Assert.Equal(0, Standing().Counted);
    }

    [Fact]
    public void AnotherActivityDoesNotCount()
    {
        AtTheStep(Waiting(Searches()));

        _book.Record("F1", D47Event.Did(StoryActivities.Find("search for a system")!, At(2)));

        Assert.Equal(1, Standing().Current);
    }

    [Fact]
    public void ACountedActivityCountsEachSearch()
    {
        AtTheStep(Waiting(Searches(count: 2)));

        _book.Record("F1", Searched(2));
        Assert.Equal(1, Standing().Counted);
        Assert.Equal("Search for a station: 1 of 2", Standing().NextTrigger());

        _book.Record("F1", Searched(3));
        Assert.Equal(2, Standing().Current);
    }

    [Fact]
    public void ACatchUpWalkGivesTheStandingTheLiveRunGave()
    {
        AtTheStep(Waiting(Searches(count: 3)));

        _book.Record("F1", Searched(2));
        _book.Record("F1", Searched(3));
        _book.Observe(Docked(Anchorage, At(4)), "F1");
        _book.Record("F1", Searched(5));

        var live = Standing();
        Assert.Equal(2, live.Current);

        var journal = Journal(Commander("F1", Accepted.AddMinutes(-1)), Jump(Lantern, At(1)), Docked(Anchorage, At(4)));
        (_store, _book) = Open();
        _book.CatchUp([journal]);

        var walked = Standing();
        Assert.Equal(live.Current, walked.Current);
        Assert.Equal(live.StepFires.Select(fire => (fire.Beat, fire.Step, fire.At)), walked.StepFires.Select(fire => (fire.Beat, fire.Step, fire.At)));
        Assert.Equal(At(5), walked.StepFires[^1].At);
    }

    [Fact]
    public void AnActivityObjectiveOffersNoCourse()
    {
        var standing = new AdventureStanding { Adventure = Waiting(Searches() with { System = "Ossen's Lantern" }), Fired = [At(1)] };

        Assert.Equal(TriggerKind.Activity, standing.CurrentTrigger?.Kind);
        Assert.Null(standing.Destination);
    }

    [Fact]
    public void TheObjectiveIsDescribedByItsTaskOrItsActivity()
    {
        Assert.Equal(SearchForAStation, Searches().Describe());
        Assert.Equal("find a place to sell", (Searches() with { Task = "find a place to sell" }).Describe());
        Assert.Equal("You searched for a station.", Searches().Done());
        Assert.Equal("You searched for a station 3 times.", Searches(count: 3).Done());
    }

    [Fact]
    public void AnUnknownActivityIsNotResolved() =>
        Assert.False((Searches() with { Activity = "search for a megaship" }).IsResolved);
}
