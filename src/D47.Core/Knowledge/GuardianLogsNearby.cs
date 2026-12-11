using System.Globalization;
using D47.Core.Capabilities;
using D47.Core.Journal;

namespace D47.Core.Knowledge;

/// <summary>The nearest Guardian sites that give a log not marked decoded.</summary>
public static class GuardianLogsNearby
{
    private const int Answered = 3;

    private static readonly Lazy<IReadOnlyDictionary<(long, string), GuardianSite>> Bodies = new(
        () => GuardianSites.All
            .DistinctBy(body => Key(body.Address, body.Body))
            .ToDictionary(body => Key(body.Address, body.Body)),
        LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>A null <paramref name="kind"/> is both kinds and a null <paramref name="category"/> is every category.</summary>
    public static string Say(
        StarPosition? here,
        GuardianSiteKind? kind,
        string? category,
        IReadOnlySet<GuardianLogName> decoded)
    {
        ArgumentNullException.ThrowIfNull(decoded);

        var wanted = GuardianLogs.All
            .Where(log => (kind is null || log.Kind == kind) && (category is null || log.Category == category))
            .Select(GuardianLogName.Of)
            .Where(log => !decoded.Contains(log))
            .ToHashSet();

        var of = category is null ? string.Empty : $"{category} ";

        if (wanted.Count == 0)
        {
            var named = kind switch
            {
                GuardianSiteKind.Ruin => $"ruins {of}",
                GuardianSiteKind.Structure => $"structure {of}",
                _ => category is null ? "Guardian " : of,
            };

            return $"You have marked every {named}log decoded.";
        }

        if (here is not { } position)
        {
            return "I do not know where you are, so I cannot say which site is nearest.";
        }

        // Every body in a system is at the same position, so the names settle ties.
        var nearest = GuardianLogs.Sites
            .Select(site => (
                Site: site,
                Body: Bodies.Value.GetValueOrDefault(Key(site.Address, site.Body)),
                Count: site.Logs.Distinct().Count(log => wanted.Contains(GuardianLogName.Of(log)))))
            .Where(found => found.Count > 0 && found.Body is not null)
            .OrderBy(found => found.Body!.At.DistanceTo(position))
            .ThenBy(found => found.Body!.System, StringComparer.Ordinal)
            .ThenBy(found => found.Body!.Body, StringComparer.Ordinal)
            .ThenByDescending(found => found.Count)
            .ThenBy(found => found.Site.Latitude)
            .Take(Answered)
            .ToList();

        if (nearest.Count == 0)
        {
            return $"I know of no site that gives a {of}log you have not decoded.";
        }

        var places = kind switch
        {
            GuardianSiteKind.Ruin => "ruins",
            GuardianSiteKind.Structure => "structures",
            _ => "Guardian sites",
        };

        var bodies = nearest
            .GroupBy(found => found.Body!)
            .Select(group =>
            {
                var sites = group.Select(found => Counted(found.Site, found.Count)).ToList();

                if (sites.Count > 1)
                {
                    sites = [.. sites.Select((site, index) => $"{site} at {(index == 0 ? "one site" : "another")}")];
                }

                var distance = group.Key.At.DistanceTo(position).ToString("0.#", CultureInfo.InvariantCulture);

                return $"{Named(group.Key)}, {distance} light years: {SpokenList.Names(sites)}.";
            });

        return $"Nearest {places} with {of}logs you have not decoded. {string.Join(" ", bodies)}";
    }

    private static (long, string) Key(long address, string body) => (address, body.ToUpperInvariant());

    private static string Named(GuardianSite body) =>
        body.Body.StartsWith($"{body.System} ", StringComparison.OrdinalIgnoreCase)
            ? $"{body.System}, body {body.Body[(body.System.Length + 1)..]}"
            : $"{body.System}, {body.Body}";

    private static string Counted(GuardianLogSite site, int count)
    {
        var logs = $"{count} {(count == 1 ? "log" : "logs")}";

        // A body can hold a second structure the table has no row for (#2861), so say which one this is.
        return site.Kind == GuardianSiteKind.Structure
            ? $"{logs} at latitude {Degrees(site.Latitude)}, longitude {Degrees(site.Longitude)}"
            : logs;
    }

    private static int Degrees(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
}
