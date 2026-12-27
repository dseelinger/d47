using System.Globalization;

namespace D47.Core.Knowledge;

/// <summary>Which of the service's search indexes a filter is sent to.</summary>
public enum GalaxySearchKind
{
    Systems,
    Stations,
    Bodies,
    Outfitting,
    Signals,
    Rares,
    Commodities,
}

/// <summary>How one filter is shaped on the wire, which is also what makes a value valid.</summary>
public enum GalaxyFilterKind
{
    /// <summary>A closed vocabulary.</summary>
    Choice,

    /// <summary>A numeric span sent as <c>{"min","max"}</c>, which the service honours for distance only.</summary>
    Range,

    /// <summary>A free name, sent as one value in the choice shape.</summary>
    Name,

    /// <summary>A numeric span sent as <c>{"value":[min,max],"comparison":"&lt;=&gt;"}</c>.</summary>
    Comparison,

    /// <summary>"Only these". The service cannot express false, so false sends nothing.</summary>
    Flag,
}

/// <summary>One filter the galaxy search understands, and the values it accepts.</summary>
public sealed record GalaxyFilter(string Name, GalaxyFilterKind Kind, IReadOnlyList<string> Choices)
{
    /// <summary>The service's key on each search kind that honours this filter.</summary>
    public required IReadOnlyDictionary<GalaxySearchKind, string> Fields { get; init; }

    /// <summary>The tool parameter's description.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>
    /// The key inside the one <c>minor_faction_presences</c> element, for a filter on a faction present.
    /// </summary>
    public string? Presence { get; init; }

    /// <summary>The key inside the filter's own object, for a filter on something the system lists, such as its bodies.</summary>
    public string? Within { get; init; }

    /// <summary>The largest number the service accepts for the filter; it fails the whole search on a larger one. Null for no limit.</summary>
    public double? Largest { get; init; }

    /// <summary>Why the filter takes no upper bound; null where it takes one.</summary>
    public string? NoMaximum { get; init; }

    /// <summary>
    /// Takes several choices, comma-separated. The tool schema lists them in the description, because an enum
    /// would refuse the list.
    /// </summary>
    public bool Several { get; init; }

    /// <summary>Checked by d47 on the rows the service returns. The service ignores it, so it is never sent.</summary>
    public bool CheckedOnRows { get; init; }

    public bool Honours(GalaxySearchKind kind) => Fields.ContainsKey(kind);

    /// <summary>The key on <paramref name="kind"/>; only valid where <see cref="Honours"/> holds.</summary>
    public string FieldOn(GalaxySearchKind kind) => Fields[kind];

    // Deliberately not an overload taking the field name. `Choice(name, description, params string[])` would
    // swallow the first choice as the field on every existing call site, and the result is a filter sent
    // under the key "Alliance" — which the service ignores silently, the exact failure GalaxyFilters exists
    // to prevent.
    public static GalaxyFilter Choice(string name, string description, params string[] choices) =>
        new(name, GalaxyFilterKind.Choice, choices) { Fields = Systems(name), Description = description };

    /// <summary>A choice filter the service keys under a different name.</summary>
    public static GalaxyFilter ChoiceOf(string name, string field, string description, IReadOnlyList<string> choices) =>
        new(name, GalaxyFilterKind.Choice, choices) { Fields = Systems(field), Description = description };

    public static GalaxyFilter Range(string name, string description) =>
        new(name, GalaxyFilterKind.Range, []) { Fields = Systems(name), Description = description };

    /// <summary>A name filter the service keys under a different name.</summary>
    public static GalaxyFilter NameOf(string name, string field, string description) =>
        new(name, GalaxyFilterKind.Name, []) { Fields = Systems(field), Description = description };

    public static GalaxyFilter ComparisonOf(string name, string field, string description) =>
        new(name, GalaxyFilterKind.Comparison, []) { Fields = Systems(field), Description = description };

    public static GalaxyFilter FlagOf(string name, string field, string description) =>
        new(name, GalaxyFilterKind.Flag, []) { Fields = Systems(field), Description = description };

    /// <summary>This filter, also honoured by <paramref name="kind"/> under <paramref name="field"/>.</summary>
    public GalaxyFilter On(GalaxySearchKind kind, string field) =>
        this with { Fields = new Dictionary<GalaxySearchKind, string>(Fields) { [kind] = field } };

    private static Dictionary<GalaxySearchKind, string> Systems(string field) =>
        new() { [GalaxySearchKind.Systems] = field };
}

/// <summary>The filter vocabulary, and the local validation that is the reason for it.</summary>
public static class GalaxyFilters
{
    public const string State = "state";

    /// <summary>The filter that keeps only systems where one of the <see cref="State"/> values is listed as active.</summary>
    public const string ConfirmedState = "confirmed_state";

    /// <summary>The twelve Powers, spelled as the galaxy search's <c>power</c> filter takes them.</summary>
    public static IReadOnlyList<string> Powers { get; } =
    [
        "A. Lavigny-Duval", "Aisling Duval", "Archon Delaine", "Denton Patreus", "Edmund Mahon",
        "Felicia Winters", "Jerome Archer", "Li Yong-Rui", "Nakato Kaine", "Pranav Antal", "Yuri Grom",
        "Zemina Torval",
    ];

    private static readonly string[] Governments =
    [
        "Anarchy", "Communism", "Confederacy", "Cooperative", "Corporate", "Democracy", "Dictatorship", "Feudal",
        "None", "Patronage", "Prison", "Prison Colony", "Theocracy",
    ];

    private static readonly string[] States =
    [
        "Blight", "Boom", "Bust", "Civil Liberty", "Civil Unrest", "Civil War", "Drought", "Election", "Expansion",
        "Famine", "Infrastructure Failure", "Investment", "Lockdown", "Natural Disaster", "None", "Outbreak",
        "Pirate Attack", "Public Holiday", "Retreat", "Terrorist Attack", "War",
    ];

    /// <summary>Every filter d47 offers, on any search kind.</summary>
    public static IReadOnlyList<GalaxyFilter> All { get; } =
    [
        GalaxyFilter.Range("distance", "How far to look, in light years."),
        GalaxyFilter.Choice(
            "allegiance",
            "Superpower allegiance.",
            "Alliance", "Empire", "Federation", "Guardian", "Independent", "Pilots Federation", "Thargoid")
            .On(GalaxySearchKind.Stations, "allegiance") with { Several = true },
        GalaxyFilter.ChoiceOf("government", "government", "Form of government.", Governments)
            .On(GalaxySearchKind.Stations, "government"),
        GalaxyFilter.Choice(
            "primary_economy",
            "The system's main economy.",
            "Agriculture", "Colony", "Extraction", "High Tech", "Industrial", "Military", "None", "Refinery",
            "Service", "Terraforming", "Tourism")
            .On(GalaxySearchKind.Stations, "system_primary_economy"),
        GalaxyFilter.Choice("security", "Security level.", "Anarchy", "High", "High Criminal", "Low", "Low Criminal", "Medium",
            "Medium Criminal"),
        new GalaxyFilter(
            "station_economy",
            GalaxyFilterKind.Choice,
            [
                "Agriculture", "Colony", "Extraction", "High Tech", "Industrial", "Military", "Prison",
                "Private Enterprise", "Refinery", "Rescue", "Service", "Terraforming", "Tourism",
            ])
        {
            Fields = new Dictionary<GalaxySearchKind, string> { [GalaxySearchKind.Stations] = "primary_economy" },
            Description = "The station's own main economy.",
            Several = true,
        },

        new GalaxyFilter(
            "station_state",
            GalaxyFilterKind.Choice,
            ["Construction", "Damaged", "DamagedHuman", "UnderAttack", "UnderRepairs"])
        {
            Fields = new Dictionary<GalaxySearchKind, string> { [GalaxySearchKind.Stations] = "state" },
            Description = "The station's own state. Crowd-reported, so it may be out of date.",
            Several = true,
        },

        // What the controlling faction is going through, which is what a Commander means by "a system in
        // Boom" and what gates where several grade-5 materials can be found at all
        // (docs/spikes/engineering-data-sources.md §6).
        GalaxyFilter.ChoiceOf(
            State,
            "controlling_minor_faction_state",
            "What the controlling faction is going through. Crowd-reported, so this finds systems reported in "
            + "that state.",
            States).On(GalaxySearchKind.Stations, "controlling_minor_faction_state") with { Several = true },
        GalaxyFilter.FlagOf(
            ConfirmedState,
            ConfirmedState,
            "Only systems whose controlling faction also lists one of the state values as active. Needs state.")
            with { CheckedOnRows = true },

        GalaxyFilter.NameOf(
            "faction", "minor_faction_presences", "A minor faction present in the system, by its exact name.")
            with { Presence = "name" },
        GalaxyFilter.NameOf(
            "controlling_faction",
            "controlling_minor_faction",
            "The controlling minor faction, by its exact name.")
            .On(GalaxySearchKind.Stations, "controlling_minor_faction"),

        // The twelve names /api/systems/field_values/power returns.
        GalaxyFilter.ChoiceOf(
            "power",
            "controlling_power",
            "The Powerplay power controlling the system.",
            Powers) with
        {
            Fields = new Dictionary<GalaxySearchKind, string>
            {
                [GalaxySearchKind.Systems] = "controlling_power",
                [GalaxySearchKind.Bodies] = "system_controlling_power",
                [GalaxySearchKind.Stations] = "system_controlling_power",
            },
        },
        GalaxyFilter.ChoiceOf(
            "acquiring_power",
            "power",
            "A Powerplay power acquiring the system, which has no controlling power yet; \"mine\" is the "
            + "Commander's pledged power. Use with power_state Unoccupied.",
            ["mine", .. Powers]) with
        {
            Fields = new Dictionary<GalaxySearchKind, string>
            {
                [GalaxySearchKind.Systems] = "power",
                [GalaxySearchKind.Stations] = "system_power",
            },
        },
        GalaxyFilter.ChoiceOf(
            "power_state",
            "power_state",
            "The system's Powerplay state.",
            ["Exploited", "Fortified", "Stronghold", "Unoccupied"]) with
        {
            Fields = new Dictionary<GalaxySearchKind, string>
            {
                [GalaxySearchKind.Systems] = "power_state",
                [GalaxySearchKind.Bodies] = "system_power_state",
                [GalaxySearchKind.Stations] = "system_power_state",
            },
        },

        // A comparison, not a range: the service drops the min/max shape for population.
        GalaxyFilter.ComparisonOf(
            "population", "population", "How many people live there. \"0\" means unpopulated.")
            .On(GalaxySearchKind.Stations, "system_population"),
        GalaxyFilter.ComparisonOf(
            "bodies", "body_count", "How many bodies the system has, stars included. \"10-\" means 10 or more.")
            with { Largest = int.MaxValue },
        GalaxyFilter.ComparisonOf(
            "furthest_body",
            "bodies",
            "How far the furthest body is from arrival, in light seconds, stars included. A minimum only: "
            + "\"20000-\" means at least 20,000.")
            with
            {
                Within = "distance_to_arrival",
                NoMaximum = "the search can find a body at least that far out, but not rule out one further",
            },
        GalaxyFilter.FlagOf("colonised", "is_colonised", "Only colonised systems.")
            .On(GalaxySearchKind.Stations, "system_is_colonised"),
    ];

    /// <summary>The filters <paramref name="kind"/> honours.</summary>
    public static IReadOnlyList<GalaxyFilter> For(GalaxySearchKind kind) =>
        [.. All.Where(filter => filter.Honours(kind))];

    public static GalaxyFilter? Find(string name) =>
        All.FirstOrDefault(filter => string.Equals(filter.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// <paramref name="kind"/>'s vocabulary with every value spelled out, for the sentence a rejected filter
    /// gets back and for spoken help.
    /// </summary>
    public static string Describe(GalaxySearchKind kind = GalaxySearchKind.Systems) =>
        string.Join(", ", For(kind).Select(filter => filter.Kind switch
        {
            GalaxyFilterKind.Range or GalaxyFilterKind.Comparison => $"{filter.Name} (a range)",
            GalaxyFilterKind.Name => $"{filter.Name} (a minor faction's exact name)",
            GalaxyFilterKind.Flag => $"{filter.Name} (true, or left out)",
            _ => $"{filter.Name} ({string.Join("/", filter.Choices)})",
        }));

    /// <summary>The filter names alone, for the tool description.</summary>
    public static string Names(GalaxySearchKind kind = GalaxySearchKind.Systems) =>
        string.Join(", ", For(kind).Select(filter => filter.Name));
}

/// <summary>One filter with the value asked for, already known to be valid.</summary>
public sealed record GalaxyCriterion
{
    public required GalaxyFilter Filter { get; init; }

    /// <summary>Set for <see cref="GalaxyFilterKind.Choice"/> and <see cref="GalaxyFilterKind.Name"/>.</summary>
    public IReadOnlyList<string> Choices { get; init; } = [];

    /// <summary>Set for <see cref="GalaxyFilterKind.Range"/> and <see cref="GalaxyFilterKind.Comparison"/>.</summary>
    public double? Min { get; init; }

    public double? Max { get; init; }
}

/// <summary>Turns requested filter values into criteria one search kind honours.</summary>
public static class GalaxyCriteria
{
    /// <summary>Validates <paramref name="requested"/>, or explains what was wrong in words the model can act on.</summary>
    public static bool TryParse(
        GalaxySearchKind kind,
        IReadOnlyDictionary<string, string> requested,
        out IReadOnlyList<GalaxyCriterion> criteria,
        out string failure)
    {
        criteria = [];
        failure = string.Empty;

        var parsed = new List<GalaxyCriterion>();

        foreach (var (name, value) in requested)
        {
            var filter = GalaxyFilters.Find(name);

            if (filter is null)
            {
                failure =
                    $"There is no '{name}' filter. The ones I have are: {GalaxyFilters.Describe(kind)}.";
                return false;
            }

            if (!filter.Honours(kind))
            {
                var (plural, singular) = Nouns(kind);
                failure =
                    $"{plural} can't be filtered by {filter.Name}: the {singular} index doesn't carry it.";
                return false;
            }

            if (!TryParseOne(filter, value, parsed, out failure))
            {
                return false;
            }
        }

        if (parsed.Any(criterion => criterion.Filter.Name == GalaxyFilters.ConfirmedState)
            && !parsed.Any(criterion => criterion.Filter.Name == GalaxyFilters.State && criterion.Choices.Count > 0))
        {
            failure =
                $"{GalaxyFilters.ConfirmedState} needs {GalaxyFilters.State}: it keeps the systems where one of the "
                + "states asked for is listed as active, and none was asked for.";
            return false;
        }

        criteria = parsed;
        return true;
    }

    private static bool TryParseOne(GalaxyFilter filter, string value, List<GalaxyCriterion> parsed, out string failure)
    {
        failure = string.Empty;

        switch (filter.Kind)
        {
            case GalaxyFilterKind.Name:
                parsed.Add(new GalaxyCriterion { Filter = filter, Choices = [value.Trim()] });
                return true;

            case GalaxyFilterKind.Flag:
                if (!bool.TryParse(value.Trim(), out var only))
                {
                    failure = $"{filter.Name} is true or left out, and '{value}' is neither.";
                    return false;
                }

                if (only)
                {
                    parsed.Add(new GalaxyCriterion { Filter = filter });
                }

                return true;

            case GalaxyFilterKind.Choice:
                var chosen = value
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .ToList();

                var unknown = chosen.FirstOrDefault(one =>
                    !filter.Choices.Any(allowed => string.Equals(allowed, one, StringComparison.OrdinalIgnoreCase)));

                if (unknown is not null)
                {
                    failure =
                        $"'{unknown}' is not a {filter.Name} I know. It has to be one of: "
                        + $"{string.Join(", ", filter.Choices)}.";
                    return false;
                }

                // Canonicalised to the service's own casing: the comparison above is forgiving because the
                // model is speaking, and the request is exact because the service is not.
                parsed.Add(new GalaxyCriterion
                {
                    Filter = filter,
                    Choices = [.. chosen.Select(one => filter.Choices.First(allowed =>
                        string.Equals(allowed, one, StringComparison.OrdinalIgnoreCase)))],
                });

                return true;

            default:
                if (!TryParseRange(value, out var min, out var max))
                {
                    failure =
                        $"I couldn't read '{value}' as a range for {filter.Name}. "
                        + "Give it as a number, or as two numbers separated by a dash.";
                    return false;
                }

                if (max is not null && filter.NoMaximum is { } reason)
                {
                    failure =
                        $"{filter.Name} takes only a minimum, written with a trailing dash like \"20000-\": {reason}.";
                    return false;
                }

                parsed.Add(new GalaxyCriterion { Filter = filter, Min = min, Max = max });
                return true;
        }
    }

    private static (string Plural, string Singular) Nouns(GalaxySearchKind kind) => kind switch
    {
        GalaxySearchKind.Stations => ("Stations", "station"),
        GalaxySearchKind.Bodies => ("Bodies", "body"),
        _ => ("Systems", "system"),
    };

    /// <summary>Reads "20", "0-20", "-20" (up to) or "20-" (from).</summary>
    public static bool TryParseRange(string value, out double? min, out double? max)
    {
        min = null;
        max = null;

        var text = value.Trim();

        if (text.Length == 0)
        {
            return false;
        }

        var dash = text.IndexOf('-', 1);

        if (dash < 0)
        {
            if (text.StartsWith('-'))
            {
                return TryNumber(text[1..], out max);
            }

            // A bare number is an upper bound. "Systems within 20 light years" is the question being asked;
            // "systems exactly 20 light years away" is not a question anybody asks.
            return TryNumber(text, out max);
        }

        var left = text[..dash];
        var right = text[(dash + 1)..];

        if (right.Trim().Length == 0)
        {
            return TryNumber(left, out min);
        }

        return TryNumber(left, out min) && TryNumber(right, out max);
    }

    private static bool TryNumber(string text, out double? value)
    {
        value = null;

        if (!double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
        {
            return false;
        }

        value = parsed;
        return true;
    }
}

/// <summary>A validated galaxy search.</summary>
public sealed record GalaxyQuery
{
    /// <summary>The result count when none is asked for.</summary>
    public const int DefaultSize = 25;

    /// <summary>The furthest, in light years, a body search goes: the galaxy's diameter plus 1,000.</summary>
    public const double FarthestDistance = 101_000;

    /// <summary>The most results one search returns.</summary>
    public const int MaxSize = 100;

    /// <summary>The match count Spansh stops at; a total at or above it is a lower bound.</summary>
    public const int CountCeiling = 10_000;

    /// <summary>A match total as spoken: exact below the ceiling, "10,000 or more" at it.</summary>
    public static string SayTotal(int total) =>
        total >= CountCeiling ? $"{CountCeiling:N0} or more" : total.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// Whether a service page has rows past it: a page shorter than its size is the last, and a total at the
    /// ceiling is a lower bound.
    /// </summary>
    public static bool HasMore(int page, int size, int returned, int total) =>
        returned >= size && (total >= CountCeiling || (long)page * size < total);

    /// <summary>The sentence for a search that checked only its first <paramref name="matches"/> matches.</summary>
    public static string SayChecked(int matches) =>
        $"Only the first {matches.ToString("N0", CultureInfo.InvariantCulture)} matches were checked.";

    /// <summary>A page number as asked: anything below 1 is 1.</summary>
    public static int PageOf(int page) => Math.Max(1, page);

    private GalaxyQuery()
    {
    }

    /// <summary>Where distances are measured from.</summary>
    public string? ReferenceSystem { get; init; }

    /// <summary>Centres the search on a point instead of <see cref="ReferenceSystem"/>.</summary>
    public Journal.StarPosition? ReferencePosition { get; init; }

    public IReadOnlyList<GalaxyCriterion> Criteria { get; init; } = [];

    public int Size { get; init; } = 5;

    /// <summary>Which page of <see cref="Size"/> results, from 1.</summary>
    public int Page { get; init; } = 1;

    /// <summary>What the results are sorted by; null is nearest first.</summary>
    public SearchSort? Sort { get; init; }

    /// <summary>Oldest report to match, in hours; null sends no bound.</summary>
    public int? MaxReportAgeHours { get; init; }

    /// <summary>
    /// The states of which the controlling faction must list one as active; null where the search does not ask for that.
    /// </summary>
    public IReadOnlyList<string>? ConfirmedStates =>
        Criteria.Any(criterion => criterion.Filter.Name == GalaxyFilters.ConfirmedState)
            ? [.. Criteria.Where(criterion => criterion.Filter.Name == GalaxyFilters.State).SelectMany(criterion => criterion.Choices)]
            : null;

    /// <summary>Builds a query, or explains what was wrong with it in words the model can act on.</summary>
    public static bool TryParse(
        string? referenceSystem,
        IReadOnlyDictionary<string, string> requested,
        int size,
        out GalaxyQuery query,
        out string failure,
        string? orderBy = null,
        string? order = null)
    {
        query = new GalaxyQuery();

        if (!SearchSorts.TryParse(GalaxySearchKind.Systems, orderBy, order, out var sort, out failure))
        {
            return false;
        }

        if (!GalaxyCriteria.TryParse(GalaxySearchKind.Systems, requested, out var criteria, out failure))
        {
            return false;
        }

        query = new GalaxyQuery
        {
            ReferenceSystem = string.IsNullOrWhiteSpace(referenceSystem) ? null : referenceSystem.Trim(),
            Criteria = criteria,
            Sort = sort,

            // Clamped rather than rejected.
            Size = Math.Clamp(size <= 0 ? GalaxyQuery.DefaultSize : size, 1, GalaxyQuery.MaxSize),
        };

        return true;
    }
}
