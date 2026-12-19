using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using D47.App.Theming;
using D47.Core.Adventures;
using D47.Core.Interface;
using Xunit;
using static D47.App.Tests.NotForMeGroupFixture;

namespace D47.App.Tests;

/// <summary>On a stock story's chapter page, Mark done sits under the objective with no way to change it, and Story on is in a row below. Captures go to <see cref="TestSurface.CaptureDirectory"/>.</summary>
[Trait("Category", "Integration")]
public sealed class MarkDoneSitsUnderTheObjectiveTests
{
    [AvaloniaFact]
    public void TheNextGroupHoldsTheObjectiveAndOnlyMarkDone()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var surface = Open(TriggerKind.Arrive);
        ReadChapter(surface);
        Save(surface.Window, "mark-done-under-objective-chapter.png");

        var head = Assert.IsAssignableFrom<TextBlock>(Starting(surface.Panel, "Next"));
        var objective = Assert.IsAssignableFrom<TextBlock>(Starting(surface.Panel, "Arrive"));
        var done = Assert.IsAssignableFrom<Button>(Pressable(surface.Panel, "Mark done"));
        var storyOn = Assert.Single(surface.Panel.GetVisualDescendants().OfType<CheckBox>(), box => box.Content is TextBlock { Text: "Story on" });

        Assert.True(Top(head, surface.Window) < Top(objective, surface.Window));
        Assert.True(Bottom(objective, surface.Window) <= Top(done, surface.Window));
        Assert.True(Bottom(done, surface.Window) <= Top(storyOn, surface.Window));

        foreach (var gone in new[] { "Change objective", "Never ask this", "Write chapter again" })
        {
            Assert.Null(Pressable(surface.Panel, gone));
        }

        surface.Window.Close();
    }

    [AvaloniaFact]
    public void TheBeaconScanCanBeMarkedDoneAndNotChanged()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var surface = Open(TriggerKind.Beacon);
        ReadChapter(surface);

        Assert.NotNull(Pressable(surface.Panel, "Mark done"));
        Assert.Null(Pressable(surface.Panel, "Never ask this"));

        surface.Window.Close();
    }
}
