using System.Text.Json;

namespace D47.Core.Interface;

/// <summary>An invented EDHM <c>ThemeSettings.json</c>, in the shape EDHM v23 writes it.</summary>
public sealed class EdhmThemeFile
{
    private readonly List<Dictionary<string, object>> _elements = [];
    private double[]? _matrix;

    /// <summary>The colour of <paramref name="element"/>, written as EDHM writes it: a signed ARGB integer with full alpha.</summary>
    public EdhmThemeFile Colour(EdhmElement element, uint rgb) => Element("Advanced", element.ColourKey, Argb(rgb));

    /// <summary>The mode of <paramref name="element"/>, which must have a mode key.</summary>
    public EdhmThemeFile Mode(EdhmElement element, double mode) => Element("Startup-Profile", element.ModeKey!, mode);

    /// <summary>Adds an element, replacing one with the same file and key.</summary>
    public EdhmThemeFile Element(string file, string key, double value)
    {
        _elements.RemoveAll(element => Equals(element["File"], file) && Equals(element["Key"], key));
        _elements.Add(new Dictionary<string, object>
        {
            ["Category"] = "Invented",
            ["Title"] = key,
            ["File"] = file,
            ["Section"] = "Constants",
            ["Key"] = key,
            ["Value"] = value,
        });

        return this;
    }

    /// <summary>The nine <c>xml_profile</c> values, x150 to z152 in the order of Elite's XML rows.</summary>
    public EdhmThemeFile Matrix(params double[] nine)
    {
        _matrix = nine;
        return this;
    }

    public static double Argb(uint rgb) => unchecked((int)(0xFF000000u | rgb));

    public string Json()
    {
        string[] keys = ["x150", "y150", "z150", "x151", "y151", "z151", "x152", "y152", "z152"];

        var document = new Dictionary<string, object?>
        {
            ["language"] = "en",
            ["game"] = "ODYSS",
            ["version"] = "23.00",
            ["ui_groups"] = new object[]
            {
                new Dictionary<string, object?> { ["Name"] = "Settings", ["Title"] = "Settings", ["Elements"] = _elements },
                new Dictionary<string, object?> { ["Name"] = "Empty", ["Title"] = "Empty", ["Elements"] = null },
            },
            ["xml_profile"] = _matrix is null
                ? new object[0]
                : keys.Select((key, i) => (object)new Dictionary<string, object> { ["key"] = key, ["value"] = _matrix[i] }).ToArray(),
        };

        return JsonSerializer.Serialize(document, new JsonSerializerOptions { WriteIndented = true });
    }
}
