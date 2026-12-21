using D47.Core.Adventures;
using D47.Core.Knowledge;
using D47.Core.Stories;
using D47.Core.Tests.Knowledge;
using Xunit;

namespace D47.Core.Tests.Stories;

public class ThePlacesOfAWrittenStoryAreLookedUpTests
{
    private const string Claim = "do: claim\nwhy: O3 why";

    private readonly Systems _systems = new();

    private readonly Galaxy _galaxy = new();

    private FoundPlaces _known = new();

    private async Task<(StoryDocument Document, AdventureTrigger Trigger)> Find(string objective, string? document = null)
    {
        var read = StoryDocument.Parse(document ?? WrittenStories.With(Claim, $"{objective}\nwhy: O3 why"));

        Assert.Empty(read.Faults);

        var found = await new StoryPlaces(_systems, _galaxy, _known).FindAsync(read, TestContext.Current.CancellationToken);

        return (found, found.Story.Chapters[1].Objectives[0].Steps[0].Trigger);
    }

    [Fact]
    public async Task ANamedStationIsWrittenWithItsIds()
    {
        var (document, trigger) = await Find("do: dock\nsystem: alpha sample\nstation: first port");

        Assert.Empty(document.Faults);
        Assert.Equal(("Alpha Sample", 1L, "First Port", 11L), (trigger.System, trigger.SystemAddress, trigger.Station, trigger.MarketId));
    }

    [Fact]
    public async Task ANamedBodyIsWrittenWithItsIdFromItsShortName()
    {
        var (document, trigger) = await Find("do: land\nsystem: Alpha Sample\nbody: 2 a");

        Assert.Empty(document.Faults);
        Assert.Equal(("Alpha Sample 2 a", 7), (trigger.Body, trigger.BodyId));
    }

    [Theory]
    [InlineData("alpha sample", "Alpha Sample", null)]
    [InlineData("Twin Sample", "Twin Sample", null)]
    [InlineData("Nowhere Sample", "Nowhere Sample", "There is no system called \"Nowhere Sample\".")]
    public async Task TheSystemASettingIsToNameIsLookedUp(string value, string written, string? fault)
    {
        var (document, trigger) = await Find($"do: setting\nkey: callouts.homeSystem\nvalue: {value}\ntask: set a home system");

        Assert.Equal(fault, document.Faults.SingleOrDefault()?.Text);
        Assert.Equal((written, (long?)null), (trigger.Value, trigger.SystemAddress));
    }

    [Fact]
    public async Task AStationNamedAloneIsFoundAnywhere()
    {
        var (document, trigger) = await Find("do: sell\ncount: 10\nstation: First Port");

        Assert.Empty(document.Faults);
        Assert.Equal((11L, "Alpha Sample"), (trigger.MarketId, trigger.System));
    }

    [Theory]
    [InlineData("do: arrive\nsystem: Nowhere Sample", "There is no system called \"Nowhere Sample\".")]
    [InlineData("do: arrive\nsystem: Twin Sample", "There are 2 systems called \"Twin Sample\".")]
    [InlineData("do: course\nsystem: Nowhere Sample", "There is no system called \"Nowhere Sample\".")]
    [InlineData("do: dock\nsystem: Alpha Sample\nstation: No Port", "There is no station called \"No Port\" in Alpha Sample.")]
    [InlineData("do: dock\nsystem: Alpha Sample\nstation: Moving Port", "There is no station called \"Moving Port\" in Alpha Sample.")]
    [InlineData("do: sell\ncount: 10\nstation: Common Port", "There are 2 stations called \"Common Port\"; add its system.")]
    [InlineData("do: scan\nsystem: Alpha Sample\nbody: 9", "There is no body called \"9\" in Alpha Sample.")]
    [InlineData("do: land\nsystem: Alpha Sample\nbody: 1", "Alpha Sample 1 cannot be landed on.")]
    public async Task APlaceThatIsNotFoundOrIsFoundTwiceIsAFaultOnItsStep(string objective, string fault)
    {
        var (document, _) = await Find(objective);
        var reported = Assert.Single(document.Faults);

        Assert.StartsWith(fault, reported.Text, StringComparison.Ordinal);
        Assert.Equal(WrittenStories.LineOf(WrittenStories.With(Claim, objective), objective.Split('\n')[0]), reported.Line);
    }

    [Fact]
    public async Task ACourseIsWrittenWithItsSystemsId()
    {
        var (document, trigger) = await Find("do: course\nsystem: alpha sample");

        Assert.Empty(document.Faults);
        Assert.Equal((TriggerKind.Course, "Alpha Sample", 1L), (trigger.Kind, trigger.System, trigger.SystemAddress));
    }

    [Fact]
    public void ACourseWithNoSystemIsAFault()
    {
        var document = WrittenStories.With(Claim, "do: course\nwhy: O3 why");

        Assert.Contains(StoryDocument.Parse(document).Faults, fault => fault.Text.Contains("names no system", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ASystemThatNeedsAPermitIsAWarningAndNotAFault()
    {
        var (document, _) = await Find("do: arrive\nsystem: Sol");

        Assert.Empty(document.Faults);
        Assert.Contains("Sol needs a permit", Assert.Single(document.Warnings).Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANameUsedTwiceIsAskedForOnce()
    {
        const string Again = "do: srv\ncount: 1\nwhy: O5 why";
        var document = WrittenStories.With(Claim, "do: arrive\nsystem: Alpha Sample\nwhy: O3 why")
            .Replace(Again, "do: arrive\nsystem: Alpha Sample\nwhy: O5 why", StringComparison.Ordinal);

        await Find(string.Empty, document);

        Assert.Equal(1, _systems.Asked);
    }

    [Theory]
    [InlineData("do: arrive\nsystem: alpha sample")]
    [InlineData("do: dock\nsystem: Alpha Sample\nstation: First Port")]
    [InlineData("do: sell\ncount: 10\nstation: First Port")]
    [InlineData("do: land\nsystem: Alpha Sample\nbody: 2 a")]
    [InlineData("do: scan\nsystem: Alpha Sample\nbody: Alpha Sample 1")]
    public async Task APlaceFoundAtAnEarlierCheckIsNotLookedUpAgain(string objective)
    {
        var (_, first) = await Find(objective);

        _known = FoundPlaces.Read(_known.ToJson());
        _systems.Down = _galaxy.Down = true;

        var (document, second) = await Find(objective);

        Assert.Empty(document.Faults);
        Assert.Equal(first, second);
    }

    [Fact]
    public async Task APlaceThatWasNotFoundIsLookedUpAgain()
    {
        const string Objective = "do: dock\nsystem: Alpha Sample\nstation: Late Port";

        Assert.Single((await Find(Objective)).Document.Faults);

        _galaxy.Opened = "Late Port";

        Assert.Empty((await Find(Objective)).Document.Faults);
        Assert.Equal(1, _systems.Asked);
    }

    [Fact]
    public async Task ABodyThatCannotBeLandedOnIsStillAFaultWhenItIsNotLookedUpAgain()
    {
        const string Objective = "do: land\nsystem: Alpha Sample\nbody: 1";
        var (first, _) = await Find(Objective);

        _galaxy.Down = true;

        var (second, _) = await Find(Objective);

        Assert.Equal(Assert.Single(first.Faults), Assert.Single(second.Faults));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("""{"systems": [null, {"name": "Alpha Sample"}]}""")]
    public void ADamagedListOfPlacesHasNoneInIt(string json) =>
        Assert.Equal(new FoundPlaces().ToJson(), FoundPlaces.Read(json).ToJson());

    [Fact]
    public async Task ASearchThatCannotBeMadeIsOneFault()
    {
        _systems.Down = true;

        var document = WrittenStories.With(Claim, "do: arrive\nsystem: Alpha Sample\nwhy: O3 why")
            .Replace("do: srv\ncount: 1", "do: arrive\nsystem: Sol", StringComparison.Ordinal);
        var (found, _) = await Find(string.Empty, document);

        Assert.Contains("could not be checked", Assert.Single(found.Faults).Text, StringComparison.Ordinal);
        Assert.Equal(1, _systems.Asked);
    }

    [Fact]
    public async Task ABeaconIsFoundWithoutASearch()
    {
        var beacon = D47.Core.Persona.GuardianCores.Beacons.First();
        var (document, trigger) = await Find($"do: beacon\nsystem: {beacon.Value}");

        Assert.Empty(document.Faults);
        Assert.Equal(beacon.Key, trigger.SystemAddress);
        Assert.Equal(0, _systems.Asked);
    }

    private sealed class Systems : IStarSystemService
    {
        private static readonly SystemNameMatch[] Known =
        [
            new("Alpha Sample", 1, default), new("Alpha Sample Two", 2, default),
            new("Twin Sample", 3, default), new("Twin Sample", 4, default), new("Sol", 5, default),
        ];

        public bool Down { get; set; }

        public int Asked { get; private set; }

        public Task<IReadOnlyList<SystemNameMatch>> MatchNamesAsync(string typed, CancellationToken cancellationToken)
        {
            Asked++;

            return Down
                ? throw new GalaxyUnavailableException("The search did not answer.")
                : Task.FromResult<IReadOnlyList<SystemNameMatch>>([.. Known.Where(system => system.Name.StartsWith(typed, StringComparison.OrdinalIgnoreCase))]);
        }

        public Task<StarSystemProfile?> ProfileAsync(long systemAddress, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<SystemNameMatch>> PrefixNamesAsync(string typed, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<PowerplayNeighbourhood> PowerplayNearAsync(string system, double lightYears, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class Galaxy : StubGalaxyService
    {
        private static readonly StationSummary[] Stations =
        [
            Station("First Port", "Alpha Sample", 1, 11), Station("First Port East", "Alpha Sample", 1, 12),
            Station("Common Port", "Alpha Sample", 1, 13), Station("Common Port", "Sol", 5, 14),
            Station("Moving Port", "Alpha Sample", 1, 15) with { Type = "Drake-Class Carrier" },
        ];

        public bool Down { get; set; }

        /// <summary>A station in Alpha Sample that the search did not have at first.</summary>
        public string? Opened { get; set; }

        public override Task<StationSearchResult> FindStationsAsync(StationQuery query, CancellationToken cancellationToken) => Down
            ? throw new GalaxyUnavailableException("The search did not answer.")
            : Task.FromResult(new StationSearchResult(
                query.ReferenceSystem, Stations.Length, Opened is null ? Stations : [.. Stations, Station(Opened, "Alpha Sample", 1, 16)]));

        public override Task<BodySearchResult> FindBodiesAsync(BodyQuery query, CancellationToken cancellationToken) => Down
            ? throw new GalaxyUnavailableException("The search did not answer.")
            : Task.FromResult(new BodySearchResult(query.ReferenceSystem, 2,
            [
                new BodySummary { Name = "Alpha Sample 1", SystemName = "Alpha Sample", SystemAddress = 1, BodyId = 5 },
                new BodySummary { Name = "Alpha Sample 2 a", SystemName = "Alpha Sample", SystemAddress = 1, BodyId = 7, IsLandable = true },
            ]));

        private static StationSummary Station(string name, string system, long address, long market) =>
            new() { Name = name, SystemName = system, SystemAddress = address, MarketId = market, Type = "Coriolis Starport", LargePads = 1 };
    }
}
