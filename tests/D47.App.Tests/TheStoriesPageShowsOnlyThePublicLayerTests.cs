using D47.Core.Storage;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Panel;
using D47.App.Tests.Stories;
using D47.App.Theming;
using D47.Core;
using D47.Core.Adventures;
using D47.Core.Interface;
using D47.Core.Stories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>
/// The Stories page lists every card by title, genre and blurb, and the running story, a card reads in full with Begin story, Continue story or Switch,
/// and no hidden sentence is drawn anywhere. Captures are saved to <see cref="TestSurface.CaptureDirectory"/>.
/// </summary>
[Trait("Category", "Integration")]
public class TheStoriesPageShowsOnlyThePublicLayerTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 30, 20, 0, 0, TimeSpan.Zero);

    private sealed record Surface(Window Window, PanelView Panel, StoryDirector Director);

    private static Surface Open(
        bool running,
        StoryCatalog? catalog = null,
        SpeakerPictures? pictures = null,
        Func<StoryCatalog>? catalogs = null,
        StoryDownloader? downloads = null,
        Story? onRecord = null)
    {
        var paths = new AppPaths(TempFolders.Create("d47-stories-capture"));
        paths.EnsureCreated();

        var book = new AdventureBook(
            new AdventureStore(Path.Combine(paths.Data, "adventures.json"), new DiskFileSystem(), NullLogger<AdventureStore>.Instance),
            NullLogger<AdventureBook>.Instance);

        var stories = StoryStore.Open(Path.Combine(paths.Data, "story.json"), new DiskFileSystem(), NullLogger<StoryStore>.Instance);
        var card = StoryFixture.Story;

        if (running)
        {
            Assert.Null(book.Write("F1", new Adventure
            {
                Key = "the-first-light",
                Name = "The First Light",
                Source = AdventureSource.Generated,
                StoryId = card.Id,
                Spine = new AdventureSpine { Premise = "A stock voice asks for something." },
                Beats =
                [
                    new AdventureBeat
                    {
                        Title = "The Beacon",
                        Trigger = new AdventureTrigger { Kind = TriggerKind.Arrive, SystemAddress = 13872878396833, System = "IC 2391 Sector MX-T b3-6" },
                        Line = "Scan it.",
                    },
                ],
                AcceptedAt = Now.AddHours(-1),
            }));

            stories.Save("F1", new Story
            {
                Id = card.Id,
                Title = card.Title,
                PublicLayer = "-",
                Format = StoryCard.WrittenFormat,
                Chapters = ["the-first-light"],
                PickedAt = Now.AddHours(-1),
            });
        }

        if (onRecord is not null)
        {
            stories.Save("F1", onRecord);
        }

        var director = new StoryDirector(
            stories, book, catalogs ?? (() => catalog ?? StoryFixture.Catalog), (_, _) => { }, NullLogger.Instance);

        var surface = new AdventureSurface(
            book, () => null, () => "F1", () => Now, _ => { },
            Stories: director,
            Pictures: pictures,
            Downloads: downloads);

        var (window, panel) = StoriesPanelHosting.Show(surface);

        return new Surface(window, panel, director);
    }

    private static string Save(Window window, string name)
    {
        Dispatcher.UIThread.RunJobs();

        var path = name;

        using (var frame = window.CaptureRenderedFrame()!)
        {
            frame.SaveCapture(path);
        }

        return path;
    }

    private static List<string> Drawn(PanelView panel) =>
        [.. panel.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text ?? string.Empty)];

    /// <summary>Whether a text block draws <paramref name="text"/>, in any case, since list rows are drawn in capitals.</summary>
    private static bool Shows(PanelView panel, string text) =>
        Drawn(panel).Any(drawn => string.Equals(drawn, text, StringComparison.OrdinalIgnoreCase));

    private static List<string> Buttons(PanelView panel) =>
        [.. panel.GetVisualDescendants().OfType<Button>().Select(button => button.Content as string ?? string.Empty)];

    private static void NoHiddenSentence(PanelView panel)
    {
        var drawn = string.Join("\n", Drawn(panel));

        foreach (var reason in StoryFixture.Written.Chapters.SelectMany(chapter => chapter.Objectives).SelectMany(objective => objective.Steps).Select(step => step.Reason!))
        {
            Assert.DoesNotContain(reason, drawn, StringComparison.OrdinalIgnoreCase);
        }
    }

    [AvaloniaFact]
    public void WithNoStoryTheCardsAreListedAndACardOffersPick()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var surface = Open(running: false);
        var panel = surface.Panel;
        Assert.True(Shows(panel, "The Test Story"));
        Assert.True(Shows(panel, "The Other Story"));
        Assert.True(Shows(panel, "Whydunit · Archivist"));
        Assert.True(Shows(panel, StoryFixture.Story.Blurb));
        NoHiddenSentence(panel);
        Save(surface.Window, "stories-root.png");

        panel.Nav.GoTo(new NavCrumb(StoriesView.ReadPrefix + StoryFixture.Other.Id, StoryFixture.Other.Title));
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("Begin story", Buttons(panel));
        Assert.True(Shows(panel, "Buddy Love · Archivist"));
        Assert.True(Shows(panel, StoryFixture.Other.Blurb));
        NoHiddenSentence(panel);
        Save(surface.Window, "stories-card.png");

        surface.Window.Close();
    }

    private static void WriteSquare(IFileSystem files, string path)
    {
        var square = new Border { Width = 64, Height = 64, Background = Avalonia.Media.Brushes.Goldenrod };
        square.Measure(new Avalonia.Size(64, 64));
        square.Arrange(new Avalonia.Rect(0, 0, 64, 64));

        using var bitmap = new RenderTargetBitmap(new Avalonia.PixelSize(64, 64));
        bitmap.Render(square);
        using var png = new MemoryStream();
        bitmap.Save(png, new PngBitmapEncoderOptions());
        files.WriteBytes(path, png.ToArray());
    }

    private static List<Image> Covers(PanelView panel) =>
        [.. panel.GetVisualDescendants().OfType<Image>()
            .Where(image => Avalonia.Automation.AutomationProperties.GetName(image)?.StartsWith("Cover of ", StringComparison.Ordinal) == true)];

    [AvaloniaFact]
    public void ACardShowsItsCoverWholeAndNoCastAndNothingWhenTheCoverIsNotOnDisk()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var paths = new AppPaths(Path.Combine(Path.GetTempPath(), "d47-card-cover"));
        var pictures = new SpeakerPictures(new MemoryFileSystem(), paths);
        var id = StoryFixture.Story.Id;

        WriteSquare(pictures.Files, pictures.Default($"{id}.cast"));
        WriteSquare(pictures.Files, pictures.Default($"{id}.cover"));

        var card = StoryFixture.Story with { Cover = $"{id}.cover", CastPictures = [$"{id}.cast"] };
        var catalog = new StoryCatalog([card, StoryFixture.Other with { Cover = "the-other-story.cover" }], [StoryFixture.Written]);

        var shown = Open(running: false, catalog, pictures);
        var covers = Covers(shown.Panel);

        var cover = Assert.Single(covers);
        var slot = Assert.IsType<Border>(cover.Parent);
        Assert.Equal(160, slot.Bounds.Width);
        Assert.Equal(240, slot.Bounds.Height);
        Assert.Equal(Avalonia.Media.Stretch.Uniform, cover.Stretch);
        Assert.Equal(0, slot.Bounds.X);
        Assert.Equal(0, slot.Bounds.Y);
        Assert.DoesNotContain(shown.Panel.GetVisualDescendants().OfType<Image>(), image => image.Bounds.Width == 44);
        Save(shown.Window, "stories-cover.png");
        shown.Window.Close();
    }

    private static readonly string LongBlurb = string.Join(" ", Enumerable.Repeat("A voice in the cockpit knows a song it should not, and the song is older than the ship.", 8));

    private static void WriteCover(IFileSystem files, string path)
    {
        var cover = new Border { Width = 80, Height = 120, Background = Avalonia.Media.Brushes.Goldenrod };
        cover.Child = new Border { Margin = new Avalonia.Thickness(8), Background = Avalonia.Media.Brushes.SaddleBrown };
        cover.Measure(new Avalonia.Size(80, 120));
        cover.Arrange(new Avalonia.Rect(0, 0, 80, 120));

        using var bitmap = new RenderTargetBitmap(new Avalonia.PixelSize(80, 120));
        bitmap.Render(cover);
        using var png = new MemoryStream();
        bitmap.Save(png, new PngBitmapEncoderOptions());
        files.WriteBytes(path, png.ToArray());
    }

    [AvaloniaTheory]
    [InlineData(1280, 1160, true)]
    [InlineData(1280, 1160, false)]
    [InlineData(1024, 640, true)]
    [InlineData(1024, 640, false)]
    public void TheCatalogueAndAStorysPageAreCapturedWithAndWithoutACover(int width, int height, bool withCover)
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var paths = new AppPaths(Path.Combine(Path.GetTempPath(), "d47-card-captures"));
        var pictures = new SpeakerPictures(new MemoryFileSystem(), paths);
        var id = StoryFixture.Story.Id;

        WriteSquare(pictures.Files, pictures.Default($"{id}.ren"));

        if (withCover)
        {
            WriteCover(pictures.Files, pictures.Default($"{id}.cover"));
            WriteCover(pictures.Files, pictures.Default("the-other-story.cover"));
        }

        var cards = new[]
        {
            StoryFixture.Story with { Cover = $"{id}.cover", Tagline = "A short sentence that sells the story.", Blurb = LongBlurb, CastPictures = [$"{id}.ren"] },
            StoryFixture.Other with { Cover = "the-other-story.cover", Tagline = "Another sentence.", Blurb = LongBlurb, Title = "A Title Long Enough To Wrap Onto A Second Line At Four Hundred And Eighty Pixels Wide Or Narrower" },
        };
        var catalog = new StoryCatalog(cards, [StoryFixture.Written]);
        var shown = Open(running: false, catalog, pictures);

        shown.Window.Width = width;
        shown.Window.Height = height;
        Dispatcher.UIThread.RunJobs();

        var suffix = $"{width}x{height}-{(withCover ? "cover" : "no-cover")}";
        var row = shown.Panel.GetVisualDescendants().OfType<CardGrid>().Single().Children;

        Assert.Equal(withCover ? 2 : 0, Covers(shown.Panel).Count);
        Assert.All(Covers(shown.Panel), image => Assert.Equal(240, ((Border)image.Parent!).Bounds.Height));

        if (width >= 1280)
        {
            Assert.Equal(row.Count, row.Count(card => card.Bounds.Top == 0));

            var blurbs = shown.Panel.GetVisualDescendants().OfType<ClampedText>().ToList();
            Assert.Equal([4, 3], blurbs.Select(blurb => blurb.Lines));
            Assert.All(blurbs, blurb => Assert.EndsWith("…", blurb.Text));
        }

        Save(shown.Window, $"stories-catalogue-{suffix}.png");

        shown.Panel.Nav.GoTo(StoriesView.PageCrumb(id, StoryFixture.Story.Title));
        Dispatcher.UIThread.RunJobs();

        var page = Covers(shown.Panel).Where(image => ((Border)image.Parent!).Width == 288).ToList();
        Assert.Equal(withCover ? 1 : 0, page.Count);
        Assert.All(page, image => Assert.Equal(432, ((Border)image.Parent!).Bounds.Height));
        Save(shown.Window, $"stories-page-{suffix}.png");
        shown.Window.Close();
    }

    [AvaloniaFact]
    public void AShelvedStorysPageOffersContinueStoryInPlaceOfBeginStory()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var card = StoryFixture.Story;

        var surface = Open(running: false, onRecord: new Story
        {
            Id = card.Id,
            Title = card.Title,
            PublicLayer = "-",
            Format = StoryCard.WrittenFormat,
            State = StoryState.Shelved,
            PickedAt = Now.AddHours(-1),
        });

        var panel = surface.Panel;

        panel.Nav.GoTo(new NavCrumb(StoriesView.ReadPrefix + card.Id, card.Title));
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("Continue story", Buttons(panel));
        Assert.DoesNotContain("Begin story", Buttons(panel));
        Assert.DoesNotContain("Pick", Buttons(panel));
        Assert.True(Shows(panel, StoriesView.ShelvedLine));
    }

    /// <summary>Pumps the dispatcher until <paramref name="done"/> holds or five seconds pass.</summary>
    private static bool Until(Func<bool> done)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);

        while (!done() && DateTime.UtcNow < deadline)
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(20);
        }

        return done();
    }

    private static readonly WrittenStory WithRen = StoryFixture.Written with { Cast = [new WrittenMember { Id = "ren", Name = "Ren", Who = "A dock hand.", Role = "the dock hand who knows the old address" }] };

    private static Story RunningWith(params string[] introduced) => new()
    {
        Id = StoryFixture.Story.Id,
        Title = StoryFixture.Story.Title,
        PublicLayer = "-",
        Format = StoryCard.WrittenFormat,
        PickedAt = Now.AddHours(-1),
        Introduced = introduced,
    };

    [AvaloniaFact]
    public void OpeningTheRunningStorysPageFetchesItsFilesAndThenDrawsItsCast()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);
        using var release = new StoryRelease();
        StoryReleaseFixture.ServeAll(release);
        var gate = new TaskCompletionSource();
        release.Hold = (StoryCatalog.SealedExtension, gate.Task);

        var downloads = release.Downloader();
        var id = StoryReleaseFixture.Id;
        var catalog = new StoryCatalog([StoryFixture.Story, StoryFixture.Other]);
        downloads.Landed += () =>
        {
            if (downloads.IsOnDisk(id))
            {
                catalog = new StoryCatalog([StoryFixture.Story, StoryFixture.Other], [WithRen]);
            }
        };

        var surface = Open(running: false, catalogs: () => catalog, downloads: downloads, onRecord: RunningWith("ren"));
        var panel = surface.Panel;

        panel.Nav.GoTo(new NavCrumb(StoriesView.ReadPrefix + id, StoryFixture.Story.Title));
        Dispatcher.UIThread.RunJobs();

        Assert.True(Until(() => release.Asked.Contains(id + StoryCatalog.SealedExtension)));
        Assert.True(Until(() => Progress().IsVisible));
        Assert.Equal(StoriesView.DownloadingText(null), Progress().Text);
        Assert.False(Shows(panel, "Cast"));
        Assert.False(Shows(panel, "Ren"));

        gate.SetResult();

        Assert.True(Until(() => Shows(panel, "Ren")));
        Assert.True(Until(() => !Progress().IsVisible));
        Assert.True(Shows(panel, "Cast"));
        Assert.Equal(1, release.Asked.Count(file => file == id + StoryCatalog.SealedExtension));
        NoHiddenSentence(panel);
        Save(surface.Window, "stories-card-cast-fetched.png");

        surface.Window.Close();

        TextBlock Progress() => panel.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Name == "DownloadProgress");
    }

    [Fact]
    public void AStorysPageSaysHowFarItsDownloadHasGot()
    {
        Assert.Equal("Downloading this story: 40%", StoriesView.DownloadingText(40));
        Assert.Equal("Downloading this story…", StoriesView.DownloadingText(null));
    }

    [AvaloniaFact]
    public void ACastMembersRoleShowsUnderTheirNameWithACapital()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var catalog = new StoryCatalog([StoryFixture.Story, StoryFixture.Other], [WithRen]);
        var surface = Open(running: false, catalog, onRecord: RunningWith("ren"));
        var panel = surface.Panel;

        panel.Nav.GoTo(new NavCrumb(StoriesView.ReadPrefix + StoryReleaseFixture.Id, StoryFixture.Story.Title));
        Dispatcher.UIThread.RunJobs();

        var drawn = Drawn(panel);
        var name = drawn.IndexOf("Ren");

        Assert.True(name >= 0);
        Assert.Equal("The dock hand who knows the old address", drawn[name + 1]);
        Save(surface.Window, "stories-cast-role.png");

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void WithNoStoriesThePageSaysSo()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var surface = Open(running: false, StoryFixture.Empty);

        Assert.True(Shows(surface.Panel, "No stories yet."));
        Save(surface.Window, "stories-empty.png");

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void WithAStoryRunningItLeadsTheListAndAnotherCardOffersSwitch()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var surface = Open(running: true);
        var panel = surface.Panel;

        Assert.True(Shows(panel, "Your story — chapter 1 under way."));
        Assert.Contains("Abandon", Buttons(panel));
        Assert.Contains("Read the chapter", Buttons(panel));
        Save(surface.Window, "stories-running.png");
        Assert.False(Shows(panel, StoriesView.PickingLine));

        panel.Nav.GoTo(new NavCrumb(StoriesView.ReadPrefix + StoryFixture.Other.Id, StoryFixture.Other.Title));
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("Switch", Buttons(panel));
        Assert.DoesNotContain("Begin story", Buttons(panel));
        Assert.True(Shows(panel, StoriesView.PickingLine));

        panel.Nav.GoTo(new NavCrumb(StoriesView.ReadPrefix + StoryFixture.Story.Id, StoryFixture.Story.Title));
        Dispatcher.UIThread.RunJobs();

        Assert.True(Shows(panel, "This is your story."));
        Assert.False(Shows(panel, StoriesView.PickingLine));

        surface.Window.Close();
    }

    private static readonly StoryCatalog ThreeInTheCast = new(
        [StoryFixture.Story, StoryFixture.Other],
        [
            StoryFixture.Written with
            {
                Cast =
                [
                    new WrittenMember { Id = "ren", Name = "Ren", Who = "A dock hand.", Role = "a dock hand" },
                    new WrittenMember { Id = "dane", Name = "Dane", Who = "A broker.", Role = "a broker" },
                    new WrittenMember { Id = "vex", Name = "Vex", Who = "A rival.", Role = "a rival" },
                ],
            },
        ]);

    [AvaloniaFact]
    public void ARunningStorysPageListsTheCastIntroducedSoFarAndAnUnbegunOnesListsNone()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var running = Open(running: false, ThreeInTheCast, onRecord: RunningWith("ren", "dane"));
        running.Panel.Nav.GoTo(StoriesView.PageCrumb(StoryFixture.Story.Id, StoryFixture.Story.Title));
        Dispatcher.UIThread.RunJobs();

        var drawn = Drawn(running.Panel);
        Assert.True(drawn.IndexOf("Ren") >= 0 && drawn.IndexOf("Ren") < drawn.IndexOf("Dane"));
        Assert.DoesNotContain("Vex", drawn);
        running.Window.Close();

        var unpicked = Open(running: false, ThreeInTheCast);
        unpicked.Panel.Nav.GoTo(StoriesView.PageCrumb(StoryFixture.Story.Id, StoryFixture.Story.Title));
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotContain("Ren", Drawn(unpicked.Panel));
        unpicked.Window.Close();
    }

    [AvaloniaFact]
    public void AMemberIntroducedAfterThePageWasDrawnAppearsInItsCast()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var surface = Open(running: false, ThreeInTheCast, onRecord: RunningWith("ren"));
        surface.Panel.Nav.GoTo(StoriesView.PageCrumb(StoryFixture.Story.Id, StoryFixture.Story.Title));
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("Ren", Drawn(surface.Panel));
        Assert.DoesNotContain("Dane", Drawn(surface.Panel));

        surface.Director.Introduced("F1", StoryFixture.Story.Id, "dane");
        Dispatcher.UIThread.RunJobs();

        var drawn = Drawn(surface.Panel);
        Assert.True(drawn.IndexOf("Ren") >= 0 && drawn.IndexOf("Ren") < drawn.IndexOf("Dane"));
        surface.Window.Close();
    }

    [AvaloniaFact]
    public void APickedStoryLosesBeginAndOffersTryAgainOnceItsChapterDoesNotStart()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        // Chapter one needs a station found, and the director has no station search.
        var step = new WrittenStep { Trigger = new AdventureTrigger { Kind = TriggerKind.Dock }, Find = WrittenStep.FindStation };
        var chapter = new WrittenChapter { Title = "C1", Objectives = [new WrittenObjective { Title = "O1", Steps = [step] }] };
        var surface = Open(running: false, new StoryCatalog([StoryFixture.Story, StoryFixture.Other], [StoryFixture.Written with { Id = StoryFixture.Other.Id, Chapters = [chapter] }]));
        var panel = surface.Panel;

        panel.Nav.GoTo(new NavCrumb(StoriesView.ReadPrefix + StoryFixture.Other.Id, StoryFixture.Other.Title));
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("Begin story", Buttons(panel));
        Assert.DoesNotContain("Try again", Buttons(panel));

        panel.GetVisualDescendants().OfType<Button>().Single(button => button.Content as string == "Begin story")
            .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

        Assert.True(Until(() => surface.Director.WriteFailed("F1") && Buttons(panel).Contains("Try again")));
        Assert.DoesNotContain("Begin story", Buttons(panel));
        Assert.True(Shows(panel, "This is your story."));
        Save(surface.Window, "stories-card-try-again.png");

        surface.Window.Close();
    }
}
