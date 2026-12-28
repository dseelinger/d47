using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Journal;

public class TheSystemAnswerOpensWithTheBodiesNotScannedTests
{
    private const long Here = 1000300;

    private const string NoHonk =
        "I have no discovery scan of this system on record, so I cannot say how many bodies are not scanned.";

    private const string NoScan = " I have no scan of the bodies here on record, so I cannot say what is left to do.";

    private static readonly string[] Arrival =
    [
        """{"timestamp":"2026-11-20T09:00:00Z","event":"Commander","FID":"F1","Name":"Fixture"}""",
        """{"timestamp":"2026-11-20T09:00:01Z","event":"LoadGame","FID":"F1","Commander":"Fixture","Credits":1}""",
        $$"""{"timestamp":"2026-11-20T09:00:02Z","event":"Location","StarSystem":"Fixture","SystemAddress":{{Here}},"StarPos":[0,0,0]}""",
    ];

    private static string Honk(int bodies, string progress = "0.2") => $$"""
        {"timestamp":"2026-11-20T09:01:00Z","event":"FSSDiscoveryScan","Progress":{{progress}},"BodyCount":{{bodies}},"NonBodyCount":0,"SystemName":"Fixture","SystemAddress":{{Here}}}
        """;

    private static readonly string AllFound = $$"""
        {"timestamp":"2026-11-20T09:20:00Z","event":"FSSAllBodiesFound","SystemName":"Fixture","SystemAddress":{{Here}},"Count":28}
        """;

    private static IEnumerable<string> Scans(int first, int count) => Enumerable.Range(first, count).Select(id => $$"""
        {"timestamp":"2026-11-20T09:10:00Z","event":"Scan","ScanType":"Detailed","StarSystem":"Fixture","SystemAddress":{{Here}},"BodyID":{{id}},"BodyName":"Fixture {{id}}","PlanetClass":"Icy body","Atmosphere":"","Volcanism":"","Landable":false,"TerraformState":"","WasDiscovered":true,"WasMapped":true}
        """);

    private static readonly string BeltCluster = $$"""
        {"timestamp":"2026-11-20T09:10:00Z","event":"Scan","ScanType":"AutoScan","StarSystem":"Fixture","SystemAddress":{{Here}},"BodyID":90,"BodyName":"Fixture A Belt Cluster 1","WasDiscovered":true,"WasMapped":false}
        """;

    private static JournalEvent Parse(string json)
    {
        Assert.True(JournalEvent.TryParse(json, NullLogger.Instance, out var parsed));
        return parsed!;
    }

    private static async Task<string> Ask(
        IEnumerable<string> live, IEnumerable<string>? earlier = null, HistoryState history = HistoryState.Done)
    {
        var files = new MemoryFileSystem();
        var store = new GameStateStore();
        var scans = new OwnScanIndex(files, NullLogger.Instance);
        var found = new FullyFoundSystems(files, NullLogger.Instance);

        if (earlier is not null)
        {
            const string path = "j/Journal.2026-11-19T090000.01.log";
            files.WriteLines(path, [Arrival[1], .. earlier]);
            scans.FoldHistory([path], TestContext.Current.CancellationToken);
            found.FoldHistory([path], TestContext.Current.CancellationToken);
        }

        var events = Arrival.Concat(live).Select(Parse).ToList();

        foreach (var journalEvent in events)
        {
            store.Apply(journalEvent);
        }

        scans.Apply(events);
        found.Apply(events);

        var registry = CapabilityRegistry.Build(
        [
            JournalCapability.Create(
                store,
                () => history,
                ownScans: (address, token) => scans.Read("F1", address, token),
                everyBodyFound: address => found.Contains("F1", address)),
        ]);
        var result = await registry.InvokeAsync(
            JournalCapability.SystemWorthTool, ToolArguments.FromJson("{}"), TestContext.Current.CancellationToken);

        Assert.False(result.IsError);

        return result.Content;
    }

    [Theory]
    [InlineData(3, "25 of the 28 bodies here are not scanned yet.")]
    [InlineData(27, "1 of the 28 bodies here is not scanned yet.")]
    public async Task TheBodiesNotScannedAreCountedAgainstTheHonk(int scanned, string opening)
    {
        Assert.Equal(
            opening + " Nothing on the bodies you have scanned is left to do.",
            await Ask([Honk(28), .. Scans(1, scanned)]));
    }

    [Fact]
    public async Task ABeltClusterIsNotABodyScanned()
    {
        Assert.StartsWith("25 of the 28 bodies", await Ask([Honk(28), .. Scans(1, 3), BeltCluster]), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AScanFromAnEarlierSessionCounts()
    {
        Assert.Equal(
            "23 of the 28 bodies here are not scanned yet. Nothing on the bodies you have scanned is left to do.",
            await Ask(Scans(4, 2), earlier: [Honk(28), .. Scans(1, 3)]));
    }

    [Fact]
    public async Task ASystemWithEveryBodyFoundSaysSo()
    {
        Assert.Equal(
            "Every body here has been found. Nothing I can see in this system is left to do.",
            await Ask([Honk(28), .. Scans(1, 28), AllFound]));
    }

    [Fact]
    public async Task AHonkThatFoundEveryBodyIsNotContradictedByHavingNoScans()
    {
        Assert.Equal("Every body here has been found." + NoScan, await Ask([Honk(28, progress: "1.0")]));
    }

    [Fact]
    public async Task AHonkedSystemWithNoBodyScannedGivesTheCount()
    {
        Assert.Equal("28 of the 28 bodies here are not scanned yet.", await Ask([Honk(28)]));
    }

    [Fact]
    public async Task ASystemNotHonkedSaysTheCountIsNotKnown()
    {
        Assert.Equal(NoHonk + NoScan, await Ask([]));
        Assert.Equal(NoHonk + " Nothing I can see in this system is left to do.", await Ask(Scans(1, 3)));
    }

    [Fact]
    public async Task ACountTakenBeforeTheOlderJournalsAreReadSaysSo()
    {
        Assert.StartsWith(
            "25 of the 28 bodies here are not scanned yet. I have not finished reading the journal history yet, so some may be scanned already.",
            await Ask([Honk(28), .. Scans(1, 3)], history: HistoryState.Running),
            StringComparison.Ordinal);
        Assert.StartsWith(
            "I have not finished reading the journal history yet, so I cannot say how many bodies are not scanned.",
            await Ask(Scans(1, 3), history: HistoryState.Running),
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Are there unscanned bodies in this system?")]
    [InlineData("any unscanned bodies here")]
    public void AskingForUnscannedBodiesReachesTheToolWithoutTheModel(string said)
    {
        var router = new KeywordRouter(CapabilityRegistry.Build([JournalCapability.Create(new GameStateStore())]));

        Assert.Equal(JournalCapability.SystemWorthTool, router.Match(said)?.ToolName);
    }
}
