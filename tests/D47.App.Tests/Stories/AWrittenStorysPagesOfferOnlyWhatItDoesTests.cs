using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Panel;
using D47.App.Theming;
using D47.Core;
using D47.Core.Adventures;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Conversation;
using D47.Core.Interface;
using D47.Core.Stories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests.Stories;

/// <summary>A written story is picked with no language model, its objectives are not changed, and a chapter that did not start says why (#2938).</summary>
[Trait("Category", "Integration")]
public sealed class AWrittenStorysPagesOfferOnlyWhatItDoesTests
{
    private const string Commander = "F1";

    private static readonly DateTimeOffset Now = new(2026, 9, 30, 20, 0, 0, TimeSpan.Zero);

    private static readonly StoryCard Card = StoryReleaseFixture.Card with
    {
        Tagline = "One sample sentence.",
        Core = null,
    };

    private static readonly WrittenStory Written = StoryReleaseFixture.Written with
    {
        Chapters =
        [
            .. StoryReleaseFixture.Written.Chapters,
            new WrittenChapter
            {
                Title = "C2",
                Objectives =
                [
                    new WrittenObjective
                    {
                        Title = "O2",
                        Steps = [new WrittenStep { Trigger = new AdventureTrigger { Kind = TriggerKind.Dock }, Find = WrittenStep.FindStation, Reason = "O2 why" }],
                    },
                ],
            },
        ],
    };

    private sealed record Built(PanelView Panel, Window Window, StoryDirector Director, AdventureSurface Surface, AdventureCapability.AdventureDesk Desk);

    /// <summary>The Stories tab with the one story listed and no language model configured.</summary>
    private static Built Open(WrittenStory? written = null)
    {
        var paths = new AppPaths(TestSurface.MemoryFolder("d47-written-pages"));
        var adventures = AdventureFixture.Surface(paths);
        var catalog = new StoryCatalog([Card with { Unfinished = written?.Unfinished == true }], [written ?? Written]);
        var director = new StoryDirector(
            StoryStore.Open(Path.Combine(paths.Data, "story.json"), TestSurface.FilesFor(paths), NullLogger<StoryStore>.Instance),
            adventures.Book,
            () => catalog,
            (_, _) => Assert.Fail("A written story changed the Backstory."),
            NullLogger.Instance)
        {
            Clock = () => Now,
        };

        var bench = new StoryBench(
            paths.Data, TestSurface.FilesFor(paths), director.Stories, adventures.Book.Store, director.Archive, NullLogger<StoryBench>.Instance) { Director = director };
        var surface = adventures with { Now = () => Now, Stories = director, Bench = bench };
        var desk = new AdventureCapability.AdventureDesk();
        var (window, panel) = StoriesPanelHosting.Show(surface, desk);
        return new Built(panel, window, director, surface, desk);
    }

    private static List<string> Drawn(PanelView panel) =>
        [.. panel.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsEffectivelyVisible).Select(block => block.Text ?? string.Empty)];

    private static List<string> Buttons(PanelView panel) =>
        [.. panel.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible).Select(button => button.Content as string ?? string.Empty)];

    private static void Go(Built built, string key)
    {
        built.Panel.Nav.SelectRoot(StoriesView.RootKey);
        built.Panel.Nav.GoTo(new NavCrumb(key, "Page") { Whole = true });
        Dispatcher.UIThread.RunJobs();
    }

    private static void Press(Built built, string label)
    {
        built.Panel.GetVisualDescendants().OfType<Button>()
            .Single(button => button.IsEffectivelyVisible && button.Content as string == label)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task UntilAsync(Func<bool> done)
    {
        for (var tries = 0; tries < 500 && !done(); tries++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.True(done());
    }

    [AvaloniaFact]
    public async Task ItIsPickedFromItsPageWithNoLanguageModel()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);
        var built = Open();
        Go(built, StoriesView.ReadPrefix + Card.Id);

        var drawn = Drawn(built.Panel);
        Assert.Contains(drawn, text => text.StartsWith(Card.Genre, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(Card.Tagline, drawn);
        Assert.Contains(StoriesView.PickingLine, drawn);
        Assert.DoesNotContain(drawn, text => text.Contains("1 year", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(drawn, text => text.StartsWith("Core:", StringComparison.Ordinal));
        Assert.DoesNotContain("In your words", drawn);
        Save(built.Window, "written-story-page.png");

        Press(built, "Begin story");
        await UntilAsync(() => built.Director.Stories.Current(Commander)?.CurrentChapter is not null);

        Assert.Equal("C1", built.Surface.Book.Standing(Commander, built.Director.Stories.Current(Commander)!.CurrentChapter!)!.Adventure.Name);
        built.Window.Close();
    }

    [AvaloniaFact]
    public async Task ItsChapterOffersMarkDoneAndNoOtherObjective()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);
        var built = Open();
        Assert.Null(await built.Director.PickAsync(Commander, Card.Id, Now, CancellationToken.None));

        Go(built, AdventuresPage.ReadPrefix + built.Director.Stories.Current(Commander)!.CurrentChapter);

        var buttons = Buttons(built.Panel);
        Assert.Contains("Mark done", buttons);
        Assert.DoesNotContain("Change objective", buttons);
        Assert.DoesNotContain("Write chapter again", buttons);
        Assert.DoesNotContain("Never ask this", buttons);
        Save(built.Window, "written-story-chapter.png");
        built.Window.Close();
    }

    [AvaloniaFact]
    public async Task TheBenchAndTheRunPageNameNoLengthDayOrClue()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);
        var built = Open();
        Assert.Null(await built.Director.PickAsync(Commander, Card.Id, Now, CancellationToken.None));

        built.Panel.Nav.SelectRoot(StoryBenchPage.RootKey);
        Dispatcher.UIThread.RunJobs();
        Save(built.Window, "written-story-bench.png");
        NoPacing(built.Panel);

        Go(built, StoryRunPage.KeyOf(built.Director.Stories.Current(Commander)!));
        Save(built.Window, "written-story-run.png");
        NoPacing(built.Panel);
        built.Window.Close();

        static void NoPacing(PanelView panel) => Assert.DoesNotContain(
            Drawn(panel),
            text => text.Contains("year", StringComparison.OrdinalIgnoreCase) || text.StartsWith("Clue ", StringComparison.OrdinalIgnoreCase) || text.Contains("clues given", StringComparison.OrdinalIgnoreCase));
    }

    [AvaloniaFact]
    public async Task AnOldStoryStillRunningWithNoFileBreaksNoPage()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);
        var built = Open();
        Assert.Null(built.Surface.Book.Store.Save(Commander, new Adventure
        {
            Key = "old-chapter",
            Name = "Old Chapter",
            StoryId = "an-old-story",
            Beats = [new AdventureBeat { Title = "One", Trigger = new AdventureTrigger { Kind = TriggerKind.Arrive, SystemAddress = 1, System = "Oppi" }, Line = "Said." }],
            AcceptedAt = Now.AddDays(-2),
        }));
        var old = new Story { Id = "an-old-story", Title = "An Old Story", PublicLayer = "-", Chapters = ["old-chapter"], PickedAt = Now.AddDays(-2) };
        built.Director.Stories.Save(Commander, old);

        if (built.Director.Tick(Commander, Now) is { } work)
        {
            await work;
        }

        foreach (var key in new[] { StoriesView.ReadPrefix + old.Id, AdventuresPage.ReadPrefix + "old-chapter", StoryRunPage.KeyOf(old) })
        {
            Go(built, key);
            Assert.NotEmpty(Drawn(built.Panel));
        }

        built.Panel.Nav.SelectRoot(StoryBenchPage.RootKey);
        Dispatcher.UIThread.RunJobs();
        Assert.Contains(Drawn(built.Panel), text => text.Equals("An Old Story", StringComparison.OrdinalIgnoreCase));
        built.Window.Close();
    }

    [AvaloniaFact]
    public async Task AChapterThatDidNotStartSaysWhyAndIsTriedAgainFromThePage()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);
        var built = Open();
        Assert.Null(await built.Director.PickAsync(Commander, Card.Id, Now, CancellationToken.None));
        Assert.Null(built.Director.MarkObjectiveDone(Commander, Now));
        Assert.Equal(StoryDirector.NoStationSearch, await built.Director.Tick(Commander, Now)!);

        Go(built, StoriesView.ReadPrefix + Card.Id);

        Assert.Contains(StoryDirector.NoStationSearch, Drawn(built.Panel));
        Assert.Contains("Try again", Buttons(built.Panel));
        Assert.DoesNotContain("Write it again", Buttons(built.Panel));
        Save(built.Window, "written-story-not-started.png");

        var tries = 0;
        built.Director.Galaxy = () =>
        {
            Interlocked.Increment(ref tries);
            return null;
        };
        Press(built, "Try again");
        await UntilAsync(() => Volatile.Read(ref tries) == 1 && !built.Director.IsWriting(Commander));

        built.Window.Close();
    }

    [AvaloniaFact]
    public async Task AStoryWaitingForItsNextChapterSaysSoOnEveryPage()
    {
        const string Waits = "hapter 1 is done. The next chapter is not published yet.";

        using var look = AppLook.Put(ThemeCatalog.Elite, null);
        var built = Open(StoryReleaseFixture.Written with { Unfinished = true });
        Assert.Null(await built.Director.PickAsync(Commander, Card.Id, Now, CancellationToken.None));
        Assert.Null(built.Director.MarkObjectiveDone(Commander, Now));
        Assert.Null(built.Director.Tick(Commander, Now));

        built.Panel.Nav.SelectRoot(AdventuresPage.RootKey);
        Dispatcher.UIThread.RunJobs();
        Assert.Contains(Drawn(built.Panel), text => text.Equals("Your story — c" + Waits, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain("Try again", Buttons(built.Panel));
        Assert.DoesNotContain(Drawn(built.Panel), text => text.StartsWith("No stories", StringComparison.Ordinal));
        Save(built.Window, "written-story-waiting.png");

        built.Panel.Nav.SelectRoot(StoriesView.RootKey);
        Dispatcher.UIThread.RunJobs();
        Assert.Contains(Drawn(built.Panel), text => text.Equals("Your story — c" + Waits, StringComparison.OrdinalIgnoreCase));
        Save(built.Window, "written-story-waiting-catalogue.png");

        Go(built, StoriesView.ReadPrefix + Card.Id);
        Assert.Contains(Drawn(built.Panel), text => text.Contains("UNFINISHED", StringComparison.Ordinal));
        Assert.DoesNotContain(Drawn(built.Panel), text => text.Contains("The end.", StringComparison.Ordinal));
        built.Window.Close();

        var mini = new Window { Width = 500, Height = 400, Content = new AdventureMini(built.Surface) };
        mini.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.Contains("C" + Waits, mini.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text));
        Save(mini, "written-story-waiting-mini.png");
        mini.Close();
    }

    private static void Save(Window window, string name)
    {
        Dispatcher.UIThread.RunJobs();

        using var frame = window.CaptureRenderedFrame()!;
        frame.SaveCapture(name);
    }
}
