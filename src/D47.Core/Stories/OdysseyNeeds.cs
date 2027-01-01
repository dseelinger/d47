using D47.Core.Adventures;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Stories;

/// <summary>Which activities, event steps and places need Elite Dangerous: Odyssey.</summary>
public static class OdysseyNeeds
{
    private const string OnFootCrime = "onFoot_";

    /// <summary>Whether <paramref name="ask"/> may hold objectives that need Odyssey: always for a stock story, and for a short story unless the last LoadGame ran without it.</summary>
    public static bool Allowed(CommanderGameState? state, AdventureAsk ask)
    {
        ArgumentNullException.ThrowIfNull(ask);

        return ask.Story is not null || state?.Session.Odyssey != false;
    }

    /// <summary>Whether the row can only be done with Odyssey.</summary>
    public static bool Is(DrawableActivity row)
    {
        ArgumentNullException.ThrowIfNull(row);

        return row.Gates.HasFlag(ActivityGate.Odyssey);
    }

    /// <summary>Whether an event step testing <paramref name="field"/> for <paramref name="value"/> can only be met with Odyssey: an on-foot crime, a dock at an Odyssey settlement, or a taxi ride.</summary>
    public static bool IsValue(string eventName, string field, string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        return (eventName, field) switch
        {
            ("CommitCrime", "CrimeType") => value.StartsWith(OnFootCrime, StringComparison.OrdinalIgnoreCase),
            ("Docked", "StationType") => string.Equals(value, "OnFootSettlement", StringComparison.OrdinalIgnoreCase),
            (_, "Taxi") => string.Equals(value, "true", StringComparison.OrdinalIgnoreCase),
            _ => false,
        };
    }

    /// <summary>Whether the station is an Odyssey settlement.</summary>
    public static bool IsDock(StationSummary station)
    {
        ArgumentNullException.ThrowIfNull(station);

        return string.Equals(station.Type, "Settlement", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether landing on the body needs Odyssey: it has an atmosphere. An atmosphere not given counts as none.</summary>
    public static bool IsLanding(BodySummary body)
    {
        ArgumentNullException.ThrowIfNull(body);

        return !string.IsNullOrWhiteSpace(body.Atmosphere) && !body.Atmosphere.Contains("No atmosphere", StringComparison.OrdinalIgnoreCase);
    }
}
