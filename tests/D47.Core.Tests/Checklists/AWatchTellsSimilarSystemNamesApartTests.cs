using D47.Core.Checklists;
using D47.Core.Journal;
using D47.Core.Tests.Journal;
using Xunit;

namespace D47.Core.Tests.Checklists;

/// <summary>A watch on a system matches the same words and numbers in the same order, and no other system (#3108).</summary>
public class AWatchTellsSimilarSystemNamesApartTests
{
    private const string Commander =
        """{"timestamp":"2026-10-01T09:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}""";

    /// <summary>The name on the line, the name in the journal, and whether they are one system.</summary>
    public static TheoryData<string, string, bool> Names => new()
    {
        { "AB-C d1-23", "AB-C d1-23", true },
        { "ab c d1 23", "AB-C d1-23", true },
        { "  AB-C   d1-23 ", "AB-C d1-23", true },
        { "Barnards Star", "Barnard's Star", true },
        { "Barnard\u2019s Star", "Barnard's Star", true },
        { "Sagittarius A", "Sagittarius A*", true },
        { "BD+02 305", "BD+02 305", true },
        { "AB-C d12-3", "AB-C d1-23", false },
        { "ABC d1-23", "AB-C d1-23", false },
        { "BD-02 305", "BD+02 305", false },
    };

    [Theory]
    [MemberData(nameof(Names))]
    public void AnArrivalCountsOnlyInTheSameSystem(string line, string journal, bool same) =>
        Assert.Equal(same, Counted(new ChecklistWatch(ChecklistWatchKind.Arrive, line), Jump(journal)));

    [Theory]
    [MemberData(nameof(Names))]
    public void ADockCountsOnlyInTheSameSystem(string line, string journal, bool same) =>
        Assert.Equal(
            same,
            Counted(new ChecklistWatch(ChecklistWatchKind.Dock, "Ray Gateway") { Place = line }, Dock("Ray Gateway", journal)));

    [Theory]
    [MemberData(nameof(Names))]
    public void APrimaryPortCountsOnlyInTheSameSystem(string line, string journal, bool same)
    {
        var sites = JournalScript.State(Commander, Jump(journal), Depot).Colonisation;

        Assert.Equal(
            same,
            ChecklistWatching.PortFinished(new ChecklistWatch(ChecklistWatchKind.PrimaryPort, line), sites) is not null);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void TwoProposalsAreOneRequestOnlyForTheSameSystem(string first, string second, bool same)
    {
        Assert.Equal(same ? 1 : 2, Proposed(
            new ChecklistWatch(ChecklistWatchKind.Arrive, first),
            new ChecklistWatch(ChecklistWatchKind.Arrive, second)));
        Assert.Equal(same ? 1 : 2, Proposed(
            new ChecklistWatch(ChecklistWatchKind.Dock, "Ray Gateway") { Place = first },
            new ChecklistWatch(ChecklistWatchKind.Dock, "Ray Gateway") { Place = second }));
    }

    [Fact]
    public void StationAndCommodityNamesIgnoreWhereTheSeparatorsFall()
    {
        Assert.True(Counted(new ChecklistWatch(ChecklistWatchKind.Dock, "raygate way"), Dock("Ray Gateway", "Sol")));
        Assert.True(Counted(new ChecklistWatch(ChecklistWatchKind.Buy, "Hydrogen Fuel"), Bought));
        Assert.Equal(1, Proposed(
            new ChecklistWatch(ChecklistWatchKind.Buy, "Hydrogen Fuel") { Place = "Ray Gateway" },
            new ChecklistWatch(ChecklistWatchKind.Buy, "hydrogenfuel") { Place = "raygate way" }));
    }

    private static bool Counted(ChecklistWatch watch, string json) =>
        ChecklistWatching.Count(watch, [JournalScript.Parse(json)], here: null) is { Done: true };

    /// <summary>How many proposals wait after the same line is proposed with each watch.</summary>
    private static int Proposed(ChecklistWatch first, ChecklistWatch second)
    {
        var game = new GameStateStore();
        game.Apply(JournalScript.Parse(Commander));
        var checklists = TestSurface.Checklists(new MemoryInstall().Paths, game);
        checklists.Poll(announce: false);

        checklists.ProposeAdd(ChecklistScope.Universal, ["The line"], watch: first);
        checklists.ProposeAdd(ChecklistScope.Universal, ["The line"], watch: second);

        return checklists.Proposals.Pending.Count;
    }

    private static string Jump(string system) =>
        $$"""{"timestamp":"2026-10-07T19:10:00Z","event":"FSDJump","StarSystem":"{{system}}","SystemAddress":2,"StarPos":[1,2,3]}""";

    private static string Dock(string station, string system) =>
        $$"""
        {"timestamp":"2026-10-07T19:10:00Z","event":"Docked","StationName":"{{station}}","StationType":"Coriolis",
         "StarSystem":"{{system}}","SystemAddress":2,"MarketID":5}
        """;

    private const string Bought =
        """
        {"timestamp":"2026-10-07T19:10:00Z","event":"MarketBuy","MarketID":5,"Type":"hydrogenfuel","Count":1,
         "BuyPrice":85,"TotalCost":85}
        """;

    private const string Depot =
        """
        {"timestamp":"2026-10-07T19:20:00Z","event":"ColonisationConstructionDepot","MarketID":77,"ConstructionProgress":1,
         "ConstructionComplete":true,"ConstructionFailed":false,"ResourcesRequired":[]}
        """;
}
