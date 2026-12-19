using Avalonia.Controls;
using D47.Core.Storage;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Panel;
using D47.App.Theming;
using D47.Core;
using D47.Core.Adventures;
using D47.Core.Configuration;
using D47.Core.Interface;
using D47.Core.Stories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>The Catalogue sorts its cards by the sentence of tokens, says how many it shows, and remembers the sort.</summary>
[Trait("Category", "Integration")]
public class TheStoriesPageFiltersItsListTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 2, 20, 0, 0, TimeSpan.Zero);

    private static readonly string[] Genres =
    [
        "Whydunit", "Buddy Love", "Golden Fleece", "Whydunit", "Superhero", "Buddy Love",
        "Golden Fleece", "Whydunit", "Superhero", "Buddy Love", "Golden Fleece",
    ];

    private sealed record Page(Window Window, PanelView Panel, ViewStateStore Store);

    private static (AdventureSurface Surface, ViewStateStore Store) Build(AppPaths paths)
    {
        var cards = Genres
            .Select((genre, i) => StoryFixture.Story with
            {
                Id = $"story-{i}",
                Number = i,
                Title = $"Story {i}",
                Genre = genre,
            })
            .ToList();

        var catalog = new StoryCatalog(cards, () => [.. cards.Select(card => StoryFixture.Secret with { Id = card.Id })]);

        var book = new AdventureBook(
            new AdventureStore(Path.Combine(paths.Data, "adventures.json"), new DiskFileSystem(), NullLogger<AdventureStore>.Instance),
            NullLogger<AdventureBook>.Instance);
        var stories = StoryStore.Open(Path.Combine(paths.Data, "story.json"), new DiskFileSystem(), NullLogger<StoryStore>.Instance);
        var generator = AdventureFixture.Generator();
        var director = new StoryDirector(
            stories, book, () => catalog, generator.GenerateAsync, () => null, _ => { }, NullLogger.Instance);

        var store = new ViewStateStore(paths, new DiskFileSystem(), NullLogger<ViewStateStore>.Instance);
        var surface = new AdventureSurface(
            book, generator, () => null, () => "F1", () => Now, _ => { }, () => true, () => null, () => { },
            Stories: director, StoryFilters: new StoryFilterMemory(store));

        return (surface, store);
    }

    private static Page Open(AppPaths paths)
    {
        var (surface, store) = Build(paths);
        var (window, panel) = StoriesPanelHosting.Show(surface);

        return new Page(window, panel, store);
    }

    private static AppPaths NewPaths()
    {
        var paths = new AppPaths(TempFolders.Create("d47-story-filter"));
        paths.EnsureCreated();
        return paths;
    }

    private static List<string> Drawn(PanelView panel) =>
        [.. panel.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsEffectivelyVisible).Select(CatalogueControls.TextOf)];

    private static List<string> Order(PanelView panel) =>
        [.. Drawn(panel).Where(text => text.StartsWith("Story ", StringComparison.OrdinalIgnoreCase) && text.Length < 10).Select(text => "Story " + text[6..])];

    private static int Rows(PanelView panel) => Order(panel).Count;

    private static List<string> Sentence(PanelView panel) =>
        [.. panel.GetVisualDescendants().OfType<WrapPanel>().First(wrap => wrap.GetVisualAncestors().OfType<StoriesView>().Any()).Children.Where(child => child.IsVisible).Select(child => child switch
        {
            TextBlock words => words.Text ?? string.Empty,
            _ => child.GetVisualDescendants().OfType<TextBlock>().First().Text ?? string.Empty,
        })];

    private static void Save(Window window, string name)
    {
        Dispatcher.UIThread.RunJobs();

        using var frame = window.CaptureRenderedFrame()!;
        frame.SaveCapture(name);
    }

    [AvaloniaFact]
    public void TheSentenceHasNoLevelLengthOrSettingToken()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var page = Open(NewPaths());

        Assert.Equal(["Show all stories", "sorted by", "CATALOGUE ORDER"], Sentence(page.Panel));
        Assert.Contains(CatalogueFilters.TokenHint, Drawn(page.Panel));

        foreach (var name in new[] { "Level", "Length", "Story length", "Setting" })
        {
            Assert.DoesNotContain(page.Panel.GetVisualDescendants().OfType<Button>(), button =>
                button.Classes.Contains(CatalogueFilters.TokenClass) && Avalonia.Automation.AutomationProperties.GetName(button) == name);
        }

        page.Window.Close();
    }

    [AvaloniaFact]
    public void GenreSortsByGenreNameAndKeepsCatalogueOrderWithinAGenre()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var page = Open(NewPaths());

        Assert.Equal(11, Rows(page.Panel));

        CatalogueControls.Choose(page.Panel, "Sort", 1);

        Assert.Equal(
            ["Story 1", "Story 5", "Story 9", "Story 2", "Story 6", "Story 10", "Story 4", "Story 8", "Story 0", "Story 3", "Story 7"],
            Order(page.Panel));
        Assert.Equal("GENRE", CatalogueControls.TokenText(page.Panel, "Sort"));
        Assert.Equal(StorySort.Genre, page.Store.Load().StoryFilter?.Sort);
        Assert.Contains("11 of 11 stories", Drawn(page.Panel));
        Assert.Contains("BUDDY LOVE · ARCHIVIST", Drawn(page.Panel).Select(text => text.ToUpperInvariant()));
        Save(page.Window, "stories-sorted-by-genre.png");

        page.Window.Close();
    }

    [AvaloniaFact]
    public void ASortOffersCatalogueOrderAndGenreAndClearFiltersBringsBackTheCatalogueOrder()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var page = Open(NewPaths());

        Assert.DoesNotContain(page.Panel.GetVisualDescendants().OfType<Button>(), button => button.Content as string == "Clear filters" && button.IsEffectivelyVisible);

        CatalogueControls.PressToken(page.Panel, "Sort");

        var options = page.Panel.GetVisualDescendants().OfType<Segment>().Single(segment => Avalonia.Automation.AutomationProperties.GetName(segment) == "Sort options");
        Assert.Equal(["Catalogue order", "Genre"], options.ItemsSource.ToArray());

        CatalogueControls.PressToken(page.Panel, "Sort");
        CatalogueControls.Choose(page.Panel, "Sort", 1);

        page.Panel.GetVisualDescendants().OfType<Button>().Single(button => button.Content as string == "Clear filters")
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("CATALOGUE ORDER", CatalogueControls.TokenText(page.Panel, "Sort"));
        Assert.Equal(Enumerable.Range(0, 11).Select(i => $"Story {i}"), Order(page.Panel));
        Assert.Null(page.Store.Load().StoryFilter);
        Assert.DoesNotContain(page.Panel.GetVisualDescendants().OfType<Button>(), button => button.Content as string == "Clear filters" && button.IsEffectivelyVisible);
        Save(page.Window, "stories-catalogue-ratings-off.png");

        page.Window.Close();
    }

    [AvaloniaFact]
    public void EveryTokenAndOptionIsAtLeastFortyFourTall()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var page = Open(NewPaths());

        Assert.True(CatalogueControls.Token(page.Panel, "Sort").Bounds.Height >= 44);

        CatalogueControls.PressToken(page.Panel, "Sort");
        Assert.All(page.Panel.GetVisualDescendants().OfType<Segment>().SelectMany(segment => segment.GetVisualDescendants().OfType<RadioButton>()).Where(option => option.IsEffectivelyVisible), option => Assert.True(option.Bounds.Height >= 44));

        page.Window.Close();
    }

    [AvaloniaFact]
    public void TheSortIsStillSetWhenTheAppOpensAgain()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var paths = NewPaths();
        var first = Open(paths);

        CatalogueControls.Choose(first.Panel, "Sort", 1);
        first.Window.Close();

        var second = Open(paths);

        Assert.Equal(new StoryFilter(Sort: StorySort.Genre), second.Store.Load().StoryFilter);
        Assert.Equal("GENRE", CatalogueControls.TokenText(second.Panel, "Sort"));
        Assert.Equal("Story 1", Order(second.Panel)[0]);

        second.Window.Close();
    }

    [AvaloniaFact]
    public void AFilterSavedWithALevelLengthAndSettingLoadsAndKeepsItsSort()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var paths = NewPaths();
        File.WriteAllText(paths.ViewStateFile, "{\"storyFilter\":{\"level\":[\"endgame\"],\"compare\":1,\"length\":\"1-month\",\"inTheBlack\":true,\"sort\":2}}");

        var page = Open(paths);

        Assert.Equal(11, Rows(page.Panel));
        Assert.Equal("GENRE", CatalogueControls.TokenText(page.Panel, "Sort"));
        Assert.Contains("11 of 11 stories", Drawn(page.Panel));

        page.Window.Close();
    }

    [AvaloniaFact]
    public void TheBigPanelAtItsDefaultSizeShowsTwoCardsInItsFirstRow()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var (surface, _) = Build(NewPaths());
        var (settings, _, _) = TestSurface.Create();
        settings.Apply(D47.Core.Capabilities.Builtin.VrCapability.ModeKey, "full", SettingsCaller.Panel);

        using var vr = new D47.App.Headset.VrPanelSurface(new PanelViewModel(), settings, _ => null, gameState: () => null, adventures: surface);

        vr.Nav.Select(PanelTab.Stories);
        vr.Nav.SelectRoot(StoriesView.RootKey);
        Dispatcher.UIThread.RunJobs();
        vr.Board.Render();
        Dispatcher.UIThread.RunJobs();
        vr.Board.Render();

        var grid = vr.Board.View.GetVisualDescendants().OfType<CardGrid>().Single();
        var firstRow = grid.Children.Where(card => card.Bounds.Top == 0).ToList();

        Assert.Equal(2, firstRow.Count);
        Assert.True(grid.Bounds.Width <= 940 + 1);
        Assert.All(grid.Children, card => Assert.True(card.Bounds.Right <= grid.Bounds.Width + 0.5));

        vr.Board.Render().SaveCapture("stories-catalogue-vr-big-panel.png");
    }

    [AvaloniaFact]
    public void AStorysPageOpensAloneOnTheBigPanel()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var (surface, _) = Build(NewPaths());
        var (settings, _, _) = TestSurface.Create();
        settings.Apply(D47.Core.Capabilities.Builtin.VrCapability.ModeKey, "full", SettingsCaller.Panel);

        using var vr = new D47.App.Headset.VrPanelSurface(new PanelViewModel(), settings, _ => null, gameState: () => null, adventures: surface);

        vr.Nav.Select(PanelTab.Stories);
        vr.Nav.SelectRoot(StoriesView.RootKey);
        Dispatcher.UIThread.RunJobs();
        vr.Board.Render();

        var card = surface.Stories!.Catalog.Cards[0];
        Assert.True(vr.Nav.GoTo(StoriesView.Crumb, StoriesView.PageCrumb(card.Id, card.Title)));
        Dispatcher.UIThread.RunJobs();
        vr.Board.Render();
        Dispatcher.UIThread.RunJobs();

        var strip = vr.Board.View.GetVisualDescendants().OfType<DrillView>().Single();
        Assert.Equal(1, strip.Panes);
        Assert.DoesNotContain(vr.Board.View.GetVisualDescendants().OfType<CardGrid>(), grid => grid.IsEffectivelyVisible && grid.Bounds.Width > 0);

        vr.Board.Render().SaveCapture("stories-page-vr-big-panel.png");
    }

    [AvaloniaFact]
    public void TheSortOptionsAreOneRowOnTheBigPanel()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var (surface, _) = Build(NewPaths());
        var (settings, _, _) = TestSurface.Create();
        settings.Apply(D47.Core.Capabilities.Builtin.VrCapability.ModeKey, "full", SettingsCaller.Panel);

        using var vr = new D47.App.Headset.VrPanelSurface(new PanelViewModel(), settings, _ => null, gameState: () => null, adventures: surface);

        vr.Nav.Select(PanelTab.Stories);
        vr.Nav.SelectRoot(StoriesView.RootKey);
        Dispatcher.UIThread.RunJobs();
        vr.Board.Render();

        vr.Board.View.GetVisualDescendants().OfType<Button>()
            .Single(button => button.Classes.Contains(CatalogueFilters.TokenClass) && Avalonia.Automation.AutomationProperties.GetName(button) == "Sort")
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        vr.Board.Render();
        Dispatcher.UIThread.RunJobs();
        vr.Board.Render();

        var options = vr.Board.View.GetVisualDescendants().OfType<Segment>()
            .Single(segment => Avalonia.Automation.AutomationProperties.GetName(segment) == "Sort options")
            .GetVisualDescendants().OfType<RadioButton>().ToList();

        Assert.Equal(2, options.Count);
        Assert.Single(options.Select(option => option.Bounds.Top).Distinct());
        Assert.All(options, option => Assert.True(option.Bounds.Height >= 44));

        vr.Board.Render().SaveCapture("stories-catalogue-vr-sort.png");
    }

    [AvaloniaFact]
    public void CardsAreAtLeast460WideSoTwoNeed922()
    {
        Assert.Equal(2, CardGrid.ColumnsAt(930));
        Assert.Equal(1, CardGrid.ColumnsAt(920));
        Assert.Equal(2, CardGrid.ColumnsAt(922));
        Assert.Equal(1, CardGrid.ColumnsAt(300));
        Assert.Equal(2, CardGrid.ColumnsAt(1240));
    }
}
