using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

/// <summary><c>find_undiscovered_system</c>: a number missing from a boxel, then recorded systems with no body count.</summary>
public sealed class UndiscoveredSystemsAreTheGapsInTheNumberingTests
{
    /// <summary>The low corner of <see cref="Near"/>, so its farthest corner is one box diagonal away.</summary>
    private static readonly StarPosition Here = new(15, 15, 15);

    /// <summary>A mass code b box of 20 light years with its low corner at <see cref="Here"/>.</summary>
    private static readonly Boxel Near = new(1, 2500, 2050, 1206);

    private static readonly Boxel Farther = Near with { X = Near.X + 1 };

    private static readonly Boxel Farthest = Near with { X = Near.X + 2 };

    private static readonly Boxel Beyond = Near with { X = Near.X + 3 };

    private sealed class FakeSystems : IStarSystemService
    {
        public List<RecordedSystem> Nearby { get; } = [];

        /// <summary>On record, but not among the nearest.</summary>
        public List<RecordedSystem> Elsewhere { get; } = [];

        public bool Complete { get; set; } = true;

        public string? Fails { get; set; }

        public List<(StarPosition Position, double LightYears)> Searches { get; } = [];

        public List<IReadOnlyCollection<long>> Asked { get; } = [];

        public Task<RecordedNeighbourhood> RecordedNearAsync(StarPosition position, double lightYears, CancellationToken cancellationToken)
        {
            Searches.Add((position, lightYears));

            return Fails is { } reason
                ? throw new GalaxyUnavailableException(reason)
                : Task.FromResult(new RecordedNeighbourhood(Nearby, Complete));
        }

        public Task<IReadOnlyList<RecordedSystem>> RecordedAmongAsync(
            IReadOnlyCollection<long> systemAddresses, CancellationToken cancellationToken)
        {
            Asked.Add(systemAddresses);

            return Task.FromResult<IReadOnlyList<RecordedSystem>>(
                [.. Nearby.Concat(Elsewhere).Where(system => systemAddresses.Contains(system.SystemAddress))]);
        }

        public Task<StarSystemProfile?> ProfileAsync(long systemAddress, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<SystemNameMatch>> MatchNamesAsync(string typed, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<SystemNameMatch>> PrefixNamesAsync(string typed, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<PowerplayNeighbourhood> PowerplayNearAsync(string system, double lightYears, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private readonly FakeSystems _systems = new();

    private readonly LastFoundSystem _lastFound = new();

    /// <summary>A surveyed system in a box, named as its address says.</summary>
    private static RecordedSystem In(Boxel box, int number, string sector = "Eol Prou", double distance = 10) =>
        new($"{sector} AA-A {box.Letter}{box.X}-{number}", box.Address(number), distance, BodyCount: 5);

    /// <summary>A system with no body count, alone in its box and numbered 0, so the box has no gap.</summary>
    private static RecordedSystem Uncounted(int box, double distance, string sector = "Eol Prou") =>
        In(Near with { X = Near.X + box }, 0, sector, distance) with { BodyCount = null };

    private static string Name(Boxel box, int number) => In(box, number).Name;

    private async Task<UndiscoveredSystems> FindAsync(params long[] visited) =>
        await UndiscoveredSearch.FindAsync(_systems, Here, visited.Contains, TestContext.Current.CancellationToken);

    private async Task<ToolResult> AskAsync(StarPosition? position, long? current = null) =>
        await GalaxyCapability.Create(
                null,
                () => "Fixture",
                TestSurface.For(new MemoryInstall()).Settings,
                lastFound: _lastFound,
                systems: _systems,
                currentAddress: () => current,
                currentPosition: () => position)
            .Tools.Single(tool => tool.Name == "find_undiscovered_system")
            .Handler(ToolArguments.Empty, TestContext.Current.CancellationToken);

    [Fact]
    public async Task ANumberMissingBelowTheHighestIsNamedFromAKnownSystemInTheBoxel()
    {
        _systems.Nearby.AddRange([In(Near, 0), In(Near, 3)]);
        _systems.Elsewhere.Add(In(Near, 1));

        var gap = Assert.Single((await FindAsync()).Gaps);

        Assert.Equal(Name(Near, 2), gap.Name);
        Assert.Equal(Near.Address(2), gap.SystemAddress);
        Assert.Equal(Near.FarthestFrom(Here), gap.WithinLightYears);
        Assert.Equal([(Here, 100d)], _systems.Searches);
        Assert.Equal([Near.Address(0), Near.Address(1), Near.Address(2)], Assert.Single(_systems.Asked));
    }

    [Fact]
    public async Task UpToThreeAreNamedOnePerBoxelNearestBoxFirst()
    {
        _systems.Nearby.AddRange([In(Beyond, 4), In(Farthest, 4), In(Near, 4), In(Farther, 4)]);

        var found = await FindAsync();

        Assert.Equal([Name(Near, 0), Name(Farther, 0), Name(Farthest, 0)], found.Gaps.Select(gap => gap.Name));
        Assert.Empty(found.Uncounted);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task ABoxelOfAnotherMassCodeIsLeftOut(int massCode)
    {
        _systems.Nearby.Add(In(new Boxel(massCode, 10, 10, 10), 5));

        Assert.Empty((await FindAsync()).Gaps);
        Assert.Empty(_systems.Asked);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task ABoxelOfMassCodeBCOrDIsSearched(int massCode)
    {
        var box = new Boxel(massCode, 10, 10, 10);
        _systems.Nearby.Add(In(box, 1));

        Assert.Equal(Name(box, 0), Assert.Single((await FindAsync()).Gaps).Name);
    }

    public static TheoryData<string, RecordedSystem> Unreliable => new()
    {
        { "hand-named", In(Near, 1) with { Name = "Colonia" } },
        { "no name", In(Near, 1) with { Name = string.Empty } },
        { "another system's number in its name", In(Near, 1) with { Name = Name(Near, 7) } },
        { "needs a permit", In(Near, 1) with { NeedsPermit = true } },
        { "another sector", In(Near, 1, sector: "Dryafea") },
    };

    [Theory]
    [MemberData(nameof(Unreliable))]
    public async Task ABoxelHoldingAnUnreliableSystemIsLeftOut(string reason, RecordedSystem system)
    {
        _systems.Nearby.AddRange([In(Near, 4), system]);

        Assert.True((await FindAsync()).Gaps.Count == 0, reason);
        Assert.Empty(_systems.Asked);
    }

    [Theory]
    [MemberData(nameof(Unreliable))]
    public async Task ABoxelIsLeftOutForASystemOnlyTheSecondAnswerHolds(string reason, RecordedSystem system)
    {
        _systems.Nearby.Add(In(Near, 4));
        _systems.Elsewhere.Add(system);

        Assert.True((await FindAsync()).Gaps.Count == 0, reason);
        Assert.Single(_systems.Asked);
    }

    [Fact]
    public async Task ABoxelInANamedSectorIsLeftOut()
    {
        _systems.Nearby.Add(In(Near, 4, sector: "Col 285 Sector"));

        Assert.Empty((await FindAsync()).Gaps);
        Assert.Empty(_systems.Asked);
    }

    [Fact]
    public async Task ABoxelThatDoesNotFitInFiveHundredIsSkippedForTheNextThatDoes()
    {
        _systems.Nearby.AddRange([In(Near, 300), In(Farther, 201), In(Farthest, 200), In(Beyond, 1)]);

        var found = await FindAsync();

        Assert.Equal(500, Assert.Single(_systems.Asked).Count);
        Assert.Equal([Name(Near, 0), Name(Farthest, 0)], found.Gaps.Select(gap => gap.Name));
    }

    [Fact]
    public async Task AVisitedSystemGivesWayToTheNextGap()
    {
        _systems.Nearby.AddRange([In(Near, 2), In(Farther, 1)]);

        var found = await FindAsync(Near.Address(0), Farther.Address(0));

        Assert.Equal(Name(Near, 1), Assert.Single(found.Gaps).Name);
    }

    [Fact]
    public async Task WithNoGapTheNearestSystemsWithNoBodyCountAreNamed()
    {
        var visited = Uncounted(0, 1);
        RecordedSystem[] expected = [Uncounted(4, 5), Uncounted(5, 6), Uncounted(6, 7)];

        _systems.Nearby.AddRange(
        [
            visited,
            Uncounted(1, 2) with { Population = 1000 },
            Uncounted(2, 3) with { NeedsPermit = true },
            Uncounted(3, 4) with { BodyCount = 1 },
            .. expected,
            Uncounted(7, 8),
        ]);

        var found = await FindAsync(visited.SystemAddress);

        Assert.Empty(found.Gaps);
        Assert.Equal(expected, found.Uncounted);
    }

    [Theory]
    [InlineData("Test")]
    [InlineData("Barnard's Star")]
    [InlineData("")]
    [InlineData("Eol Prou AA-A b2500-7")]
    [InlineData("Eol Prou AA-A c2500-0")]
    public async Task ARecordWhoseNameIsNotTheOneItsAddressGivesIsNeverNamed(string name)
    {
        var matching = Uncounted(1, 5);
        _systems.Nearby.AddRange([Uncounted(0, 1) with { Name = name }, matching]);

        Assert.Equal([matching], (await FindAsync()).Uncounted);
    }

    [Fact]
    public async Task WithOnlyRecordsWhoseNamesDoNotMatchNothingIsFound()
    {
        _systems.Nearby.Add(Uncounted(0, 1) with { Name = "Test" });

        var result = await AskAsync(Here);

        Assert.Equal("I looked for undiscovered systems and found nothing within 100 light years.", result.Content);
        Assert.Null(_lastFound.System);
    }

    [Fact]
    public async Task ASystemInANamedSectorIsNamedWhenItsNameMatches()
    {
        var system = Uncounted(0, 1, sector: "Col 285 Sector");
        _systems.Nearby.Add(system);

        Assert.Equal([system], (await FindAsync()).Uncounted);
    }

    [Theory]
    [InlineData(true, 100)]
    [InlineData(false, 64)]
    public async Task TheDistanceSearchedIsTheWholeRadiusOrTheFarthestSystemReturned(bool complete, int lightYears)
    {
        _systems.Nearby.AddRange([In(Near, 0, distance: 64.9), In(Farther, 0, distance: 12)]);
        _systems.Complete = complete;

        var result = await AskAsync(Here);

        Assert.False(result.IsError);
        Assert.Equal($"I looked for undiscovered systems and found nothing within {lightYears} light years.", result.Content);
        Assert.Null(_lastFound.System);
    }

    [Fact]
    public async Task OneGapIsSaidAsProbablyUndiscoveredAndIsWhatACourseIsSetTo()
    {
        _systems.Nearby.Add(In(Near, 1));

        var result = await AskAsync(Here);

        Assert.Equal(
            $"One system near you has no record on Spansh, so it is probably undiscovered: {Name(Near, 0)}, within 35 light years. "
            + $"Somebody who did not upload may have been there. Say \"set a course\" to plot to {Name(Near, 0)}.",
            result.Content);
        Assert.Equal(Name(Near, 0), _lastFound.System);
    }

    [Fact]
    public async Task SeveralGapsAreSaidWithTheirDistancesAndTheFirstIsRemembered()
    {
        _systems.Nearby.AddRange([In(Near, 1), In(Farther, 1)]);

        var result = await AskAsync(Here);

        Assert.StartsWith(
            $"2 systems near you have no record on Spansh, so they are probably undiscovered: {Name(Near, 0)}, within 35 light years; "
            + $"{Name(Farther, 0)}, within 49 light years. ",
            result.Content,
            StringComparison.Ordinal);
        Assert.Equal(Name(Near, 0), _lastFound.System);
    }

    [Fact]
    public async Task TheFallbackSaysNoBodyCountAndNotUndiscovered()
    {
        var (first, second) = (Uncounted(0, 4.256), Uncounted(1, 8));
        _systems.Nearby.AddRange([first, second]);

        var result = await AskAsync(Here);

        Assert.Equal(
            "I found no unvisited system missing from the record near you. 2 systems are on record with no body count: "
            + $"{first.Name}, 4.26 light years; {second.Name}, 8.00 light years. Say \"set a course\" to plot to {first.Name}.",
            result.Content);
        Assert.DoesNotContain("undiscovered", result.Content, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(first.Name, _lastFound.System);
    }

    [Fact]
    public async Task TheSystemTheCommanderIsInIsNotNamed()
    {
        _systems.Nearby.Add(In(Near, 2));

        await AskAsync(Here, current: Near.Address(0));

        Assert.Equal(Name(Near, 1), _lastFound.System);
    }

    [Fact]
    public async Task WithNoPositionNothingIsAskedOrNamed()
    {
        var result = await AskAsync(null);

        Assert.True(result.IsError);
        Assert.Equal("I don't know where the Commander is right now, so I can't look for systems nearby.", result.Content);
        Assert.Empty(_systems.Searches);
        Assert.Null(_lastFound.System);
    }

    [Fact]
    public async Task AFailedLookupIsSaid()
    {
        _systems.Fails = "The galaxy search reported a server error.";

        var result = await AskAsync(Here);

        Assert.True(result.IsError);
        Assert.Equal("The galaxy search reported a server error.", result.Content);
        Assert.Null(_lastFound.System);
    }

    [Theory]
    [InlineData("find an undiscovered system")]
    [InlineData("find an undiscovered system near here")]
    [InlineData("find me an undiscovered system")]
    public void EachPhraseReachesTheToolWithoutAModel(string said)
    {
        var router = new KeywordRouter(TestSurface.For(new MemoryInstall()).Registry);

        Assert.Equal("find_undiscovered_system", router.MatchToolCommand(said)?.ToolName);
    }
}
