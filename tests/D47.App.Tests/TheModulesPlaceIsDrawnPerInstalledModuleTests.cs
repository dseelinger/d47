using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Settings;
using D47.App.Theming;
using D47.Core.Configuration;
using D47.Core.Modules;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.App.Tests.SettingsPageReading;

namespace D47.App.Tests;

/// <summary>The Modules settings place: absent with no module, one group per installed module otherwise.</summary>
[Trait("Category", "Integration")]
public sealed class TheModulesPlaceIsDrawnPerInstalledModuleTests
{
    private static ModuleManifest Manifest(string id, string name, int interval = 120) =>
        new(1, id, name, "Ana Vey", "1.4.0", id + ".exe", [], interval, [], null);

    private static ModulesSource Source(
        IReadOnlyList<InstalledModule> installed, IReadOnlyList<ModuleStatusReport>? statuses = null) =>
        new(
            () => installed,
            () => statuses ?? [],
            _ => { },
            () => [("warden", "Warden")],
            () => [],
            () => []);

    private static SettingsHost Draw(ModulesSource? source)
    {
        var (settings, viewState, paths) = TestSurface.Create();
        return SettingsHost.Open(settings, viewState, paths, modules: source);
    }

    private static T Named<T>(SettingsHost host, string name)
        where T : Control =>
        host.View.GetVisualDescendants().OfType<T>().First(c => c.Name == name);

    [AvaloniaFact]
    public void ThePlaceIsAbsentWithNoModuleInstalled()
    {
        var host = Draw(Source([]));

        Assert.DoesNotContain(PlaceItems(host.View), item => item.IsVisible && Name(item).Text == "Modules");

        host.Close();
    }

    [AvaloniaFact]
    public void EachInstalledModuleGetsAGroupWithItsRows()
    {
        var ledger = new ReadyModule("ledger", Manifest("ledger", "Bounty ledger"), "ledger.exe");
        var comms = new ReadyModule("comms", Manifest("comms", "Comms filter"), "comms.exe");
        var host = Draw(Source([ledger, comms]));

        Assert.Contains(PlaceItems(host.View), item => item.IsVisible && Name(item).Text == "Modules");

        Open(host.View, "modules");

        Assert.Equal(2, host.View.GetVisualDescendants().OfType<StackPanel>().Count(p => p.Name == ModulesPlaceView.GroupName));

        var box = Named<CheckBox>(host, ModulesPlaceView.TurnedOnName + ".ledger");
        Assert.Equal("Run Bounty ledger with D47", ((TextBlock)box.Content!).Text);

        Assert.NotNull(Named<Button>(host, ModulesPlaceView.SpeaksAsName + ".comms"));
        Assert.NotNull(Named<Control>(host, ModulesPlaceView.LeavesName + ".comms"));

        host.Close();
    }

    [AvaloniaFact]
    public void TickingTurnedOnTurnsTheModuleOnAndClearingItTurnsItOff()
    {
        var (settings, viewState, paths) = TestSurface.Create();
        var ledger = new ReadyModule("ledger", Manifest("ledger", "Bounty ledger"), "ledger.exe");
        var host = SettingsHost.Open(settings, viewState, paths, modules: Source([ledger]));

        Open(host.View, "modules");

        Named<CheckBox>(host, ModulesPlaceView.TurnedOnName + ".ledger").IsChecked = true;
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.True(settings.Current.ModuleFor("ledger").Enabled);

        Named<CheckBox>(host, ModulesPlaceView.TurnedOnName + ".ledger").IsChecked = false;
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.False(settings.Current.ModuleFor("ledger").Enabled);

        host.Close();
    }

    [AvaloniaFact]
    public void AnIntervalShorterThanTheModulesMinimumIsDisabled()
    {
        var (settings, viewState, paths) = TestSurface.Create();
        var slow = new ReadyModule("slow", Manifest("slow", "Exo notes", interval: 900), "slow.exe");
        var host = SettingsHost.Open(settings, viewState, paths, modules: Source([slow]));

        settings.Replace("on", s => s with { Modules = new Dictionary<string, ModuleSettings> { ["slow"] = new() { Enabled = true } } });
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Open(host.View, "modules");

        var segment = Named<Segment>(host, ModulesPlaceView.IntervalName + ".slow");
        var buttons = segment.GetVisualDescendants().OfType<Button>().ToList();

        Assert.False(buttons[1].IsEnabled);
        Assert.True(buttons[2].IsEnabled);

        host.Close();
    }

    /// <summary>The settings page on Modules, with one module that has a volume and is stored as <paramref name="chosen"/>.</summary>
    private static SettingsHost DrawWithVolume(ModuleSettings chosen, bool volume = true)
    {
        var (settings, viewState, paths) = TestSurface.Create();
        ModulePlace.Set(settings, "radio", "test", _ => chosen);

        var radio = new ReadyModule("radio", Manifest("radio", "Dockside radio") with { Volume = volume }, "radio.exe");
        var host = SettingsHost.Open(settings, viewState, paths, modules: Source([radio]));

        Open(host.View, "modules");

        return host;
    }

    private static Level? Bar(SettingsHost host) =>
        host.View.GetVisualDescendants().OfType<Level>().SingleOrDefault(c => c.Name == ModulesPlaceView.LevelName + ".radio");

    /// <summary>The middle of segment <paramref name="segment"/>, counted from 1, in the window.</summary>
    private static Point At(SettingsHost host, Level level, int segment)
    {
        var bar = level.GetVisualDescendants().OfType<Grid>().First(grid => grid.ColumnDefinitions.Count == 20);

        return bar.TranslatePoint(new Point(bar.Bounds.Width / 20 * (segment - 0.5), bar.Bounds.Height / 2), host.Window)!.Value;
    }

    [AvaloniaFact]
    public void AModuleWithAVolumeHasALevelDirectlyAboveMuteWhileItIsOn()
    {
        var host = DrawWithVolume(new ModuleSettings { Enabled = true, Level = 0.6 });
        var group = host.View.GetVisualDescendants().OfType<StackPanel>().Single(p => p.Name == ModulesPlaceView.GroupName);
        var mute = Named<CheckBox>(host, ModulesPlaceView.MuteName + ".radio");
        var bar = Bar(host)!;

        Assert.Equal(0.6, bar.Value);
        Assert.False(bar.Muted);

        int RowOf(Control control) => group.Children.IndexOf(group.Children.Single(row => row.IsVisualAncestorOf(control)));

        Assert.Equal(RowOf(mute) - 1, RowOf(bar));

        ModulePlace.Set(host.Settings, "radio", "test", m => m with { Enabled = false });
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.Null(Bar(host));

        host.Close();
    }

    [AvaloniaFact]
    public void AModuleWithoutAVolumeHasMuteAndNoLevel()
    {
        var host = DrawWithVolume(new ModuleSettings { Enabled = true }, volume: false);

        Assert.NotNull(Named<CheckBox>(host, ModulesPlaceView.MuteName + ".radio"));
        Assert.Null(Bar(host));

        host.Close();
    }

    [AvaloniaFact]
    public void OnePressDragsAcrossTheLevelAndStoresEachSegment()
    {
        var host = DrawWithVolume(new ModuleSettings { Enabled = true });
        var bar = Bar(host)!;

        bar.BringIntoView();
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        host.Window.MouseDown(At(host, bar, 4), MouseButton.Left);

        foreach (var segment in new[] { 4, 9, 13 })
        {
            host.Window.MouseMove(At(host, bar, segment), RawInputModifiers.LeftMouseButton);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();

            Assert.Equal(segment * 0.05, host.Settings.Current.ModuleFor("radio").Level, 6);
            Assert.Same(bar, Bar(host));
        }

        host.Window.MouseUp(At(host, bar, 13), MouseButton.Left);

        host.Close();
    }

    [AvaloniaFact]
    public void ALevelChangedElsewhereMovesTheBarInPlace()
    {
        var host = DrawWithVolume(new ModuleSettings { Enabled = true });
        var bar = Bar(host)!;

        ModulePlace.Set(host.Settings, "radio", "test", m => m with { Level = 0.25 });
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        Assert.Same(bar, Bar(host));
        Assert.Equal(0.25, bar.Value);

        host.Close();
    }

    [AvaloniaFact]
    public void MutingDrawsTheLevelMutedAndItCanStillBeMoved()
    {
        using var look = AppLook.ControlKit();
        var host = DrawWithVolume(new ModuleSettings { Enabled = true, Level = 0.6 });

        new ThemeManager(Application.Current!, NullLogger<ThemeManager>.Instance).FollowSettings(host.Settings);
        host.Window.SaveFrame("module-level.png");

        Named<CheckBox>(host, ModulesPlaceView.MuteName + ".radio").IsChecked = true;
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        var bar = Bar(host)!;

        Assert.True(bar.Muted);
        Assert.Equal(0.6, bar.Value);

        host.Window.SaveFrame("module-level-muted.png");

        bar.Focus();
        host.Window.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();

        var stored = host.Settings.Current.ModuleFor("radio");

        Assert.Equal(0.65, stored.Level, 6);
        Assert.True(stored.Muted);

        host.Close();
    }

    [AvaloniaFact]
    public void ARefusedModuleShowsItsNoticeAndACheckboxThatCannotBeTicked()
    {
        var refused = new RefusedModule("signal", ModuleRefusalReason.UnknownContract, "contract 9");
        var host = Draw(Source([refused]));

        Open(host.View, "modules");

        var box = Named<CheckBox>(host, ModulesPlaceView.TurnedOnName + ".signal");
        Assert.False(box.IsEnabled);
        Assert.NotNull(Named<Notice>(host, ModulesPlaceView.NoticeName));

        host.Close();
    }
}
