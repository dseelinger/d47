using D47.Core.Storage;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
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
/// The Stories page lists every card by title, level and blurb, and the running story, a card reads in full with Begin story, Continue story or Switch,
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
        Assert.True(Shows(panel, "Archivist"));
        Assert.False(Shows(panel, "Whydunit"));
        Assert.True(Shows(panel, StoryFixture.Story.Blurb));
        Assert.False(Shows(panel, StoryFixture.Story.InYourWords));
        NoHiddenSentence(panel);
        Save(surface.Window, "stories-root.png");

        panel.Nav.GoTo(new NavCrumb(StoriesView.ReadPrefix + StoryFixture.Other.Id, StoryFixture.Other.Title));
        Dispatcher.UIThread.RunJobs();

        Assert.Contains("Begin story", Buttons(panel));
        Assert.DoesNotContain(panel.GetVisualDescendants().OfType<TextBlock>(), block => block.Text?.Contains("19 chapters", StringComparison.Ordinal) == true || block.Text?.Contains("new commander", StringComparison.OrdinalIgnoreCase) == true);
        Assert.False(Shows(panel, "Buddy Love"));
        Assert.True(Shows(panel, "Core: Archivist"));
        Assert.True(Shows(panel, StoryFixture.Other.Blurb));
        Assert.True(Shows(panel, "In your words"));
        Assert.True(Shows(panel, "The beacon"));
        NoHiddenSentence(panel);
        Save(surface.Window, "stories-card.png");

        surface.Window.Close();
    }

    private static void WriteSquare(IFileSystem files, string path, Avalonia.Media.IBrush? fill = null)
    {
        var square = new Border { Width = 64, Height = 64, Background = fill ?? Avalonia.Media.Brushes.Goldenrod };
        square.Measure(new Avalonia.Size(64, 64));
        square.Arrange(new Avalonia.Rect(0, 0, 64, 64));

        using var bitmap = new RenderTargetBitmap(new Avalonia.PixelSize(64, 64));
        bitmap.Render(square);
        using var png = new MemoryStream();
        bitmap.Save(png, new PngBitmapEncoderOptions());
        files.WriteBytes(path, png.ToArray());
    }

    private static List<Image> CastStrip(PanelView panel) =>
        [.. panel.GetVisualDescendants().OfType<Avalonia.Controls.Panel>()
            .Where(strip => Avalonia.Automation.AutomationProperties.GetName(strip) == "Cast")
            .SelectMany(strip => strip.Children.OfType<Image>())];

    [AvaloniaFact]
    public void ACardShowsThePicturesOfItsPrimaryCastThatAreOnDisk()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var paths = new AppPaths(Path.Combine(Path.GetTempPath(), "d47-cast-strip"));
        var pictures = new SpeakerPictures(new MemoryFileSystem(), paths);
        var id = StoryFixture.Story.Id;

        WriteSquare(pictures.Files, pictures.Default($"{id}.ren"));
        WriteSquare(pictures.Files, pictures.Default($"{id}.cray.for-woman"));
        WriteSquare(pictures.Files, pictures.Chosen($"{id}.ila"));

        var card = StoryFixture.Story with
        {
            CastPictures = [$"{id}.ren", $"{id}.cray.for-man", $"{id}.cray.for-woman", $"{id}.ila", $"{id}.absent"],
        };
        var catalog = new StoryCatalog([card, StoryFixture.Other], () => [StoryFixture.Secret]);

        var woman = Open(running: false, catalog, () => CommanderGender.Woman, pictures);
        var strip = CastStrip(woman.Panel);

        Assert.Equal(3, strip.Count);
        Assert.All(strip.Skip(1), image => Assert.Equal(44, image.Bounds.Width));
        Assert.All(strip.Skip(1), image => Assert.Equal(44, image.Bounds.Height));
        Assert.Equal(strip[0].Bounds.Width, strip[0].Bounds.Height);
        Assert.True(strip[0].Bounds.Width > 44);
        var largeWidth = strip[0].Bounds.Width;
        Save(woman.Window, "stories-cast-strip.png");
        woman.Window.Close();

        var unset = Open(running: false, catalog, () => null, pictures);
        Assert.Equal(2, CastStrip(unset.Panel).Count);
        unset.Window.Close();

        var lone = Open(running: false, new StoryCatalog([StoryFixture.Story with { CastPictures = [$"{id}.ren"] }, StoryFixture.Other], () => [StoryFixture.Secret]), () => CommanderGender.Woman, pictures);
        var one = CastStrip(lone.Panel);
        Assert.Single(one);
        Assert.Equal(one[0].Bounds.Width, one[0].Bounds.Height);
        Assert.Equal(largeWidth, one[0].Bounds.Width);
        lone.Window.Close();

        var none = Open(running: false, new StoryCatalog([StoryFixture.Story, StoryFixture.Other], () => [StoryFixture.Secret]), () => CommanderGender.Woman, pictures);
        Assert.Empty(CastStrip(none.Panel));
        none.Window.Close();
    }

    [AvaloniaFact]
    public void ACardShowsTheManVersionUntilTheGenderIsChosenAndThenChangesInPlace()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var pictures = new SpeakerPictures(new MemoryFileSystem(), new AppPaths(Path.Combine(Path.GetTempPath(), "d47-cast-version")));
        var id = StoryFixture.Story.Id;
        var forMan = $"{id}.cray.{StorySpeakerVersions.ForManKey}";
        var forWoman = $"{id}.cray.{StorySpeakerVersions.ForWomanKey}";

        WriteSquare(pictures.Files, pictures.Default(forMan), Avalonia.Media.Brushes.SteelBlue);
        WriteSquare(pictures.Files, pictures.Default(forWoman), Avalonia.Media.Brushes.Goldenrod);

        string? gender = null;
        var catalog = new StoryCatalog(
            [.. StoryFixture.Versioned.Cards.Select(card => card.Id == id ? card with { CastPictures = [forMan, forWoman] } : card)],
            () => [.. StoryFixture.Versioned.Secrets]);
        var surface = Open(running: false, catalog, () => gender, pictures);
        var panel = surface.Panel;
        surface.Director.SetGender = chosen => gender = chosen;
        surface.Window.Width = 1600;

        Dispatcher.UIThread.RunJobs();

        var man = Assert.Single(CastStrip(panel)).Source;
        Save(surface.Window, "stories-card-version-unset.png");

        panel.Nav.GoTo(new NavCrumb(StoriesView.ReadPrefix + id, StoryFixture.Story.Title));
        Dispatcher.UIThread.RunJobs();
        Assert.Same(man, Assert.Single(CastStrip(panel)).Source);

        panel.GetVisualDescendants().OfType<D47.App.Controls.Segment>().Single()
            .GetVisualDescendants().OfType<RadioButton>().Last().IsChecked = true;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(CommanderGender.Woman, gender);
        Assert.NotSame(man, Assert.Single(CastStrip(panel)).Source);
        Save(surface.Window, "stories-card-version-woman.png");

        surface.Window.Close();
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
        release.ServeSealed(PrimaryRen);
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
        Assert.False(Shows(panel, "Cast"));
        Assert.False(Shows(panel, "Ren"));

        gate.SetResult();

        Assert.True(Until(() => Shows(panel, "Ren")));
        Assert.True(Shows(panel, "Cast"));
        Assert.Contains("Begin story", Buttons(panel));
        Assert.Equal(1, release.Asked.Count(file => file == id + StoryCatalog.SealedExtension));
        NoHiddenSentence(panel);
        Save(surface.Window, "stories-card-cast-fetched.png");

        surface.Window.Close();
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

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ARepublishedPictureIsRedrawnWhenTheListLands(bool onStorysPage, bool chosen)
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);
        using var release = new StoryRelease();
        var picture = StoryReleaseFixture.Id + ".ren";
        // The old picture is square and the new one is not, so the drawn bitmap says which it is.
        var old = TheCommandersPictureReplacesTheDefaultTests.Jpeg(40, 40, Avalonia.Media.Colors.Red);
        var republished = TheCommandersPictureReplacesTheDefaultTests.Jpeg(40, 20, Avalonia.Media.Colors.Blue);
        ARepublishedPictureReplacesTheOneOnDiskTests.ServeIndex(release, [(picture, ARepublishedPictureReplacesTheOneOnDiskTests.Hash(republished))]);
        release.Serve(picture + ".jpg", republished);
        var onDisk = Path.Combine(release.Folder, picture + ".jpg");
        File.WriteAllBytes(onDisk, old);
        File.SetLastWriteTimeUtc(onDisk, Now.UtcDateTime.AddDays(-1));
        var gate = new TaskCompletionSource();
        release.Hold = (StoryCatalog.IndexFile, gate.Task);

        var pictures = new SpeakerPictures(new DiskFileSystem(), Path.Combine(release.Folder, "chosen"), Path.Combine(release.Folder, "shipped"), release.Folder);

        if (chosen)
        {
            Directory.CreateDirectory(Path.Combine(release.Folder, "chosen"));
            File.WriteAllBytes(pictures.Chosen(picture), old);
        }

        var card = StoryFixture.Story with { CastPictures = [picture] };
        var catalog = new StoryCatalog([card, StoryFixture.Other], () => [PrimaryRen]);
        var surface = Open(running: false, catalog, () => CommanderGender.Woman, pictures, downloads: release.Downloader());
        var panel = surface.Panel;

        if (onStorysPage)
        {
            panel.Nav.GoTo(new NavCrumb(StoriesView.ReadPrefix + card.Id, card.Title));
            Dispatcher.UIThread.RunJobs();
        }

        bool Square(bool square) => (onStorysPage
                ? panel.GetVisualDescendants().OfType<PictureChooser>().SelectMany(chooser => chooser.Children.OfType<Image>())
                : CastStrip(panel))
            .Select(image => ((Bitmap)image.Source!).PixelSize)
            .ToList() is [var size, ..] && (size.Width == size.Height) == square;

        Assert.True(Square(true));

        gate.SetResult();

        Assert.True(Until(() => File.ReadAllBytes(onDisk).SequenceEqual(republished) && Square(chosen)));

        if (chosen)
        {
            Assert.Equal(old, File.ReadAllBytes(pictures.Chosen(picture)));
        }

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void WithDownloadsOffOpeningAStorysPageFetchesNothing()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);
        using var release = new StoryRelease();
        StoryReleaseFixture.ServeAll(release);

        var downloads = release.Downloader(allowed: false);
        var empty = new StoryCatalog([StoryFixture.Story, StoryFixture.Other], () => []);
        var surface = Open(running: false, catalogs: () => empty, downloads: downloads);

        surface.Panel.Nav.GoTo(new NavCrumb(StoriesView.ReadPrefix + StoryReleaseFixture.Id, StoryFixture.Story.Title));
        Dispatcher.UIThread.RunJobs();
        Thread.Sleep(200);
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(release.Asked);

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

        var week = StoryFixture.Secret with { Id = "the-short-story", Clues = [.. StoryFixture.Secret.Clues.Take(StoryPacing.OneWeek.Clues)] };
        var catalog = new StoryCatalog([StoryFixture.Story, StoryFixture.Story with { Id = "the-short-story", Title = "The Short Story" }, StoryFixture.Other], () =>
            [StoryFixture.Secret, week, StoryFixture.Secret with { Id = StoryFixture.Other.Id }]);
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
    public void AStoryWithNoBeaconShowsNoCoreAndNoBeacon()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var plain = StoryFixture.Story with { Beacon = null };
        var surface = Open(running: false, new StoryCatalog([plain], () => [StoryFixture.Secret]));
        var panel = surface.Panel;
        var core = D47.Core.Persona.PersonaCatalog.Resolve(plain.Core).Name;

        Assert.DoesNotContain(Drawn(panel), text => text.Contains(core, StringComparison.Ordinal));
        Save(surface.Window, "stories-no-beacon-card.png");

        panel.Nav.GoTo(new NavCrumb(StoriesView.ReadPrefix + plain.Id, plain.Title));
        Dispatcher.UIThread.RunJobs();

        Assert.True(Shows(panel, StoriesView.PickingLineNoBeacon));
        Assert.DoesNotContain(Drawn(panel), text => text.Contains("beacon", StringComparison.OrdinalIgnoreCase) || text.StartsWith("Core:", StringComparison.Ordinal));
        Save(surface.Window, "stories-no-beacon-page.png");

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
