using System.Globalization;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Callouts;

/// <summary>On arrival in a Criminal-security system, its level, controlling faction and the Commander's band with it (#2876).</summary>
public sealed class CriminalSystemCallout : ICallout
{
    public string Id => "criminal-system";

    public const string KeyPrefix = "criminal-system.";

    public static readonly TimeSpan Cooldown = TimeSpan.FromHours(1);

    private const string SymbolPrefix = "$GALAXY_MAP_SECURITY_";

    private const string SymbolSuffix = "_criminal;";

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        if (context.IsPriming)
        {
            yield break;
        }

        foreach (var journalEvent in context.Events)
        {
            if (journalEvent.Kind is not ("FSDJump" or "CarrierJump" or "Location")
                || Level(journalEvent.String("SystemSecurity")) is not { } level)
            {
                continue;
            }

            var spoken = journalEvent.String("SystemSecurity_Localised") is { Length: > 0 } localised
                         && !JournalJson.IsPlaceholder(localised)
                ? localised
                : $"{level} Criminal";

            var system = journalEvent.Long("SystemAddress")?.ToString(CultureInfo.InvariantCulture)
                         ?? journalEvent.String("StarSystem")
                         ?? string.Empty;

            yield return new Announcement(KeyPrefix + system, Line(journalEvent, spoken))
            {
                Cooldown = Cooldown,
            };
        }
    }

    private static string? Level(string? symbol)
    {
        if (symbol is null
            || !symbol.StartsWith(SymbolPrefix, StringComparison.OrdinalIgnoreCase)
            || !symbol.EndsWith(SymbolSuffix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var level = symbol[SymbolPrefix.Length..^SymbolSuffix.Length].ToLowerInvariant();

        return level switch
        {
            "low" => "Low",
            "medium" => "Medium",
            "high" => "High",
            _ => null,
        };
    }

    private static string Line(JournalEvent journalEvent, string security)
    {
        var line = $"{security} system.";

        if (journalEvent.Object("SystemFaction")?.String("Name") is not { Length: > 0 } faction)
        {
            return line;
        }

        line += $" {faction} runs it";

        var reputation = journalEvent.Items("Factions")
            .FirstOrDefault(entry => string.Equals(entry.String("Name"), faction, StringComparison.OrdinalIgnoreCase))
            .Double("MyReputation");

        if (reputation is not { } value)
        {
            return line + ".";
        }

        var band = ReputationBands.Of(value);

        line += $"; you are {band} with them.";

        return band is ReputationBand.Hostile or ReputationBand.Unfriendly
            ? line + " They may demand a toll on valuable cargo."
            : line;
    }
}
