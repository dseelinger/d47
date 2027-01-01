using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Conversation;
using D47.Core.Knowledge;
using D47.Core.Tests.Journal;
using Xunit;

namespace D47.Core.Tests.Knowledge;

/// <summary><c>plan_colony_chain</c>: what it says, and which of the Commander's own colonies it starts from.</summary>
public class AColonyChainIsSaidWithItsLimitsTests
{
    private static readonly DateTimeOffset Claimed = new(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly SphereGalaxy _galaxy = new();

    private string[] _journal = [];

    private DateTimeOffset _now = Claimed;

    private async Task<string> AskAsync(string? from = null)
    {
        var store = JournalScript.Store(
        [
            """{"timestamp":"2026-10-01T09:00:00Z","event":"Commander","FID":"F1","Name":"Fixture"}""", .. _journal,
        ]);

        var arguments = new Dictionary<string, string>(StringComparer.Ordinal) { ["to"] = "Target" };

        if (from is not null)
        {
            arguments["from"] = from;
        }

        var result = await CapabilityRegistry
            .Build([ColonisationCapability.Create(() => store.Active, _galaxy, now: () => _now)])
            .InvokeAsync(
                ColonisationCapability.PlanChainTool,
                new ToolArguments(arguments),
                TestContext.Current.CancellationToken);

        Assert.False(result.IsError, result.Content);

        return result.Content.ReplaceLineEndings("\n");
    }

    /// <summary>Home, then Mine, then Target, each 14 light years from the last.</summary>
    private void AddLine()
    {
        _galaxy.Add("Home", 0, population: 1_000);
        _galaxy.Add("Mine", 14, bodies: 7);
        _galaxy.Add("Target", 28, unsurveyed: true);
    }

    private const string Claim =
        """{"timestamp":"2026-10-01T12:00:00Z","event":"ColonisationSystemClaim","StarSystem":"Mine","SystemAddress":2}""";

    private const string Beacon =
        """{"timestamp":"2026-10-01T13:00:00Z","event":"ColonisationBeaconDeployed"}""";

    private const string Arrival =
        """{"timestamp":"2026-10-01T12:30:00Z","event":"Location","StarSystem":"Mine","SystemAddress":2,"Docked":false}""";

    private static string Depot(bool complete, bool failed = false) =>
        $$"""
        {"timestamp":"2026-10-02T12:00:00Z","event":"ColonisationConstructionDepot","MarketID":77,"ConstructionProgress":0.5,
         "ConstructionComplete":{{(complete ? "true" : "false")}},"ConstructionFailed":{{(failed ? "true" : "false")}},"ResourcesRequired":[]}
        """;

    [Fact]
    public async Task TheAnswerNamesTheStartEachClaimInOrderAndEveryLimit()
    {
        AddLine();

        Assert.Equal(
            """
            2 claims reach Target from Home, 28 light years away in a straight line.

            Start at Home.
            Claim Mine — 14.00 ly, 7 bodies.
            Claim Target — 14.00 ly, nobody has surveyed it.

            Each primary port has to be finished before the next claim.
            This is the fewest claims I found within 48 light years of the straight line, among systems the index knows.
            The index lags, another Commander may already have claimed one of these, and I cannot see claims. Check each system at the System Colonisation Contact, and ask again if one is taken.
            Before claiming, check the build slots and where the primary port goes in the system map; no index carries either.
            """.ReplaceLineEndings("\n"),
            await AskAsync());
    }

    [Fact]
    public async Task ASystemWithPlanetsAndNoBodyCountGivesItsPlanets()
    {
        _galaxy.Add("Home", 0, population: 1_000);
        _galaxy.Add("Target", 14, bodies: 0, worlds: 3);

        Assert.Contains("Claim Target — 14.00 ly, 3 known planets.", await AskAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFinishedPortOfTheCommandersIsAStartAtAnyAge()
    {
        AddLine();
        _journal = [Claim, Arrival, Beacon, Depot(complete: true)];
        _now = Claimed.AddYears(1);

        var said = await AskAsync();

        Assert.Contains("1 claim reaches Target from Mine", said, StringComparison.Ordinal);
        Assert.Contains("Start at Mine.\n", said, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(23, false, true)]
    [InlineData(25, false, false)]
    [InlineData(25, true, true)]
    [InlineData(27 * 24, true, true)]
    [InlineData(29 * 24, true, false)]
    public async Task AClaimInsideItsDeadlinesIsAStartWhosePortComesFirst(int hours, bool beacon, bool starts)
    {
        AddLine();
        _journal = beacon ? [Claim, Arrival, Beacon] : [Claim];
        _now = Claimed.AddHours(hours);

        var said = await AskAsync();

        if (starts)
        {
            Assert.Contains(
                "Start at Mine. You have claimed it, and its primary port has to be finished first.",
                said,
                StringComparison.Ordinal);
        }
        else
        {
            Assert.Contains("Start at Home.", said, StringComparison.Ordinal);
            Assert.Contains("Claim Mine", said, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData(false, "Start at Mine.")]
    [InlineData(true, "Start at Home.")]
    public async Task AFailedPortIsNotAStart(bool failed, string start)
    {
        AddLine();
        _journal = [Claim, Arrival, Beacon, Depot(complete: false, failed)];
        _now = Claimed.AddDays(2);

        Assert.Contains(start, await AskAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANamedStartThatIsNotOneIsSaid()
    {
        AddLine();

        Assert.StartsWith("A chain can't start from Mine.", await AskAsync("Mine"), StringComparison.Ordinal);
        Assert.Equal(
            "The index has no system called Nowhere, so I can't start a chain there.", await AskAsync("Nowhere"));
    }

    [Theory]
    [InlineData("populated", "Target is populated, so it can't be claimed.")]
    [InlineData("permit", "Target needs a permit, so I can't plan a chain to it.")]
    [InlineData("missing", "The index has no system called Target, so I can't plan a chain to it.")]
    public async Task ADestinationThatCannotBeClaimedIsSaid(string why, string expected)
    {
        if (why != "missing")
        {
            _galaxy.Add("Target", 0, population: why == "populated" ? 5 : 0, permit: why == "permit");
        }

        Assert.Equal(expected, await AskAsync());
    }

    [Fact]
    public async Task TooFarGivesTheLeastNumberOfClaims()
    {
        _galaxy.Add("Home", 0, population: 1_000);
        _galaxy.Add("Target", 316);

        Assert.Equal(
            "Home is 316 light years from Target, so a chain would take at least 22 claims. I plan chains of up to "
            + "300 light years.",
            await AskAsync("Home"));
        Assert.Equal(
            "No populated system is within 300 light years of Target, so a chain would take at least 21 claims. I plan "
            + "chains of up to 300 light years.",
            await AskAsync());
    }

    [Fact]
    public async Task NoChainSaysHowFarEitherSideWasSearched()
    {
        _galaxy.Add("Home", 0, population: 1_000);
        _galaxy.Add("Target", 28);

        Assert.Equal(
            "I found no chain of claims to Target. I searched 48 light years either side of the straight line to Home, "
            + "28 light years away, among systems the index knows.",
            await AskAsync());
    }

    [Fact]
    public async Task StoppingAtTheLimitIsSaid()
    {
        AddLine();
        _galaxy.Crowd = 9_000;

        Assert.Contains("I stopped at 30 requests", await AskAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnUnreachableIndexIsSaid()
    {
        AddLine();
        _galaxy.FailsAt = 20;

        var result = await CapabilityRegistry
            .Build([ColonisationCapability.Create(() => null, _galaxy)])
            .InvokeAsync(
                ColonisationCapability.PlanChainTool,
                new ToolArguments(new Dictionary<string, string>(StringComparer.Ordinal) { ["to"] = "Target" }),
                TestContext.Current.CancellationToken);

        Assert.True(result.IsError);
        Assert.Contains("rate limiting", result.Content, StringComparison.Ordinal);
    }

    /// <summary>The destination is free text, so the example is left to the model rather than another tool's phrase.</summary>
    [Fact]
    public void TheExampleIsNotTakenByAnotherToolsPhrase()
    {
        var router = new KeywordRouter(TestSurface.For(new MemoryInstall()).Registry);

        Assert.Null(router.MatchToolCommand("plan a chain of colonies to Betelgeuse"));
        Assert.Null(router.Match("plan a chain of colonies to Betelgeuse"));
    }
}
