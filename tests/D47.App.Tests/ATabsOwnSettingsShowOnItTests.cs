using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Panel;
using D47.App.Settings;
using D47.Core.Storage;
using D47.Core;
using D47.Core.Capabilities.Builtin;
using D47.Core.Checklists;
using D47.Core.Configuration;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Ships;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>
/// A tab's own settings, drawn from its <see cref="SettingsLayout"/> tab place (#218): the strip
/// SettingsView draws in place mode, and where it lands on Commander › Assets › Ships, Astrometrics › Community Goal
/// and Adventures.
/// </summary>
public class ATabsOwnSettingsShowOnItTests
{
    private static (SettingsView View, Window Window) OpenStrip(
        SettingsService settings, ViewStateStore viewState, AppPaths paths, string tabPlaceId, double width = 400)
    {
        var view = new SettingsView();
        view.Attach(settings, viewState, tabPlaceId: tabPlaceId);

        var window = new Window { Content = view, Width = width, Height = 400 };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        return (view, window);
    }

    [Trait("Category", "Integration")]
    [AvaloniaFact]
    public void TheFleetShipsStripDrawsWhatIsFittedAndHullPictures()
    {
        var (settings, viewState, paths) = TestSurface.Create();
        var (view, window) = OpenStrip(settings, viewState, paths, "fleet-ships");

        var texts = view.GetVisualDescendants().OfType<TextBlock>()
            .Select(block => block.Text)
            .ToList();

        Assert.Contains("What is fitted, remembered", texts);
        Assert.Contains("Hull pictures", texts);

        Assert.Contains(
            view.GetVisualDescendants().OfType<Button>(),
            button => (button.Content as string) == "Rescan my journals");

        window.Close();
    }

    /// <summary>The captain and tower's names and voices are on Commander › Assets › Carrier, not the settings window (#305).</summary>
    [Trait("Category", "Integration")]
    [AvaloniaFact]
    public void TheFleetCarrierStripDrawsTheNamesAndVoices()
    {
        var (settings, viewState, paths) = TestSurface.Create();
        var (view, window) = OpenStrip(settings, viewState, paths, "fleet-carrier");

        var texts = view.GetVisualDescendants().OfType<TextBlock>()
            .Select(block => block.Text)
            .ToList();

        Assert.Contains("Captain name", texts);
        Assert.Contains("Carrier captain voice", texts);
        Assert.Contains("Tower name", texts);
        Assert.Contains("Carrier tower voice", texts);

        window.Close();
    }

    /// <summary>No nav, no page-top strip, no card header, no width floor — at any width.</summary>
    [Trait("Category", "Integration")]
    [AvaloniaTheory]
    [InlineData(300)]
    [InlineData(1400)]
    public void TheStripHasNoNavAndNoWidthFloorAtAnyWidth(double width)
    {
        var (settings, viewState, paths) = TestSurface.Create();
        var (view, window) = OpenStrip(settings, viewState, paths, "fleet-ships", width);

        var nav = (Control)view.GetVisualDescendants().First(c => c.Name == "Nav");
        var root = (Grid)view.GetVisualDescendants().First(c => c.Name == "Root");

        Assert.False(nav.IsVisible);
        Assert.Equal(0, root.ColumnDefinitions[0].Width.Value);
        Assert.Equal(0, root.MinWidth);

        window.Close();
    }

    /// <summary>An open strip at the narrowest a pane can be fits it, with no sideways scrolling.</summary>
    [Trait("Category", "Integration")]
    [AvaloniaFact]
    public void AnOpenStripAtTheNarrowestPaneDoesNotScrollSideways()
    {
        var (settings, viewState, paths) = TestSurface.Create();

        viewState.Save(viewState.Load().With("fleet-ships", expanded: true));

        var (view, window) = OpenStrip(settings, viewState, paths, "fleet-ships", DrillView.MinimumPaneWidth);

        var scroller = (ScrollViewer)view.GetVisualDescendants().First(c => c.Name == "Scroller");

        Assert.Equal(ScrollBarVisibility.Disabled, scroller.HorizontalScrollBarVisibility);
        Assert.True(scroller.Extent.Width <= scroller.Viewport.Width);

        window.Close();
    }

    /// <summary>An open strip taller than half the page is drawn at its full height, inside the page's scroll.</summary>
    [Trait("Category", "Integration")]
    [AvaloniaFact]
    public void AnOpenStripTallerThanHalfThePageIsDrawnWholeInsideTheScroll()
    {
        var surface = new Panel.AdventureSurface(
            new D47.Core.Adventures.AdventureBook(
                new D47.Core.Adventures.AdventureStore(
                    Path.Combine(TempFolders.Create("d47-tab-settings-strip-tests"), "adventures.json"),
                    new D47.Core.Storage.DiskFileSystem(),
                    NullLogger<D47.Core.Adventures.AdventureStore>.Instance),
                NullLogger<D47.Core.Adventures.AdventureBook>.Instance),
            new D47.Core.Adventures.AdventureGenerator(
                () => null, () => null, () => null, () => null, () => null, () => null,
                () => null, () => null, null, null, NullLogger.Instance),
            () => null,
            () => null,
            () => DateTimeOffset.UtcNow,
            _ => { },
            () => false,
            () => null,
            () => { });

        var panel = new PanelView { DataContext = new PanelViewModel() };
        var marker = new Border { Name = "StripMarker", Height = 1000 };

        panel.EnableAdventures(surface, settingsStrip: () => marker);

        var window = new Window { Content = panel, Width = 900, Height = 700 };
        window.Show();

        panel.Tab = PanelTab.Stories;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1000, marker.Bounds.Height);
        Assert.Contains(marker.GetVisualAncestors(), c => c is ScrollViewer);

        window.Close();
    }

    /// <summary>A strip inside a page's scroll has no scroll bar of its own, and opening it brings the page to the top.</summary>
    [Trait("Category", "Integration")]
    [AvaloniaFact]
    public void AStripInAPagesScrollOpensAtTheTopWithNoScrollOfItsOwn()
    {
        var (settings, viewState, _) = TestSurface.Create();
        var strip = new SettingsView();
        strip.Attach(settings, viewState, tabPlaceId: "adventures");

        var page = new ScrollViewer { Content = new Border { Child = new Border { Height = 3000 } }.WithStripAbove(strip) };
        var window = new Window { Content = page, Width = 600, Height = 400 };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var own = (ScrollViewer)strip.GetVisualDescendants().First(c => c.Name == "Scroller");

        Assert.Equal(ScrollBarVisibility.Disabled, own.VerticalScrollBarVisibility);

        page.Offset = new Avalonia.Vector(0, 500);
        Dispatcher.UIThread.RunJobs();

        ((Button)strip.BarTool!).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(0, page.Offset.Y);

        window.Close();
    }

    [Trait("Category", "Integration")]
    [AvaloniaFact]
    public void TheStripIsClosedByDefaultAndOpensOnClick()
    {
        var (settings, viewState, paths) = TestSurface.Create();
        var (view, window) = OpenStrip(settings, viewState, paths, "adventures");

        var strip = (StackPanel)view.GetVisualDescendants().First(c => c.Name == SettingsView.TabStripName);
        var content = (StackPanel)strip.Children[0];
        var header = (Button)view.BarTool!;

        Assert.False(content.IsVisible);

        header.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.True(content.IsVisible);
        Assert.StartsWith("▾ SETTINGS ", header.Content as string, StringComparison.Ordinal);

        window.Close();
    }

    /// <summary>A strip left open is open after the panel is rebuilt.</summary>
    [Trait("Category", "Integration")]
    [AvaloniaFact]
    public void AStripLeftOpenStaysOpenOnTheNextInstance()
    {
        var (settings, viewState, paths) = TestSurface.Create();

        viewState.Save(viewState.Load().With("adventures", expanded: true));

        var (view, window) = OpenStrip(settings, viewState, paths, "adventures");

        var strip = (StackPanel)view.GetVisualDescendants().First(c => c.Name == SettingsView.TabStripName);
        var content = (StackPanel)strip.Children[0];

        Assert.True(content.IsVisible);

        window.Close();
    }

    /// <summary>The strip's rows sit at the top of the page's scroll, under its head (#954).</summary>
    [Trait("Category", "Integration")]
    [AvaloniaFact]
    public void TheFleetShipsPageDrawsTheGivenStripAtTheTopOfItsScroll()
    {
        var root = TempFolders.Create("d47-tab-settings-strip-tests");

        var checklists = TestSurface.Checklists(root);

        var ships = TestSurface.ShipPlans(checklists, root, () => null);

        var panel = new PanelView { DataContext = new PanelViewModel() };
        var marker = new TextBlock { Name = "StripMarker", Text = "strip" };

        panel.EnableLoadout(ships, checklists, () => null, settingsStrip: () => marker);

        var window = new Window { Content = panel, Width = 900, Height = 700 };
        window.Show();

        panel.Nav.Show(PanelTabNames.AssetsRoot);
        Dispatcher.UIThread.RunJobs();

        Assert.Contains(marker.GetVisualAncestors(), c => c is ScrollViewer);
        Assert.Equal(0, marker.Bounds.Top);

        window.Close();
    }

    /// <summary>The Log File page shows the tile on the title line and docks nothing at the bottom (#954).</summary>
    [Trait("Category", "Integration")]
    [AvaloniaFact]
    public void TheLogFilePageHasItsSettingsTileOnTheTitleLine()
    {
        var (settings, viewState, paths) = TestSurface.Create();
        var strip = new SettingsView();
        strip.Attach(settings, viewState, tabPlaceId: "log-levels");

        var panel = new PanelView { DataContext = new PanelViewModel() };
        panel.EnableLog(() => strip);
        panel.Tab = PanelTab.Transcript;
        panel.Page = TranscriptPage.Log;

        var window = new Window { Content = panel, Width = 1000, Height = 700 };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var line = panel.FindControl<Control>("TitleLine")!;
        var tool = panel.FindControl<ContentControl>("PageTool")!;
        var holder = panel.FindControl<ContentControl>("LogSettingsStrip")!;

        Assert.Same(strip.BarTool, tool.Content);
        Assert.True(tool.IsVisible);
        Assert.True(line.IsVisible);
        Assert.Equal(Dock.Top, DockPanel.GetDock(holder));
        Assert.False(((StackPanel)strip.GetVisualDescendants().First(c => c.Name == SettingsView.TabStripName)).Children[0].IsVisible);

        ((Button)strip.BarTool!).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.True(((StackPanel)strip.GetVisualDescendants().First(c => c.Name == SettingsView.TabStripName)).Children[0].IsVisible);
        Assert.StartsWith("▾ SETTINGS ", ((Button)strip.BarTool!).Content as string, StringComparison.Ordinal);

        window.Close();
    }

    [Trait("Category", "Integration")]
    [AvaloniaFact]
    public void TheAdventuresPageDrawsTheGivenStrip()
    {
        var surface = new Panel.AdventureSurface(
            new D47.Core.Adventures.AdventureBook(
                new D47.Core.Adventures.AdventureStore(
                    Path.Combine(TempFolders.Create("d47-tab-settings-strip-tests"), "adventures.json"),
                    new D47.Core.Storage.DiskFileSystem(),
                    NullLogger<D47.Core.Adventures.AdventureStore>.Instance),
                NullLogger<D47.Core.Adventures.AdventureBook>.Instance),
            new D47.Core.Adventures.AdventureGenerator(
                () => null, () => null, () => null, () => null, () => null, () => null,
                () => null, () => null, null, null, NullLogger.Instance),
            () => null,
            () => null,
            () => DateTimeOffset.UtcNow,
            _ => { },
            () => false,
            () => null,
            () => { });

        var panel = new PanelView { DataContext = new PanelViewModel() };
        var marker = new TextBlock { Name = "StripMarker", Text = "strip" };

        panel.EnableAdventures(surface, settingsStrip: () => marker);

        var window = new Window { Content = panel, Width = 900, Height = 700 };
        window.Show();

        panel.Tab = PanelTab.Stories;
        Dispatcher.UIThread.RunJobs();

        Assert.Contains(panel.GetVisualDescendants(), c => c.Name == "StripMarker");

        window.Close();
    }

    /// <summary>Media › Music's strip draws the five music rows, the two hotkeys with their key slots (#2683).</summary>
    [Trait("Category", "Integration")]
    [AvaloniaFact]
    public void TheMediaMusicStripDrawsTheMusicRows()
    {
        var (settings, viewState, paths) = TestSurface.Create();
        var (view, window) = OpenStrip(settings, viewState, paths, "media-music", width: 900);

        view.ExpandTabStrip();
        Dispatcher.UIThread.RunJobs();

        var texts = view.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text).ToList();

        Assert.Contains("Download the D47 music library", texts);
        Assert.Contains("Audio player", texts);
        Assert.Contains("Thumbs down the playing track", texts);
        Assert.Contains("Music publish token", texts);

        window.SaveFrame("media-music-strip.png");
        window.Close();
    }

    /// <summary>Media › Music's tile counts the rows the strip draws: four without a publish token, five with one, following a change while open (#2697).</summary>
    [Trait("Category", "Integration")]
    [AvaloniaFact]
    public void TheMediaMusicTileCountsOnlyTheRowsDrawn()
    {
        var maintainer = false;
        var (settings, viewState, paths) = TestSurface.Create(musicMaintainer: () => maintainer, musicRejectCount: () => 0);
        var (view, window) = OpenStrip(settings, viewState, paths, "media-music", width: 900);

        Assert.Contains("SETTINGS 4", (string)((Button)view.BarTool!).Content!, StringComparison.Ordinal);

        maintainer = true;
        view.Refresh();
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("SETTINGS 5", (string)((Button)view.BarTool!).Content!, StringComparison.Ordinal);

        maintainer = false;
        view.Refresh();
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("SETTINGS 4", (string)((Button)view.BarTool!).Content!, StringComparison.Ordinal);

        window.Close();
    }

    /// <summary>Media › Movies' strip draws the push-to-talk row and no row for D47 speaking (#2673).</summary>
    [Trait("Category", "Integration")]
    [AvaloniaFact]
    public void TheMediaMoviesStripDrawsOnlyThePushToTalkRow()
    {
        var (settings, viewState, paths) = TestSurface.Create();
        var (view, window) = OpenStrip(settings, viewState, paths, "media-movies", width: 900);

        view.ExpandTabStrip();
        Dispatcher.UIThread.RunJobs();

        var texts = view.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text).ToList();

        Assert.Contains("Pause while you hold push-to-talk", texts);
        Assert.DoesNotContain(texts, text => text?.Contains("D47 speaks", StringComparison.OrdinalIgnoreCase) == true);

        window.Close();
    }

    /// <summary>Every SettingsTabPlace.RootKey is a root furnished on a tab.</summary>
    [AvaloniaFact]
    public void EveryTabPlaceRootKeyIsARootThisAppFurnishes()
    {
        var known = new[]
        {
            LoadoutPages.FleetRoot, LoadoutPages.CarrierRoot, AdventuresPage.RootKey,
            "checklist", PanelView.LogRoot, PanelView.ConversationRoot, MediaFurnishing.MusicRoot, MediaFurnishing.PodcastsRoot,
            MediaFurnishing.MoviesRoot,
        };

        foreach (var tab in SettingsLayout.Tabs)
        {
            Assert.Contains(tab.RootKey, known);
        }
    }

    /// <summary>The Checklist tab place draws no strip.</summary>
    [AvaloniaFact]
    public void TheChecklistTabPlaceHasNoStrip()
    {
        var tab = SettingsLayout.Tabs.First(t => t.RootKey == "checklist");

        Assert.False(tab.Strip);
    }
}
