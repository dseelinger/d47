using System.Globalization;

namespace D47.Core.Knowledge;

/// <summary>One group of materials a High Grade Emission can hold, and the condition that produces it.</summary>
/// <param name="Allegiances">
/// The allegiances that produce it, exactly as the journal spells them — <c>Federation</c>, <c>Empire</c>,
/// <c>Independent</c>, <c>Alliance</c>.
/// </param>
/// <param name="States">
/// The states the controlling faction must be in — any one of them — in the journal's own spelling. Empty for a
/// group the system's allegiance alone produces.
/// </param>
/// <param name="Materials">The material symbols, as the journal writes them.</param>
public sealed record EmissionGroup(
    IReadOnlyList<string> Allegiances,
    IReadOnlyList<string> States,
    IReadOnlyList<string> Materials);

/// <summary>
/// What a High Grade Emission holds, and where. A minority faction's state can also produce its materials,
/// too rarely to count.
/// </summary>
public static class EmissionRules
{
    /// <summary>The population a system needs before a High Grade Emission is worth mentioning at all.</summary>
    public const long MinimumPopulation = 1_000_000;

    /// <summary>The fewest bodies, stars included, a system needs before an emission search names it.</summary>
    public const int MinimumBodies = 10;

    /// <summary>How far out, in light seconds from arrival, a system's furthest body must be for an emission search to name it.</summary>
    public const int MinimumFurthestBody = 20_000;

    /// <summary>The oldest report a search on a faction's state considers, in days.</summary>
    public const int StateReportAgeDays = 3;

    /// <summary>The system allegiances under which the controlling faction's state produces the state groups.</summary>
    private static readonly string[] StateAllegiances = ["Independent", "Alliance"];

    /// <summary>The six groups.</summary>
    public static readonly IReadOnlyList<EmissionGroup> Groups =
    [
        new(["Federation"], [], ["fedcorecomposites", "fedproprietarycomposites"]),
        new(["Empire"], [], ["imperialshielding"]),
        new(StateAllegiances, ["CivilUnrest"], ["improvisedcomponents"]),
        new(StateAllegiances, ["War", "CivilWar"], ["militarygradealloys", "militarysupercapacitors"]),
        new(StateAllegiances, ["Boom"], ["protoheatradiators", "protolightalloys", "protoradiolicalloys"]),
        new(StateAllegiances, ["Outbreak"], ["pharmaceuticalisolators"]),
    ];

    /// <summary>
    /// Every group a system offers: the group of its allegiance, and the group of each state its controlling
    /// faction is in.
    /// </summary>
    public static IReadOnlyList<EmissionGroup> For(string? systemAllegiance, IEnumerable<string>? states)
    {
        var controlling = (states ?? []).ToList();

        return
        [
            .. Groups.Where(group =>
                Includes(group.Allegiances, systemAllegiance)
                && (group.States.Count == 0 || controlling.Any(state => Includes(group.States, state)))),
        ];
    }

    private static bool Includes(IEnumerable<string> list, string? value) =>
        value is { Length: > 0 } && list.Contains(value, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The Systems search that finds where <paramref name="group"/> is produced: allegiance, the controlling
    /// faction's state listed as active, 500 light years, the population floor, the number of bodies and the distance of the furthest.
    /// </summary>
    public static IReadOnlyDictionary<string, string> SearchArguments(EmissionGroup group)
    {
        var arguments = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["distance"] = "500",
            ["allegiance"] = string.Join(",", group.Allegiances),
            ["population"] = MinimumPopulation.ToString(CultureInfo.InvariantCulture) + "-",
            ["bodies"] = MinimumBodies.ToString(CultureInfo.InvariantCulture) + "-",
            ["furthest_body"] = MinimumFurthestBody.ToString(CultureInfo.InvariantCulture) + "-",
        };

        if (group.States.Count > 0)
        {
            arguments[GalaxyFilters.State] = string.Join(",", group.States.Select(FarmingAdvice.Spaced));
            arguments[GalaxyFilters.ConfirmedState] = "true";
        }

        return arguments;
    }

    /// <summary>
    /// The oldest report, in hours, a search for <paramref name="group"/> considers; null for any age. Not one of
    /// <see cref="SearchArguments"/>, because it is not a galaxy filter.
    /// </summary>
    public static int? MaxReportAgeHours(EmissionGroup group) =>
        group.States.Count > 0 ? StateReportAgeDays * 24 : null;

    /// <summary>The search's conditions as a Commander reads them: "Independent or Alliance", then "Outbreak, listed as active".</summary>
    public static IReadOnlyList<string> Conditions(EmissionGroup group)
    {
        var conditions = new List<string> { string.Join(" or ", group.Allegiances) };

        if (group.States.Count > 0)
        {
            conditions.Add(string.Join(" or ", group.States.Select(FarmingAdvice.Spaced)) + ", listed as active");
        }

        return conditions;
    }

    /// <summary>What one material needs, or null for one no emission carries.</summary>
    public static EmissionGroup? Holding(string? symbol) =>
        symbol is { Length: > 0 }
            ? Groups.FirstOrDefault(group =>
                group.Materials.Any(material =>
                    string.Equals(material, symbol, StringComparison.OrdinalIgnoreCase)))
            : null;
}
