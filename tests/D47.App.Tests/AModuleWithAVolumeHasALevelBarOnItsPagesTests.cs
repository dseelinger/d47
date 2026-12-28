using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Panel;
using D47.App.Settings;
using D47.Core.Capabilities;
using D47.Core.Configuration;
using D47.Core.Interface;
using D47.Core.Modules;
using Xunit;

namespace D47.App.Tests;

/// <summary>The level bar d47 draws above what a module with a volume sent, setting the level its Settings row shows.</summary>
[Trait("Category", "Integration")]
public sealed class AModuleWithAVolumeHasALevelBarOnItsPagesTests
{
    private const string First = """
        {"parts":[
          {"type":"GroupHead","title":"The War of the Worlds","description":"H. G. Wells"},
          {"type":"DataBlock","cells":[{"label":"Chapter","value":"4"},{"label":"State","value":"Playing","tone":"here"}]},
          {"type":"TileButtons","buttons":[{"label":"Chapters","page":"chapters"}]}
        ]}
        """;

    private const string Chapters = ModulePageDrawing.ButtonName + ".chapters";

    private sealed class Reader(bool volume = true)
    {
        public Dictionary<string, string> Pages { get; } = new(StringComparer.Ordinal)
        {
            ["d47://pages/now"] = First,
            ["d47://pages/chapters"] = """{"parts":[{"type":"DataBlock","prose":"The Cylinder Opens"}]}""",
        };

        public ModuleStatus Status { get; set; } = ModuleStatus.Running;

        public Action<string, string>? Updated { get; private set; }

        public ModulesSource Source(SettingsService settings)
        {
            var module = new ReadyModule(
                "modules\\reader",
                new ModuleManifest(
                    1, "reader", "Audiobook reader", "CMDR Ana Vey", "1.0.0", "reader.exe", [], 120,
                    [new ModulePage("now", "Audiobook reader"), new ModulePage("chapters", "Chapters")], null) with { Volume = volume },
                "reader.exe");

            return new ModulesSource(
                () => [module],
                () => [new ModuleStatusReport(module.Folder, "reader", Status, DateTimeOffset.UnixEpoch)],
                _ => { },
                () => [],
                () => [],
                () => [])
            {
                Settings = settings,
                Pages = new ModulePageServices
                {
                    ReadAsync = (_, uri, _) => Task.FromResult(Pages.GetValueOrDefault(uri)),
                    ToolsAsync = (_, _) => Task.FromResult<IReadOnlyList<string>>([]),
                    InvokeAsync = (_, _, _, _) => Task.FromResult(ToolResult.Ok("done")),
                    SpeakerName = _ => "Tally",
                    Warn = (_, _, _) => { },
                    Watch = handler => Updated = handler,
                },
            };
        }
    }

    private static (SettingsHost Host, ModulesSource Source) Show(Reader reader, ModuleSettings chosen, bool headset = false)
    {
        var (settings, viewState, paths) = TestSurface.Create();
        ModulePlace.Set(settings, "reader", "test", _ => chosen);

        var source = reader.Source(settings);
        var host = SettingsHost.Open(
            settings, viewState, paths, headset: headset, width: headset ? 1024 : 1280, height: headset ? 640 : 900, modules: source);
        host.Panel.EnableModules(source);
        Dispatcher.UIThread.RunJobs();

        host.Panel.Tab = PanelTab.Modules;
        Dispatcher.UIThread.RunJobs();
        Press(Find<Button>(host, ModulesInstalledPage.RowName + ".Audiobook reader")!);
        Settle(host, () => Drawn(host));

        return (host, source);
    }

    private static bool Drawn(SettingsHost host) =>
        Find<StackPanel>(host, ModulePageView.ContentName) is not null
        || Find<Notice>(host, ModulePageView.NoticeName) is not null
        || Find<Border>(host, ModulePageView.StartingName) is not null
        || Find<Border>(host, ModulePageView.OffName) is not null;

    private static void Settle(SettingsHost host, Func<bool> done)
    {
        for (var i = 0; i < 1000 && !done(); i++)
        {
            Thread.Sleep(10);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.True(done());
        Dispatcher.UIThread.RunJobs();
        host.Window.UpdateLayout();
    }

    private static T? Find<T>(SettingsHost host, string name)
        where T : Control =>
        host.Panel.GetVisualDescendants().OfType<T>().FirstOrDefault(c => c.Name == name && c.IsEffectivelyVisible);

    private static Level? Bar(SettingsHost host) => Find<Level>(host, ModulePageView.LevelName);

    private static Border? Line(SettingsHost host) => Find<Border>(host, ModulePageView.LevelLineName);

    private static Level SettingsRow(SettingsHost host) =>
        host.View.GetVisualDescendants().OfType<Level>().Single(c => c.Name == ModulesPlaceView.LevelName + ".reader");

    private static void Press(Button button) => button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

    private static Rect In(SettingsHost host, Control control) =>
        new(control.TranslatePoint(default, host.Window)!.Value, control.Bounds.Size);

    /// <summary>The middle of segment <paramref name="segment"/>, counted from 1, in the window.</summary>
    private static Point At(SettingsHost host, Level level, int segment)
    {
        var bar = level.GetVisualDescendants().OfType<Grid>().First(grid => grid.ColumnDefinitions.Count == 20);

        return bar.TranslatePoint(new Point(bar.Bounds.Width / 20 * (segment - 0.5), bar.Bounds.Height / 2), host.Window)!.Value;
    }

    private static double Stored(SettingsHost host) => host.Settings.Current.ModuleFor("reader").Level;

    [AvaloniaTheory]
    [InlineData(false, "module-page-level-window.png")]
    [InlineData(true, "module-page-level-big-panel.png")]
    public void TheLineIsTheSameSizeAboveThePageOnBothSurfaces(bool headset, string capture)
    {
        using var look = AppLook.Put();
        var (host, _) = Show(new Reader(), new ModuleSettings { Enabled = true, Level = 0.6 }, headset);

        host.Window.SaveFrame(capture);

        var bar = Bar(host)!;
        var line = Line(host)!;
        var label = line.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == "Module level");
        var page = host.Panel.GetVisualDescendants().OfType<ModulePageView>().Single();
        var content = Find<StackPanel>(host, ModulePageView.ContentName)!;

        Assert.Equal(0.6, bar.Value);
        Assert.False(bar.Muted);
        Assert.Equal(400, bar.Bounds.Width);
        Assert.Equal(132, In(host, bar).X - In(host, label).X);
        Assert.Equal(45, line.Bounds.Height);
        Assert.Equal(new Thickness(0, 0, 0, 1), line.BorderThickness);
        Assert.Equal(In(host, content).X, In(host, line).X);
        Assert.Equal(page.Bounds.Width - 28, line.Bounds.Width);
        Assert.True(In(host, line).Bottom <= In(host, content).Y);
        Assert.DoesNotContain(page.GetVisualDescendants().OfType<ScrollViewer>(), scroll => scroll.IsVisualAncestorOf(line));

        host.Close();
    }

    [AvaloniaTheory]
    [InlineData(ModuleStatus.Starting)]
    [InlineData(ModuleStatus.NotResponding)]
    [InlineData(ModuleStatus.StoppedAfterRepeatedCrashes)]
    [InlineData(ModuleStatus.Running)]
    public void TheBarIsShownAndMovesInEveryStateOfAModuleThatIsOn(ModuleStatus status)
    {
        using var look = AppLook.Put();
        var reader = new Reader { Status = status };
        reader.Pages.Clear();
        var (host, _) = Show(reader, new ModuleSettings { Enabled = true, Level = 0.6 });

        Assert.Null(Find<StackPanel>(host, ModulePageView.ContentName));

        host.Window.MouseDown(At(host, Bar(host)!, 5), MouseButton.Left);
        host.Window.MouseUp(At(host, Bar(host)!, 5), MouseButton.Left);

        Assert.Equal(0.25, Stored(host), 6);

        host.Close();
    }

    [AvaloniaFact]
    public void AModuleThatIsOffHasNoLineAndTurningItOnShowsIt()
    {
        using var look = AppLook.Put();
        var reader = new Reader { Status = ModuleStatus.Off };
        var (host, source) = Show(reader, new ModuleSettings { Enabled = false });

        Assert.Null(Line(host));
        Assert.Null(Bar(host));

        reader.Status = ModuleStatus.Starting;
        ModulePlace.Set(host.Settings, "reader", "test", m => m with { Enabled = true });
        source.Raise();
        Dispatcher.UIThread.RunJobs();

        Assert.NotNull(Line(host));

        ModulePlace.Set(host.Settings, "reader", "test", m => m with { Enabled = false });
        Dispatcher.UIThread.RunJobs();

        Assert.Null(Line(host));

        host.Close();
    }

    [AvaloniaTheory]
    [InlineData(ModuleStatus.Running)]
    [InlineData(ModuleStatus.StoppedAfterRepeatedCrashes)]
    public void AModuleWithoutAVolumeHasNoLine(ModuleStatus status)
    {
        using var look = AppLook.Put();
        var (host, _) = Show(new Reader(volume: false) { Status = status }, new ModuleSettings { Enabled = true });

        Assert.Null(Line(host));
        Assert.Null(Bar(host));

        host.Close();
    }

    [AvaloniaFact]
    public void AnotherPageOfTheModuleHasTheBarInTheSamePlace()
    {
        using var look = AppLook.Put();
        var (host, _) = Show(new Reader(), new ModuleSettings { Enabled = true, Level = 0.6 });
        var first = In(host, Bar(host)!);

        Press(Find<Button>(host, Chapters)!);
        Settle(host, () => Drawn(host) && Find<Button>(host, Chapters) is null);

        Assert.Equal(first, In(host, Bar(host)!));

        ModulePlace.Set(host.Settings, "reader", "test", m => m with { Level = 0.25 });
        host.Panel.GoBack();
        Settle(host, () => Find<Button>(host, Chapters) is not null);

        Assert.Equal(0.25, Bar(host)!.Value);

        host.Close();
    }

    [AvaloniaFact]
    public void ReadingThePageAgainDoesNotInterruptADrag()
    {
        using var look = AppLook.Put();
        var reader = new Reader();
        var (host, _) = Show(reader, new ModuleSettings { Enabled = true });
        var bar = Bar(host)!;

        host.Window.MouseDown(At(host, bar, 4), MouseButton.Left);

        Assert.Equal(0.2, Stored(host), 6);

        reader.Pages["d47://pages/now"] = """{"parts":[{"type":"DataBlock","prose":"Chapter five."}]}""";
        reader.Updated!("reader", "d47://pages/now");
        Settle(host, () => Drawn(host) && Find<Button>(host, Chapters) is null);

        Assert.Same(bar, Bar(host));

        // Below the bar, where only a captured pointer still moves it.
        host.Window.MouseMove(At(host, bar, 13) + new Point(0, 200), RawInputModifiers.LeftMouseButton);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(0.65, Stored(host), 6);
        Assert.Equal(0.65, bar.Value, 6);

        host.Window.MouseUp(At(host, bar, 13), MouseButton.Left);

        host.Close();
    }

    [AvaloniaFact]
    public void ThePageAndSettingsShowTheSameLevel()
    {
        using var look = AppLook.Put();
        var (host, _) = Show(new Reader(), new ModuleSettings { Enabled = true, Level = 0.6 });

        host.Panel.Tab = PanelTab.Settings;
        Dispatcher.UIThread.RunJobs();
        SettingsPageReading.Open(host.View, "modules");

        SettingsRow(host).Focus();
        host.Window.KeyPress(Key.Left, RawInputModifiers.None, PhysicalKey.ArrowLeft, null);

        host.Panel.Tab = PanelTab.Modules;
        Dispatcher.UIThread.RunJobs();

        var bar = Bar(host)!;
        Assert.Equal(0.55, bar.Value, 6);

        bar.Focus();
        host.Window.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
        host.Window.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(0.65, Stored(host), 6);

        host.Panel.Tab = PanelTab.Settings;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(0.65, SettingsRow(host).Value, 6);

        host.Close();
    }

    [AvaloniaFact]
    public void MutingDrawsTheBarMutedAndItStillSetsTheLevel()
    {
        using var look = AppLook.Put();
        var (host, _) = Show(new Reader(), new ModuleSettings { Enabled = true, Level = 0.6 });

        ModulePlace.Set(host.Settings, "reader", "test", m => m with { Muted = true });
        Dispatcher.UIThread.RunJobs();

        var bar = Bar(host)!;
        Assert.True(bar.Muted);
        Assert.Equal(0.6, bar.Value);

        host.Window.SaveFrame("module-page-level-muted.png");

        host.Window.MouseDown(At(host, bar, 8), MouseButton.Left);
        host.Window.MouseUp(At(host, bar, 8), MouseButton.Left);

        Assert.Equal(0.4, Stored(host), 6);
        Assert.True(host.Settings.Current.ModuleFor("reader").Muted);

        host.Close();
    }
}
