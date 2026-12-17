using Avalonia.Media;
using D47.Core.Interface;

namespace D47.App.Theming;

/// <summary>Elite's token table for one theme: fixed neutrals, one meaning per coloured token.</summary>
public sealed record Palette
{
    public required bool IsDark { get; init; }

    /// <summary>Whether the theme draws bloom and scanlines.</summary>
    public required bool Glows { get; init; }

    /// <summary>Window ground.</summary>
    public required Color Bg { get; init; }

    /// <summary>Title bar, modal ground.</summary>
    public required Color Bar { get; init; }

    /// <summary>Read-only data tile.</summary>
    public required Color Slab { get; init; }

    /// <summary>Identity and speech.</summary>
    public required Color White { get; init; }

    /// <summary>Labels, helper prose.</summary>
    public required Color Grey { get; init; }

    /// <summary>Placeholders, disabled.</summary>
    public required Color Grey2 { get; init; }

    /// <summary>Values, interactive text, rules, frames.</summary>
    public required Color A { get; init; }

    /// <summary>Text on solid <see cref="A"/>.</summary>
    public required Color Knock { get; init; }

    /// <summary>Secondary text in a selected row.</summary>
    public required Color Brown { get; init; }

    /// <summary>Yours, here, ready.</summary>
    public required Color Cyan { get; init; }

    /// <summary>Confirmed, met.</summary>
    public required Color Blue { get; init; }

    /// <summary>Destructive, hostile, locked, error.</summary>
    public required Color Red { get; init; }

    /// <summary>A caution the Commander can act on.</summary>
    public required Color Warn { get; init; }

    /// <summary>Stored, capacity.</summary>
    public required Color Yellow { get; init; }

    /// <summary><see cref="A"/> at 20% onto <see cref="Bg"/>, in OKLab.</summary>
    public Color Tile => Mix(Bg, A, 0.20);

    /// <summary><see cref="A"/> at 30% onto <see cref="Bg"/>, in OKLab.</summary>
    public Color Tile2 => Mix(Bg, A, 0.30);

    /// <summary><see cref="A"/> at 55% onto <see cref="Bg"/>, in OKLab.</summary>
    public Color Line => Mix(Bg, A, 0.55);

    /// <summary><see cref="A"/> at 28% onto <see cref="Bg"/>, in OKLab.</summary>
    public Color Line2 => Mix(Bg, A, 0.28);

    /// <summary><see cref="Cyan"/> at 7% onto <see cref="Bg"/>, in OKLab: the ground of the Commander's own turns.</summary>
    public Color CyanGround => Mix(Bg, Cyan, 0.07);

    /// <summary><see cref="A"/> at 8% onto <see cref="Bg"/>, in OKLab: the galaxy map's region ground.</summary>
    public Color MapGround => Mix(Bg, A, 0.08);

    /// <summary><see cref="A"/> at 14, 24, 34 and 46% onto <see cref="Bg"/>, in OKLab: the galaxy map's exobiology fill, fewest species first.</summary>
    public IReadOnlyList<Color> ExobiologySteps => [Mix(Bg, A, 0.14), Mix(Bg, A, 0.24), Mix(Bg, A, 0.34), Mix(Bg, A, 0.46)];

    /// <summary><see cref="Red"/> at 22% onto <see cref="Bg"/>, in OKLab: a destructive tile at rest.</summary>
    public Color RedTile => Mix(Bg, Red, 0.22);

    /// <summary><see cref="Red"/> at 12% onto <see cref="Bg"/>, in OKLab: the ground of an error notice.</summary>
    public Color RedGround => Mix(Bg, Red, 0.12);

    /// <summary><see cref="Warn"/> at 12% onto <see cref="Bg"/>, in OKLab: the ground of a warning notice.</summary>
    public Color WarnGround => Mix(Bg, Warn, 0.12);

    /// <summary><see cref="Yellow"/> at 22% onto <see cref="Slab"/>, in OKLab: the track under a capacity bar.</summary>
    public Color YellowTrack => Mix(Slab, Yellow, 0.22);

    /// <summary>Passes the coloured tokens through Elite's HUD matrix, leaving the neutrals as they are.</summary>
    public Palette RecolouredBy(GuiColourMatrix matrix) => this with
    {
        A = Transform(matrix, A),
        Knock = Transform(matrix, Knock),
        Brown = Transform(matrix, Brown),
        Cyan = Transform(matrix, Cyan),
        Blue = Transform(matrix, Blue),
        Red = Transform(matrix, Red),
        Warn = Transform(matrix, Warn),
        Yellow = Transform(matrix, Yellow),
    };

    /// <summary>The contrast a coloured token needs on its ground under the EDHM theme.</summary>
    public const double EdhmContrast = 4.5;

    /// <summary>
    /// Takes the coloured tokens from the Commander's EDHM theme, leaving the neutrals as they are. A colour EDHM
    /// hides by darkening is replaced: <see cref="A"/> is mixed toward <see cref="White"/> until it reads on
    /// <see cref="Bg"/>, <see cref="Knock"/> becomes this palette's or <see cref="White"/>, and the others become
    /// this palette's own.
    /// </summary>
    public Palette RecolouredBy(EdhmTheme theme)
    {
        var a = Readable(From(theme, EdhmElement.PanelIcons, A));
        var knock = From(theme, EdhmElement.HighlightedText, Knock);

        if (Ratio(knock, a) < EdhmContrast)
        {
            knock = Ratio(Knock, a) >= Ratio(White, a) ? Knock : White;
        }

        return this with
        {
            A = a,
            Knock = knock,
            Brown = Mix(a, knock, 0.60),
            Cyan = OnGround(From(theme, EdhmElement.SecondaryPanelIcons, Cyan), Cyan),
            Blue = OnGround(From(theme, EdhmElement.TargetAlignment, Blue), Blue),
            Red = OnGround(From(theme, EdhmElement.HostileTargets, Red), Red),
            Warn = OnGround(From(theme, EdhmElement.SpeedingWarning, Warn), Warn),
            Yellow = OnGround(From(theme, EdhmElement.Stars, Yellow), Yellow),
        };

        Color OnGround(Color colour, Color own) => Ratio(colour, Bg) >= EdhmContrast ? colour : own;

        Color Readable(Color colour)
        {
            if (Ratio(colour, Bg) >= EdhmContrast)
            {
                return colour;
            }

            for (var step = 1; step < 100; step++)
            {
                var mixed = Mix(colour, White, step / 100.0);

                if (Ratio(mixed, Bg) >= EdhmContrast)
                {
                    return mixed;
                }
            }

            return White;
        }
    }

    /// <summary>Mixes <paramref name="to"/> into <paramref name="from"/> by <paramref name="t"/>, in OKLab.</summary>
    public static Color Mix(Color from, Color to, double t)
    {
        var (r, g, b) = OklabMixing.Mix((from.R, from.G, from.B), (to.R, to.G, to.B), t);
        return Color.FromRgb(r, g, b);
    }

    private static Color From(EdhmTheme theme, EdhmElement element, Color own)
    {
        var (r, g, b) = theme.Colour(element, (own.R, own.G, own.B));
        return Color.FromRgb(r, g, b);
    }

    private static double Ratio(Color one, Color other) => ColourContrast.Ratio((one.R, one.G, one.B), (other.R, other.G, other.B));

    private static Color Transform(GuiColourMatrix matrix, Color colour)
    {
        var (r, g, b) = matrix.Transform(colour.R, colour.G, colour.B);
        return Color.FromArgb(colour.A, r, g, b);
    }
}

/// <summary>The shipped palettes, one per <see cref="ThemeCatalog"/> id.</summary>
public static class Palettes
{
    public static Palette Elite { get; } = new()
    {
        IsDark = true,
        Glows = true,
        Bg = Color.Parse("#070606"),
        Bar = Color.Parse("#0F0D0C"),
        Slab = Color.Parse("#232120"),
        White = Color.Parse("#EDE9E3"),
        Grey = Color.Parse("#A09B94"),
        Grey2 = Color.Parse("#6E6A65"),
        A = Color.Parse("#FF7A1A"),
        Knock = Color.Parse("#140800"),
        Brown = Color.Parse("#6B2F00"),
        Cyan = Color.Parse("#33D6E8"),
        Blue = Color.Parse("#1FA8F5"),
        Red = Color.Parse("#F0343F"),
        Warn = Color.Parse("#FFA41C"),
        Yellow = Color.Parse("#F5D426"),
    };

    public static Palette Dark { get; } = Mixed(
        isDark: true,
        bg: Color.Parse("#1E1E1E"),
        bar: Color.Parse("#2D2D2D"),
        slab: Color.Parse("#252526"),
        white: Color.Parse("#D4D4D4"),
        grey: Color.Parse("#9D9D9D"),
        a: Color.Parse("#3794FF"),
        knock: Color.Parse("#0B1F33"),
        cyan: Color.Parse("#4EC9B0"),
        blue: Color.Parse("#569CD6"),
        red: Color.Parse("#F48771"),
        warn: Color.Parse("#CCA700"),
        yellow: Color.Parse("#DCDCAA"));

    public static Palette Light { get; } = Mixed(
        isDark: false,
        bg: Color.Parse("#F4F1EB"),
        bar: Color.Parse("#E6E1D8"),
        slab: Color.Parse("#E4DFD6"),
        white: Color.Parse("#1C1917"),
        grey: Color.Parse("#5E5852"),
        a: Color.Parse("#B84E00"),
        knock: Color.Parse("#FFFFFF"),
        cyan: Color.Parse("#007C8A"),
        blue: Color.Parse("#0B6BCB"),
        red: Color.Parse("#C8192B"),
        warn: Color.Parse("#A04A00"),
        yellow: Color.Parse("#8A6D00"));

    /// <summary>
    /// The caption diamond's colour for a build marked "test-drive", "local-release" or "new-install", matching the frame of
    /// its icon in <c>assets/</c> whatever the theme; null for a published build.
    /// </summary>
    public static Color? BuildMark(string? mark) => mark switch
    {
        "test-drive" => Color.Parse("#29B6F6"),
        "local-release" => Color.Parse("#4CD964"),
        "new-install" => Color.Parse("#FFFFFF"),
        _ => null,
    };

    /// <summary>The palette for a theme id, before any HUD matrix is applied.</summary>
    public static Palette For(string? themeId) => ThemeCatalog.Selected(themeId).Id switch
    {
        ThemeCatalog.Dark => Dark,
        ThemeCatalog.Light => Light,
        _ => Elite,
    };

    /// <summary>A palette without glow whose <see cref="Palette.Grey2"/> is grey 45% toward bg and <see cref="Palette.Brown"/> is a 60% toward knock.</summary>
    private static Palette Mixed(
        bool isDark, Color bg, Color bar, Color slab, Color white, Color grey,
        Color a, Color knock, Color cyan, Color blue, Color red, Color warn, Color yellow) => new()
    {
        IsDark = isDark,
        Glows = false,
        Bg = bg,
        Bar = bar,
        Slab = slab,
        White = white,
        Grey = grey,
        Grey2 = Palette.Mix(grey, bg, 0.45),
        A = a,
        Knock = knock,
        Brown = Palette.Mix(a, knock, 0.60),
        Cyan = cyan,
        Blue = blue,
        Red = red,
        Warn = warn,
        Yellow = yellow,
    };
}
