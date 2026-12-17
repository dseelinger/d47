using System.Text.Json;
using D47.Core.Storage;

namespace D47.Core.Interface;

/// <summary>One EDHM element a d47 colour comes from: its colour key in <c>Advanced</c> and its mode key, if any, in <c>Startup-Profile</c>.</summary>
public sealed record EdhmElement(string ColourKey, string? ModeKey)
{
    public static EdhmElement PanelIcons { get; } = new("x53|y53|z53", "z75");

    public static EdhmElement HighlightedText { get; } = new("x143|y143|z143|w143", "z87");

    /// <summary>Panel icons, secondary: cyan in original Elite.</summary>
    public static EdhmElement SecondaryPanelIcons { get; } = new("x178|y178|z178", "z75");

    /// <summary>Correct target alignment: blue in original Elite.</summary>
    public static EdhmElement TargetAlignment { get; } = new("x51|y51|z51", "x140");

    public static EdhmElement HostileTargets { get; } = new("x247|y247|z247|w247", null);

    public static EdhmElement SpeedingWarning { get; } = new("x172|y172|z172", "y104");

    public static EdhmElement Stars { get; } = new("x243|y243|z243|w243", null);
}

/// <summary>The Commander's current EDHM theme, read from the <c>ThemeSettings.json</c> EDHM writes. d47 never writes it.</summary>
public sealed class EdhmTheme
{
    private const string ColourFile = "Advanced";
    private const string ModeFile = "Startup-Profile";

    /// <summary>The mode that shows the EDHM colour.</summary>
    private const double CustomMode = 100;

    /// <summary>The mode that shows original Elite through the theme's XML matrix.</summary>
    private const double MatrixMode = 199;

    private static readonly string[] MatrixKeys = ["x150", "y150", "z150", "x151", "y151", "z151", "x152", "y152", "z152"];

    private readonly Dictionary<(string File, string Key), double> _values;

    private EdhmTheme(Dictionary<(string File, string Key), double> values, GuiColourMatrix? matrix)
    {
        _values = values;
        Matrix = matrix;
    }

    /// <summary>The theme's <c>xml_profile</c> as Elite's matrix; null when any of the nine values is missing.</summary>
    public GuiColourMatrix? Matrix { get; }

    /// <summary>Where EDHM for Odyssey keeps the current theme, unless the Commander moved EDHM's data folder.</summary>
    public static string DefaultPath() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        "EDHM_UI",
        "ODYSS",
        "EDHM",
        "EDHM-Ini",
        "ThemeSettings.json");

    /// <summary>Null when the file is missing, cannot be read or is not an EDHM theme.</summary>
    public static EdhmTheme? Read(IFileSystem fileSystem, string path)
    {
        try
        {
            using var stream = fileSystem.OpenRead(path);

            if (stream is null)
            {
                return null;
            }

            using var document = JsonDocument.Parse(stream);

            return Parse(document.RootElement);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// The colour <paramref name="element"/> takes, before any contrast check. Mode 100, or no mode key: the EDHM colour.
    /// Mode 199: <paramref name="elite"/> through <see cref="Matrix"/>. Any other mode, or no EDHM colour: <paramref name="elite"/>.
    /// </summary>
    public (byte R, byte G, byte B) Colour(EdhmElement element, (byte R, byte G, byte B) elite)
    {
        var mode = element.ModeKey is { } modeKey && _values.TryGetValue((ModeFile, modeKey), out var set) ? set : CustomMode;

        if (mode == MatrixMode)
        {
            return Matrix?.Transform(elite.R, elite.G, elite.B) ?? elite;
        }

        if (mode != CustomMode || !_values.TryGetValue((ColourFile, element.ColourKey), out var value)
            || value < int.MinValue || value > uint.MaxValue || value != Math.Floor(value))
        {
            return elite;
        }

        // A signed 32-bit ARGB integer; the alpha byte is ignored.
        var argb = unchecked((uint)(long)value);

        return ((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
    }

    private static EdhmTheme? Parse(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("ui_groups", out var groups)
            || groups.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var values = new Dictionary<(string File, string Key), double>();

        foreach (var group in groups.EnumerateArray())
        {
            if (group.ValueKind != JsonValueKind.Object
                || !group.TryGetProperty("Elements", out var elements)
                || elements.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var element in elements.EnumerateArray())
            {
                if (Text(element, "File") is { } file && Text(element, "Key") is { } key && Number(element, "Value") is { } value)
                {
                    values.TryAdd((file, key), value);
                }
            }
        }

        return new EdhmTheme(values, MatrixOf(root));
    }

    private static GuiColourMatrix? MatrixOf(JsonElement root)
    {
        if (!root.TryGetProperty("xml_profile", out var profile) || profile.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var found = new Dictionary<string, double>(StringComparer.Ordinal);

        foreach (var entry in profile.EnumerateArray())
        {
            if (Text(entry, "key") is { } key && Number(entry, "value") is { } value)
            {
                found.TryAdd(key, value);
            }
        }

        if (!MatrixKeys.All(found.ContainsKey))
        {
            return null;
        }

        // x150, y150, z150 are the first of Elite's XML rows, MatrixRed.
        double[] Row(int row) => [found[MatrixKeys[row * 3]], found[MatrixKeys[(row * 3) + 1]], found[MatrixKeys[(row * 3) + 2]]];

        return GuiColourMatrix.FromRows(Row(0), Row(1), Row(2));
    }

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static double? Number(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object
        && element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetDouble(out var number)
            ? number
            : null;
}

/// <summary>WCAG 2 contrast between two sRGB colours.</summary>
public static class ColourContrast
{
    /// <summary>From 1 (the same luminance) to 21 (black on white).</summary>
    public static double Ratio((byte R, byte G, byte B) one, (byte R, byte G, byte B) other)
    {
        var (a, b) = (Luminance(one), Luminance(other));

        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static double Luminance((byte R, byte G, byte B) colour) =>
        (0.2126 * OklabColour.SrgbToLinear(colour.R))
        + (0.7152 * OklabColour.SrgbToLinear(colour.G))
        + (0.0722 * OklabColour.SrgbToLinear(colour.B));
}
