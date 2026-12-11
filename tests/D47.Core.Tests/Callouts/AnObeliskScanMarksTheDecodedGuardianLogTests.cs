using System.Globalization;
using D47.Core.Callouts;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using D47.Core.Tests.Knowledge;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Callouts;

/// <summary>An obelisk scan at Guardian ruins marks the log the SRV's items and the pattern material identify (#2850).</summary>
public sealed class AnObeliskScanMarksTheDecodedGuardianLogTests
{
    private const string FilePath = @"C:\d47-test\data\guardian-logs.json";

    private static readonly DateTimeOffset Start = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    /// <summary>A ruin where a casket gives History 1, and a casket with an orb also Technology 3.</summary>
    private static readonly GuardianLogSite Site =
        GuardianLogs.Sites.Single(site => site.Address == 85731250834 && site.Latitude == -32.0542);

    private static readonly GuardianLogName History1 = new(GuardianSiteKind.Ruin, "History", 1);

    private sealed class World
    {
        private readonly CalloutEngine _engine = new(NullLogger<CalloutEngine>.Instance);
        private readonly GameStateStore _game = new();

        public World()
        {
            Store = new GuardianLogStore(FilePath, Files, NullLogger<GuardianLogStore>.Instance)
            {
                Dispatch = work => Writes.Add(work),
            };
            _engine.Add(new GuardianLogCallout(Store));

            Apply("""{"timestamp":"2026-12-11T09:00:00Z","event":"Commander","FID":"F1","Name":"Fixture"}""");
            Apply("""{"timestamp":"2026-12-11T09:00:01Z","event":"LoadGame","FID":"F1","Commander":"Fixture","Credits":1}""");
        }

        public MemoryFileSystem Files { get; } = new();

        public List<Action> Writes { get; } = [];

        public GuardianLogStore Store { get; }

        public string Vessel { get; set; } = "SRV";

        public long Address { get; init; } = Site.Address;

        public string Body { get; init; } = Site.Body;

        public double Latitude { get; set; } = Site.Latitude;

        public double Longitude { get; set; } = Site.Longitude;

        public List<CargoItem> Items { get; } = [];

        public World Carrying(params string[] symbols)
        {
            Items.AddRange(symbols.Select(symbol => new CargoItem(symbol, 1)));
            return this;
        }

        public List<string> Tick(double seconds, params string[] lines) => Tick(false, seconds, lines);

        public List<string> Tick(bool priming, double seconds, params string[] lines)
        {
            Apply(string.Create(
                CultureInfo.InvariantCulture,
                $$"""{"timestamp":"2026-12-11T09:00:02Z","event":"Location","StarSystem":"Fixture","SystemAddress":{{Address}},"Body":"{{Body}}","Docked":false}"""));
            var events = lines.Select(Apply).ToList();
            _game.Active!.Hold = new CargoHold { Vessel = Vessel, Items = [.. Items], ReadAt = Start };

            var status = new GameStatus
            {
                BodyName = Body,
                Latitude = Latitude,
                Longitude = Longitude,
                PlanetRadius = 1_000_000,
            };

            _engine.Tick(new CalloutContext(Start.AddSeconds(seconds), priming, _game.Active, status, NavRoute.None, events));

            return [.. _engine.Drain().Select(announcement => announcement.Text)];
        }

        private JournalEvent Apply(string line)
        {
            Assert.True(JournalEvent.TryParse(line, NullLogger.Instance, out var parsed));
            _game.Apply(parsed!);
            return parsed!;
        }
    }

    private static string Scan(string type = "$Datascan_ANCIENTCODEX;", int second = 0) =>
        $$"""{"timestamp":"2026-12-11T12:00:{{second:00}}Z","event":"DataScanned","Type":"{{type}}"}""";

    private static string Material(string name, int second = 0) =>
        $$"""{"timestamp":"2026-12-11T12:00:{{second:00}}Z","event":"MaterialCollected","Category":"Encoded","Name":"{{name}}","Count":3}""";

    private static World Tied() => new World().Carrying("ancientcasket", "ancientorb");

    [Fact]
    public void TheItemsThatFitOneLogOfTheSiteMarkIt()
    {
        var world = new World().Carrying("ancientcasket");

        Assert.Empty(world.Tick(0, Scan()));

        Assert.Equal(["The ruins log History 1 is marked decoded. 20 History logs remain."], world.Tick(5));
        Assert.Equal([History1], world.Store.Decoded("F1"));
    }

    [Fact]
    public void TheFileIsWrittenOffTheTickAndReadBackForTheCommander()
    {
        var world = new World().Carrying("ancientcasket");

        world.Tick(0, Scan());
        world.Tick(5);

        Assert.Null(world.Files.ReadText(FilePath));
        Assert.Single(world.Writes).Invoke();

        var read = new GuardianLogStore(FilePath, world.Files, NullLogger<GuardianLogStore>.Instance);
        read.Load();

        Assert.Equal([History1], read.Decoded("F1"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void TheMaterialsCategoryBreaksATie(int second)
    {
        var world = Tied();

        world.Tick(0, Scan());
        var said = world.Tick(1, Material("ancienthistoricaldata", second));

        Assert.Equal(["The ruins log History 1 is marked decoded. 20 History logs remain."], said);
        Assert.Equal([History1], world.Store.Decoded("F1"));
    }

    [Fact]
    public void ATieTheCategoryDoesNotBreakIsNamedAndNothingIsMarked()
    {
        // At this ruin a casket and a totem fit History 8 and History 15.
        var world = new World { Latitude = 37.4571, Longitude = 47.0723, Address = 8219259477, Body = "HIP 39768 A 14 f" }
            .Carrying("ancientcasket", "ancienttotem");

        var said = world.Tick(0, Scan(), Material("ancienthistoricaldata"));

        Assert.Equal(
            ["That scan fits more than one ruins log: History 8 and History 15. Say which you decoded and I will mark it."],
            said);
        Assert.Empty(world.Store.Decoded("F1"));
        Assert.Empty(world.Writes);
    }

    [Fact]
    public void ATieWithNoMaterialIsNamedAfterTheWait()
    {
        var world = Tied();

        Assert.Empty(world.Tick(0, Scan()));

        Assert.Equal(
            ["That scan fits more than one ruins log: History 1 and Technology 3. Say which you decoded and I will mark it."],
            world.Tick(5));
        Assert.Empty(world.Writes);
    }

    [Fact]
    public void AMaterialNoCandidateHasTheCategoryOfSaysNothing()
    {
        var world = Tied();

        Assert.Empty(world.Tick(0, Scan(), Material("ancientculturaldata")));
        Assert.Empty(world.Tick(5));
        Assert.Empty(world.Store.Decoded("F1"));
    }

    [Fact]
    public void AMaterialStampedAfterFiveSecondsDoesNotNarrow()
    {
        var world = Tied();

        world.Tick(0, Scan());
        var said = world.Tick(1, Material("ancienthistoricaldata", 6));

        Assert.StartsWith("That scan fits more than one ruins log", Assert.Single(said), StringComparison.Ordinal);
        Assert.Empty(world.Store.Decoded("F1"));
    }

    [Fact]
    public void ABeaconScanMarksNothing()
    {
        var world = new World().Carrying("ancientcasket");

        world.Tick(0, Scan("$Datascan_AncientPylon;"));

        Assert.Empty(world.Tick(10));
        Assert.Empty(world.Store.Decoded("F1"));
    }

    [Fact]
    public void AScanFromTheShipMarksNothingAndSaysNothing()
    {
        var world = new World { Vessel = "Ship" }.Carrying("ancientcasket");

        world.Tick(0, Scan());

        Assert.Empty(world.Tick(10));
        Assert.Empty(world.Store.Decoded("F1"));
    }

    [Fact]
    public void AScanAwayFromAnyRuinInTheTableMarksNothingAndSaysNothing()
    {
        var world = new World { Latitude = Site.Latitude + 1 }.Carrying("ancientcasket");

        world.Tick(0, Scan());

        Assert.Empty(world.Tick(10));
        Assert.Empty(world.Store.Decoded("F1"));
    }

    [Fact]
    public void AScanReadFromTheBacklogMarksNothing()
    {
        var world = new World().Carrying("ancientcasket");

        world.Tick(priming: true, 0, Scan());

        Assert.Empty(world.Tick(10));
        Assert.Empty(world.Store.Decoded("F1"));
    }

    [Fact]
    public void ALogThatNeedsOneItemTwiceNeedsTwoOfIt()
    {
        var urns = new GuardianLog(GuardianSiteKind.Ruin, "Biology", 2, "ancienturn", "ancienturn");
        var site = Site with { Logs = [urns, urns] };

        Assert.Empty(GuardianLogs.Candidates(site, [new CargoItem("ancienturn", 1)], null));
        Assert.Equal([urns], GuardianLogs.Candidates(site, [new CargoItem("ancienturn", 2)], null));
        Assert.Empty(GuardianLogs.Candidates(site, [new CargoItem("ancienturn", 2)], "History"));
    }
}
