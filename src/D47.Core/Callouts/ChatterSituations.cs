using D47.Core.Journal;

namespace D47.Core.Callouts;

/// <summary>Where a situation fits.</summary>
public enum ChatterPlace
{
    Anywhere,
    Docked,
    OpenSpace,
    Supercruise,
    DockedOrOpenSpace,

    /// <summary>An exchange with a station or carrier controller, and nothing else.</summary>
    Controller,
}

/// <summary>What one invented exchange is about.</summary>
/// <param name="Key">What a used situation is remembered by; it does not change when the text is edited.</param>
/// <param name="Condition">
/// <c>state</c>, <c>economy</c> or <c>station</c>, an equals sign, and the journal values that satisfy it separated by
/// <c>|</c>; null where the situation always holds.
/// </param>
public sealed record ChatterSituation(string Key, ChatterPlace Place, string? Condition, string Text)
{
    /// <summary>Whether the condition holds in the system and station the Commander is at.</summary>
    public bool Holds(JournalLocation? at)
    {
        if (Condition is null)
        {
            return true;
        }

        var split = Condition.IndexOf('=', StringComparison.Ordinal);
        var accepted = Condition[(split + 1)..].Split('|');

        string?[] actual = Condition[..split] switch
        {
            "state" => [at?.SystemFactionState],
            "economy" => [at?.SystemEconomy, at?.StationEconomy],
            "station" => [at?.StationType],
            var other => throw new InvalidOperationException($"Situation {Key} has the unknown condition {other}."),
        };

        return actual.Any(value => value is not null && accepted.Contains(value, StringComparer.OrdinalIgnoreCase));
    }
}

/// <summary>The situations invented chatter is written about, shipped as <c>ChatterSituations.tsv</c>.</summary>
public static class ChatterSituations
{
    private const string ResourceName = "D47.Core.ChatterSituations";

    private static readonly Lazy<IReadOnlyList<ChatterSituation>> Loaded = new(() =>
    {
        using var stream = typeof(ChatterSituations).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded resource {ResourceName} could not be opened.");

        using var reader = new StreamReader(stream);

        return Parse(reader.ReadToEnd());
    });

    /// <summary>Every situation, in table order.</summary>
    public static IReadOnlyList<ChatterSituation> All => Loaded.Value;

    /// <summary>The situations an exchange of this kind may be about here; none for a kind that takes no situation.</summary>
    public static IReadOnlyList<ChatterSituation> Fitting(NpcChatterKind kind, bool docked, bool supercruise, JournalLocation? at)
    {
        ChatterPlace[] places = kind switch
        {
            NpcChatterKind.Controller => [ChatterPlace.Controller],
            NpcChatterKind.Passersby when docked => [ChatterPlace.Anywhere, ChatterPlace.Docked, ChatterPlace.DockedOrOpenSpace],
            NpcChatterKind.Passersby when supercruise => [ChatterPlace.Anywhere, ChatterPlace.Supercruise],
            NpcChatterKind.Passersby => [ChatterPlace.Anywhere, ChatterPlace.OpenSpace, ChatterPlace.DockedOrOpenSpace],
            _ => [],
        };

        return [.. All.Where(situation => places.Contains(situation.Place) && situation.Holds(at))];
    }

    private static List<ChatterSituation> Parse(string text)
    {
        var table = new List<ChatterSituation>();

        foreach (var line in text.Split('\n').Select(line => line.TrimEnd('\r')))
        {
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            if (line.Split('\t') is not [var key, var place, var condition, var situation])
            {
                throw new InvalidOperationException($"{ResourceName} has a line without four cells: {line}");
            }

            table.Add(new ChatterSituation(key, PlaceOf(place), condition.Length > 0 ? condition : null, situation));
        }

        return table;
    }

    private static ChatterPlace PlaceOf(string place) => place switch
    {
        "anywhere" => ChatterPlace.Anywhere,
        "docked" => ChatterPlace.Docked,
        "open-space" => ChatterPlace.OpenSpace,
        "supercruise" => ChatterPlace.Supercruise,
        "docked-or-open-space" => ChatterPlace.DockedOrOpenSpace,
        "controller" => ChatterPlace.Controller,
        _ => throw new InvalidOperationException($"{ResourceName} has the unknown place {place}."),
    };
}
