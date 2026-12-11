using System.Globalization;
using System.Reflection;
using D47.Core.Journal;

namespace D47.Core.Knowledge;

/// <summary>One Guardian log and the Materials symbols of the items an obelisk needs for it; <paramref name="Second"/> is null for one item.</summary>
public sealed record GuardianLog(GuardianSiteKind Kind, string Category, int Number, string First, string? Second);

/// <summary>One Guardian site on a body, with the logs its active obelisks give.</summary>
public sealed record GuardianLogSite(GuardianSiteKind Kind, long Address, string Body, double Latitude, double Longitude, string Type, IReadOnlyList<GuardianLog> Logs);

/// <summary>The Guardian logs and the sites that give them, from the tables tools/gen-guardian-logs.py writes.</summary>
public static class GuardianLogs
{
    private const string LogsResourceName = "D47.Core.GuardianLogs";

    private const string SitesResourceName = "D47.Core.GuardianLogSites";

    private const double RuinRadiusDegrees = 0.03;

    private const double StructureRadiusDegrees = 1;

    /// <summary>How far from a ruin's position an SRV at one of its obelisks may be.</summary>
    private const double RuinScanRadiusMetres = 2000;

    private static readonly string[] RuinCategories = ["Biology", "Culture", "History", "Language", "Technology"];

    private static readonly string[] StructureCategories = ["Technology", "Thargoid", "Civil War", "Body Protectorate", "Language"];

    private static readonly Lazy<IReadOnlyList<GuardianLog>> LoadedLogs =
        new(() => Load(LogsResourceName, Parse), LazyThreadSafetyMode.ExecutionAndPublication);

    private static readonly Lazy<IReadOnlyList<GuardianLogSite>> LoadedSites =
        new(() => Load(SitesResourceName, reader => Parse(reader, All)), LazyThreadSafetyMode.ExecutionAndPublication);

    public static IReadOnlyList<GuardianLog> All => LoadedLogs.Value;

    public static IReadOnlyList<GuardianLogSite> Sites => LoadedSites.Value;

    /// <summary>The categories of a kind's logs, in the order the logs are listed.</summary>
    public static IReadOnlyList<string> Categories(GuardianSiteKind kind) =>
        kind == GuardianSiteKind.Ruin ? RuinCategories : StructureCategories;

    /// <summary>The logs by category, in the order of <see cref="Categories"/>, then by number.</summary>
    public static IReadOnlyList<GuardianLog> InOrder(IEnumerable<GuardianLog> logs) =>
    [
        .. logs
            .OrderBy(log => Array.IndexOf(log.Kind == GuardianSiteKind.Ruin ? RuinCategories : StructureCategories, log.Category))
            .ThenBy(log => log.Number),
    ];

    /// <summary>
    /// The site of this kind nearest the position on the body, or null where none is within 0.03 degrees for a ruin
    /// or 1 degree for a structure. A body can hold a second structure the table has no row for.
    /// </summary>
    public static GuardianLogSite? SiteAt(GuardianSiteKind kind, long address, string body, double latitude, double longitude) =>
        Nearest(Sites, kind, address, body, latitude, longitude);

    /// <summary>
    /// The ruin site nearest an SRV on the body, or null where none is within 2 km, or within 0.03 degrees where
    /// the body's radius is not known.
    /// </summary>
    public static GuardianLogSite? RuinNear(long address, string body, double latitude, double longitude, double? radiusMetres) =>
        Nearest(
            Sites,
            GuardianSiteKind.Ruin,
            address,
            body,
            latitude,
            longitude,
            radiusMetres is { } radius and > 0 ? double.RadiansToDegrees(RuinScanRadiusMetres / radius) : null);

    /// <summary>
    /// The site's logs whose items are all among <paramref name="srvItems"/>, two where a log needs one item twice,
    /// and only those of <paramref name="category"/> where it is given.
    /// </summary>
    public static IReadOnlyList<GuardianLog> Candidates(GuardianLogSite site, IReadOnlyList<CargoItem> srvItems, string? category)
    {
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(srvItems);

        int Carried(string symbol) =>
            srvItems.Where(item => item.Symbol.Equals(symbol, StringComparison.OrdinalIgnoreCase)).Sum(item => item.Count);

        return
        [
            .. site.Logs.Distinct().Where(log =>
                (category is null || log.Category.Equals(category, StringComparison.OrdinalIgnoreCase))
                && Carried(log.First) >= (log.First == log.Second ? 2 : 1)
                && (log.Second is null || Carried(log.Second) >= 1)),
        ];
    }

    /// <summary>What is said once a log's mark has been set or taken off.</summary>
    public static string Marked(GuardianLogName name, bool decoded, bool changed, IReadOnlySet<GuardianLogName> marks)
    {
        ArgumentNullException.ThrowIfNull(marks);

        var said = (decoded, changed) switch
        {
            (true, true) => "marked decoded",
            (true, false) => "already marked decoded",
            (false, true) => "no longer marked decoded",
            (false, false) => "not marked decoded",
        };

        var left = All.Count(log =>
            log.Kind == name.Kind && log.Category == name.Category && !marks.Contains(GuardianLogName.Of(log)));
        var remaining = left switch
        {
            0 => $"No {name.Category} logs remain.",
            1 => $"1 {name.Category} log remains.",
            _ => string.Create(CultureInfo.InvariantCulture, $"{left} {name.Category} logs remain."),
        };
        var site = name.Kind == GuardianSiteKind.Ruin ? "ruins" : "structure";

        return string.Create(CultureInfo.InvariantCulture, $"The {site} log {name.Category} {name.Number} is {said}. {remaining}");
    }

    internal static GuardianLogSite? Nearest(
        IEnumerable<GuardianLogSite> sites,
        GuardianSiteKind kind,
        long address,
        string body,
        double latitude,
        double longitude,
        double? radiusDegrees = null)
    {
        GuardianLogSite? nearest = null;
        var closest = radiusDegrees ?? (kind == GuardianSiteKind.Structure ? StructureRadiusDegrees : RuinRadiusDegrees);

        foreach (var site in sites)
        {
            if (site.Kind != kind || site.Address != address || !site.Body.Equals(body, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var apart = DegreesApart(site.Latitude, site.Longitude, latitude, longitude);

            if (apart <= closest)
            {
                nearest = site;
                closest = apart;
            }
        }

        return nearest;
    }

    public static IReadOnlyList<GuardianLog> Parse(TextReader reader)
    {
        var logs = new List<GuardianLog>();

        foreach (var cells in Rows(reader))
        {
            if (cells.Length < 4 || !int.TryParse(cells[2], CultureInfo.InvariantCulture, out var number))
            {
                continue;
            }

            var second = cells.Length > 4 && cells[4].Length > 0 ? cells[4] : null;

            logs.Add(new GuardianLog(KindOf(cells[0]), cells[1], number, cells[3], second));
        }

        return logs;
    }

    /// <summary>Reads the sites table; a log it names that <paramref name="logs"/> lacks is left off the site.</summary>
    public static IReadOnlyList<GuardianLogSite> Parse(TextReader reader, IReadOnlyList<GuardianLog> logs)
    {
        var named = logs.ToDictionary(log => (log.Kind, Name: string.Create(CultureInfo.InvariantCulture, $"{log.Category} {log.Number}")));
        var sites = new List<GuardianLogSite>();

        foreach (var cells in Rows(reader))
        {
            if (cells.Length < 6
                || !long.TryParse(cells[1], CultureInfo.InvariantCulture, out var address)
                || !double.TryParse(cells[3], CultureInfo.InvariantCulture, out var latitude)
                || !double.TryParse(cells[4], CultureInfo.InvariantCulture, out var longitude))
            {
                continue;
            }

            var kind = KindOf(cells[0]);
            var given = new List<GuardianLog>();

            foreach (var name in cells.Length > 6 ? cells[6].Split(';', StringSplitOptions.RemoveEmptyEntries) : [])
            {
                if (named.TryGetValue((kind, name), out var log))
                {
                    given.Add(log);
                }
            }

            sites.Add(new GuardianLogSite(kind, address, cells[2], latitude, longitude, cells[5], given));
        }

        return sites;
    }

    private static IEnumerable<string[]> Rows(TextReader reader)
    {
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#' || line.StartsWith("kind\t", StringComparison.Ordinal))
            {
                continue;
            }

            yield return line.Split('\t');
        }
    }

    private static GuardianSiteKind KindOf(string cell) =>
        cell == "structure" ? GuardianSiteKind.Structure : GuardianSiteKind.Ruin;

    private static double DegreesApart(double latitude, double longitude, double otherLatitude, double otherLongitude)
    {
        var first = double.DegreesToRadians(latitude);
        var second = double.DegreesToRadians(otherLatitude);
        var halfNorth = Math.Sin((second - first) / 2);
        var halfEast = Math.Sin(double.DegreesToRadians(otherLongitude - longitude) / 2);
        var haversine = (halfNorth * halfNorth) + (Math.Cos(first) * Math.Cos(second) * halfEast * halfEast);

        return double.RadiansToDegrees(2 * Math.Asin(Math.Min(1, Math.Sqrt(haversine))));
    }

    private static IReadOnlyList<T> Load<T>(string resource, Func<TextReader, IReadOnlyList<T>> parse)
    {
        using var stream = typeof(GuardianLogs).GetTypeInfo().Assembly.GetManifestResourceStream(resource);

        if (stream is null)
        {
            return [];
        }

        using var reader = new StreamReader(stream);

        return parse(reader);
    }
}
