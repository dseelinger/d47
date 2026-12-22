using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using D47.App.Settings;
using D47.Core.Capabilities.Builtin;
using Xunit;

namespace D47.App.Tests;

/// <summary>The Stories tab's settings strip has a Raise my weakest areas checkbox above the career ratings, clear until it is ticked.</summary>
public sealed class TheStoriesStripOffersRaiseMyWeakestAreasTests
{
    [Trait("Category", "Integration")]
    [AvaloniaFact]
    public void TickingItOnTheStoriesTabTurnsItOn()
    {
        using var look = AppLook.Put();

        var (settings, viewState, _) = TestSurface.Create();
        var view = new SettingsView();

        viewState.Save(viewState.Load().With("adventures", expanded: true));
        view.Attach(settings, viewState, tabPlaceId: "adventures");

        var window = new Window { Content = view, Width = 640, Height = 900 };
        window.Show();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        var box = Assert.IsType<CheckBox>(view.ControlFor(settings, AdventureCapability.RaiseWeakestAreasKey));
        var rating = Assert.IsAssignableFrom<Control>(view.ControlFor(settings, AdventureCapability.RatingKeyPrefix + "combat"));

        Assert.True(box.IsEffectivelyVisible);
        Assert.False(box.IsChecked);
        Assert.True(box.TranslatePoint(default, view)!.Value.Y < rating.TranslatePoint(default, view)!.Value.Y);

        box.IsChecked = true;
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.True(settings.Current.RaiseWeakestAreas);

        using (var frame = window.CaptureRenderedFrame()!)
        {
            frame.SaveCapture("stories-strip-raise-weakest-areas.png");
        }

        window.Close();
    }
}
