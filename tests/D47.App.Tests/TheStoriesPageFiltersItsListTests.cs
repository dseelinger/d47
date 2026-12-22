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
using D47.App.Tests.Stories;
using D47.App.Theming;
using D47.Core;
using D47.Core.Adventures;
using D47.Core.Configuration;
using D47.Core.Interface;
using D47.Core.Stories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>The Catalogue narrows its cards by the sentence of tokens, says how many it hides, and remembers the filter.</summary>
[Trait("Category", "Integration")]
public class TheStoriesPageFiltersItsListTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 2, 20, 0, 0, TimeSpan.Zero);

    /// <summary>The <c>black</c> of each card; four of the eleven are in the black.</summary>
    private static readonly string?[] Settings = ["none", "part", null, "most", "none", "none", "part", "none", "most", "none", null];

    private sealed record Page(Window Window, PanelView Panel, ViewStateStore Store);

    private static (AdventureSurface Surface, ViewStateStore Store) Build(AppPaths paths, IReadOnlyList<string?>? settings = null, StoryRatingClient? ratings = null)
    {
        var cards = (settings ?? Settings)
            .Select((black, i) => StoryFixture.Story with
            {
                Id = $"story-{i}",
                Number = i,
                Title = $"Story {i}",
                Black = black,
            })
            .ToList();

        return Surface(paths, cards, ratings);
    }

    private static (AdventureSurface Surface, ViewStateStore Store) Surface(AppPaths paths, IReadOnlyList<StoryCard> cards, StoryRatingClient? ratings = null)
    {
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
            Stories: director, StoryFilters: new StoryFilterMemory(store), Ratings: ratings);

        return (surface, store);
    }

    private static Page Open(AppPaths paths, IReadOnlyList<string?>? settings = null, StoryRatingClient? ratings = null)
    {
        var (surface, store) = Build(paths, settings, ratings);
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

    private static int Rows(PanelView panel) =>
        Drawn(panel).Count(text => text.StartsWith("Story ", StringComparison.OrdinalIgnoreCase) && text.Length < 10);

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
    public void TheSettingNarrowsTheListAndTheCountSaysSo()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var page = Open(NewPaths());

        Assert.Equal(11, Rows(page.Panel));
        Assert.Contains("11 of 11 stories", Drawn(page.Panel));
        Assert.DoesNotContain(page.Panel.GetVisualDescendants().OfType<Button>(), button => button.Content as string == "Clear filters" && button.IsEffectivelyVisible);

        CatalogueControls.Choose(page.Panel, "Setting", 1);

        Assert.Equal(4, Rows(page.Panel));
        Assert.Contains("4 of 11 stories", Drawn(page.Panel));
        Assert.Equal(new StoryFilter(InTheBlack: true), page.Store.Load().StoryFilter);
        Save(page.Window, "stories-filter-setting.png");

        page.Window.Close();
    }

    [AvaloniaFact]
    public void PickingAnOptionClosesItsPanelAndPressingTheTokenAgainDoesToo()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var page = Open(NewPaths());

        CatalogueControls.PressToken(page.Panel, "Setting");

        Assert.Contains(page.Panel.GetVisualDescendants().OfType<Segment>(), segment => segment.IsEffectivelyVisible);

        CatalogueControls.PressToken(page.Panel, "Setting");

        Assert.DoesNotContain(page.Panel.GetVisualDescendants().OfType<Segment>(), segment => segment.IsEffectivelyVisible);

        CatalogueControls.Choose(page.Panel, "Setting", 1);

        Assert.DoesNotContain(page.Panel.GetVisualDescendants().OfType<Segment>(), segment => segment.IsEffectivelyVisible);

        page.Window.Close();
    }

    [AvaloniaFact]
    public void AFilterThatHidesEveryStoryOffersToBeCleared()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var page = Open(NewPaths(), ["none", null]);

        CatalogueControls.Choose(page.Panel, "Setting", 1);

        Assert.Equal(0, Rows(page.Panel));
        Assert.Contains("No stories match these filters.", Drawn(page.Panel));
        Save(page.Window, "stories-filter-none.png");

        page.Panel.GetVisualDescendants().OfType<Button>().Single(button => button.Content as string == "Clear filters")
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(2, Rows(page.Panel));
        Assert.DoesNotContain("No stories match these filters.", Drawn(page.Panel));
        Assert.Null(page.Store.Load().StoryFilter);

        page.Window.Close();
    }

    [AvaloniaFact]
    public void AFilterSavedWithALevelALengthAndASortOpensWithItsSetting()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var paths = NewPaths();
        File.WriteAllText(paths.ViewStateFile, """{"storyFilter":{"level":["endgame"],"compare":1,"length":"1-month","sort":1,"inTheBlack":true}}""");

        var page = Open(paths);

        Assert.Equal("IN THE BLACK", CatalogueControls.TokenText(page.Panel, "Setting"));
        Assert.Equal(4, Rows(page.Panel));

        page.Window.Close();
    }

    [AvaloniaFact]
    public void TheSentenceNamesTheSettingAndTheRatingAndNothingElse()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var stories = StoryStore.Open(Path.Combine(NewPaths().Data, "story.json"), new DiskFileSystem(), NullLogger<StoryStore>.Instance);
        var page = Open(NewPaths(), ratings: new RatingsWorker { List = """{"format":1,"stories":{}}""" }.Client(stories, true));

        Assert.Equal(["Show stories set", "ANYWHERE", "with", "ANY RATING"], Sentence(page.Panel));
        Assert.Contains(CatalogueFilters.TokenHint, Drawn(page.Panel));
        Assert.Equal(2, page.Panel.GetVisualDescendants().OfType<Button>().Count(button => button.Classes.Contains(CatalogueFilters.TokenClass)));

        CatalogueControls.Choose(page.Panel, "Setting", 1);

        Assert.Equal(["Show stories set", "IN THE BLACK", "with", "ANY RATING"], Sentence(page.Panel));

        page.Window.Close();
    }

    [AvaloniaFact]
    public void WithRatingsOffTheSentenceEndsAtTheSetting()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var page = Open(NewPaths());

        Assert.Equal(["Show stories set", "ANYWHERE"], Sentence(page.Panel));

        page.Window.Close();
    }

    [AvaloniaFact]
    public void StoriesAreListedByTitleAsItIsWrittenIgnoringCase()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        string[] titles = ["the Lifeboat", "Zero Hour", "The Hillside", "A Bad Debt", "Hollow", "good standing"];
        var cards = titles.Select((title, i) => StoryFixture.Story with { Id = $"story-{i}", Number = i, Title = title }).ToList();
        var (window, panel) = StoriesPanelHosting.Show(Surface(NewPaths(), cards).Surface);

        Assert.Equal(
            ["A Bad Debt", "good standing", "Hollow", "The Hillside", "the Lifeboat", "Zero Hour"],
            Drawn(panel).Select(text => titles.FirstOrDefault(title => string.Equals(title, text, StringComparison.OrdinalIgnoreCase))).OfType<string>());

        window.Close();
    }

    [AvaloniaFact]
    public void ACardsSecondLineIsItsCore()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var page = Open(NewPaths());
        var drawn = Drawn(page.Panel);

        Assert.Equal(11, drawn.Count(text => string.Equals(text, StoryFixture.Story.CoreName, StringComparison.OrdinalIgnoreCase)));
        Assert.DoesNotContain(drawn, text => text.Contains("chapters", StringComparison.OrdinalIgnoreCase) || text.Contains("commander ·", StringComparison.OrdinalIgnoreCase));

        page.Window.Close();
    }

    [AvaloniaFact]
    public void TheBigPanelAtItsDefaultSizeShowsThreeCardsInItsFirstRow()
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

        Assert.Equal(3, firstRow.Count);
        Assert.True(grid.Bounds.Width <= 940 + 1);
        Assert.All(grid.Children, card => Assert.True(card.Bounds.Right <= grid.Bounds.Width + 0.5));

        vr.Board.Render().SaveCapture("stories-catalogue-vr-big-panel.png");
    }

    [AvaloniaFact]
    public void ThreeCardsFitAcrossTheBigPanelsDefaultPage()
    {
        Assert.Equal(3, CardGrid.ColumnsAt(940));
        Assert.Equal(1, CardGrid.ColumnsAt(300));
        Assert.Equal(2, CardGrid.ColumnsAt(600));
    }
}
