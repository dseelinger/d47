using System.Globalization;
using D47.Core.Audio;
using D47.Core.Capabilities;
using D47.Core.Journal;

namespace D47.Core.Knowledge;

/// <summary>What is said about a Guardian site: its type, and its logs or what its structure gives.</summary>
public static class GuardianSiteReport
{
    public static GuardianLogSite? SiteOf(GuardianApproach approach)
    {
        ArgumentNullException.ThrowIfNull(approach);

        return GuardianLogs.SiteAt(approach.Kind, approach.Address, approach.Body, approach.Latitude, approach.Longitude);
    }

    /// <summary>A ruin is judged against the ruins mission and a structure against the logs mission.</summary>
    public static string Say(GuardianApproach approach, RamTahMissions live, IReadOnlySet<GuardianLogName> decoded)
    {
        ArgumentNullException.ThrowIfNull(approach);
        ArgumentNullException.ThrowIfNull(decoded);

        var ruin = approach.Kind == GuardianSiteKind.Ruin;

        if (SiteOf(approach) is not { } site)
        {
            if (!ruin && GuardianSites.LayoutOf(approach.Name) is { } layout)
            {
                return live.Logs ? $"{Structure(layout)} I have no record of its logs." : Structure(layout);
            }

            return $"{(ruin ? "Guardian ruins" : "Guardian structure")}. I have no record of this site.";
        }

        var said = ruin
            ? $"Guardian ruins, {site.Type} type."
            : Structure(GuardianSites.LayoutOf(approach.Name) ?? site.Type);

        if (ruin ? live.Ruins : live.Logs)
        {
            return $"{said} {ToDecode(site, decoded)}";
        }

        return ruin ? $"{said} {Counted(site.Logs.Distinct().Count())} at this site." : said;
    }

    private static string Structure(string layout) =>
        $"Guardian structure, {layout}. {Capitalized(GuardianSites.Gives(layout))}.";

    private static string ToDecode(GuardianLogSite site, IReadOnlySet<GuardianLogName> decoded)
    {
        var left = site.Logs
            .Distinct()
            .Where(log => !decoded.Contains(GuardianLogName.Of(log)))
            .OrderBy(log => log.Category, StringComparer.Ordinal)
            .ThenBy(log => log.Number)
            .ToList();

        if (left.Count == 0)
        {
            return "Nothing left to decode at this site.";
        }

        var categories = left.GroupBy(log => log.Category).Select(group => $"{Words(group.Count())} {group.Key}");
        var items = left
            .SelectMany(log => new[] { log.First, log.Second })
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .Select(symbol => $"a {MaterialCatalogue.Find(symbol)?.Name ?? symbol}")
            .ToList();

        return $"{Counted(left.Count)} here you have not decoded: {string.Join(", ", categories)}. Bring {SpokenList.Names(items)}.";
    }

    private static string Counted(int logs) => $"{Capitalized(Words(logs))} {(logs == 1 ? "log" : "logs")}";

    private static string Words(int count) => SpokenNumbers.Expand(count.ToString(CultureInfo.InvariantCulture));

    private static string Capitalized(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
}
