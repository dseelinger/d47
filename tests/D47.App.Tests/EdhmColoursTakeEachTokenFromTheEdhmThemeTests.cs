using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using D47.App.Theming;
using D47.Core.Interface;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>EDHM colours takes each of the eight coloured tokens from the EDHM theme, and replaces a colour that does not read on its ground.</summary>
public sealed class EdhmColoursTakeEachTokenFromTheEdhmThemeTests
{
    private const string _path = "C:/d47-test/EDHM_UI/ODYSS/EDHM/EDHM-Ini/ThemeSettings.json";

    private static readonly Palette Elite = Palettes.Elite;

    private static Palette Recoloured(EdhmThemeFile file)
    {
        var files = new MemoryFileSystem();
        files.WriteText(_path, file.Json());

        return Elite.RecolouredBy(EdhmTheme.Read(files, _path)!);
    }

    private static double Ratio(Color one, Color other) =>
        ColourContrast.Ratio((one.R, one.G, one.B), (other.R, other.G, other.B));

    /// <summary>A theme whose every colour reads on Elite's ground.</summary>
    private static EdhmThemeFile Readable() => new EdhmThemeFile()
        .Colour(EdhmElement.PanelIcons, 0x20E0FF)
        .Colour(EdhmElement.HighlightedText, 0x001018)
        .Colour(EdhmElement.SecondaryPanelIcons, 0x00E700)
        .Colour(EdhmElement.TargetAlignment, 0x40A0FF)
        .Colour(EdhmElement.HostileTargets, 0xFF3060)
        .Colour(EdhmElement.SpeedingWarning, 0xFF60FF)
        .Colour(EdhmElement.Stars, 0xFFCB00);

    [Fact]
    public void EachTokenComesFromItsElement()
    {
        var palette = Recoloured(Readable());

        Assert.Equal(Color.Parse("#20E0FF"), palette.A);
        Assert.Equal(Color.Parse("#001018"), palette.Knock);
        Assert.Equal(Color.Parse("#00E700"), palette.Cyan);
        Assert.Equal(Color.Parse("#40A0FF"), palette.Blue);
        Assert.Equal(Color.Parse("#FF3060"), palette.Red);
        Assert.Equal(Color.Parse("#FF60FF"), palette.Warn);
        Assert.Equal(Color.Parse("#FFCB00"), palette.Yellow);
    }

    [Fact]
    public void BrownIsAMixedSixtyPercentTowardKnock()
    {
        var palette = Recoloured(Readable());

        Assert.Equal(Palette.Mix(Color.Parse("#20E0FF"), Color.Parse("#001018"), 0.60), palette.Brown);
    }

    [Fact]
    public void TheNeutralsStayAsTheyAre()
    {
        var palette = Recoloured(Readable());

        Assert.Equal(
            (Elite.Bg, Elite.Bar, Elite.Slab, Elite.White, Elite.Grey, Elite.Grey2, Elite.IsDark, Elite.Glows),
            (palette.Bg, palette.Bar, palette.Slab, palette.White, palette.Grey, palette.Grey2, palette.IsDark, palette.Glows));
    }

    [Fact]
    public void AnEliteModeGivesEliteTokens()
    {
        var palette = Recoloured(Readable()
            .Mode(EdhmElement.PanelIcons, 200)
            .Mode(EdhmElement.TargetAlignment, 200)
            .Mode(EdhmElement.SpeedingWarning, 200));

        Assert.Equal(Elite.A, palette.A);
        Assert.Equal(Elite.Cyan, palette.Cyan);
        Assert.Equal(Elite.Blue, palette.Blue);
        Assert.Equal(Elite.Warn, palette.Warn);
    }

    [Fact]
    public void ADarkAIsMixedTowardWhiteUntilItReadsOnBg()
    {
        var palette = Recoloured(Readable().Colour(EdhmElement.PanelIcons, 0x000000));

        Assert.InRange(Ratio(palette.A, Elite.Bg), Palette.EdhmContrast, 5.0);
        Assert.NotEqual(Elite.White, palette.A);

        // One step less toward White does not reach it.
        var t = Enumerable.Range(1, 99).Select(step => step / 100.0)
            .First(step => Palette.Mix(Colors.Black, Elite.White, step) == palette.A);
        Assert.True(Ratio(Palette.Mix(Colors.Black, Elite.White, t - 0.01), Elite.Bg) < Palette.EdhmContrast);
    }

    [Theory]
    [InlineData("cyan")]
    [InlineData("blue")]
    [InlineData("red")]
    [InlineData("warn")]
    [InlineData("yellow")]
    public void ADarkColourBecomesTheEliteToken(string token)
    {
        var element = token switch
        {
            "cyan" => EdhmElement.SecondaryPanelIcons,
            "blue" => EdhmElement.TargetAlignment,
            "red" => EdhmElement.HostileTargets,
            "warn" => EdhmElement.SpeedingWarning,
            _ => EdhmElement.Stars,
        };

        var palette = Recoloured(Readable().Colour(element, 0x202020));

        var (got, elite) = token switch
        {
            "cyan" => (palette.Cyan, Elite.Cyan),
            "blue" => (palette.Blue, Elite.Blue),
            "red" => (palette.Red, Elite.Red),
            "warn" => (palette.Warn, Elite.Warn),
            _ => (palette.Yellow, Elite.Yellow),
        };

        Assert.Equal(elite, got);
    }

    /// <summary>On an A that reads on Elite's ground, Elite's knock always contrasts more than White.</summary>
    [Fact]
    public void KnockThatDoesNotReadOnABecomesEliteKnockOrWhiteWhicheverContrastsMore()
    {
        var palette = Recoloured(Readable()
            .Colour(EdhmElement.PanelIcons, 0xFFFF80)
            .Colour(EdhmElement.HighlightedText, 0xFFFFFF));

        Assert.True(Ratio(Elite.Knock, palette.A) > Ratio(Elite.White, palette.A));
        Assert.Equal(Elite.Knock, palette.Knock);
    }

    /// <summary>Knock is judged against A after A's own contrast check.</summary>
    [Fact]
    public void KnockIsCheckedOnTheLiftedA()
    {
        var palette = Recoloured(Readable()
            .Colour(EdhmElement.PanelIcons, 0x000000)
            .Colour(EdhmElement.HighlightedText, 0x000000));

        Assert.True(Ratio(Colors.Black, palette.A) >= Palette.EdhmContrast);
        Assert.Equal(Colors.Black, palette.Knock);
    }

    [AvaloniaFact]
    public void WithNoEdhmThemeTheThemeIsTheElitePalette()
    {
        var resources = Application.Current!.Resources;

        new ThemeManager(Application.Current!, NullLogger<ThemeManager>.Instance).Apply(ThemeCatalog.Edhm);

        Assert.Equal(Elite.A, ((SolidColorBrush)resources[ThemeManager.AKey]!).Color);
    }

    [AvaloniaFact]
    public void ApplyingAnotherThemeInEdhmRecoloursTheWindowWithoutARestart()
    {
        var files = new MemoryFileSystem();
        files.WriteText(_path, Readable().Json());

        var watch = new EdhmThemeWatch(files, _path, NullLogger.Instance) { Dispatch = work => work() };
        var (settings, _, _) = TestSurface.Create();
        settings.Apply(D47.Core.Capabilities.Builtin.InterfaceCapability.ThemeKey, ThemeCatalog.Edhm, D47.Core.Configuration.SettingsCaller.Panel);

        var themes = new ThemeManager(Application.Current!, NullLogger<ThemeManager>.Instance, watch);
        themes.FollowSettings(settings);

        Assert.Equal(Color.Parse("#20E0FF"), A());

        files.WriteText(_path, Readable().Colour(EdhmElement.PanelIcons, 0xFF40C0).Json());
        themes.Poll(DateTimeOffset.UtcNow);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(Color.Parse("#FF40C0"), A());

        static Color A() => ((SolidColorBrush)Application.Current!.Resources[ThemeManager.AKey]!).Color;
    }
}
