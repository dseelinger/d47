using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using D47.App.Theming;
using D47.Core.Adventures;
using D47.Core.Interface;
using Xunit;
using static D47.App.Tests.NotForMeGroupFixture;

namespace D47.App.Tests;

/// <summary>The Stories tab's current-story strip draws the objective on the card and Mark done in the one row of buttons under it, and draws neither for an objective that cannot be marked done.</summary>
[Trait("Category", "Integration")]
public sealed class TheStripShowsTheObjectiveMarkDoneFiresTests
{
    [AvaloniaFact]
    public void TheObjectiveIsOnTheCardAndOnlyMarkDoneIsInItsRowOfButtons()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var surface = Open(TriggerKind.Arrive);
        Save(surface.Window, "mark-done-under-objective-strip.png");

        var objective = Assert.IsAssignableFrom<TextBlock>(Starting(surface.Panel, "Arrive"));
        var done = Assert.IsAssignableFrom<Button>(Pressable(surface.Panel, "Mark done"));
        var read = Assert.IsAssignableFrom<Button>(Pressable(surface.Panel, "Read the chapter"));

        Assert.True(Bottom(objective, surface.Window) <= Top(done, surface.Window));
        Assert.Same(read.Parent, done.Parent);
        Assert.Null(Pressable(surface.Panel, "Change objective"));
        Assert.Null(Pressable(surface.Panel, "Never ask this"));

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void AnObjectiveThatCannotBeMarkedDoneIsNotDrawn()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var surface = Open(TriggerKind.Arrive);
        Assert.Null(surface.Stories!.Stories!.SetOn("F1", false, DateTimeOffset.Now));
        Dispatcher.UIThread.RunJobs();
        Save(surface.Window, "mark-done-under-objective-strip-none.png");

        Assert.Null(Pressable(surface.Panel, "Mark done"));
        Assert.Null(Starting(surface.Panel, "Arrive"));
        Assert.NotNull(Pressable(surface.Panel, "Read the chapter"));

        surface.Window.Close();
    }
}
