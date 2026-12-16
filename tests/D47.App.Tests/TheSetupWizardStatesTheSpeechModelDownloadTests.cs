using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using D47.App.Settings;
using D47.App.Theming;
using D47.Core.Listening;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>The Listening step says how large the speech model is until it is on disk.</summary>
[Trait("Category", "Integration")]
public class TheSetupWizardStatesTheSpeechModelDownloadTests
{
    [AvaloniaTheory]
    [InlineData("cohere-nano", "Downloads about 481 MB, once.")]
    [InlineData("base.en", "Downloads about 142 MB, once.")]
    [InlineData(null, null)]
    public void TheLocalModelRowStatesTheSize(string? model, string? said)
    {
        using var look = AppLook.Put();
        var (settings, _, _, _, _) = TestSurface.CreateFull();
        new ThemeManager(Application.Current!, NullLogger<ThemeManager>.Instance).FollowSettings(settings);

        var wizard = new SetupWizard(settings, speechModelToFetch: () => SpeechModels.Find(model));
        var host = wizard.Show();

        wizard.Go(SetupWizard.Step.Listening);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        var row = wizard.GetVisualDescendants().OfType<Button>()
            .Single(button => button.Name == $"SetupOption-{SttProviderCatalog.LocalId}");
        var words = string.Join(
            "\n", row.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text ?? string.Empty));
        var everything = string.Join(
            "\n", wizard.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text ?? string.Empty));

        Assert.Equal(said is not null, words.Contains("Downloads about", StringComparison.Ordinal));
        Assert.Contains(said ?? "What you say stays here.", words, StringComparison.Ordinal);
        Assert.Equal(said is null ? 1 : 2, everything.Split("Downloads about").Length);

        if (model is not null)
        {
            host.CaptureRenderedFrame()!.SaveCapture($"setup-listening-{model}.png");
        }

        host.Close();
    }
}
