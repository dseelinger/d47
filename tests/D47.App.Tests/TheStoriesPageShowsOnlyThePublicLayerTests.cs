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
        Func<string?>? gender = null,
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
                PublicLayer = card.Describe(),
                Chapters = ["the-first-light"],
                PickedAt = Now.AddHours(-1),
            });
        }

        if (onRecord is not null)
        {
            stories.Save("F1", onRecord);
        }

        var generator = AdventureFixture.Generator();

        var director = new StoryDirector(
            stories, book, catalogs ?? (() => catalog ?? StoryFixture.Catalog), generator.GenerateAsync, () => null, _ => { }, NullLogger.Instance)
        {
            Gender = gender ?? (() => null),
        };

        var surface = new AdventureSurface(
            book, generator, () => null, () => "F1", () => Now, _ => { }, () => true, () => null, () => { },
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

        foreach (var secret in StoryFixture.Catalog.Secrets)
        {
            foreach (var (_, field) in secret.Texts().Where(text => text.Text.Length > 0))
            {
                Assert.True(!drawn.Contains(field, StringComparison.OrdinalIgnoreCase), $"The page draws hidden text from {secret.Id}.");
            }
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
        Assert.False(Shows(panel, "1 year"));
        Assert.True(Shows(panel, StoryFixture.Story.Blurb));
        Assert.False(Shows(panel, StoryFixture.Story.InYourWords));
        NoHiddenSentence(panel);
        Save(surface.Window, "stories-root.png");

        panel.Nav.GoTo(new NavCrumb(StoriesView.ReadPrefix + StoryFixture.Other.Id, StoryFixture.Other.Title));
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("Begin story", Buttons(panel));
        Assert.True(Shows(panel, "Buddy Love · Archivist"));
        Assert.False(Shows(panel, "1 year · For a new commander: no engineering done yet."));
        Assert.True(Shows(panel, StoryFixture.Other.Blurb));
        Assert.False(Shows(panel, "In your words"));
        Assert.True(Shows(panel, "The beacon"));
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
        var catalog = new StoryCatalog([card, StoryFixture.Other with { Cover = "the-other-story.cover" }], () => [StoryFixture.Secret]);

        var shown = Open(running: false, catalog, () => CommanderGender.Woman, pictures);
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
        var catalog = new StoryCatalog(cards, () => [StoryFixture.Secret]);
        var shown = Open(running: false, catalog, () => CommanderGender.Woman, pictures);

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
            PublicLayer = card.Describe(),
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

    [AvaloniaFact]
    public void PickWaitsForTheCommandersGender()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        string? gender = null;
        var surface = Open(running: false, StoryFixture.Versioned, () => gender);
        var panel = surface.Panel;
        surface.Director.SetGender = chosen => gender = chosen;

        panel.Nav.SelectRoot(AdventuresPage.RootKey);
        panel.Nav.GoTo(new NavCrumb(StoriesView.ReadPrefix + StoryFixture.Story.Id, StoryFixture.Story.Title));
        Dispatcher.UIThread.RunJobs();

        Button Pick() => panel.GetVisualDescendants().OfType<Button>().Single(button => button.Content as string == "Begin story");

        Assert.True(Shows(panel, "Your Commander is"));
        Assert.True(Shows(panel, StoryDirector.NeedsGender));
        Assert.False(Pick().IsEnabled);
        Save(surface.Window, "stories-card-gender-unset.png");

        var segment = panel.GetVisualDescendants().OfType<D47.App.Controls.Segment>().Single();
        segment.GetVisualDescendants().OfType<RadioButton>().Last().IsChecked = true;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(CommanderGender.Woman, gender);
        Assert.True(Pick().IsEnabled);
        Assert.False(panel.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Text == StoryDirector.NeedsGender).IsEffectivelyVisible);
        Save(surface.Window, "stories-card-gender-set.png");

        surface.Window.Close();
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

    private static readonly StorySecret PrimaryRen = StoryReleaseFixture.Secret with
    {
        Cast = [.. StoryReleaseFixture.Secret.Cast.Select(member => member.Id == "ren" ? member with { Primary = true } : member)],
    };

    [AvaloniaFact]
    public void OpeningAStorysPageFetchesItsHiddenLayerAndThenDrawsItsCast()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);
        using var release = new StoryRelease();
        StoryReleaseFixture.ServeAll(release);
        var gate = new TaskCompletionSource();
        release.Hold = (StoryCatalog.SealedExtension, gate.Task);

        var downloads = release.Downloader();
        var id = StoryReleaseFixture.Id;
        var catalog = new StoryCatalog([StoryFixture.Story, StoryFixture.Other], () => []);
        downloads.Landed += () =>
        {
            if (downloads.IsOnDisk(id))
            {
                catalog = new StoryCatalog([StoryFixture.Story, StoryFixture.Other], () => [PrimaryRen]);
            }
        };

        var surface = Open(running: false, gender: () => CommanderGender.Woman, catalogs: () => catalog, downloads: downloads);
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
        Assert.Contains("Begin story", Buttons(panel));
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

        var withRole = PrimaryRen with
        {
            Cast = [.. PrimaryRen.Cast.Select(member => member.Id == "ren" ? member with { Role = "the dock hand who knows the old address" } : member)],
        };
        var catalog = new StoryCatalog([StoryFixture.Story, StoryFixture.Other], () => [withRole]);
        var surface = Open(running: false, catalogs: () => catalog, gender: () => CommanderGender.Woman);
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

    [AvaloniaFact]
    public void AScanOnRecordTakesTheTripOffALongStorysPage()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var week = StoryFixture.Story with { Length = StoryPacing.OneWeek.Key };
        var catalog = new StoryCatalog([StoryFixture.Story, week with { Id = "the-short-story", Title = "The Short Story" }, StoryFixture.Other], () =>
            [StoryFixture.Secret, StoryFixture.Secret with { Id = "the-short-story" }, StoryFixture.Secret with { Id = StoryFixture.Other.Id }]);
        var surface = Open(running: false, catalog, onRecord: new Story
        {
            Id = StoryFixture.Other.Id,
            Title = StoryFixture.Other.Title,
            PublicLayer = StoryFixture.Other.Describe(),
            State = StoryState.Finished,
            PickedAt = Now.AddDays(-200),
            BeaconScanAt = Now.AddDays(-199),
            BeaconSystems = [13872878396833],
            StoppedAt = Now.AddDays(-1),
        });
        var panel = surface.Panel;

        panel.Nav.GoTo(new NavCrumb(StoriesView.ReadPrefix + StoryFixture.Story.Id, StoryFixture.Story.Title));
        Dispatcher.UIThread.RunJobs();

        Assert.True(Shows(panel, StoriesView.PickingLineRemembered));
        Assert.False(Shows(panel, StoriesView.PickingLine));
        Assert.False(Shows(panel, "The beacon calls."));

        panel.Nav.GoTo(new NavCrumb(StoriesView.ReadPrefix + "the-short-story", "The Short Story"));
        Dispatcher.UIThread.RunJobs();

        Assert.True(Shows(panel, StoriesView.PickingLine));
        Assert.True(Shows(panel, "The beacon calls."));

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void ARunningStorysCardListsItsIntroducedCastAfterThePrimaryCast()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var secret = StoryFixture.Secret with
        {
            Cast =
            [
                new StorySpeaker { Id = "ren", Name = "Ren", Who = "A dock hand.", Provider = StorySpeaker.Kokoro, Voice = "bm_george", Primary = true },
                new StorySpeaker { Id = "dane", Name = "Dane", Who = "A broker.", Provider = StorySpeaker.Kokoro, Voice = "bm_lewis" },
                new StorySpeaker { Id = "vex", Name = "Vex", Who = "A rival.", Provider = StorySpeaker.Kokoro, Voice = "bm_fable" },
            ],
        };
        var catalog = new StoryCatalog([StoryFixture.Story, StoryFixture.Other], () => [secret]);
        var crumb = new NavCrumb(StoriesView.ReadPrefix + StoryFixture.Story.Id, StoryFixture.Story.Title);

        var running = Open(running: false, catalog, onRecord: new Story
        {
            Id = StoryFixture.Story.Id,
            Title = StoryFixture.Story.Title,
            PublicLayer = StoryFixture.Story.Describe(),
            PickedAt = Now.AddHours(-1),
            Introduced = ["dane"],
        });
        running.Panel.Nav.GoTo(crumb);
        Dispatcher.UIThread.RunJobs();

        var drawn = Drawn(running.Panel);
        Assert.True(drawn.IndexOf("Ren") >= 0 && drawn.IndexOf("Ren") < drawn.IndexOf("Dane"));
        Assert.DoesNotContain("Vex", drawn);
        running.Window.Close();

        var unpicked = Open(running: false, catalog);
        unpicked.Panel.Nav.GoTo(crumb);
        Dispatcher.UIThread.RunJobs();

        drawn = Drawn(unpicked.Panel);
        Assert.Contains("Ren", drawn);
        Assert.DoesNotContain("Dane", drawn);
        unpicked.Window.Close();
    }

    [AvaloniaFact]
    public void AMemberIntroducedAfterThePageWasDrawnAppearsInItsCast()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var secret = StoryFixture.Secret with
        {
            Cast =
            [
                new StorySpeaker { Id = "ren", Name = "Ren", Who = "A dock hand.", Provider = StorySpeaker.Kokoro, Voice = "bm_george", Primary = true },
                new StorySpeaker { Id = "dane", Name = "Dane", Who = "A broker.", Provider = StorySpeaker.Kokoro, Voice = "bm_lewis" },
            ],
        };
        var catalog = new StoryCatalog([StoryFixture.Story, StoryFixture.Other], () => [secret]);
        var surface = Open(running: false, catalog, onRecord: new Story
        {
            Id = StoryFixture.Story.Id,
            Title = StoryFixture.Story.Title,
            PublicLayer = StoryFixture.Story.Describe(),
            PickedAt = Now.AddHours(-1),
        });

        surface.Panel.Nav.GoTo(new NavCrumb(StoriesView.ReadPrefix + StoryFixture.Story.Id, StoryFixture.Story.Title));
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("Ren", Drawn(surface.Panel));
        Assert.DoesNotContain("Dane", Drawn(surface.Panel));

        surface.Director.Introduced("F1", StoryFixture.Story.Id, "dane");
        Dispatcher.UIThread.RunJobs();

        var drawn = Drawn(surface.Panel);
        Assert.True(drawn.IndexOf("Ren") >= 0 && drawn.IndexOf("Ren") < drawn.IndexOf("Dane"));
        surface.Window.Close();
    }

    private static List<CheckBox> BeaconAgainBoxes(PanelView panel) =>
        [.. panel.GetVisualDescendants().OfType<CheckBox>().Where(box => box.Name == "BeaconAgain")];

    [AvaloniaFact]
    public void TheBeaconAgainBoxIsDrawnOnlyOnceAScanIsOnRecord()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var bare = Open(running: false);

        Assert.Empty(BeaconAgainBoxes(bare.Panel));
        Assert.False(Shows(bare.Panel, StoriesView.BeaconAgainNote));

        bare.Window.Close();

        var surface = Open(running: false, onRecord: new Story
        {
            Id = StoryFixture.Other.Id,
            Title = StoryFixture.Other.Title,
            PublicLayer = StoryFixture.Other.Describe(),
            State = StoryState.Finished,
            PickedAt = Now.AddDays(-200),
            BeaconScanAt = Now.AddDays(-199),
            BeaconSystems = [13872878396833],
            StoppedAt = Now.AddDays(-1),
        });

        var box = Assert.Single(BeaconAgainBoxes(surface.Panel));

        Assert.False(box.IsChecked);
        Assert.True(Shows(surface.Panel, StoriesView.BeaconAgainNote));

        box.IsChecked = true;
        Dispatcher.UIThread.RunJobs();

        Assert.True(surface.Director.Stories.BeaconForgotten("F1"));
        Assert.True(Assert.Single(BeaconAgainBoxes(surface.Panel)).IsChecked);

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void APickedStoryLosesPickAndOffersWriteItAgainOnceItsChapterFails()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        // The generator has no model, so chapter one is refused.
        var surface = Open(running: false, gender: () => CommanderGender.Woman);
        var panel = surface.Panel;

        panel.Nav.GoTo(new NavCrumb(StoriesView.ReadPrefix + StoryFixture.Other.Id, StoryFixture.Other.Title));
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("Begin story", Buttons(panel));
        Assert.DoesNotContain("Write it again", Buttons(panel));

        panel.GetVisualDescendants().OfType<Button>().Single(button => button.Content as string == "Begin story")
            .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

        Assert.True(Until(() => surface.Director.WriteFailed("F1") && Buttons(panel).Contains("Write it again")));
        Assert.DoesNotContain("Begin story", Buttons(panel));
        Assert.True(Shows(panel, "This is your story."));
        Save(surface.Window, "stories-card-write-again.png");

        surface.Window.Close();
    }
}
