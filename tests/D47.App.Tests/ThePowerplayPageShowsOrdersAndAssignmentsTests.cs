using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Panel;
using D47.App.Theming;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Powerplay;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>Commander › Powerplay: the orders, the order taken, the assignments and the states with nothing to show (#2843).</summary>
public class ThePowerplayPageShowsOrdersAndAssignmentsTests
{
    private const string Me = "Edmund Mahon";

    private static readonly DateTimeOffset Now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    private sealed class Fixture
    {
        public CommanderGameState State { get; set; } = JournalScript.Commander(
            "F2843",
            "Kade Orrin",
            """{"timestamp":"2026-12-11T09:00:00Z","event":"Powerplay","Power":"Edmund Mahon","Rank":8,"Merits":100}""",
            """{ "timestamp":"2026-12-11T09:30:00Z", "event":"FSDJump", "StarSystem":"Arque", "SystemAddress":129, "StarPos":[0,0,0] }""");

        public PowerplayOrderStore OrderStore { get; } = new("powerplay-order.json", new MemoryFileSystem(), NullLogger<PowerplayOrderStore>.Instance);

        public PowerplayAssignmentStore Assignments { get; } = new("powerplay-assignments.json", new MemoryFileSystem(), NullLogger<PowerplayAssignmentStore>.Instance);

        public PowerplayOrdersSnapshot? Snapshot { get; set; } = Fetched(Order(OrderKind.Defend, "Deciat"), Order(OrderKind.Contest, "Wolf 359"), Order(OrderKind.Acquire, "Sol"));

        public List<ToolInvocation> Invoked { get; } = [];

        public CapabilityRegistry Registry { get; }

        public Fixture()
        {
            Registry = CapabilityRegistry.Build([PowerplayCapability.Create(() => State, now: () => Now, orders: () => Snapshot, orderStore: OrderStore)]);
            Registry.ToolInvoked += Invoked.Add;
        }

        public PowerplaySources Sources => new(() => State, () => Snapshot, OrderStore, Assignments, Registry) { Now = () => Now };
    }

    private static PowerplayOrder Order(OrderKind kind, string system, bool own = false) =>
        new(kind, system, system.Length, $"Reason for {system}.", null, Now.AddHours(-2), own);

    private static PowerplayOrdersSnapshot Fetched(params PowerplayOrder[] orders) =>
        new("F2843", Me, "Sol", [], [], Now.AddHours(-1), orders, Now.AddHours(-1), null, null);

    private static (Window Window, PowerplayPage Page) Open(Fixture fixture, bool headset = false)
    {
        new ThemeManager(Application.Current!, NullLogger<ThemeManager>.Instance).Apply(ThemeCatalog.Elite);

        var page = new PowerplayPage(fixture.Sources, headset);
        var window = new Window
        {
            Content = page,
            Width = headset ? AppLook.CaptureWidth : 1280,
            Height = headset ? AppLook.CaptureHeight : 900,
            Background = (IBrush)Application.Current!.Resources[ThemeManager.BgKey]!,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        return (window, page);
    }

    private static IEnumerable<T> In<T>(Control root) where T : Visual => root.GetVisualDescendants().OfType<T>();

    private static Button? Tile(Control root, string name) => In<Button>(root).FirstOrDefault(button => button.Name == name);

    private static bool Shows(Control root, string text) => In<TextBlock>(root).Any(block => block.Text == text);

    private static bool ShowsPart(Control root, string text) => In<TextBlock>(root).Any(block => block.Text?.Contains(text, StringComparison.Ordinal) == true);

    private static void Press(Control control)
    {
        control.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public void PowerplayIsASubTabAfterBgs()
    {
        var tabs = CommanderFurnishing.SubTabs.ToList();

        Assert.Equal(tabs.IndexOf(CampaignPage.RootKey) + 1, tabs.IndexOf(PowerplayPage.RootKey));
    }

    [AvaloniaFact]
    public void EveryRankedOrderHasATakeTileAndNoneIsMarkedOldReport()
    {
        var fixture = new Fixture();
        var (window, page) = Open(fixture);

        foreach (var order in fixture.Snapshot!.Orders)
        {
            Assert.NotNull(Tile(page, PowerplayPage.TakeName(order)));
        }

        Assert.False(ShowsPart(page, "OLD REPORT"));
        Assert.True(Shows(page, "Deciat"));

        window.Close();
    }

    [AvaloniaFact]
    public void AnUndermineRowShowsItsKindOnOneLineLikeTheOtherKinds()
    {
        var fixture = new Fixture
        {
            Snapshot = Fetched(Order(OrderKind.Defend, "Deciat"), Order(OrderKind.Acquire, "Sol"), Order(OrderKind.Undermine, "Ross 128")),
        };
        var (window, page) = Open(fixture);

        var defend = In<TextBlock>(page).First(block => block.Text == "Defend");
        var undermine = In<TextBlock>(page).First(block => block.Text == "Undermine");

        Assert.Equal(defend.Bounds.Height, undermine.Bounds.Height);
        Assert.NotNull(Tile(page, PowerplayPage.TakeName(fixture.Snapshot!.Orders[2])));

        using var frame = window.CaptureRenderedFrame()!;
        frame.SaveCapture("powerplay-undermine-row.png");
        window.Close();
    }

    [AvaloniaFact]
    public void TakeOnARowCallsTheToolAsTheCommanderWithTheRowsSystem()
    {
        var fixture = new Fixture();
        var (window, page) = Open(fixture);

        Press(Tile(page, PowerplayPage.TakeName(fixture.Snapshot!.Orders[1]))!);

        var taken = fixture.OrderStore.Taken("F2843", Me, PowerplayCapability.CycleStart(Now));

        Assert.Equal("Wolf 359", taken?.System);
        Assert.Contains(fixture.Invoked, call => call.Tool == PowerplayCapability.TakeOrderTool && call.Caller == ToolCaller.Commander && call.Succeeded);
        Assert.NotNull(Tile(page, PowerplayPage.NextOrderName));
        Assert.NotNull(Tile(page, PowerplayPage.DropOrderName));
        Assert.Null(Tile(page, PowerplayPage.TakeTopName));
        Assert.True(Shows(page, "TAKEN"));

        window.Close();
    }

    [AvaloniaFact]
    public void TakeTheTopOrderTakesTheTopOrderWithNoSystem()
    {
        var fixture = new Fixture();
        var (window, page) = Open(fixture);

        Press(Tile(page, PowerplayPage.TakeTopName)!);

        Assert.Equal("Deciat", fixture.OrderStore.Taken("F2843", Me, PowerplayCapability.CycleStart(Now))?.System);
        Assert.Contains(fixture.Invoked, call => call.Tool == PowerplayCapability.TakeOrderTool && call.Caller == ToolCaller.Commander);

        window.Close();
    }

    [AvaloniaFact]
    public void NextOrderAndDropTheOrderCallTheirTools()
    {
        var fixture = new Fixture();
        var (window, page) = Open(fixture);

        Press(Tile(page, PowerplayPage.TakeTopName)!);
        Press(Tile(page, PowerplayPage.NextOrderName)!);

        Assert.Equal("Wolf 359", fixture.OrderStore.Taken("F2843", Me, PowerplayCapability.CycleStart(Now))?.System);

        Press(Tile(page, PowerplayPage.DropOrderName)!);

        Assert.Null(fixture.OrderStore.Taken("F2843", Me, PowerplayCapability.CycleStart(Now)));
        Assert.NotNull(Tile(page, PowerplayPage.TakeTopName));
        Assert.Contains(fixture.Invoked, call => call.Tool == PowerplayCapability.NextOrderTool && call.Caller == ToolCaller.Commander);
        Assert.Contains(fixture.Invoked, call => call.Tool == PowerplayCapability.DropOrderTool && call.Caller == ToolCaller.Commander);

        window.Close();
    }

    [AvaloniaFact]
    public void AnOrderTakenThatIsNoLongerRankedKeepsItsSlabWithTheGreyLine()
    {
        var fixture = new Fixture();

        fixture.OrderStore.Take("F2843", new TakenOrder(Me, OrderKind.Contest, "Lave", 4, Now.AddHours(-1), PowerplayCapability.CycleStart(Now)));

        var (window, page) = Open(fixture);

        Assert.True(Shows(page, PowerplayModel.NotAmongOrdersText));
        Assert.True(Shows(page, "Lave"));
        Assert.NotNull(Tile(page, PowerplayPage.DropOrderName));

        window.Close();
    }

    [AvaloniaFact]
    public void ANotPledgedCommanderSeesOnlyTheNotPledgedLine()
    {
        var fixture = new Fixture
        {
            State = JournalScript.Commander("F2843", "Kade Orrin"),
        };
        var (window, page) = Open(fixture);

        Assert.True(Shows(page, PowerplayModel.NotPledgedText));
        Assert.Empty(In<Segment>(page));

        window.Close();
    }

    [AvaloniaFact]
    public void NothingFetchedYetSaysSoAndAFetchInProgressShowsTheWaitMark()
    {
        var fixture = new Fixture
        {
            Snapshot = new PowerplayOrdersSnapshot("F2843", Me, null, [], [], null, [], null, null, null),
        };
        var (window, page) = Open(fixture);

        Assert.Contains(In<WaitingState>(page), mark => mark.Name == PowerplayPage.WaitingName);
        Assert.True(Shows(page, PowerplayModel.FetchingText(Me)));

        window.Close();

        fixture.Snapshot = null;
        (window, page) = Open(fixture);

        Assert.True(Shows(page, PowerplayModel.NothingFetchedText(Me)));
        Assert.Empty(In<WaitingState>(page));

        window.Close();
    }

    [AvaloniaFact]
    public void AFailedFetchIsAWarningNoticeWithTheReasonAndTheOlderOrdersUnderIt()
    {
        var fixture = new Fixture();

        fixture.Snapshot = fixture.Snapshot! with { Failure = "HTTP 503", FailedAt = Now.AddMinutes(-5) };

        var (window, page) = Open(fixture);
        var notice = In<Notice>(page).Single(each => each.Name == PowerplayPage.NoticeName);

        Assert.Equal(PowerplayModel.FailedLabel, notice.Label);
        Assert.Equal("HTTP 503", notice.Detail);
        Assert.NotNull(Tile(page, PowerplayPage.TakeTopName));

        window.Close();
    }

    [AvaloniaFact]
    public void NoOrdersSaysSoAndOffersNoTile()
    {
        var fixture = new Fixture { Snapshot = Fetched() };
        var (window, page) = Open(fixture);

        Assert.True(Shows(page, PowerplayModel.NoOrdersText(Me)));
        Assert.Null(Tile(page, PowerplayPage.TakeTopName));

        window.Close();
    }

    [AvaloniaFact]
    public void TheAssignmentsSectionListsTheRowsAndNothingOnItReadsOrFetches()
    {
        var fixture = new Fixture();
        var cycle = PowerplayCapability.CycleStart(Now);

        fixture.Assignments.Record("F2843", cycle, new PowerplayAssignment(1, "bounty-hunting", PowerplayTarget.Undermining, null, 5_000_000, 1_250_000, Now.AddHours(-1)));
        fixture.Assignments.Record("F2843", cycle, new PowerplayAssignment(2, PowerplayAssignmentStore.Other, null, "Sol", 400, 120, Now.AddHours(-1)));

        var (window, page) = Open(fixture);

        Assert.True(page.OpenSectionById("ASSIGNMENTS"));
        Dispatcher.UIThread.RunJobs();

        Assert.True(Shows(page, "1,250,000 OF 5,000,000 CR"));
        Assert.True(Shows(page, "120 OF 400"));
        Assert.True(Shows(page, PowerplayModel.OtherActivityText));
        Assert.True(Shows(page, "in undermining systems"));
        Assert.True(Shows(page, PowerplayModel.AssignmentsPhrase));
        Assert.DoesNotContain(In<Button>(page), button => button.Name is { } name && name.StartsWith("PowerplayTake", StringComparison.Ordinal));
        Assert.Empty(fixture.Invoked);

        window.Close();
    }

    [AvaloniaFact]
    public void NoAssignmentsReadThisCycleSaysHowToReadThem()
    {
        var fixture = new Fixture();
        var (window, page) = Open(fixture);

        page.OpenSectionById("ASSIGNMENTS");
        Dispatcher.UIThread.RunJobs();

        Assert.True(Shows(page, PowerplayModel.NoAssignmentsText));

        window.Close();
    }

    [AvaloniaFact]
    public void OnTheBigPanelEveryPressedItemIs44PixelsHigh()
    {
        var fixture = new Fixture();
        var (window, page) = Open(fixture, headset: true);

        Press(Tile(page, PowerplayPage.TakeTopName)!);

        var tiles = In<Button>(page).Where(button => button.IsVisible).ToList();

        Assert.NotEmpty(tiles);
        Assert.All(tiles, tile => Assert.True(tile.Bounds.Height >= TypeScale.MinimumTarget - 0.5, $"{tile.Name} is {tile.Bounds.Height}"));
        Assert.All(In<Segment>(page), segment => Assert.True(segment.Bounds.Height >= TypeScale.MinimumTarget - 0.5));

        window.Close();
    }
}
