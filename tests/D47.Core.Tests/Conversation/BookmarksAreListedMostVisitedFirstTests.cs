using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Conversation;

public class BookmarksAreListedMostVisitedFirstTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly BookmarkStore _store = new("bookmarks.json", new MemoryFileSystem(), NullLogger<BookmarkStore>.Instance);

    private readonly TravelLog _travel = new(new MemoryFileSystem(), NullLogger.Instance);

    private int _minute;

    private void Arrive(string fid, params (string Kind, long Address, string System)[] arrivals) =>
        _travel.Fold(
        [
            "{\"timestamp\":\"2026-10-01T09:00:00Z\",\"event\":\"LoadGame\",\"FID\":\"" + fid + "\"}",
            .. arrivals.Select(arrival =>
                "{\"timestamp\":\"" + new DateTime(2026, 10, 2, 0, 0, 0, DateTimeKind.Utc).AddMinutes(_minute++).ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture)
                + "\",\"event\":\"" + arrival.Kind + "\",\"StarSystem\":\"" + arrival.System
                + "\",\"SystemAddress\":" + arrival.Address + ",\"StarPos\":[1,2,3]}"),
        ]);

    private void Jump(string fid, params (long Address, string System)[] systems) =>
        Arrive(fid, [.. systems.Select(system => ("FSDJump", system.Address, system.System))]);

    private void Mark(string name, string system, int day, long? address = null, string fid = "F1", BookmarkKind kind = BookmarkKind.System, bool isGlobal = false) =>
        Assert.True(_store.Add(fid, new Bookmark(name, system, At.AddDays(day), kind, SystemAddress: address, IsGlobal: isGlobal)));

    private IEnumerable<string> Order(string fid = "F1")
    {
        _travel.FoldHistory([]);

        return _store.MostVisitedFirst(fid, _travel).Select(bookmark => bookmark.Name);
    }

    [Fact]
    public void TheMostVisitedSystemComesFirst()
    {
        Mark("Often", "Alpha", 0, 1);
        Mark("Once", "Beta", 1, 2);
        Jump("F1", (1, "Alpha"), (2, "Beta"), (1, "Alpha"));

        Assert.Equal(["Often", "Once"], Order());
    }

    [Fact]
    public void RepeatedLoginsInOneSystemAreOneVisit()
    {
        Mark("Visited twice", "Alpha", 0, 1);
        Mark("Logged in at", "Beta", 1, 2);
        Arrive(
            "F1",
            ("FSDJump", 1, "Alpha"),
            ("FSDJump", 2, "Beta"),
            ("Location", 2, "Beta"),
            ("Location", 2, "Beta"),
            ("Location", 2, "Beta"),
            ("FSDJump", 1, "Alpha"));

        Assert.Equal(["Visited twice", "Logged in at"], Order());
        Assert.Equal(1, _travel.Visits("F1").To(2, "Beta"));
    }

    [Fact]
    public void EqualCountsAreNewestFirst()
    {
        Mark("Visited, old", "Alpha", 0, 1);
        Mark("Visited, new", "Beta", 1, 2);
        Mark("Never, old", "Gamma", 2, 3);
        Mark("Never, new", "Delta", 3, 4);
        Jump("F1", (2, "Beta"), (1, "Alpha"));

        Assert.Equal(["Visited, new", "Visited, old", "Never, new", "Never, old"], Order());
    }

    [Fact]
    public void ABodyOrStationCountsItsSystemsVisits()
    {
        Mark("Body", "Alpha", 0, 1, kind: BookmarkKind.Body);
        Mark("Station", "Beta", 1, 2, kind: BookmarkKind.Station);
        Mark("System", "Gamma", 2, 3);
        Jump("F1", (1, "Alpha"), (2, "Beta"), (1, "Alpha"));

        Assert.Equal(["Body", "Station", "System"], Order());
    }

    [Fact]
    public void AGlobalBookmarkCountsOnlyTheFlyingCommandersVisits()
    {
        Mark("Shared", "Alpha", 0, 1, isGlobal: true);
        Mark("First's own", "Beta", 1, 2);
        Mark("Second's own", "Beta", 1, 2, fid: "F2");
        Jump("F1", (2, "Beta"));
        Jump("F2", (1, "Alpha"), (2, "Beta"), (1, "Alpha"));

        Assert.Equal(["First's own", "Shared"], Order());
        Assert.Equal(["Shared", "Second's own"], Order("F2"));
    }

    [Fact]
    public void ABookmarkWithNoAddressIsMatchedByNameWithoutRegardToCase()
    {
        Mark("No address", "aLPHA", 0);
        Mark("Addressed", "Beta", 1, 2);
        Jump("F1", (1, "Alpha"), (2, "Beta"), (1, "Alpha"));

        Assert.Equal(["No address", "Addressed"], Order());
    }

    [Fact]
    public void UntilTheHistoryIsFoldedTheOrderIsNewestFirst()
    {
        Mark("Often", "Alpha", 0, 1);
        Mark("Never", "Beta", 1, 2);
        Jump("F1", (1, "Alpha"));

        Assert.Equal(["Never", "Often"], _store.MostVisitedFirst("F1", _travel).Select(bookmark => bookmark.Name));
        Assert.Equal(["Often", "Never"], Order());
    }

    [Fact]
    public async Task TheSpokenListIsInVisitOrder()
    {
        Mark("Often", "Alpha", 0, 1);
        Mark("Never", "Beta", 1, 2);
        Jump("F1", (1, "Alpha"));
        _travel.FoldHistory([], TestContext.Current.CancellationToken);

        var registry = CapabilityRegistry.Build(
        [
            BookmarksCapability.Create(
                _store,
                () => "F1",
                () => GameStatus.Unknown,
                () => null,
                () => PhraseBook.From(CapabilityRegistry.Build([]), []),
                () => At,
                travelLog: _travel),
        ]);

        var result = await registry.InvokeAsync(
            BookmarksCapability.ListTool,
            new ToolArguments(new Dictionary<string, string>(StringComparer.Ordinal)),
            TestContext.Current.CancellationToken);

        Assert.Equal("Often, in Alpha. Never, in Beta.", result.Spoken);
    }
}
