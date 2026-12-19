using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Panel;
using D47.Core;
using D47.Core.Adventures;
using D47.Core.Interface;
using D47.Core.Storage;
using D47.Core.Stories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests.Stories;

/// <summary>The Story bench page's maintainer sections, present only while the bench is on.</summary>
[Trait("Category", "Integration")]
public sealed class TheStoryBenchPageTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 13, 20, 0, 0, TimeSpan.Zero);

    private static WrittenChapter Chapter(string title, string beat) => new()
    {
        Title = title,
        Beat = beat,
        Objectives = [new WrittenObjective { Title = "O1", Steps = [new WrittenStep { Trigger = new AdventureTrigger { Kind = TriggerKind.Bounty, Count = 1 } }] }],
    };

    private static readonly WrittenStory Written = StoryFixture.Written with
    {
        Chapters = [Chapter("C1", "setUp"), Chapter("C2", "catalyst"), Chapter("C3", "funAndGames"), Chapter("C4", string.Empty)],
    };

    private sealed record Rig(PanelView Panel, StoryBench? Bench, StoryStore Stories, StoryDirector Director, AdventureBook Book);

    private static Rig Build(bool benchOn)
    {
        var paths = new AppPaths(TempFolders.Create("d47-story-bench-page"));
        paths.EnsureCreated();

        var files = new DiskFileSystem();
        var catalog = new StoryCatalog([StoryFixture.Story], [Written]);
        var mine = (Stories: Path.Combine(paths.Data, "story.json"), Adventures: Path.Combine(paths.Data, "adventures.json"), Chapters: Path.Combine(paths.Data, "story-chapters.jsonl"));
        var stories = StoryStore.Open(mine.Stories, files, NullLogger<StoryStore>.Instance);
        var adventures = new AdventureStore(mine.Adventures, files, NullLogger<AdventureStore>.Instance);
        var archive = StoryChapterArchive.Open(files, mine.Chapters, NullLogger<StoryChapterArchive>.Instance);
        var book = new AdventureBook(adventures, NullLogger<AdventureBook>.Instance);
        adventures.Changed += book.Reconcile;

        var director = new StoryDirector(stories, book, () => catalog, (_, _) => { }, NullLogger.Instance)
        {
            Archive = archive,
        };

        stories.Save("F1", new Story
        {
            Id = StoryFixture.Story.Id,
            Title = StoryFixture.Story.Title,
            PublicLayer = "-",
            Format = StoryCard.WrittenFormat,
            PickedAt = Now,
            Chapters = ["one"],
        });

        var bench = benchOn
            ? new StoryBench(paths.Data, files, stories, adventures, archive, NullLogger<StoryBench>.Instance) { Director = director }
            : null;

        var surface = new AdventureSurface(
            book, () => null, () => "F1", () => Now, _ => { },
            Stories: director, Bench: bench);
        var panel = new PanelView { DataContext = new PanelViewModel(), Mode = PanelMode.Full };
        panel.EnableAdventures(surface);
        new Window { Content = panel, Width = 1280, Height = 860 }.Show();

        panel.Tab = PanelTab.Stories;
        Dispatcher.UIThread.RunJobs();

        return new Rig(panel, bench, stories, director, book);
    }

    private static AdventureBeat Beat(string title, string function, long address) => new()
    {
        Title = title,
        Function = function,
        Trigger = new AdventureTrigger { Kind = TriggerKind.Arrive, SystemAddress = address, System = title },
        Line = "Said.",
    };

    private static void BeginChapter(Rig rig)
    {
        rig.Book.Write("F1", new Adventure
        {
            Key = "one",
            Name = "The Lantern Route",
            Source = AdventureSource.Generated,
            StoryId = StoryFixture.Story.Id,
            Opening = "Begins.",
            Beats = [Beat("The Lantern", "setup", 1001), Beat("The Survey", "catalyst", 1002)],
        });
        Assert.Null(rig.Book.Begin("F1", "one", Now));
        rig.Book.Drain();
        rig.Book.Told("F1", "one", new AdventureTold { Kind = AdventureToldKind.Beat, Text = "Begins.", At = Now });
        rig.Book.CatchUp([]);
    }

    [AvaloniaFact]
    public void WithNothingUnderWayTheBeatsSectionSaysSo()
    {
        var rig = Build(benchOn: true);
        rig.Stories.RemovePickedBy("F1", Now);

        rig.Panel.Nav.SelectRoot(StoryBenchPage.RootKey);
        Dispatcher.UIThread.RunJobs();

        var drawn = Drawn(rig.Panel);
        Assert.Contains(StoryBenchPage.NothingUnderWay, drawn);
        Assert.Contains(drawn, text => string.Equals(text, StoryBenchPage.UnderWayHead, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(StoryBenchPage.NoBeatsNotice, drawn);
        Assert.DoesNotContain(StoryBenchPage.NoCheckpointsNotice, drawn);
        Assert.Null(Find(rig.Panel, "NextBeat"));
    }

    [AvaloniaFact]
    public void AStoryChapterHeaderNamesTheChapterAndTheObjective()
    {
        var rig = Build(benchOn: true);
        rig.Book.Write("F1", new Adventure
        {
            Key = "one",
            Name = "The First Chapter",
            Source = AdventureSource.Generated,
            StoryId = StoryFixture.Story.Id,
            Opening = "Begins.",
            Beats = [Beat("The Lantern", "setup", 1001), Beat("The Survey", "complication", 1002), Beat("The Anchorage", "resolution", 1003)],
        });
        Assert.Null(rig.Book.Begin("F1", "one", Now));
        rig.Book.Drain();

        rig.Panel.Nav.SelectRoot(StoryBenchPage.RootKey);
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("Story chapter 1 · Objective 1 of 3", Drawn(rig.Panel), StringComparer.OrdinalIgnoreCase);
    }

    [AvaloniaFact]
    public void AChapterListsItsBeatsAndNextBeatStepsTheWaitingOne()
    {
        var rig = Build(benchOn: true);
        BeginChapter(rig);

        rig.Panel.Nav.SelectRoot(StoryBenchPage.RootKey);
        Dispatcher.UIThread.RunJobs();

        var drawn = Drawn(rig.Panel);
        Assert.Contains(drawn, text => string.Equals(text, "The Lantern Route", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(drawn, text => text.StartsWith("Story chapter 1 · ", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(drawn, text => string.Equals(text, "Waiting", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(drawn, text => string.Equals(text, "setup", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("The Lantern", drawn);
        Assert.Contains("The Survey", drawn);
        Assert.DoesNotContain(StoryBenchPage.StirringNotice, drawn);

        Press(Find(rig.Panel, "NextBeat")!);
        Settle(() => rig.Book.Standing("F1", "one")!.Current == 1);

        Assert.Equal(1, rig.Book.Standing("F1", "one")!.Current);
        Assert.True(rig.Book.IsStirring("F1", "one"));
        Assert.False(Find(rig.Panel, "NextBeat")!.IsEnabled);
        Assert.Contains(StoryBenchPage.StirringNotice, Drawn(rig.Panel));
        Assert.Contains(Drawn(rig.Panel), text => string.Equals(text, "✓ Fired", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(Drawn(rig.Panel), text => string.Equals(text, "Waiting", StringComparison.OrdinalIgnoreCase));

        rig.Book.Told("F1", "one", new AdventureTold { Kind = AdventureToldKind.Beat, Text = "Said.", At = Now });
        Settle(() => Find(rig.Panel, "NextBeat")?.IsEnabled == true);

        Assert.True(Find(rig.Panel, "NextBeat")!.IsEnabled);
    }

    private static Button? Find(PanelView panel, string name) =>
        panel.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => button.Name == name && button.IsEffectivelyVisible);

    private static List<string> Drawn(PanelView panel) =>
        [.. panel.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsEffectivelyVisible)
            .Select(block => block.Inlines is { Count: > 0 } inlines ? inlines.Text ?? string.Empty : block.Text ?? string.Empty)];

    /// <summary>Changes the running story, which takes the checkpoint of its chapter.</summary>
    private static void TakeACheckpoint(Rig rig)
    {
        rig.Stories.Update("F1", StoryFixture.Story.Id, story => story with { Introduced = ["ren"] });
        Settle(() => rig.Bench!.Checkpoints("F1").Count == 1);
    }

    private static void Press(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    private static void Settle(Func<bool> done)
    {
        for (var attempt = 0; attempt < 200 && !done(); attempt++)
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(25);
        }

        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaFact]
    public void WithTheBenchOffThePageHasNoMaintainerSections()
    {
        var rig = Build(benchOn: false);

        Assert.Contains(rig.Panel.Nav.Roots(PanelTab.Stories), root => root.Key == StoryBenchPage.RootKey);

        rig.Panel.Nav.SelectRoot(StoryBenchPage.RootKey);
        Dispatcher.UIThread.RunJobs();

        var drawn = Drawn(rig.Panel);
        Assert.Null(Find(rig.Panel, "Jump"));
        Assert.DoesNotContain(StoryBenchPage.BenchFlag, drawn);
        Assert.DoesNotContain(drawn, text => string.Equals(text, "Checkpoints", StringComparison.OrdinalIgnoreCase));
    }

    [AvaloniaFact]
    public void WithTheBenchOnTheSubTabOpensThePage()
    {
        var rig = Build(benchOn: true);

        rig.Panel.Nav.SelectRoot(StoryBenchPage.RootKey);
        Dispatcher.UIThread.RunJobs();

        Assert.NotNull(Find(rig.Panel, "Jump"));
        Assert.Contains(StoryBenchPage.BenchFlag, Drawn(rig.Panel));
        Assert.Null(Find(rig.Panel, "NewSlot"));
        Assert.Null(Find(rig.Panel, "SwitchTo"));
        Assert.DoesNotContain(Drawn(rig.Panel), text => string.Equals(text, "Slots", StringComparison.OrdinalIgnoreCase));
    }

    [AvaloniaFact]
    public void AJumpMovesTheStoryAndTheDropdownFollows()
    {
        var rig = Build(benchOn: true);

        rig.Panel.Nav.SelectRoot(StoryBenchPage.RootKey);
        Dispatcher.UIThread.RunJobs();
        Assert.Single(rig.Stories.Current("F1")!.Chapters);

        var stepper = rig.Panel.GetVisualDescendants().OfType<Control>().Last(control => control is D47.App.Controls.IChoiceControl && control.IsEffectivelyVisible);
        ((D47.App.Controls.IChoiceControl)stepper).SelectedIndex = 2;

        Press(Find(rig.Panel, "Jump")!);
        Settle(() => rig.Stories.Current("F1")!.Chapters.Count == 3);

        var drawn = Drawn(rig.Panel);
        Assert.True(rig.Stories.Current("F1")!.Chapters.Count == 3, string.Join(" | ", drawn));
        Assert.Equal("C3", rig.Book.Standing("F1", rig.Stories.Current("F1")!.CurrentChapter!)!.Adventure.Name);
        Assert.Contains("3 / 4", drawn);
    }

    [AvaloniaFact]
    public void TheRewindButtonRestoresACheckpointAndPausesTheStory()
    {
        var rig = Build(benchOn: true);
        var id = StoryFixture.Story.Id;

        TakeACheckpoint(rig);
        rig.Stories.Update("F1", id, story => story with { Introduced = ["ren", "dane"] });

        rig.Panel.Nav.SelectRoot(StoryBenchPage.RootKey);
        Dispatcher.UIThread.RunJobs();
        Assert.Contains(Drawn(rig.Panel), text => string.Equals(text, "Chapter 1", StringComparison.OrdinalIgnoreCase));

        Press(Find(rig.Panel, "Rewind")!);
        Settle(() => rig.Stories.Current("F1")!.State == StoryState.Paused);

        Assert.Equal(StoryState.Paused, rig.Stories.Current("F1")!.State);
        Assert.Equal(["ren"], rig.Stories.Current("F1")!.Introduced);
    }

    [AvaloniaFact]
    public void ABenchWithAPartSteppedChapterIsCaptured()
    {
        using var look = AppLook.Put();
        var rig = Build(benchOn: true);
        BeginChapter(rig);
        Assert.Null(rig.Bench!.Step("F1", "one", Now.AddMinutes(5)));
        rig.Book.Told("F1", "one", new AdventureTold { Kind = AdventureToldKind.Beat, Text = "Said.", At = Now });

        rig.Panel.Nav.SelectRoot(StoryBenchPage.RootKey);
        Dispatcher.UIThread.RunJobs();

        using var frame = ((Window)TopLevel.GetTopLevel(rig.Panel)!).CaptureRenderedFrame()!;
        frame.SaveCapture("story-bench-beats.png");

        rig.Panel.Nav.SelectRoot(StoryBenchPage.RootKey);
        TakeACheckpoint(rig);
        Dispatcher.UIThread.RunJobs();
        using var slots = ((Window)TopLevel.GetTopLevel(rig.Panel)!).CaptureRenderedFrame()!;
        slots.SaveCapture("story-bench-checkpoints.png");
    }

    [AvaloniaFact]
    public void ThePageHasNoTitleOfItsOwnAndTheSummaryIsTheHeaders()
    {
        var rig = Build(benchOn: true);

        rig.Panel.Nav.SelectRoot(StoryBenchPage.RootKey);
        Dispatcher.UIThread.RunJobs();

        Assert.Single(Drawn(rig.Panel), text => string.Equals(text, StoryBenchPage.PageName, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(StoryBenchPage.SummaryText, Drawn(rig.Panel));
    }

    [AvaloniaFact]
    public void TheJumpSectionShowsTheStoryAndHowManyChaptersHaveBegun()
    {
        var rig = Build(benchOn: true);

        rig.Panel.Nav.SelectRoot(StoryBenchPage.RootKey);
        Dispatcher.UIThread.RunJobs();

        var drawn = Drawn(rig.Panel);

        foreach (var label in new[] { "Story", "Chapters" })
        {
            Assert.Contains(drawn, text => string.Equals(text, label, StringComparison.OrdinalIgnoreCase));
        }

        Assert.Contains("1 / 4", drawn);
    }

    [AvaloniaFact]
    public void ARewindButtonIsADestructiveTile()
    {
        var rig = Build(benchOn: true);
        TakeACheckpoint(rig);

        rig.Panel.Nav.SelectRoot(StoryBenchPage.RootKey);
        Dispatcher.UIThread.RunJobs();

        Assert.Contains(D47.App.Settings.SettingsView.DestructiveClass, Find(rig.Panel, "Rewind")!.Classes);
    }

    [AvaloniaFact]
    public void EveryCheckpointNameIsDrawnInAnInk()
    {
        using var look = AppLook.Put();
        var rig = Build(benchOn: true);
        TakeACheckpoint(rig);

        rig.Panel.Nav.SelectRoot(StoryBenchPage.RootKey);
        Dispatcher.UIThread.RunJobs();

        var names = rig.Panel.GetVisualDescendants().OfType<TextBlock>()
            .Where(block => block.IsEffectivelyVisible && block.Text is "CHAPTER 1")
            .ToList();

        Assert.Single(names);
        Assert.All(names, block => Assert.NotNull(block.Foreground));
    }

    [Fact]
    public void AJumpChoiceNamesTheChapterItsTitleAndItsBeat() =>
        Assert.Equal(
            ["Chapter 1 · C1 · Set-Up", "Chapter 2 · C2 · Catalyst", "Chapter 3 · C3 · Fun and Games", "Chapter 4 · C4"],
            StoryBenchPage.ChapterChoices(Written));
}
