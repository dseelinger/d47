using D47.Core.Storage;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Panel;
using D47.Core;
using D47.Core.Adventures;
using D47.Core.Audio;
using D47.Core.Configuration;
using D47.Core.Interface;
using D47.Core.Messages;
using D47.Core.Stories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>
/// The running story's page lists the cast members introduced so far, and no one else, with no voice controls (#2943); a waiting message from any cast member carries Change voice (#737).
/// </summary>
[Trait("Category", "Integration")]
public sealed class AnyCastMembersVoiceCanBeChangedFromItsMessageTests
{
    private static readonly StoryCatalog Catalog = new(
        [StoryFixture.Story with
        {
            Blurb = "Juno and Harrow know a song they should not.",
            CastPictures = [$"{StoryFixture.Story.Id}.juno", $"{StoryFixture.Story.Id}.harrow"],
        }],
        [
            StoryFixture.Written with
            {
                Cast =
                [
                    new WrittenMember { Id = "juno", Name = "Juno", Who = "A stowaway.", Role = "the stowaway aboard" },
                    new WrittenMember { Id = "harrow", Name = "Harrow", Who = "A broker.", Role = "the broker" },
                    new WrittenMember { Id = "teller", Name = "Quill", Who = "A bank teller.", Role = "a bank teller" },
                ],
            },
        ]);

    private static (AdventureSurface Surface, StoryDirector Director, Dictionary<string, StoryVoiceChoice> Choices) Open(AppPaths paths)
    {
        var surface = AdventureFixture.Surface(paths);
        var stories = StoryStore.Open(Path.Combine(paths.Data, "story.json"), new DiskFileSystem(), NullLogger<StoryStore>.Instance);
        var choices = new Dictionary<string, StoryVoiceChoice>(StringComparer.Ordinal);
        var director = new StoryDirector(
            stories, surface.Book, () => Catalog, (_, _) => { }, NullLogger.Instance)
        {
            Choices = () => choices,
        };

        var voices = new CastVoiceSurface(
            director.CastMember,
            (key, provider, voice, name) =>
            {
                if (provider is null || voice is null)
                {
                    choices.Remove(key);
                }
                else
                {
                    choices[key] = new StoryVoiceChoice(provider, voice) { VoiceName = name };
                }
            },
            (_, _) => Task.FromResult(VoiceCatalogue.Silent),
            (_, _) => { },
            _ => null);

        return (surface with { Stories = director, CastVoices = voices, Messages = null }, director, choices);
    }

    private static List<string> Drawn(Control control) =>
        [.. control.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text ?? string.Empty)];

    private static List<string> Buttons(Control control) =>
        [.. control.GetVisualDescendants().OfType<Button>().Select(button => button.Content as string ?? string.Empty)];

    private static Window Show(Control page, string capture)
    {
        var window = new Window { Content = page, Width = 640, Height = 900 };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        using (var frame = window.CaptureRenderedFrame()!)
        {
            frame.SaveCapture(capture);
        }

        return window;
    }

    [AvaloniaFact]
    [Trait("Category", "Integration")]
    public void TheReadingPageListsTheTwoIntroducedMembersAndNotTheOther()
    {
        var paths = new AppPaths(TempFolders.Create("d47-cast-voices"));
        paths.EnsureCreated();
        using var look = AppLook.Put(ThemeCatalog.Elite, null);
        var (opened, director, choices) = Open(paths);
        director.Stories.Save("F1", new Story
        {
            Id = StoryFixture.Story.Id,
            Title = StoryFixture.Story.Title,
            PublicLayer = "-",
            Format = StoryCard.WrittenFormat,
            Introduced = ["juno", "harrow"],
        });
        var pictures = new SpeakerPictures(new MemoryFileSystem(), paths);

        foreach (var who in new[] { "juno", "harrow" })
        {
            var square = new Border { Width = 64, Height = 64, Background = Avalonia.Media.Brushes.Goldenrod };
            square.Measure(new Avalonia.Size(64, 64));
            square.Arrange(new Avalonia.Rect(0, 0, 64, 64));
            using var bitmap = new Avalonia.Media.Imaging.RenderTargetBitmap(new Avalonia.PixelSize(64, 64));
            bitmap.Render(square);
            using var png = new MemoryStream();
            bitmap.Save(png, new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
            pictures.Files.WriteBytes(pictures.Default($"{StoryFixture.Story.Id}.{who}"), png.ToArray());
        }

        var surface = opened with { Pictures = pictures };
        choices[$"{StoryFixture.Story.Id}.harrow"] = new StoryVoiceChoice(TtsProviderCatalog.ElevenLabsId, "JBFqnCBsd6RMkjVDRZzb") { VoiceName = "George" };

        var view = new StoriesView(surface, director, new PanelNavigator(), new PanelPrompts(new PanelNavigator(), new Avalonia.Controls.Panel()));
        var page = view.Build(new NavCrumb(StoriesView.ReadPrefix + StoryFixture.Story.Id, StoryFixture.Story.Title))!;
        using var window = new DisposableWindow(Show(page, "story-cast-section.png"));

        var drawn = Drawn(page);

        Assert.Contains("Juno", drawn);
        Assert.Contains("Harrow", drawn);
        Assert.Contains("The stowaway aboard", drawn);
        Assert.Contains("The broker", drawn);
        Assert.DoesNotContain(drawn, text => text.Contains("Quill", StringComparison.Ordinal));
        Assert.DoesNotContain(drawn, text => text.Contains("George", StringComparison.Ordinal) || text.Contains("af_river", StringComparison.Ordinal));
        Assert.DoesNotContain("Change voice", Buttons(page));
        Assert.DoesNotContain("Play sample", Buttons(page));
        Assert.Equal(2, Buttons(page).Count(label => label == "Change picture"));
        Assert.Equal(2, page.GetVisualDescendants().OfType<Image>().Count(image => image.Bounds.Width == 120 && image.Bounds.Height == 120));
    }

    [Trait("Category", "Integration")]
    [AvaloniaFact]
    public void ChangeVoiceStaysBesideThePictureButtonsWhenThePictureIsShownAgain()
    {
        var pictures = new SpeakerPictures(new MemoryFileSystem(), new AppPaths(Path.Combine(Path.GetTempPath(), "d47-cast-voices")));
        var changeVoice = new Button { Content = "Change voice" };

        var chooser = new PictureChooser(pictures, "the-test-story.juno", 240, null, changeVoice);
        var second = new PictureChooser(pictures, "the-test-story.juno", 240, null, changeVoice);

        Assert.Same(second.Children.OfType<StackPanel>().Single(), changeVoice.Parent);
        Assert.DoesNotContain(changeVoice, chooser.Children.OfType<StackPanel>().Single().Children);
    }

    private sealed class DisposableWindow(Window window) : IDisposable
    {
        public void Dispose() => window.Close();
    }
}
