using D47.Core.Storage;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace D47.Core.Journal;

/// <summary>
/// What a star is, as far as it matters to a Commander crossing it: can it refuel them, and will it
/// hurt them.
/// </summary>
public static class StarClasses
{
    /// <summary>The main-sequence classes a fuel scoop works on.</summary>
    private static readonly HashSet<string> Scoopable =
        new(["K", "G", "B", "F", "O", "A", "M"], StringComparer.OrdinalIgnoreCase);

    /// <summary>Classes that start with a scoopable letter but are not scoopable.</summary>
    private static readonly HashSet<string> NotScoopableDespiteTheLetter =
        new(["AeBe"], StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether a fuel scoop works here.</summary>
    public static bool? IsScoopable(string? starClass)
    {
        if (string.IsNullOrWhiteSpace(starClass))
        {
            return null;
        }

        var trimmed = starClass.Trim();

        if (NotScoopableDespiteTheLetter.Contains(trimmed))
        {
            return false;
        }

        if (Scoopable.Contains(trimmed))
        {
            return true;
        }

        // The giant and supergiant variants: "K_OrangeGiant", "M_RedSuperGiant", "A_BlueWhiteSuperGiant".
        var underscore = trimmed.IndexOf('_');

        if (underscore > 0 && Scoopable.Contains(trimmed[..underscore]))
        {
            return true;
        }

        // Known and definitely not scoopable.
        if (IsNeutron(trimmed) || IsWhiteDwarf(trimmed) || IsBlackHole(trimmed))
        {
            return false;
        }

        // Brown dwarfs, Wolf-Rayets, carbon stars and the rest.
        if (trimmed is "L" or "T" or "Y" or "TTS" or "MS" or "S" or "X" ||
            trimmed.StartsWith('W') || trimmed.StartsWith('C'))
        {
            return false;
        }

        return null;
    }

    private static readonly Dictionary<string, string> BySubtype = new(StringComparer.Ordinal)
    {
        ["O (Blue-White) Star"] = "O",
        ["B (Blue-White) Star"] = "B",
        ["B (Blue-White super giant) Star"] = "B_BlueWhiteSuperGiant",
        ["A (Blue-White) Star"] = "A",
        ["A (Blue-White super giant) Star"] = "A_BlueWhiteSuperGiant",
        ["F (White) Star"] = "F",
        ["F (White super giant) Star"] = "F_WhiteSuperGiant",
        ["G (White-Yellow) Star"] = "G",
        ["G (White-Yellow super giant) Star"] = "G_WhiteSuperGiant",
        ["K (Yellow-Orange) Star"] = "K",
        ["K (Yellow-Orange giant) Star"] = "K_OrangeGiant",
        ["M (Red dwarf) Star"] = "M",
        ["M (Red giant) Star"] = "M_RedGiant",
        ["M (Red super giant) Star"] = "M_RedSuperGiant",
        ["L (Brown dwarf) Star"] = "L",
        ["T (Brown dwarf) Star"] = "T",
        ["Y (Brown dwarf) Star"] = "Y",
        ["Herbig Ae/Be Star"] = "AeBe",
        ["T Tauri Star"] = "TTS",
        ["S-type Star"] = "S",
        ["MS-type Star"] = "MS",
        ["C Star"] = "C",
        ["CN Star"] = "CN",
        ["CJ Star"] = "CJ",
        ["Wolf-Rayet Star"] = "W",
        ["Wolf-Rayet N Star"] = "WN",
        ["Wolf-Rayet NC Star"] = "WNC",
        ["Wolf-Rayet C Star"] = "WC",
        ["Wolf-Rayet O Star"] = "WO",
        ["Neutron Star"] = "N",
        ["Black Hole"] = "H",
        ["Supermassive Black Hole"] = "SupermassiveBlackHole",
        ["White Dwarf (D) Star"] = "D",
        ["White Dwarf (DA) Star"] = "DA",
        ["White Dwarf (DAB) Star"] = "DAB",
        ["White Dwarf (DAV) Star"] = "DAV",
        ["White Dwarf (DAZ) Star"] = "DAZ",
        ["White Dwarf (DB) Star"] = "DB",
        ["White Dwarf (DBV) Star"] = "DBV",
        ["White Dwarf (DBZ) Star"] = "DBZ",
        ["White Dwarf (DC) Star"] = "DC",
        ["White Dwarf (DCV) Star"] = "DCV",
        ["White Dwarf (DQ) Star"] = "DQ",
    };

    /// <summary>The journal class code for a Spansh star subtype; null for a planet, null or unknown subtype.</summary>
    public static string? FromSubtype(string? subtype) =>
        subtype is not null && BySubtype.TryGetValue(subtype.Trim(), out var code) ? code : null;

    /// <summary>A spectral class with no digit: a record older than the subclass Elite writes for every star.</summary>
    public static bool LacksSubclass(string? spectralClass) =>
        !string.IsNullOrEmpty(spectralClass) && !spectralClass.Any(char.IsAsciiDigit);

    /// <summary>A neutron star.</summary>
    public static bool IsNeutron(string? starClass) =>
        string.Equals(starClass?.Trim(), "N", StringComparison.OrdinalIgnoreCase);

    /// <summary>A white dwarf.</summary>
    public static bool IsWhiteDwarf(string? starClass) =>
        starClass?.Trim() is { Length: > 0 } trimmed &&
        trimmed.StartsWith('D') &&
        !trimmed.Contains('_');

    public static bool IsBlackHole(string? starClass) =>
        starClass?.Trim() is "H" or "SupermassiveBlackHole";

    /// <summary>Whether arriving here warrants a warning of its own.</summary>
    public static bool IsHazardous(string? starClass) =>
        IsNeutron(starClass) || IsWhiteDwarf(starClass) || IsBlackHole(starClass);

    /// <summary>How to say the class out loud.</summary>
    public static string Speak(string? starClass) => starClass?.Trim() switch
    {
        null or "" => "unknown class",
        "N" => "a neutron star",
        "H" or "SupermassiveBlackHole" => "a black hole",
        { } dwarf when IsWhiteDwarf(dwarf) => "a white dwarf",
        { } other => StarClassText.Spoken(other) ?? SpeakClass(other),
    };

    private static string SpeakClass(string starClass)
    {
        var underscore = starClass.IndexOf('_');

        if (underscore <= 0)
        {
            return $"class {starClass}";
        }

        var size = starClass[(underscore + 1)..];
        var words = size.EndsWith("SuperGiant", StringComparison.Ordinal)
            ? $"{SplitWords(size[..^"SuperGiant".Length])} supergiant"
            : size.EndsWith("Giant", StringComparison.Ordinal)
                ? $"{SplitWords(size[..^"Giant".Length])} giant"
                : null;

        return words is null ? $"class {starClass}" : $"class {starClass[..underscore]} {words.TrimStart()}";
    }

    private static string SplitWords(string pascal) =>
        string.Join('-', System.Text.RegularExpressions.Regex.Split(pascal, "(?<=[a-z])(?=[A-Z])").Select(w => w.ToLowerInvariant()));

    /// <summary>The Mk II overcharge booster's item suffix — the only drive that reaches ×6/×3.</summary>
    private const string OverchargeBoosterMkIiSuffix = "_overchargebooster_mkii";

    /// <summary>The frame shift drive family, boosted or plain.</summary>
    private const string HyperdrivePrefix = "int_hyperdrive";

    /// <summary>
    /// The jump range multiplier a fitted frame shift drive gets from supercharging at
    /// <paramref name="starClass"/> — null where the star does not supercharge, or the drive is
    /// unknown.
    /// </summary>
    public static double? SuperchargeMultiplier(string? starClass, string? frameShiftDriveItem)
    {
        if (frameShiftDriveItem is null)
        {
            return null;
        }

        var mkTwo = frameShiftDriveItem.Contains(OverchargeBoosterMkIiSuffix, StringComparison.OrdinalIgnoreCase);
        var anyDrive = mkTwo || frameShiftDriveItem.StartsWith(HyperdrivePrefix, StringComparison.OrdinalIgnoreCase);

        if (!anyDrive)
        {
            return null;
        }

        if (IsNeutron(starClass))
        {
            return mkTwo ? 6.0 : 4.0;
        }

        if (IsWhiteDwarf(starClass))
        {
            return mkTwo ? 3.0 : 1.5;
        }

        return null;
    }
}

/// <summary>One system on the plotted route.</summary>
public sealed record RouteHop(string StarSystem, string? StarClass)
{
    /// <summary>Galactic coordinates, from the route file.</summary>
    public (double X, double Y, double Z)? Position { get; init; }

    /// <summary>The system's id64, from the route file.</summary>
    public long? SystemAddress { get; init; }

    public bool? Scoopable => StarClasses.IsScoopable(StarClass);

    public bool Hazardous => StarClasses.IsHazardous(StarClass);

    /// <summary>Light years to another hop, or null when either position is missing.</summary>
    public double? DistanceTo(RouteHop other) =>
        Position is { } from && other.Position is { } to
            ? StarPosition.Between(from, to)
            : null;
}

/// <summary>
/// The route Elite plotted, read from the <c>NavRoute.json</c> file it writes locally (Phase 8, "Route
/// Progress").
/// </summary>
public sealed record NavRoute
{
    public static readonly NavRoute None = new();

    public IReadOnlyList<RouteHop> Hops { get; init; } = [];

    public DateTimeOffset? ReadAt { get; init; }

    /// <summary>Set, with no <see cref="Hops"/>, when Elite changed the route and the file no longer describes it.</summary>
    public RouteTarget? LiveTarget { get; init; }

    public bool IsPlotted => Hops.Count > 0;

    /// <summary>The hops after the Commander's system; empty when that system is not on the route.</summary>
    public IReadOnlyList<RouteHop> Ahead(string? currentSystem)
    {
        if (currentSystem is null)
        {
            return [];
        }

        for (var index = 0; index < Hops.Count; index++)
        {
            if (string.Equals(Hops[index].StarSystem, currentSystem, StringComparison.OrdinalIgnoreCase))
            {
                return [.. Hops.Skip(index + 1)];
            }
        }

        return [];
    }

    /// <summary>Whether the Commander is in the last system of the route.</summary>
    public bool IsAtEnd(string? currentSystem) =>
        IsPlotted && string.Equals(Hops[^1].StarSystem, currentSystem, StringComparison.OrdinalIgnoreCase);
}

/// <summary>Where the Commander is in a plotted route, and what is left of it (Phase 37, "Progress").</summary>
/// <param name="Index">
/// Which hop the Commander is standing on, or -1 when they are not on the route at all.
/// </param>
/// <param name="JumpsRemaining">Hops still ahead — the whole route when off it.</param>
/// <param name="DistanceRemaining">
/// Light years left along the route, or null when any leg of it has an unknown length.
/// </param>
public sealed record RouteProgress(int Index, int JumpsRemaining, double? DistanceRemaining)
{
    /// <summary>Nothing plotted at all.</summary>
    public static readonly RouteProgress None = new(-1, 0, null);

    /// <summary>Whether the Commander is somewhere the route does not mention.</summary>
    public bool OffRoute => Index < 0;

    public static RouteProgress For(NavRoute route, string? currentSystem)
    {
        if (!route.IsPlotted)
        {
            return None;
        }

        var index = -1;

        for (var candidate = 0; candidate < route.Hops.Count; candidate++)
        {
            if (string.Equals(route.Hops[candidate].StarSystem, currentSystem, StringComparison.OrdinalIgnoreCase))
            {
                index = candidate;
                break;
            }
        }

        // Off the route the whole route is counted, for the plot confirmation and the route page.
        var from = index < 0 ? -1 : index;

        return new RouteProgress(
            index,
            route.Hops.Count - from - 1,
            DistanceFrom(route, Math.Max(from, 0)));
    }

    private static double? DistanceFrom(NavRoute route, int from)
    {
        if (route.Hops.Count <= from + 1)
        {
            return null;
        }

        var total = 0d;

        for (var hop = from; hop + 1 < route.Hops.Count; hop++)
        {
            if (route.Hops[hop].DistanceTo(route.Hops[hop + 1]) is not { } leg)
            {
                return null;
            }

            total += leg;
        }

        return total;
    }
}

/// <summary>
/// Pull-based reads of NavRoute.json, on the same terms as every other reader here: no thread, no
/// clock, re-read only when the file's write time moves.
/// </summary>
public sealed class NavRouteReader(string directory, IFileSystem files, ILogger logger)
{
    public const string FileName = "NavRoute.json";

    private DateTime _stamp;

    public NavRoute Current { get; private set; } = NavRoute.None;

    public bool Poll()
    {
        var path = Path.Combine(directory, FileName);

        DateTime written;

        try
        {
            if (files.Stat(path) is not { } info)
            {
                return false;
            }

            written = info.Written;
        }
        catch (IOException ex)
        {
            logger.LogDebug(ex, "Could not stat NavRoute.json");
            return false;
        }

        if (written == _stamp)
        {
            return false;
        }

        try
        {
            using var stream = files.OpenRead(path) ?? throw new FileNotFoundException("The file is missing.", path);

            using var document = JsonDocument.Parse(stream);

            var hops = new List<RouteHop>();

            foreach (var element in document.RootElement.Items("Route"))
            {
                if (element.String("StarSystem") is { } system)
                {
                    hops.Add(new RouteHop(system, element.String("StarClass"))
                    {
                        Position = StarPosition.Read(element) is { } star ? (star.X, star.Y, star.Z) : null,
                        SystemAddress = element.Long("SystemAddress"),
                    });
                }
            }

            Current = new NavRoute
            {
                Hops = hops,
                ReadAt = new DateTimeOffset(written, TimeSpan.Zero),
            };

            _stamp = written;
            return true;
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            logger.LogDebug(ex, "Could not read NavRoute.json; will retry");
            return false;
        }
    }
}
