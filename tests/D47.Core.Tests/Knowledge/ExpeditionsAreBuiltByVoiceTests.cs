using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using D47.Core.Tests.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Knowledge;

public class ExpeditionsAreBuiltByVoiceTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);

    private readonly MemoryFileSystem _files = new();

    private string _frontierId = "F1";

    private CommanderGameState? _commander = JournalScript.State(
    [
        """{"timestamp":"2026-12-11T08:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}""",
        """{"timestamp":"2026-12-11T08:00:01Z","event":"Location","StarSystem":"Colonia","SystemAddress":99,"StarPos":[-9530.5,-910.28,19808.1]}""",
    ]);

    private sealed class FakeSystems(
        IReadOnlyList<SystemNameMatch>? matches = null, bool fails = false) : IStarSystemService
    {
        public Task<StarSystemProfile?> ProfileAsync(long systemAddress, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<SystemNameMatch>> MatchNamesAsync(string typed, CancellationToken cancellationToken) =>
            fails
                ? throw new HttpRequestException("down")
                : Task.FromResult(matches ?? []);

        public Task<IReadOnlyList<SystemNameMatch>> PrefixNamesAsync(string typed, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<PowerplayNeighbourhood> PowerplayNearAsync(
            string system, double lightYears, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private ExpeditionBook Book() =>
        new("expeditions.json", _files, NullLogger<ExpeditionBook>.Instance, () => _frontierId);

    private BookmarkStore Bookmarks() =>
        new("bookmarks.json", _files, NullLogger<BookmarkStore>.Instance);

    private CapabilityRegistry Registry(
        ExpeditionBook book, BookmarkStore? bookmarks = null, IStarSystemService? systems = null) =>
        CapabilityRegistry.Build(
        [
            ExpeditionCapability.Create(
                book, () => _frontierId, () => _commander, () => At, bookmarks, systems),
        ]);

    private static Task<ToolResult> RunAs(
        CapabilityRegistry registry,
        string tool,
        ToolCaller caller,
        params (string Key, string Value)[] arguments) =>
        registry.InvokeAsync(
            tool,
            new ToolArguments(arguments.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal)),
            TestContext.Current.CancellationToken,
            caller: caller);

    private static Task<ToolResult> Run(CapabilityRegistry registry, string tool, params (string Key, string Value)[] arguments) =>
        RunAs(registry, tool, ToolCaller.Commander, arguments);

    [Fact]
    public async Task StartingWithoutANameCallsItExpeditionNAndMakesItActive()
    {
        var book = Book();
        var registry = Registry(book);

        var first = await Run(registry, ExpeditionCapability.StartTool);
        var second = await Run(registry, ExpeditionCapability.StartTool);

        Assert.False(first.IsError);
        Assert.Contains("\"Expedition 1\"", first.Content);
        Assert.Contains("\"Expedition 2\"", second.Content);
        Assert.Equal("Expedition 2", book.Active("F1")!.Name);
        Assert.Equal(2, book.For("F1").Count);
        Assert.Single(book.For("F1"), expedition => expedition.Active);
    }

    [Fact]
    public async Task ANumberInUseIsSkippedWhenNamingAnExpedition()
    {
        var book = Book();
        book.Create("Expedition 1", At, "F1");
        book.Create("Expedition 3", At, "F1");

        var result = await Run(Registry(book), ExpeditionCapability.StartTool);

        Assert.Contains("\"Expedition 2\"", result.Content);
    }

    [Fact]
    public async Task AGivenNameIsKeptAndANameInUseIsRefused()
    {
        var book = Book();
        var registry = Registry(book);

        var named = await Run(registry, ExpeditionCapability.StartTool, ("name", " Colonia run "));
        var again = await Run(registry, ExpeditionCapability.StartTool, ("name", "colonia run"));

        Assert.False(named.IsError);
        Assert.Equal("Colonia run", book.Active("F1")!.Name);
        Assert.True(again.IsError);
        Assert.Single(book.For("F1"));
    }

    [Fact]
    public async Task AddingWithoutASystemTakesTheCurrentOneWithItsAddressAndPosition()
    {
        var book = Book();
        var registry = Registry(book);
        await Run(registry, ExpeditionCapability.StartTool);

        var result = await Run(registry, ExpeditionCapability.AddStopTool, ("note", "refuel"));

        var stop = Assert.Single(book.Active("F1")!.Stops);
        Assert.Equal("Added Colonia as stop 1 of \"Expedition 1\".", result.Content);
        Assert.Equal("Colonia", stop.System);
        Assert.Equal(99, stop.SystemAddress);
        Assert.Equal(new StarPosition(-9530.5, -910.28, 19808.1), stop.Position);
        Assert.Equal("refuel", stop.Note);
    }

    [Fact]
    public async Task AStopNamesItsNumberInTheList()
    {
        var book = Book();
        var systems = new FakeSystems([new SystemNameMatch("Sol", 1, new StarPosition(0, 0, 0))]);
        var registry = Registry(book, systems: systems);
        await Run(registry, ExpeditionCapability.StartTool);
        await Run(registry, ExpeditionCapability.AddStopTool);

        var result = await Run(registry, ExpeditionCapability.AddStopTool, ("system", "sol"));

        Assert.Equal("Added Sol as stop 2 of \"Expedition 1\".", result.Content);
        Assert.Equal(["Colonia", "Sol"], book.Active("F1")!.Stops.Select(stop => stop.System));
    }

    [Fact]
    public async Task ABookmarkNameResolvesToItsSystemAddressPositionAndPlaceAsTheNote()
    {
        var book = Book();
        var bookmarks = Bookmarks();
        bookmarks.Add(
            "F1",
            new Bookmark("Home", "Shinrarta Dezhra", At, BookmarkKind.Station, "Jameson Memorial", 4242, At: new StarPosition(1, 2, 3)));
        var registry = Registry(book, bookmarks, new FakeSystems(fails: true));
        await Run(registry, ExpeditionCapability.StartTool);

        var result = await Run(registry, ExpeditionCapability.AddStopTool, ("system", "home"));

        var stop = Assert.Single(book.Active("F1")!.Stops);
        Assert.False(result.IsError);
        Assert.Equal("Shinrarta Dezhra", stop.System);
        Assert.Equal(4242, stop.SystemAddress);
        Assert.Equal(new StarPosition(1, 2, 3), stop.Position);
        Assert.Equal("Jameson Memorial", stop.Note);
    }

    [Fact]
    public async Task AGivenNoteBeatsTheBookmarksPlace()
    {
        var book = Book();
        var bookmarks = Bookmarks();
        bookmarks.Add("F1", new Bookmark("Home", "Shinrarta Dezhra", At, BookmarkKind.Station, "Jameson Memorial", 4242));
        var registry = Registry(book, bookmarks);
        await Run(registry, ExpeditionCapability.StartTool);

        await Run(registry, ExpeditionCapability.AddStopTool, ("system", "Home"), ("note", "buy fuel"));

        Assert.Equal("buy fuel", book.Active("F1")!.Stops[0].Note);
    }

    [Fact]
    public async Task AnExactGalaxyMatchGivesTheNameAsTheGalaxySpellsItWithAddressAndPosition()
    {
        var book = Book();
        var systems = new FakeSystems(
        [
            new SystemNameMatch("Sagittarius A*", 20, new StarPosition(25.2, -20.9, 25899.9)),
            new SystemNameMatch("Sagittarius A* Sector", 21, new StarPosition(1, 1, 1)),
        ]);
        var registry = Registry(book, systems: systems);
        await Run(registry, ExpeditionCapability.StartTool);

        await Run(registry, ExpeditionCapability.AddStopTool, ("system", "SAGITTARIUS a*"));

        var stop = Assert.Single(book.Active("F1")!.Stops);
        Assert.Equal("Sagittarius A*", stop.System);
        Assert.Equal(20, stop.SystemAddress);
        Assert.Equal(new StarPosition(25.2, -20.9, 25899.9), stop.Position);
    }

    [Fact]
    public async Task NoExactMatchAddsNothingAndNamesUpToThreeNearOnes()
    {
        var book = Book();
        var systems = new FakeSystems(
        [
            new SystemNameMatch("Sol A", 1, default),
            new SystemNameMatch("Sol B", 2, default),
            new SystemNameMatch("Sol C", 3, default),
            new SystemNameMatch("Sol D", 4, default),
        ]);
        var registry = Registry(book, systems: systems);
        await Run(registry, ExpeditionCapability.StartTool);

        var result = await Run(registry, ExpeditionCapability.AddStopTool, ("system", "Sol"));

        Assert.True(result.IsError);
        Assert.Contains("Sol A, Sol B, Sol C", result.Content);
        Assert.DoesNotContain("Sol D", result.Content);
        Assert.Empty(book.Active("F1")!.Stops);
    }

    [Fact]
    public async Task NoMatchAtAllAddsNothing()
    {
        var book = Book();
        var registry = Registry(book, systems: new FakeSystems());
        await Run(registry, ExpeditionCapability.StartTool);

        var result = await Run(registry, ExpeditionCapability.AddStopTool, ("system", "Nowhere"));

        Assert.True(result.IsError);
        Assert.Empty(book.Active("F1")!.Stops);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WithNoServiceOrAFailedLookupTheStopIsAddedAsNamedWithNoPosition(bool lookupFails)
    {
        var book = Book();
        var registry = Registry(book, systems: lookupFails ? new FakeSystems(fails: true) : null);
        await Run(registry, ExpeditionCapability.StartTool);

        var result = await Run(registry, ExpeditionCapability.AddStopTool, ("system", "Beagle Point"));

        var stop = Assert.Single(book.Active("F1")!.Stops);
        Assert.False(result.IsError);
        Assert.Equal("Beagle Point", stop.System);
        Assert.Null(stop.Position);
        Assert.Null(stop.SystemAddress);
        Assert.Contains("position is unknown", result.Content);
    }

    [Fact]
    public async Task ListingGivesEachExpeditionsArrivedOfTotalAndWhichIsActive()
    {
        var book = Book();
        var first = book.Create("First", At, "F1");
        book.AddStop(first.Id, new ExpeditionStop("Sol") { ArrivedAt = At }, At, null, frontierId: "F1");
        book.AddStop(first.Id, new ExpeditionStop("Maia"), At, null, frontierId: "F1");
        book.Create("Second", At, "F1");
        var registry = Registry(book);

        var result = await Run(registry, ExpeditionCapability.ListTool);

        Assert.Equal("First, 0 of 2 stops arrived. Second, 0 of 0 stops arrived, active.", result.Content);
    }

    [Fact]
    public async Task ListingWithNoExpeditionsSaysHowToStartOne()
    {
        var result = await Run(Registry(Book()), ExpeditionCapability.ListTool);

        Assert.Contains("start an expedition", result.Content);
    }

    [Fact]
    public async Task SwitchingMakesTheNamedExpeditionTheOnlyActiveOne()
    {
        var book = Book();
        book.Create("First", At, "F1");
        book.Create("Second", At, "F1");
        var registry = Registry(book);

        var result = await Run(registry, ExpeditionCapability.SwitchTool, ("name", "first"));

        Assert.False(result.IsError);
        Assert.Contains("\"First\"", result.Content);
        Assert.Equal("First", book.Active("F1")!.Name);
        Assert.Single(book.For("F1"), expedition => expedition.Active);
    }

    [Fact]
    public async Task SwitchingToAnUnknownNameChangesNothing()
    {
        var book = Book();
        book.Create("First", At, "F1");
        var registry = Registry(book);

        var result = await Run(registry, ExpeditionCapability.SwitchTool, ("name", "Missing"));

        Assert.True(result.IsError);
        Assert.Equal("First", book.Active("F1")!.Name);
    }

    [Fact]
    public async Task RemovingTheLastStopNamesItAndKeepsTheOthers()
    {
        var book = Book();
        var expedition = book.Create("Run", At, "F1");
        book.AddStop(expedition.Id, new ExpeditionStop("Sol"), At, null, frontierId: "F1");
        book.AddStop(expedition.Id, new ExpeditionStop("Maia"), At, null, frontierId: "F1");

        var result = await Run(Registry(book), ExpeditionCapability.RemoveStopTool);

        Assert.Equal("Removed stop 2, Maia, from \"Run\".", result.Content);
        Assert.Equal(["Sol"], book.Active("F1")!.Stops.Select(stop => stop.System));
    }

    [Fact]
    public async Task RemovingFromAnExpeditionWithNoStopsSaysSo()
    {
        var book = Book();
        book.Create("Run", At, "F1");

        var result = await Run(Registry(book), ExpeditionCapability.RemoveStopTool);

        Assert.True(result.IsError);
        Assert.Contains("no stops", result.Content);
    }

    [Fact]
    public async Task DeletingRemovesTheActiveExpeditionAndNamesIt()
    {
        var book = Book();
        book.Create("Keep", At, "F1");
        book.Create("Drop", At, "F1");

        var result = await Run(Registry(book), ExpeditionCapability.DeleteTool);

        Assert.Equal("Deleted \"Drop\".", result.Content);
        Assert.Equal(["Keep"], book.For("F1").Select(expedition => expedition.Name));
        Assert.Null(book.Active("F1"));
    }

    [Theory]
    [InlineData(ExpeditionCapability.AddStopTool)]
    [InlineData(ExpeditionCapability.RemoveStopTool)]
    [InlineData(ExpeditionCapability.DeleteTool)]
    public async Task WithNoActiveExpeditionTheReplyGivesThePhraseThatStartsOne(string tool)
    {
        var result = await Run(Registry(Book()), tool);

        Assert.True(result.IsError);
        Assert.Contains("'start an expedition'", result.Content);
    }

    [Theory]
    [InlineData(ExpeditionCapability.StartTool)]
    [InlineData(ExpeditionCapability.AddStopTool)]
    [InlineData(ExpeditionCapability.ListTool)]
    [InlineData(ExpeditionCapability.RemoveStopTool)]
    [InlineData(ExpeditionCapability.DeleteTool)]
    public async Task WithNobodyFlyingEveryToolRefusesInOneSentence(string tool)
    {
        _frontierId = string.Empty;

        var result = await Run(Registry(Book()), tool);

        Assert.True(result.IsError);
        Assert.Equal(ExpeditionCapability.NoCommander, result.Content);
    }

    [Fact]
    public async Task SwitchingWithNobodyFlyingRefuses()
    {
        _frontierId = string.Empty;

        var result = await Run(Registry(Book()), ExpeditionCapability.SwitchTool, ("name", "x"));

        Assert.Equal(ExpeditionCapability.NoCommander, result.Content);
    }

    [Theory]
    [InlineData(ExpeditionCapability.RemoveStopTool)]
    [InlineData(ExpeditionCapability.DeleteTool)]
    public async Task TheModelIsRefusedTheToolsThatRemoveAndTheCommanderIsNot(string tool)
    {
        var book = Book();
        var expedition = book.Create("Run", At, "F1");
        book.AddStop(expedition.Id, new ExpeditionStop("Sol"), At, null, frontierId: "F1");
        var registry = Registry(book);

        var refused = await RunAs(registry, tool, ToolCaller.Model);

        Assert.True(refused.IsError);
        Assert.Single(book.For("F1"));
        Assert.Single(book.Active("F1")!.Stops);

        var allowed = await RunAs(registry, tool, ToolCaller.Commander);

        Assert.False(allowed.IsError);
    }

    [Fact]
    public void EachPhraseInTheTableIsOnItsTool()
    {
        var registry = Registry(Book());
        var phrases = registry.All.SelectMany(capability => capability.Descriptor.Tools)
            .ToDictionary(tool => tool.Name, tool => tool.Commands.Select(command => command.Phrase).ToArray());

        Assert.Equal(["start an expedition", "new expedition"], phrases[ExpeditionCapability.StartTool]);
        Assert.Equal(["add this system to the expedition"], phrases[ExpeditionCapability.AddStopTool]);
        Assert.Equal(["list my expeditions", "what are my expeditions"], phrases[ExpeditionCapability.ListTool]);
        Assert.Empty(phrases[ExpeditionCapability.SwitchTool]);
        Assert.Equal(["remove the last expedition stop"], phrases[ExpeditionCapability.RemoveStopTool]);
        Assert.Equal(["delete this expedition"], phrases[ExpeditionCapability.DeleteTool]);
    }
}
