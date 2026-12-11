using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Panel;
using D47.App.Theming;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core;
using D47.Core.Configuration;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>Commander › Ledgers › Guardian logs: the decoded logs, the last site approached and the nearest sites (#2829).</summary>
public sealed class TheGuardianLogsPageKeepsRamTahsLogsTests
{
    private const string Fid = "F735466";

    private const string RuinsMission =
        """{"timestamp":"2026-12-11T09:00:02Z","event":"MissionAccepted","Name":"Mission_TheDead","MissionID":1}""";

    private const string LogsMission =
        """{"timestamp":"2026-12-11T09:00:03Z","event":"MissionAccepted","Name":"Mission_TheDead_002","MissionID":2}""";

    private const string AtTheRuins =
        """{"timestamp":"2026-12-11T09:10:00Z","event":"FSDJump","StarSystem":"Synuefe XR-H d11-102","SystemAddress":3515254557027,"StarPos":[357.34375,-49.34375,-74.75]}""";

    private const string RuinApproached =
        """{"timestamp":"2026-12-11T09:20:00Z","event":"ApproachSettlement","Name":"$Ancient:#index=1;","SystemAddress":3515254557027,"BodyName":"Synuefe XR-H d11-102 1 b","Latitude":-46.5769,"Longitude":133.9851}""";

    private const string StructureApproached =
        """{"timestamp":"2026-12-11T09:30:00Z","event":"ApproachSettlement","Name":"$Ancient_Tiny_002:#index=1;","SystemAddress":18515739820,"BodyName":"HD 62755 10 b","Latitude":31.068,"Longitude":130.9747}""";

    private static readonly GuardianLogName Biology1 = new(GuardianSiteKind.Ruin, "Biology", 1);

    private static GuardianLogStore Store(IFileSystem? files = null) =>
        new("guardian-logs.json", files ?? new MemoryFileSystem(), NullLogger<GuardianLogStore>.Instance);

    private static GuardianLogStore PartlyDecoded()
    {
        var store = Store();

        foreach (var (kind, category, numbers) in new (GuardianSiteKind, string, int[])[]
        {
            (GuardianSiteKind.Ruin, "Biology", [1, 2, 3, 4, 5, 6, 7]),
            (GuardianSiteKind.Ruin, "Culture", [1, 2, 3, 4, 6]),
            (GuardianSiteKind.Ruin, "History", [1, 2, 3, 4, 5, 6, 7, 9]),
            (GuardianSiteKind.Ruin, "Language", [1, 2, 3, 4, 5, 6]),
            (GuardianSiteKind.Ruin, "Technology", [1, 2, 3, 4, 5, 7]),
            (GuardianSiteKind.Structure, "Technology", [11, 12, 13]),
            (GuardianSiteKind.Structure, "Thargoid", [1, 2]),
            (GuardianSiteKind.Structure, "Civil War", [6]),
        })
        {
            Assert.All(numbers, number => Assert.True(store.Mark(Fid, new GuardianLogName(kind, category, number), decoded: true)));
        }

        return store;
    }

    private static PanelView Desktop(Func<CommanderGameState?> state, GuardianLogStore store)
    {
        var view = new PanelView { DataContext = new PanelViewModel() };
        view.EnableCopy(new RecordingClipboard());
        view.EnableChecklist(TestSurface.Checklists(TestSurface.MemoryFolder("d47-guardian-logs-page-tests")));
        view.EnableMissions(state, () => DateTimeOffset.UnixEpoch);
        view.EnableCombatStats(state, () => HistoryState.Done, () => DateTimeOffset.UnixEpoch);
        view.EnableCredits(state, () => HistoryState.Done, () => DateTimeOffset.UnixEpoch);
        view.EnableCodex(state, () => HistoryState.Done, () => DateTimeOffset.UnixEpoch);
        view.EnableGuardianLogs(state, store);
        view.EnableScreenshots(state, new ScreenshotSet(new MemoryFileSystem(), "C:/Pictures/D47", "C:/d47/thumbnails"));
        view.EnableSession(state);

        return view;
    }

    private static PanelView BigPanel(CommanderGameState state, GuardianLogStore store)
    {
        var view = new PanelView { DataContext = new PanelViewModel() };
        view.Classes.Add("headset");
        view.EnableColumnArrangements(new ColumnArrangementMemory(
            new ViewStateStore(new AppPaths("memory"), new MemoryFileSystem(), NullLogger<ViewStateStore>.Instance), headset: true));
        new MiniPanelServices
        {
            Checklists = TestSurface.Checklists(TestSurface.MemoryFolder("d47-guardian-logs-headset-tests")),
            Clipboard = new RecordingClipboard(),
            GameState = () => state,
            HistoryState = () => HistoryState.Done,
            GuardianLogs = store,
            Screenshots = new ScreenshotSet(new MemoryFileSystem(), "C:/Pictures/D47", "C:/d47/thumbnails"),
        }.Furnish(view);

        return view;
    }

    private static Window Show(Control content, double width = 1280, double height = 900)
    {
        var window = new Window
        {
            Content = content,
            Width = width,
            Height = height,
            Background = (IBrush)Application.Current!.Resources[ThemeManager.BgKey]!,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        return window;
    }

    private static Window OpenPage(PanelView view, double width = 1280, double height = 900)
    {
        var window = Show(view, width, height);
        view.Tab = PanelTab.Commander;
        view.Nav.SelectRoot(PanelTab.Commander, LedgersPage.RootKey);
        Assert.True(view.Nav.Show(GuardianLogsPage.PageKey));
        Dispatcher.UIThread.RunJobs();

        return window;
    }

    private static CommanderGameState Commander(params string[] lines) => JournalScript.Commander(Fid, "John Deparagon", lines);

    private static IEnumerable<T> In<T>(Visual root) where T : Visual => root.GetVisualDescendants().OfType<T>();

    private static string Said(TextBlock block) => block.Inlines is { Count: > 0 } inlines ? inlines.Text ?? string.Empty : block.Text ?? string.Empty;

    private static bool Shows(Visual root, string text) => In<TextBlock>(root).Any(block => Said(block) == text);

    private static List<CheckBox> Tiles(Visual page, string section) =>
        [.. In<CheckBox>(page).Where(tile => tile.Tag is (string named, GuardianLogName _) && named == section)];

    private static CheckBox Tile(Visual page, string section, GuardianLogName log) =>
        Tiles(page, section).Single(tile => tile.Tag is (string _, GuardianLogName named) && named == log);

    private static Segment Kinds(Visual page) => In<Segment>(page).Single(segment => segment.Name == "GuardianLogKinds");

    private static void Choose(Visual page, int section)
    {
        In<RadioButton>(Kinds(page)).ElementAt(section).IsChecked = true;
        Dispatcher.UIThread.RunJobs();
    }

    private static void Toggle(CheckBox tile)
    {
        tile.IsChecked = tile.IsChecked != true;
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task Say(GuardianLogStore store, string arguments)
    {
        var registry = CapabilityRegistry.Build(
            [GuardianLogsCapability.Create(store, () => Fid, () => default, () => null, () => null)]);

        var result = await registry.InvokeAsync(
            GuardianLogsCapability.MarkTool, ToolArguments.FromJson(arguments), TestContext.Current.CancellationToken);

        Assert.False(result.IsError);
    }

    [AvaloniaFact]
    public async Task TickingALogWritesTheRecordTheSpokenMarkWritesAndUntickingRemovesIt()
    {
        using var look = AppLook.Put();
        var (ticked, said) = (new MemoryFileSystem(), new MemoryFileSystem());
        var (page, spoken) = (Store(ticked), Store(said));
        var view = new GuardianLogsPage(() => Commander(), page);
        var window = Show(view);

        Toggle(Tile(view, "Biology", Biology1));
        await Say(spoken, """{"category":"Biology","number":1}""");

        Assert.Equal([Biology1], page.Decoded(Fid));
        Assert.Equal(said.ReadText("guardian-logs.json"), ticked.ReadText("guardian-logs.json"));

        Toggle(Tile(view, "Biology", Biology1));
        await Say(spoken, """{"category":"Biology","number":1,"decoded":false}""");

        Assert.Empty(page.Decoded(Fid));
        Assert.Equal(said.ReadText("guardian-logs.json"), ticked.ReadText("guardian-logs.json"));

        window.Close();
    }

    [AvaloniaFact]
    public void EveryCountFollowsATick()
    {
        using var look = AppLook.Put();
        var view = new GuardianLogsPage(() => Commander(AtTheRuins, RuinApproached), Store());
        var window = Show(view);
        var history8 = new GuardianLogName(GuardianSiteKind.Ruin, "History", 8);

        Assert.True(Shows(view, "✓ 0 of 101"));
        Assert.True(Shows(view, "9 OF ITS 9 LOGS REMAIN"));

        Toggle(Tile(view, GuardianLogsPage.LastSiteTitle, history8));

        Assert.True(Shows(view, "✓ 1 of 101"));
        Assert.True(Shows(view, "100"));
        Assert.Equal("1 of 101 decoded", Kinds(view).Statuses[0]!.Text);
        Assert.True(Shows(view, "8 OF ITS 9 LOGS REMAIN"));
        Assert.True(Shows(view, "✓ 1 DECODED"));
        Assert.True(Shows(view, "20 REMAIN"));
        Assert.True(Tile(view, "History", history8).IsChecked);
        Assert.Contains(In<TextBlock>(view), block => Said(block).StartsWith("8 · History 9, History 10, ", StringComparison.Ordinal));
        Assert.DoesNotContain(In<TextBlock>(view), block => Said(block).Contains(" History 8,", StringComparison.Ordinal));

        window.Close();
    }

    [AvaloniaFact]
    public void ALogMarkedByVoiceShowsAtTheNextTick()
    {
        using var look = AppLook.Put();
        var state = Commander();
        var store = Store();
        var view = new GuardianLogsPage(() => state, store);
        var window = Show(view);

        Assert.False(view.Tick());

        store.Mark(Fid, Biology1, decoded: true);

        Assert.True(view.Tick());
        Assert.True(Tile(view, "Biology", Biology1).IsChecked);
        Assert.False(view.Tick());

        window.Close();
    }

    [AvaloniaFact]
    public void ThePageDoesNotRedrawWhileNothingChanges()
    {
        using var look = AppLook.Put();
        var state = Commander(RuinsMission, LogsMission, AtTheRuins, RuinApproached, StructureApproached);
        var view = new GuardianLogsPage(() => state, PartlyDecoded());
        var window = Show(view);

        view.Tick();

        Assert.False(view.Tick());
        Assert.False(view.Tick());

        window.Close();
    }

    [AvaloniaFact]
    public void ATickFarDownThePageLeavesItWhereItWasScrolled()
    {
        using var look = AppLook.Put();
        var view = new GuardianLogsPage(() => Commander(AtTheRuins, RuinApproached), PartlyDecoded());
        var scroll = new ScrollViewer { Content = view };
        var window = Show(scroll);
        var log = new GuardianLogName(GuardianSiteKind.Ruin, "Technology", 18);

        scroll.Offset = new Vector(0, Tile(view, "Technology", log).TranslatePoint(default, view)!.Value.Y - 400);
        Dispatcher.UIThread.RunJobs();
        var before = scroll.Offset.Y;
        var at = Tile(view, "Technology", log).TranslatePoint(new Point(20, 20), window)!.Value;
        window.MouseDown(at, MouseButton.Left);
        window.MouseUp(at, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        Assert.InRange(at.Y, 0, window.Height);
        Assert.True(before > 0);
        Assert.True(Tile(view, "Technology", log).IsChecked);
        Assert.Equal(before, scroll.Offset.Y);

        window.Close();
    }

    [AvaloniaFact]
    public void ThePageOpensOnTheSectionWhoseMissionIsLive()
    {
        using var look = AppLook.Put();

        foreach (var (lines, section) in new (string[], int)[]
        {
            ([], 0),
            ([RuinsMission], 0),
            ([LogsMission], 1),
            ([RuinsMission, LogsMission], 0),
        })
        {
            var window = Show(new GuardianLogsPage(() => Commander(lines), Store()));

            Assert.Equal(section, Kinds(window).SelectedIndex);

            window.Close();
        }
    }

    [AvaloniaFact]
    public void TheMissionSlabSaysLiveOnlyForTheSectionsOwnMission()
    {
        using var look = AppLook.Put();
        var window = Show(new GuardianLogsPage(() => Commander(LogsMission), Store()));

        Assert.True(Shows(window, "RAM TAH'S LOGS MISSION"));
        Assert.True(Shows(window, "LIVE"));

        Choose(window, 0);

        Assert.True(Shows(window, "RAM TAH'S RUINS MISSION"));
        Assert.True(Shows(window, "Not live"));

        window.Close();
    }

    [AvaloniaFact]
    public void EachSectionListsItsCategoriesInOrderWithEveryLog()
    {
        using var look = AppLook.Put();
        var window = Show(new GuardianLogsPage(() => Commander(), Store()));

        foreach (var kind in new[] { GuardianSiteKind.Ruin, GuardianSiteKind.Structure })
        {
            Choose(window, (int)kind);

            Assert.Equal(
                GuardianLogs.InOrder(GuardianLogs.All.Where(log => log.Kind == kind)).Select(GuardianLogName.Of),
                In<CheckBox>(window).Where(tile => tile.Tag is (string, GuardianLogName)).Select(tile => (((string, GuardianLogName))tile.Tag!).Item2));
        }

        window.Close();
    }

    [AvaloniaFact]
    public void OnlyWhatRemainsHidesDecodedLogsFromTheCategoriesAndLeavesTheLastSiteWhole()
    {
        using var look = AppLook.Put();
        var store = PartlyDecoded();

        foreach (var log in GuardianLogs.All.Where(log => log.Kind == GuardianSiteKind.Ruin && log.Category == "Biology"))
        {
            store.Mark(Fid, GuardianLogName.Of(log), decoded: true);
        }

        var view = new GuardianLogsPage(() => Commander(AtTheRuins, RuinApproached), store);
        var window = Show(view);

        Assert.Equal(19, Tiles(view, "Biology").Count);

        Toggle((CheckBox)view.BarTool!);

        Assert.Empty(Tiles(view, "Biology"));
        Assert.True(Shows(view, "Every Biology log is decoded."));
        Assert.Equal(13, Tiles(view, "History").Count);
        Assert.All(Tiles(view, "History"), tile => Assert.False(tile.IsChecked));
        Assert.Equal(9, Tiles(view, GuardianLogsPage.LastSiteTitle).Count);

        window.Content = null;
        Dispatcher.UIThread.RunJobs();
        window.Content = view;
        Dispatcher.UIThread.RunJobs();

        Assert.False(((CheckBox)view.BarTool!).IsChecked);
        Assert.Equal(19, Tiles(view, "Biology").Count);

        window.Close();
    }

    [AvaloniaFact]
    public void TheLastSiteIsTheLastOfTheSectionsOwnKind()
    {
        using var look = AppLook.Put();
        var view = new GuardianLogsPage(() => Commander(AtTheRuins, RuinApproached, StructureApproached), Store());
        var window = Show(view);

        Assert.True(Shows(view, "Body 1 b · Beta ruin"));

        Choose(view, 1);

        Assert.True(Shows(view, "HD 62755"));
        Assert.True(Shows(view, "Body 10 b · Crossroads structure"));
        Assert.Equal(2, Tiles(view, GuardianLogsPage.LastSiteTitle).Count);

        window.Close();
    }

    [AvaloniaFact]
    public void WithNoSiteApproachedALineSaysTheNextOneShows()
    {
        using var look = AppLook.Put();
        var view = new GuardianLogsPage(() => Commander(RuinApproached), Store());
        var window = Show(view);

        Choose(view, 1);

        Assert.True(Shows(
            view, "No Guardian structure approached yet. The next one you reach shows here with the logs its obelisks give."));
        Assert.DoesNotContain(In<TextBlock>(view), block => Said(block).Contains("OF ITS", StringComparison.Ordinal));

        window.Close();
    }

    [AvaloniaFact]
    public void ASiteD47HasNoRecordOfSaysSoAndHasNoTiles()
    {
        using var look = AppLook.Put();
        var elsewhere = RuinApproached.Replace("-46.5769", "10", StringComparison.Ordinal);
        var view = new GuardianLogsPage(() => Commander(AtTheRuins, elsewhere), Store());
        var window = Show(view);

        Assert.True(Shows(view, "Body 1 b · Guardian ruin"));
        Assert.True(Shows(view, GuardianLogsPage.UnknownSiteText));
        Assert.Empty(Tiles(view, GuardianLogsPage.LastSiteTitle));

        window.Close();
    }

    [AvaloniaFact]
    public void TheNearestTableListsFiveSitesNearestFirstWithEveryLogNeeded()
    {
        using var look = AppLook.Put();
        var view = new GuardianLogsPage(() => Commander(AtTheRuins), Store());
        var window = Show(view);

        Assert.Equal(5, In<TextBlock>(view).Count(block => Said(block).EndsWith(" LY", StringComparison.Ordinal)));
        Assert.True(Shows(view, "0.0 LY"));
        Assert.True(Shows(
            view,
            "9 · History 8, History 9, History 10, History 11, History 13, Language 10, Language 12, Technology 8, Technology 9"));

        window.Close();
    }

    [AvaloniaFact]
    public void TheNearestTableGivesWayToALineWhenThereIsNothingToList()
    {
        using var look = AppLook.Put();
        var nowhere = new GuardianLogsPage(() => Commander(), Store());
        var window = Show(nowhere);

        Assert.True(Shows(nowhere, GuardianLogsPage.NoPositionText));
        window.Close();

        var store = Store();

        foreach (var log in GuardianLogs.All.Where(log => log.Kind == GuardianSiteKind.Ruin))
        {
            store.Mark(Fid, GuardianLogName.Of(log), decoded: true);
        }

        var done = new GuardianLogsPage(() => Commander(AtTheRuins), store);
        window = Show(done);

        Assert.True(Shows(done, "Every ruin log is decoded."));
        window.Close();
    }

    [AvaloniaFact]
    public void ARecordThatCannotBeSavedLeavesTheTileAsItWasAndSaysSo()
    {
        using var look = AppLook.Put();
        var files = new MemoryFileSystem();
        files.WriteText("guardian-logs.json", "not json");
        var store = Store(files);
        store.Load();
        var view = new GuardianLogsPage(() => Commander(), store);
        var window = Show(view);

        Toggle(Tile(view, "Biology", Biology1));

        Assert.False(Tile(view, "Biology", Biology1).IsChecked);
        Assert.Equal(GuardianLogsPage.NotSavedText, In<Notice>(view).Single().Text);

        window.Close();
    }

    [AvaloniaFact]
    public void WithNoCommanderThePageSaysSoAndHasNothingToTick()
    {
        using var look = AppLook.Put();
        CommanderGameState? state = null;
        var view = new GuardianLogsPage(() => state, Store());
        var window = Show(view);

        Assert.True(Shows(view, GuardianLogsPage.NoCommanderText));
        Assert.Empty(In<CheckBox>(view));
        Assert.False(((CheckBox)view.BarTool!).IsEnabled);

        state = Commander(LogsMission);

        Assert.True(view.Tick());
        Assert.Equal(1, Kinds(view).SelectedIndex);
        Assert.True(((CheckBox)view.BarTool!).IsEnabled);

        window.Close();
    }

    [AvaloniaFact]
    public void ATickFromTheKeyboardKeepsTheFocusOnTheLog()
    {
        using var look = AppLook.Put();
        var view = new GuardianLogsPage(() => Commander(), Store());
        var window = Show(view);

        Tile(view, "Biology", Biology1).Focus(NavigationMethod.Tab);
        window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
        window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        var tile = Tile(view, "Biology", Biology1);

        Assert.True(tile.IsChecked);
        Assert.True(tile.IsFocused);

        window.Close();
    }

    [AvaloniaFact]
    public void ThePageIsALedgerBetweenCodexAndScreenshotsWithItsToolOnTheTitleLine()
    {
        using var look = AppLook.Put();
        var state = Commander(RuinsMission, AtTheRuins, RuinApproached);
        var view = Desktop(() => state, PartlyDecoded());
        var window = OpenPage(view, 1440, 1100);

        Assert.Equal(
            ["This session", "Combat stats", "Credits", "Codex", "Guardian logs", "Screenshots"],
            view.Nav.PagesOf(LedgersPage.RootKey).Select(page => page.Word));
        Assert.True(Shows(view, GuardianLogsPage.SummaryText));
        Assert.Contains(In<CheckBox>(view), box => box.Content as string == GuardianLogsPage.OnlyRemainingLabel);
        Assert.Equal(
            1 + GuardianLogsPage.NearestListed,
            In<Button>(In<GuardianLogsPage>(view).Single()).Count(button => AutomationProperties.GetName(button) == CopyGlyph.Name));

        Capture(window, "guardian-logs-window.png");
        Scrolled(view, window, 900, "guardian-logs-window-scrolled.png");

        Choose(view, 1);
        Scrolled(view, window, 0, "guardian-logs-window-structures.png");

        window.Close();
    }

    [AvaloniaFact]
    public void TheBigPanelDrawsTheSamePageWithNoStatusLines()
    {
        using var look = AppLook.Put();
        var view = BigPanel(Commander(RuinsMission, AtTheRuins, RuinApproached), PartlyDecoded());
        var window = OpenPage(view, 1024, 1024);

        Assert.Empty(Kinds(view).Statuses);
        Assert.Equal(TypeScale.MinimumTarget, Kinds(view).Bounds.Height);
        Assert.Equal(9, Tiles(view, GuardianLogsPage.LastSiteTitle).Count);
        Assert.Equal(GuardianLogsPage.NearestListed, In<TextBlock>(view).Count(block => Said(block).EndsWith(" LY", StringComparison.Ordinal)));

        Capture(window, "guardian-logs-big-panel.png");
        Scrolled(view, window, 700, "guardian-logs-big-panel-scrolled.png");

        window.Close();
    }

    private static void Scrolled(PanelView view, Window window, double to, string capture)
    {
        var scroll = In<GuardianLogsPage>(view).Single().GetVisualAncestors().OfType<ScrollViewer>().First();
        scroll.Offset = new Vector(0, to);
        Dispatcher.UIThread.RunJobs();
        Capture(window, capture);
    }

    private static void Capture(Window window, string name)
    {
        if (TestSurface.CapturesWanted)
        {
            using var frame = window.CaptureRenderedFrame()!;
            frame.SaveCapture(name);
        }
    }
}
