using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Panel;
using D47.Core.Adventures;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Stories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests.Stories;

/// <summary>A stock story with no live chapter keeps its card on Your story, and the card and the Catalogue row say what the story waits for.</summary>
[Trait("Category", "Integration")]
public sealed class YourStoryShowsWhatAWaitingStoryWaitsForTests
{
    private const string AwaitingClue = "Your story — chapter 2 is finished. Chapter 3 is written once the next clue has been said.";

    private static readonly DateTimeOffset Now = new(2026, 10, 14, 20, 0, 0, TimeSpan.Zero);

    [AvaloniaFact]
    public void AFinishedChapterWaitingForItsClueShowsTheStory()
    {
        using var look = AppLook.Put();
        var surface = Open(story => story with { BeaconScanAt = Now, ClueChapter = 1 });

        Finish(surface);

        AssertCard(surface, AwaitingClue);
        NotForMeGroupFixture.Save(surface.Window, "your-story-awaiting-clue.png");

        surface.Panel.Nav.SelectRoot(StoriesView.RootKey);
        Dispatcher.UIThread.RunJobs();

        Assert.True(Shows(surface.Panel, AwaitingClue));
        Assert.False(Shows(surface.Panel, "Your story — chapter 2 under way."));

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void TheCardBecomesTheWritingCardThenTheNextChapter()
    {
        using var look = AppLook.Put();
        var written = new TaskCompletionSource<AdventureOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        var surface = Open(story => story with { BeaconScanAt = Now, ClueChapter = 1 }, (_, _, _) => written.Task);
        var director = surface.Stories!.Stories!;

        Finish(surface);
        AssertCard(surface, AwaitingClue);

        director.ClueGiven("F1", director.ClueDue("F1")!);
        Until(() => Shows(surface.Panel, "Your story — chapter 2 is finished. Chapter 3 is next."));

        var write = director.WriteNextAsync("F1", Now, CancellationToken.None);
        Until(() => Shows(surface.Panel, "Your story — writing chapter 3…"));

        written.SetResult(new AdventureOutcome(null, null, AdventureOutcome.NotWritten, []));
        write.GetAwaiter().GetResult();
        Until(() => Shows(surface.Panel, "Your story — chapter 3 could not be written."));

        const string Next = "the-second-light";
        var book = surface.Stories.Book;
        Assert.Null(book.Write("F1", book.Store.Find("F1", NotForMeGroupFixture.ChapterKey)! with
        {
            Key = Next, Name = "The Second Light", AcceptedAt = Now.AddHours(1), Told = [],
        }));
        director.Stories.Update("F1", StoryFixture.Story.Id, story => story with { Chapters = [.. story.Chapters, Next] });

        Until(() => AdventuresPage.SoleChapter(surface.Stories) == Next && Shows(surface.Panel, "The Second Light"));
        Assert.False(Shows(surface.Panel, "Your story — chapter 3 could not be written."));

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void TheLastChapterWaitingForItsLastLineSaysTheStoryIsEnding()
    {
        using var look = AppLook.Put();
        var pacing = StoryPacing.OneMonth;
        var surface = Open(story => story with
        {
            BeaconScanAt = Now,
            ClueCount = pacing.Clues,
            CluesGiven = pacing.Lines - 1,
            Chapters = [.. Enumerable.Range(1, pacing.FinaleChapters).Select(at => $"earlier-{at}"), NotForMeGroupFixture.ChapterKey],
            FinaleFrom = 2,
        });

        Finish(surface);

        AssertCard(surface, $"Your story — chapter {pacing.FinaleChapters + 1} is finished. The story ends once its last line has been said.");

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void APausedStoryIsShownWithResume()
    {
        using var look = AppLook.Put();
        var surface = Open(story => story);
        var director = surface.Stories!.Stories!;

        Assert.Null(surface.Stories.Book.Abandon("F1", NotForMeGroupFixture.ChapterKey, Now));
        Assert.Null(director.Tick("F1", Now));

        AssertCard(surface, "Your story — paused, chapter 2 was abandoned.");
        NotForMeGroupFixture.Save(surface.Window, "your-story-paused.png");

        NotForMeGroupFixture.Pressable(surface.Panel, "Resume")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Until(() => director.Stories.Current("F1")!.State == StoryState.Running
            && AdventuresPage.SoleChapter(surface.Stories) == NotForMeGroupFixture.ChapterKey
            && Shows(surface.Panel, "The First Light"));

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void ASwitchedOffStoryWithAFinishedChapterIsShown()
    {
        using var look = AppLook.Put();
        var surface = Open(story => story.SwitchedOff(Now));

        Finish(surface);

        AssertCard(surface, "Your story — switched off. No objectives, nudges or clues until you switch it on.");
        Assert.Null(NotForMeGroupFixture.Pressable(surface.Panel, "Resume"));

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void AnAbandonedStoryLeavesTheEmptyMessage()
    {
        using var look = AppLook.Put();
        var surface = Open(story => story);

        Finish(surface);
        surface.Stories!.Stories!.Stories.Update("F1", StoryFixture.Story.Id, story => story with { State = StoryState.Ended, StoppedAt = Now });

        Until(() => Texts(surface.Panel).Any(text => text.StartsWith("No stories under way.", StringComparison.Ordinal)));
        Assert.False(Shows(surface.Panel, StoryFixture.Story.Title));

        surface.Window.Close();
    }

    /// <summary>Your story over a story whose second chapter is under way, changed by <paramref name="change"/>.</summary>
    private static NotForMeGroupFixture.Surface Open(
        Func<Story, Story> change, Func<AdventureAsk, DateTimeOffset, CancellationToken, Task<AdventureOutcome>>? write = null)
    {
        var surface = NotForMeGroupFixture.Open(TriggerKind.Arrive, write: write);

        surface.Stories!.Stories!.Stories.Update("F1", StoryFixture.Story.Id, story => change(story with
        {
            ClueCount = StoryPacing.OneMonth.Clues,
            Chapters = ["earlier", NotForMeGroupFixture.ChapterKey],
        }));
        surface.Panel.Nav.SelectRoot(AdventuresPage.RootKey);
        Dispatcher.UIThread.RunJobs();

        return surface;
    }

    private static void Finish(NotForMeGroupFixture.Surface surface)
    {
        Assert.True(JournalEvent.TryParse(
            """{ "timestamp":"2026-10-14T20:05:00Z", "event":"FSDJump", "StarSystem":"IC 2391 Sector MX-T b3-6", "SystemAddress":13872878396833 }""",
            NullLogger.Instance,
            out var jump));

        surface.Stories!.Book.Observe(jump!, "F1");
        Dispatcher.UIThread.RunJobs();
    }

    private static void AssertCard(NotForMeGroupFixture.Surface surface, string line)
    {
        Until(() => Shows(surface.Panel, line));
        Assert.True(Shows(surface.Panel, StoryFixture.Story.Title));
        Assert.DoesNotContain(Texts(surface.Panel), text => text.StartsWith("No stories", StringComparison.OrdinalIgnoreCase));
    }

    private static List<string> Texts(Control control) =>
        [.. control.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsEffectivelyVisible).Select(block => block.Text ?? string.Empty)];

    private static bool Shows(Control page, string text) =>
        Texts(page).Any(shown => string.Equals(shown, text, StringComparison.OrdinalIgnoreCase));

    private static void Until(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);

        while (!condition() && DateTime.UtcNow < deadline)
        {
            Thread.Sleep(20);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.True(condition());
    }
}
