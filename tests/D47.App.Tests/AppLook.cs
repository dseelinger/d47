using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using D47.App.Panel;
using D47.App.Theming;
using D47.Core;
using D47.Core.Interface;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;

namespace D47.App.Tests;

/// <summary>
/// What <see cref="D47.App.App"/> sets up and <see cref="HeadlessApp"/> does not: ControlKitTheme.axaml,
/// the Dark variant and a theme's palette. Each is put onto <see cref="Application.Current"/> for the
/// caller's duration and taken off again on Dispose.
/// </summary>
public static class AppLook
{
    /// <summary>The panel size the captures use.</summary>
    public const double CaptureWidth = 1024;

    public const double CaptureHeight = 640;

    /// <summary>Merges ControlKitTheme.axaml onto Application.Current, removed again on Dispose.</summary>
    public static IDisposable ControlKit()
    {
        var include = new StyleInclude((Uri?)null)
        {
            Source = new Uri("avares://d47/Theming/ControlKitTheme.axaml"),
        };

        Application.Current!.Styles.Add(include);

        return new Undo(() => Application.Current!.Styles.Remove(include));
    }

    /// <summary>
    /// The control kit, the Dark variant and <paramref name="themeId"/>'s palette, as the app starts with
    /// them. Dispose restores the application's resources and variant to what they were.
    /// </summary>
    /// <param name="matrix">
    /// The HUD matrix for <see cref="ThemeCatalog.ElitePaletteId"/>; null reads this machine's own.
    /// </param>
    /// <param name="edhm">The EDHM theme for <see cref="ThemeCatalog.Edhm"/>; null draws the Elite palette.</param>
    public static IDisposable Put(string themeId = ThemeCatalog.Elite, GuiColourMatrix? matrix = null, EdhmThemeFile? edhm = null)
    {
        var application = Application.Current!;
        var resources = application.Resources;
        var before = resources.ToDictionary(pair => pair.Key, pair => pair.Value);
        var variant = application.RequestedThemeVariant;

        var kit = ControlKit();

        application.RequestedThemeVariant = ThemeVariant.Dark;
        new ThemeManager(application, NullLogger<ThemeManager>.Instance, Watch(edhm)).Apply(themeId, matrix);

        return new Undo(() =>
        {
            kit.Dispose();

            foreach (var key in resources.Keys.Where(key => !before.ContainsKey(key)).ToList())
            {
                resources.Remove(key);
            }

            foreach (var (key, value) in before)
            {
                resources[key] = value;
            }

            application.RequestedThemeVariant = variant;
        });
    }

    private static EdhmThemeWatch? Watch(EdhmThemeFile? edhm)
    {
        if (edhm is null)
        {
            return null;
        }

        const string path = "C:/d47-test/EDHM_UI/ODYSS/EDHM/EDHM-Ini/ThemeSettings.json";
        var files = new MemoryFileSystem();
        files.WriteText(path, edhm.Json());

        var watch = new EdhmThemeWatch(files, path, NullLogger<EdhmThemeWatch>.Instance);
        watch.Read();

        return watch;
    }

    private static readonly GuiColourMatrix Blue = new(0x1A / 255.0, 0, 0, 0, 1, 0, 0, 0, 255.0 / 0x1A);

    /// <summary>The HUD matrix a capture of <paramref name="themeId"/> uses: blue for the Elite palette, otherwise none.</summary>
    public static GuiColourMatrix? MatrixFor(string themeId) => themeId == ThemeCatalog.ElitePaletteId ? Blue : null;

    /// <summary><see cref="Put"/> with the matrix the captures use for <paramref name="themeId"/>.</summary>
    public static IDisposable PutForCapture(string themeId) => Put(themeId, MatrixFor(themeId));

    /// <summary>
    /// Points <see cref="ShipArt"/> as MainWindow does — the data folder of an empty install and the build's
    /// own <c>ships</c> folder beside the test binary — and restores what it pointed at on Dispose. Callers
    /// belong to <see cref="ShipArtCollection"/>.
    /// </summary>
    [Xunit.Trait("Category", "Integration")]
    public static IDisposable HullArt()
    {
        var files = ShipArt.Files;
        var folder = ShipArt.Folder;
        var shipped = ShipArt.Shipped;

        var paths = new AppPaths(TempFolders.Create("d47-hull-art"), AppContext.BaseDirectory);

        ShipArt.Files = new DiskFileSystem();
        ShipArt.Folder = paths.Ships;
        ShipArt.Shipped = paths.ShippedShips;

        return new Undo(() =>
        {
            ShipArt.Files = files;
            ShipArt.Folder = folder;
            ShipArt.Shipped = shipped;
        });
    }

    /// <summary>Renders <paramref name="content"/> in a window under <see cref="Put"/> and returns the frame.</summary>
    public static Avalonia.Media.Imaging.Bitmap Render(
        Control content,
        string themeId = ThemeCatalog.Elite,
        double width = CaptureWidth,
        double height = CaptureHeight,
        GuiColourMatrix? matrix = null,
        EdhmThemeFile? edhm = null)
    {
        using var look = Put(themeId, matrix, edhm);

        var window = new Window { Content = content, Width = width, Height = height };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        var frame = window.CaptureRenderedFrame()!;

        window.Close();
        Dispatcher.UIThread.RunJobs();

        return frame;
    }

    /// <summary>
    /// Renders <paramref name="content"/>, saves the frame as <paramref name="fileName"/> through
    /// <see cref="TestSurface.SaveCapture"/> and returns it for the caller to dispose.
    /// </summary>
    public static Avalonia.Media.Imaging.Bitmap Capture(
        Control content,
        string fileName,
        string themeId = ThemeCatalog.Elite,
        double width = CaptureWidth,
        double height = CaptureHeight,
        GuiColourMatrix? matrix = null)
    {
        var frame = Render(content, themeId, width, height, matrix);
        frame.SaveCapture(fileName);
        return frame;
    }

    private sealed class Undo(Action undo) : IDisposable
    {
        public void Dispose() => undo();
    }
}
