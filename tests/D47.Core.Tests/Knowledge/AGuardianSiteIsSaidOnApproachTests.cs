using System.Globalization;
using D47.Core.Callouts;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Tests.Callouts;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Knowledge;

/// <summary>The type and logs of a Guardian site are said on approach and by <c>guardian_site</c> (#2827).</summary>
public class AGuardianSiteIsSaidOnApproachTests
{
    private const string RuinsMission = "Mission_TheDead";

    private const string LogsMission = "Mission_TheDead_002";

    private static readonly (long Address, string Body, double Latitude, double Longitude) Beta =
        (8219259477, "HIP 39768 A 14 f", 37.4571, 47.0723);

    private static readonly (long Address, string Body, double Latitude, double Longitude) Turtle =
        (22810707116, "HD 63154 B 3 a", 40.7966, -106.5073);

    private static readonly (long Address, string Body, double Latitude, double Longitude) Lacrosse =
        (182443805027, "Synuefe EN-H d11-5 4 e", 58.9512, 88.5083);

    /// <summary>The second Turtle on the same body, which the logs table has no row for.</summary>
    private static readonly (long Address, string Body, double Latitude, double Longitude) OtherTurtle =
        (22810707116, "HD 63154 B 3 a", -45.78676, -102.66016);

    private static readonly DateTimeOffset Start = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    private sealed class World
    {
        private readonly CalloutEngine _engine = new(NullLogger<CalloutEngine>.Instance);
        private readonly GameStateStore _game = new();
        private int _ticks;

        public World()
        {
            var files = new MemoryInstall().Files;
            Store = new GuardianLogStore("guardian-logs.json", files, NullLogger<GuardianLogStore>.Instance);
            _engine.Add(new GuardianSiteCallout(Store));

            Apply("""{"timestamp":"2026-12-11T09:00:00Z","event":"Commander","FID":"F1","Name":"Fixture"}""");
            Apply("""{"timestamp":"2026-12-11T09:00:01Z","event":"LoadGame","FID":"F1","Commander":"Fixture","Credits":1}""");

            Registry = CapabilityRegistry.Build(
            [
                GuardianLogsCapability.Create(
                    Store,
                    () => "F1",
                    () => RamTah.Live(_game.Active?.Missions ?? MissionBoard.Empty),
                    () => _game.Active?.GuardianSite,
                    () => _game.Active?.Location.StarPos),
            ]);
        }

        public GuardianLogStore Store { get; }

        public CapabilityRegistry Registry { get; }

        public void Take(string mission) =>
            Apply($$"""{"timestamp":"2026-12-11T09:00:02Z","event":"MissionAccepted","Name":"{{mission}}","MissionID":{{mission.Length}}}""");

        public void Decode(string category, params int[] numbers)
        {
            foreach (var number in numbers)
            {
                var kind = GuardianLogs.All.First(log => log.Category == category && log.Number == number).Kind;
                Assert.True(Store.Mark("F1", new GuardianLogName(kind, category, number), decoded: true));
            }
        }

        public List<string> Tick(bool priming, params string[] lines)
        {
            var events = lines.Select(Apply).ToList();

            _engine.Tick(new CalloutContext(Start.AddSeconds(_ticks++), priming, _game.Active, GameStatus.Unknown, NavRoute.None, events));

            return [.. _engine.Drain().Select(announcement => announcement.Text)];
        }

        public async Task<string> Ask() =>
            (await Registry.InvokeAsync(
                GuardianLogsCapability.SiteTool, ToolArguments.Empty, TestContext.Current.CancellationToken)).Spoken;

        private JournalEvent Apply(string line)
        {
            Assert.True(JournalEvent.TryParse(line, NullLogger.Instance, out var parsed));
            _game.Apply(parsed!);
            return parsed!;
        }
    }

    private static string Approach(
        (long Address, string Body, double Latitude, double Longitude) at,
        string name = "$Ancient:#index=1;",
        double drift = 0) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $$"""{"timestamp":"2026-12-11T10:00:00Z","event":"ApproachSettlement","Name":"{{name}}","SystemAddress":{{at.Address}},"BodyName":"{{at.Body}}","Latitude":{{at.Latitude + drift}},"Longitude":{{at.Longitude}}}""");

    private static string Structure(
        (long Address, string Body, double Latitude, double Longitude) at,
        string name = "$Ancient_Small_005:#index=1;",
        double drift = 0) =>
        Approach(at, name, drift);

    [Fact]
    public void RuinsWithoutTheRuinsMissionSayHowManyLogs()
    {
        var world = new World();
        world.Take(LogsMission);

        Assert.Equal(["Guardian ruins, Beta type. Eight logs at this site."], world.Tick(false, Approach(Beta)));
    }

    [Fact]
    public void RuinsWithTheMissionSayWhatIsLeftAndThreeItemsAndTheRestAsACount()
    {
        var world = new World();
        world.Take(RuinsMission);

        Assert.Equal(
            ["Guardian ruins, Beta type. Eight logs here you have not decoded: three Culture, two History, three Technology. "
                + "Bring a Guardian Totem, a Guardian Orb and a Guardian Casket, and 1 more."],
            world.Tick(false, Approach(Beta)));
    }

    [Fact]
    public void ADecodedLogIsNotCounted()
    {
        var world = new World();
        world.Take(RuinsMission);
        world.Decode("Culture", 7, 8, 12);
        world.Decode("Technology", 7, 9, 10);

        Assert.Equal(
            ["Guardian ruins, Beta type. Two logs here you have not decoded: two History. Bring a Guardian Casket and a Guardian Totem."],
            world.Tick(false, Approach(Beta)));
    }

    [Fact]
    public void NothingLeftIsSaid()
    {
        var world = new World();
        world.Take(RuinsMission);
        world.Decode("Culture", 7, 8, 12);
        world.Decode("History", 8, 15);
        world.Decode("Technology", 7, 9, 10);

        Assert.Equal(["Guardian ruins, Beta type. Nothing left to decode at this site."], world.Tick(false, Approach(Beta)));
    }

    [Fact]
    public void AStructureSaysWhatItGives()
    {
        var world = new World();
        world.Take(RuinsMission);

        Assert.Equal(
            ["Guardian structure, Turtle. Module blueprints, needs a Guardian Relic."],
            world.Tick(false, Structure(Turtle)));
    }

    [Fact]
    public void AStructureWithNoBlueprintsSaysSo()
    {
        var world = new World();

        Assert.Equal(
            ["Guardian structure, Lacrosse. No blueprints."],
            world.Tick(false, Structure(Lacrosse, "$Ancient_Tiny_001:#index=1;")));
    }

    [Theory]
    [InlineData("$Ancient_Small_002:#index=1;", "Guardian structure, Bear. Weapon blueprints, needs a Guardian Relic.")]
    [InlineData("$Ancient_Small_004:#index=1;", "Guardian structure, Turtle. Module blueprints, needs a Guardian Relic.")]
    public void TheApproachNameGivesTheLayoutAndTheRowOnlyWhereTheNameDoesNot(string name, string expected)
    {
        var world = new World();

        Assert.Equal([expected], world.Tick(false, Structure(Turtle, name)));
    }

    [Fact]
    public void AStructureWithTheLogsMissionAlsoSaysTheLogs()
    {
        var world = new World();
        world.Take(RuinsMission);
        world.Take(LogsMission);

        var said = Assert.Single(world.Tick(false, Structure(Turtle)));

        Assert.StartsWith(
            "Guardian structure, Turtle. Module blueprints, needs a Guardian Relic. Five logs here you have not decoded: "
            + "one Body Protectorate, one Civil War, three Technology. Bring ",
            said,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, "Guardian structure, Turtle. Module blueprints, needs a Guardian Relic.")]
    [InlineData(
        LogsMission,
        "Guardian structure, Turtle. Module blueprints, needs a Guardian Relic. I have no record of its logs.")]
    public async Task TheOtherStructureOnABodyHasNoRecordOfItsLogs(string? mission, string expected)
    {
        var world = new World();

        if (mission is not null)
        {
            world.Take(mission);
        }

        Assert.Equal([expected], world.Tick(false, Structure(OtherTurtle)));
        Assert.Equal(expected, await world.Ask());
    }

    [Fact]
    public void EachOfTwoStructuresOnABodyIsSaidOnce()
    {
        var world = new World();

        Assert.Single(world.Tick(false, Structure(Turtle)));
        Assert.Single(world.Tick(false, Structure(OtherTurtle)));
        Assert.Empty(world.Tick(false, Structure(Turtle, drift: 0.000004)));
        Assert.Empty(world.Tick(false, Structure(OtherTurtle, drift: 0.000004)));
    }

    [Theory]
    [InlineData("$Ancient_Tiny_001:#index=1;", "Lacrosse")]
    [InlineData("$Ancient_Tiny_002:#index=1;", "Crossroads")]
    [InlineData("$Ancient_Tiny_003:#index=1;", "Fistbump")]
    [InlineData("$Ancient_Small_001:#index=1;", "Hammerbot")]
    [InlineData("$Ancient_Small_002:#index=1;", "Bear")]
    [InlineData("$Ancient_Small_003:#index=1;", "Bowl")]
    [InlineData("$Ancient_Small_005:#index=1;", "Turtle")]
    [InlineData("$Ancient_Medium_001:#index=1;", "Robolobster")]
    [InlineData("$Ancient_Medium_002:#index=1;", "Squid")]
    [InlineData("$Ancient_Medium_003:#index=1;", "Stickyhand")]
    [InlineData("$ANCIENT_small_002:#index=1;", "Bear")]
    public void AStructureNameGivesItsLayout(string name, string layout) =>
        Assert.Equal(layout, GuardianSites.LayoutOf(name));

    [Fact]
    public void RuinsAwayFromEverySiteOnTheBodyHaveNoRecord()
    {
        var world = new World();

        Assert.Equal(["Guardian ruins. I have no record of this site."], world.Tick(false, Approach(Beta, drift: 0.05)));
    }

    [Theory]
    [InlineData("$Ancient:#index=1;", "Guardian ruins. I have no record of this site.")]
    [InlineData("$Ancient_Small_004:#index=1;", "Guardian structure. I have no record of this site.")]
    public void ASiteOutsideTheTableIsSaidSo(string name, string expected)
    {
        var world = new World();

        Assert.Equal([expected], world.Tick(false, Approach((1, "Nowhere 1 a", 0, 0), name)));
    }

    [Fact]
    public void ASiteIsSaidOnceInASessionWhateverThePositionDrift()
    {
        var world = new World();

        Assert.Single(world.Tick(false, Approach(Beta)));
        Assert.Empty(world.Tick(false, Approach(Beta, drift: 0.000004)));
        Assert.Single(world.Tick(false, Approach((Beta.Address, Beta.Body, 49.4691, -85.727), "$Ancient:#index=2;")));
    }

    [Fact]
    public void TheNextGameSessionSaysTheSiteAgain()
    {
        var world = new World();

        Assert.Single(world.Tick(false, Approach(Beta)));
        Assert.Single(world.Tick(
            false,
            """{"timestamp":"2026-12-12T09:00:01Z","event":"LoadGame","FID":"F1","Commander":"Fixture","Credits":1}""",
            Approach(Beta)));
    }

    [Fact]
    public async Task NothingIsSaidWhilePrimingButTheToolAnswersForTheSite()
    {
        var world = new World();

        Assert.Empty(world.Tick(true, Approach(Beta)));
        Assert.Empty(world.Tick(false, Approach(Beta)));
        Assert.Equal("Guardian ruins, Beta type. Eight logs at this site.", await world.Ask());
    }

    [Fact]
    public void AnotherSettlementSaysNothing()
    {
        var world = new World();

        Assert.Empty(world.Tick(
            false,
            """{"timestamp":"2026-12-11T10:00:00Z","event":"ApproachSettlement","Name":"Fixture Hub","SystemAddress":1,"BodyName":"A 1","Latitude":1,"Longitude":1}"""));
    }

    [Fact]
    public async Task TheRemainingLogsAreOrderedFromTheJournalsStarPosition()
    {
        var world = new World();
        world.Tick(false, """{"timestamp":"2026-12-11T10:00:00Z","event":"Location","StarSystem":"HIP 39768","SystemAddress":8219259477,"StarPos":[866.59375,-119.125,-109.03125]}""");

        var said = (await world.Registry.InvokeAsync(
            GuardianLogsCapability.NearbyTool, ToolArguments.Empty, TestContext.Current.CancellationToken)).Spoken;

        Assert.StartsWith("Nearest Guardian sites with logs you have not decoded. HIP 39768, body A 14 f, 0 light years: ", said, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithNoSiteApproachedTheToolSaysSo() =>
        Assert.Equal("You have not approached a Guardian site yet.", await new World().Ask());

    [Fact]
    public async Task TheToolAnswersFromTheRecordAsItStands()
    {
        var world = new World();
        world.Take(RuinsMission);
        world.Tick(false, Approach(Beta));
        world.Decode("Culture", 7, 8, 12);
        world.Decode("History", 8, 15);
        world.Decode("Technology", 7, 9, 10);

        Assert.Equal("Guardian ruins, Beta type. Nothing left to decode at this site.", await world.Ask());
    }

    [Theory]
    [InlineData("what is at this site")]
    [InlineData("which logs are here")]
    public void TheQuestionNeedsNoModel(string said)
    {
        var surface = TestSurface.For(new MemoryInstall());

        Assert.Equal(GuardianLogsCapability.SiteTool, surface.Router.MatchToolCommand(said)?.ToolName);
    }

    [Fact]
    public void TheSettingTurnsTheShippedCalloutOff()
    {
        var (engine, settings) = ShippedCatalogue.Build();
        Assert.True(engine.IsEnabled("guardian-site"));

        settings.Replace("test", current => current with { Callouts = current.Callouts with { GuardianSite = false } });
        ShippedCallouts.Apply(engine, settings, Start);

        Assert.False(engine.IsEnabled("guardian-site"));
        Assert.Contains(engine.Callouts, callout => callout is GuardianSiteCallout { Id: "guardian-site" });
    }

    [Theory]
    [InlineData("stop calling out guardian sites", false)]
    [InlineData("start calling out guardian sites", true)]
    public void TheCalloutIsSwitchedByVoice(string said, bool on)
    {
        var surface = TestSurface.For(new MemoryInstall());

        var matched = surface.Router.MatchSetting(said);

        Assert.NotNull(matched);
        Assert.Contains(CalloutCapability.GuardianSiteKey, matched!.ToString(), StringComparison.Ordinal);
        Assert.Contains(on.ToString(), matched.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}
