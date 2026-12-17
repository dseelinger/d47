using System.Globalization;
using System.Xml.Linq;
using D47.Core.Storage;

namespace D47.Core.Interface;

/// <summary>The 3x3 matrix Elite Dangerous applies to its HUD colours.</summary>
public sealed record GuiColourMatrix(
    double RedFromRed, double RedFromGreen, double RedFromBlue,
    double GreenFromRed, double GreenFromGreen, double GreenFromBlue,
    double BlueFromRed, double BlueFromGreen, double BlueFromBlue)
{
    /// <summary>The matrix that changes nothing — the game's own default.</summary>
    public static readonly GuiColourMatrix Identity = new(1, 0, 0, 0, 1, 0, 0, 0, 1);

    /// <summary>The matrix from Elite's three rows, each the colour one input channel becomes: <paramref name="red"/> is MatrixRed.</summary>
    public static GuiColourMatrix FromRows(IReadOnlyList<double> red, IReadOnlyList<double> green, IReadOnlyList<double> blue) => new(
        red[0], green[0], blue[0],
        red[1], green[1], blue[1],
        red[2], green[2], blue[2]);

    public (byte R, byte G, byte B) Transform(byte r, byte g, byte b)
    {
        var (rd, gd, bd) = (r / 255.0, g / 255.0, b / 255.0);

        return (
            Clamp(rd * RedFromRed + gd * RedFromGreen + bd * RedFromBlue),
            Clamp(rd * GreenFromRed + gd * GreenFromGreen + bd * GreenFromBlue),
            Clamp(rd * BlueFromRed + gd * BlueFromGreen + bd * BlueFromBlue));
    }

    private static byte Clamp(double value) => (byte)Math.Clamp(Math.Round(value * 255.0), 0, 255);
}

/// <summary>
/// Reads the Commander's own HUD colour scheme, so one of d47's themes can match whatever the cockpit
/// already looks like (Phase 4, "Themes").
/// </summary>
public static class ElitePalette
{
    /// <summary>Where Elite keeps the override, unless the Commander moved it.</summary>
    public static string DefaultPath() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Frontier Developments",
        "Elite Dangerous",
        "Options",
        "Graphics",
        "GraphicsConfigurationOverride.xml");

    public static GuiColourMatrix? Read(IFileSystem fileSystem, string path)
    {
        try
        {
            using var stream = fileSystem.OpenRead(path);

            if (stream is null)
            {
                return null;
            }

            var document = XDocument.Load(stream);

            var section = document.Descendants("GUIColour").Elements("Default").FirstOrDefault();
            if (section is null)
            {
                return null;
            }

            var red = ParseRow(section.Element("MatrixRed"));
            var green = ParseRow(section.Element("MatrixGreen"));
            var blue = ParseRow(section.Element("MatrixBlue"));

            if (red is null || green is null || blue is null)
            {
                return null;
            }

            return GuiColourMatrix.FromRows(red, green, blue);
        }
        catch (Exception ex) when (ex is System.Xml.XmlException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>A row is three comma-separated numbers, with whatever whitespace the editor left.</summary>
    private static double[]? ParseRow(XElement? element)
    {
        if (element is null)
        {
            return null;
        }

        var parts = element.Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 3)
        {
            return null;
        }

        var values = new double[3];
        for (var i = 0; i < 3; i++)
        {
            if (!double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i]))
            {
                return null;
            }
        }

        return values;
    }
}
