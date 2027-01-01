using D47.Core.Journal;
using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

/// <summary><see cref="ColonyChainPlanner"/>: which systems a chain goes through, and what it asks the index for.</summary>
public class AColonyChainTakesTheFewestClaimsTests
{
    private readonly SphereGalaxy _galaxy = new();

    private Task<ColonyChain> PlanAsync(string? from = null, params OwnColony[] own) =>
        new ColonyChainPlanner(_galaxy).PlanAsync("Target", from, own, TestContext.Current.CancellationToken);

    private static IEnumerable<string> Names(ColonyChain chain) => chain.Claims.Select(claim => claim.System.Name);

    [Fact]
    public async Task TheFewestClaimsWinOverBetterSystems()
    {
        _galaxy.Add("Home", 0, population: 1_000);
        _galaxy.Add("Plain", 14, unsurveyed: true);
        _galaxy.Add("Rich One", 9, 5, worlds: 5);
        _galaxy.Add("Rich Two", 18, 8, worlds: 5);
        _galaxy.Add("Target", 28);

        var chain = await PlanAsync();

        Assert.Equal(ColonyChainOutcome.Found, chain.Outcome);
        Assert.Equal("Home", chain.Start);
        Assert.True(chain.StartReady);
        Assert.Equal(["Plain", "Target"], Names(chain));
        Assert.Equal([14, 14], chain.Claims.Select(claim => claim.Length));
        Assert.Equal(28, chain.Distance);
    }

    [Fact]
    public async Task ASurveyedLinkBeatsAnUnsurveyedOneWithAHigherScore()
    {
        _galaxy.Add("Home", 0, population: 1_000);
        _galaxy.Add("Unsurveyed", 14, unsurveyed: true, bodies: 90);
        _galaxy.Add("Surveyed", 14, 3, bodies: 2);
        _galaxy.Add("Target", 28);

        Assert.Equal(["Surveyed", "Target"], Names(await PlanAsync()));
    }

    [Fact]
    public async Task AHigherTotalScoreBreaksTheTieThatIsLeft()
    {
        _galaxy.Add("Home", 0, population: 1_000);
        _galaxy.Add("Poor", 14);
        _galaxy.Add("Rich", 14, 3, worlds: 2);
        _galaxy.Add("Target", 28);

        Assert.Equal(["Rich", "Target"], Names(await PlanAsync()));
    }

    [Theory]
    [InlineData(15, true)]
    [InlineData(15.01, false)]
    public async Task NoLinkIsLongerThanAClaimReaches(double link, bool found)
    {
        _galaxy.Add("Home", 0, population: 1_000);
        _galaxy.Add("Middle", link);
        _galaxy.Add("Target", link + 10);

        var chain = await PlanAsync();

        Assert.Equal(found ? ColonyChainOutcome.Found : ColonyChainOutcome.NoChain, chain.Outcome);
        Assert.All(chain.Claims, claim => Assert.True(claim.Length <= ColonisationQuery.ClaimRange));
    }

    [Theory]
    [InlineData("colonised")]
    [InlineData("being colonised")]
    [InlineData("permit")]
    public async Task ASystemThatCannotBeClaimedIsNeverALink(string why)
    {
        _galaxy.Add("Home", 0, population: 1_000);
        _galaxy.Add(
            "Middle", 14, colonised: why == "colonised", beingColonised: why == "being colonised", permit: why == "permit");
        _galaxy.Add("Target", 28);

        var chain = await PlanAsync();

        Assert.Equal(ColonyChainOutcome.NoChain, chain.Outcome);
        Assert.Equal("Home", chain.Start);
    }

    [Fact]
    public async Task APopulatedSystemIsAStartAndNeverALink()
    {
        _galaxy.Add("Home", 0, population: 1_000);
        _galaxy.Add("Town", 14, population: 1);
        _galaxy.Add("Target", 28);

        var nearest = await PlanAsync();

        Assert.Equal("Town", nearest.Start);
        Assert.Equal(["Target"], Names(nearest));
        Assert.Equal(ColonyChainOutcome.NoChain, (await PlanAsync("Home")).Outcome);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TheCommandersOwnColonyIsAStartWhetherOrNotItsPortIsFinished(bool finished)
    {
        _galaxy.Add("Home", 0, population: 1_000);
        _galaxy.Add("Mine", 14, beingColonised: !finished);
        _galaxy.Add("Target", 28);

        var chain = await PlanAsync(null, new OwnColony("mine", null, finished));

        Assert.Equal("Mine", chain.Start);
        Assert.Equal(finished, chain.StartReady);
        Assert.Equal(["Target"], Names(chain));
    }

    [Fact]
    public async Task AStartThatIsReadyBeatsOneWhosePortIsUnfinished()
    {
        _galaxy.Add("Mine", 14, 1);
        _galaxy.Add("Home", 14, 2, population: 1_000);
        _galaxy.Add("Target", 28);

        Assert.Equal("Home", (await PlanAsync(null, new OwnColony("Mine", null, PortFinished: false))).Start);
    }

    [Fact]
    public async Task ANamedStartIsTheOnlyStart()
    {
        _galaxy.Add("Home", 0, population: 1_000);
        _galaxy.Add("Middle", 14);
        _galaxy.Add("Nearby", 28, 10, population: 1_000);
        _galaxy.Add("Target", 28);

        var chain = await PlanAsync("home");

        Assert.Equal("Home", chain.Start);
        Assert.Equal(["Middle", "Target"], Names(chain));
        Assert.DoesNotContain(_galaxy.Asked, sphere => sphere.PopulatedOnly);
    }

    [Fact]
    public async Task TheSearchWidensToReachAChainFurtherFromTheLine()
    {
        AddDetour();

        var chain = await PlanAsync();

        Assert.Equal(ColonyChainOutcome.Found, chain.Outcome);
        Assert.Equal(["D1", "D2", "D3", "D4", "D5", "Target"], Names(chain));
        Assert.Equal([20, 40, 60], _galaxy.Corridor.Select(sphere => sphere.Radius).Distinct());
        Assert.Equal(48, chain.Reach, 6);
        Assert.False(chain.CutShort);
    }

    /// <summary>A chain from Home to Target whose middle is over 20 light years from the line between them.</summary>
    private void AddDetour()
    {
        _galaxy.Add("Home", 0, population: 1_000);
        _galaxy.Add("D1", 8, 12);
        _galaxy.Add("D2", 16, 24);
        _galaxy.Add("D3", 30, 25);
        _galaxy.Add("D4", 44, 24);
        _galaxy.Add("D5", 52, 12);
        _galaxy.Add("Target", 60);
    }

    [Fact]
    public async Task AFailureWhileWideningKeepsWhatTheNarrowerSearchFound()
    {
        _galaxy.Add("Home", 0, population: 1_000);
        _galaxy.Add("Middle", 14);
        _galaxy.Add("Target", 28);
        _galaxy.FailsAt = 40;

        var chain = await PlanAsync();

        Assert.Equal(["Middle", "Target"], Names(chain));
        Assert.Equal(16, chain.Reach, 6);
    }

    [Fact]
    public async Task AFailureInTheFirstWidthIsAFailure()
    {
        AddDetour();
        _galaxy.FailsAt = 20;

        await Assert.ThrowsAsync<GalaxyUnavailableException>(() => PlanAsync());
    }

    [Theory]
    [InlineData(28)]
    [InlineData(100)]
    [InlineData(300)]
    public async Task TheSpheresOverlapAlongTheWholeLineAndStayUnderTheLimit(double length)
    {
        _galaxy.Add("Home", 0, population: 1_000);
        _galaxy.Add("Target", length);

        await PlanAsync();

        Assert.InRange(_galaxy.Corridor.Count, 1, ColonyChainPlanner.MaxRequests);
        Assert.InRange(_galaxy.MostAtOnce, 1, ColonyChainPlanner.RequestsAtOnce);

        foreach (var width in _galaxy.Corridor.GroupBy(sphere => sphere.Radius))
        {
            var along = width.Select(sphere => sphere.Centre.X).Order().ToList();

            Assert.Equal(0, along[0], 6);
            Assert.Equal(length, along[^1], 6);
            Assert.All(along.Zip(along.Skip(1)), pair => Assert.InRange(pair.Second - pair.First, 0, (width.Key * 1.2) + 1e-6));
        }
    }

    /// <summary>
    /// Over 180 light years radius 20 takes 9 spheres of one page, and radius 40 takes 5. With 2,200 systems read,
    /// radius 40 is estimated at 5 + 2,202 x 4 / 500 = 22.6 requests, which passes 30 with the 9 already made; radius
    /// 60 is estimated at 4 + 39.6.
    /// </summary>
    [Fact]
    public async Task AWidthEstimatedToPassTheLimitIsSkipped()
    {
        _galaxy.Add("Home", 0, population: 1_000);
        _galaxy.Add("Target", 180);

        for (var i = 0; i < 2_200; i++)
        {
            _galaxy.Add($"Filler {i}", (i % 220) * 0.82, 3 + (i / 220 * 0.5));
        }

        var chain = await PlanAsync();

        Assert.Equal(ColonyChainOutcome.Found, chain.Outcome);
        Assert.Equal(9, _galaxy.Corridor.Count);
        Assert.All(_galaxy.Corridor, sphere => Assert.Equal(20, sphere.Radius));
        Assert.Equal(16, chain.Reach, 6);
        Assert.False(chain.CutShort);
    }

    [Fact]
    public async Task LaterPagesAreReadSoThatASystemPastTheFirstFiveHundredIsALink()
    {
        _galaxy.Add("Home", 0, population: 1_000);
        _galaxy.Add("Middle", 14);
        _galaxy.Add("Target", 28);

        for (var i = 0; i < 600; i++)
        {
            _galaxy.Add($"Near Home {i}", -0.01 * (i % 100), 0.1 + (i / 100 * 0.01), permit: true);
            _galaxy.Add($"Near Target {i}", 28 + (0.01 * (i % 100)), 0.1 + (i / 100 * 0.01), permit: true);
        }

        var chain = await PlanAsync();

        Assert.Equal(["Middle", "Target"], Names(chain));
        Assert.Contains(_galaxy.Corridor, sphere => sphere.Page > 1);
        Assert.False(chain.CutShort);
    }

    [Fact]
    public async Task ACrowdedLineStopsAtTheLimitAndSaysSo()
    {
        _galaxy.Add("Home", 0, population: 1_000);
        _galaxy.Add("Target", 100);
        _galaxy.Crowd = 9_000;

        var chain = await PlanAsync();

        Assert.Equal(ColonyChainPlanner.MaxRequests, _galaxy.Corridor.Count);
        Assert.Equal([20.0], _galaxy.Corridor.Select(sphere => sphere.Radius).Distinct());
        Assert.True(chain.CutShort);
    }

    [Theory]
    [InlineData("populated", ColonyChainOutcome.DestinationPopulated)]
    [InlineData("permit", ColonyChainOutcome.DestinationNeedsPermit)]
    [InlineData("being colonised", ColonyChainOutcome.DestinationTaken)]
    [InlineData("own", ColonyChainOutcome.DestinationIsOwn)]
    [InlineData("missing", ColonyChainOutcome.DestinationUnknown)]
    public async Task ADestinationThatCannotBeClaimedIsRefusedBeforeAnythingElseIsAsked(
        string why, ColonyChainOutcome expected)
    {
        _galaxy.Add("Home", 0, population: 1_000);

        if (why != "missing")
        {
            _galaxy.Add(
                "Target",
                28,
                population: why == "populated" ? 5 : 0,
                beingColonised: why == "being colonised",
                permit: why == "permit");
        }

        OwnColony[] own = why == "own" ? [new OwnColony("Target", null, PortFinished: false)] : [];

        Assert.Equal(expected, (await PlanAsync(null, own)).Outcome);
        Assert.Empty(_galaxy.Corridor);
        Assert.DoesNotContain(_galaxy.Asked, sphere => sphere.PopulatedOnly);
    }

    [Theory]
    [InlineData("Nowhere", ColonyChainOutcome.StartUnknown)]
    [InlineData("Empty", ColonyChainOutcome.StartCannotClaim)]
    public async Task ANamedStartThatCannotBeClaimedFromIsRefused(string from, ColonyChainOutcome expected)
    {
        _galaxy.Add("Home", 0, population: 1_000);
        _galaxy.Add("Empty", 14);
        _galaxy.Add("Target", 28);

        var chain = await PlanAsync(from);

        Assert.Equal(expected, chain.Outcome);
        Assert.Equal(from, chain.Start);
        Assert.Empty(_galaxy.Corridor);
    }

    [Fact]
    public async Task AStartPastTheLimitGivesTheDistanceAndTheLeastClaims()
    {
        _galaxy.Add("Home", 0, population: 1_000);
        _galaxy.Add("Target", 316);

        var named = await PlanAsync("Home");
        var any = await PlanAsync();

        Assert.Equal((ColonyChainOutcome.TooFar, 316.0, 22), (named.Outcome, named.Distance, named.LeastClaims));
        Assert.Equal((ColonyChainOutcome.TooFar, null, 21), (any.Outcome, any.Distance, any.LeastClaims));
        Assert.Empty(_galaxy.Corridor);
    }
}

/// <summary>An index over the systems added, answering spheres in pages, nearest the centre first.</summary>
internal sealed class SphereGalaxy : StubGalaxyService, IGalaxyService
{
    private readonly Lock _gate = new();

    private readonly List<ColonisationSystem> _systems = [];

    private readonly List<SystemSphere> _asked = [];

    private int _running;

    public IReadOnlyList<SystemSphere> Asked => _asked;

    /// <summary>The spheres read along the line, leaving out those that find its two ends.</summary>
    public IReadOnlyList<SystemSphere> Corridor =>
        [.. _asked.Where(sphere => sphere is { PopulatedOnly: false, Radius: > 1 })];

    public int MostAtOnce { get; private set; }

    /// <summary>The radius whose spheres are refused.</summary>
    public double? FailsAt { get; set; }

    /// <summary>A count to report for every corridor sphere in place of the real one.</summary>
    public int? Crowd { get; set; }

    public void Add(
        string name,
        double x,
        double y = 0,
        long population = 0,
        int bodies = 4,
        int worlds = 0,
        bool unsurveyed = false,
        bool colonised = false,
        bool beingColonised = false,
        bool permit = false) =>
        _systems.Add(new ColonisationSystem
        {
            Name = name,
            SystemAddress = _systems.Count + 1,
            Position = new StarPosition(x, y, 0),
            Population = population,
            BodyCount = bodies,
            Planets = unsurveyed ? [] : worlds > 0 ? [("Water world", worlds)] : [("Icy body", 1)],
            Colonised = colonised,
            BeingColonised = beingColonised,
            NeedsPermit = permit,
        });

    public Task<StarPosition?> PositionAsync(string system, CancellationToken cancellationToken) =>
        Task.FromResult(_systems
            .Find(known => string.Equals(known.Name, system, StringComparison.OrdinalIgnoreCase))?.Position);

    public override async Task<ColonisationScan> ScanSphereAsync(SystemSphere sphere, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _asked.Add(sphere);
            MostAtOnce = Math.Max(MostAtOnce, ++_running);
        }

        await Task.Yield();

        lock (_gate)
        {
            _running--;
        }

        if (sphere.Radius == FailsAt)
        {
            throw new GalaxyUnavailableException("The galaxy search is rate limiting me.");
        }

        var inside = _systems
            .Where(system => sphere.Centre.DistanceTo(system.Position!.Value) <= sphere.Radius)
            .Where(system => !sphere.PopulatedOnly || system.Population > 0)
            .OrderBy(system => sphere.Centre.DistanceTo(system.Position!.Value))
            .ToList();

        return new ColonisationScan(
            null,
            sphere is { PopulatedOnly: false, Radius: > 1 } && Crowd is { } crowd ? crowd : inside.Count,
            [.. inside.Skip((sphere.Page - 1) * SystemSphere.PageSize).Take(SystemSphere.PageSize)]);
    }
}
