namespace D47.Core.Adventures;

/// <summary>Mission families a <see cref="TriggerKind.Mission"/> beat names, as prefixes of <c>MissionCompleted.Name</c>.</summary>
public static class MissionFamilies
{
    public const string Prefix = "Mission_";

    /// <summary>
    /// Families no beat may use and no beat counts, each with the issue whose spike clears it. A family
    /// matches a mission whose name starts with it.
    /// </summary>
    public static IReadOnlyList<(string Family, int Issue)> SetAside { get; } =
    [
        ("Mission_Massacre_Skimmer", 721),
        ("Mission_DisableMegaship", 722),
        ("Mission_RS_", 725),
        ("Mission_DS_", 725),
    ];

    /// <summary>Every family in <see cref="Knowledge.MissionCatalogue"/> that is not set aside, in ordinal order.</summary>
    public static IReadOnlyList<string> Offered => OfferedFamilies.Value;

    private static readonly Lazy<IReadOnlyList<string>> OfferedFamilies = new(() =>
    [
        .. Knowledge.MissionCatalogue.All
            .Select(mission => mission.Family)
            .Where(family => family.StartsWith(Prefix, StringComparison.Ordinal) && !IsSetAside(family))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal),
    ]);

    /// <summary>Families that are crimes against their target, besides any name containing <see cref="IllegalMarker"/>.</summary>
    public static IReadOnlyList<string> Illegal { get; } =
    [
        "Mission_OnFoot_Heist",
        "Mission_OnFoot_Sabotage",
    ];

    public const string IllegalMarker = "Illegal";

    /// <summary>Families whose <c>MissionAccepted</c> names a destination, as the fixture journals show.</summary>
    public static IReadOnlyList<string> WithDestination { get; } =
    [
        "Mission_Courier",
        "Mission_Delivery",
        "Mission_Massacre",
        "Mission_Assassinate",
        "Mission_OnFoot_Collect",
        "Mission_Scan",
        "Mission_Disable",
        "Mission_Hack",
        "Mission_OnFoot_Hack",
    ];

    /// <summary>Whether a mission of this family names a destination when accepted.</summary>
    public static bool CarriesDestination(string? family) =>
        !string.IsNullOrWhiteSpace(family)
        && WithDestination.Any(known => family.Trim().StartsWith(known, StringComparison.OrdinalIgnoreCase));

    /// <summary>Whether a mission name or a family is a crime against its target.</summary>
    public static bool IsIllegal(string? name) =>
        name is not null
        && (name.Contains(IllegalMarker, StringComparison.OrdinalIgnoreCase)
            || Illegal.Any(family => name.StartsWith(family, StringComparison.OrdinalIgnoreCase)));

    /// <summary>Whether a mission name or a family starts with a set-aside family.</summary>
    public static bool IsSetAside(string? name) =>
        name is not null && SetAside.Any(entry => name.StartsWith(entry.Family, StringComparison.OrdinalIgnoreCase));

    /// <summary>Whether a completed mission counts toward a beat for <paramref name="family"/>; null counts every mission.</summary>
    public static bool Counts(string? family, string? name) =>
        name is not null
        && !IsSetAside(name)
        && (string.IsNullOrWhiteSpace(family) || name.StartsWith(family.Trim(), StringComparison.OrdinalIgnoreCase));

    private static readonly Dictionary<string, string> Labels = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Mission_Massacre"] = "massacre",
        ["Mission_Assassinate"] = "assassination",
        ["Mission_Courier"] = "courier",
        ["Mission_Delivery"] = "delivery",
        ["Mission_Collect"] = "collect",
        ["Mission_Mining"] = "mining",
        ["Mission_Sightseeing"] = "sightseeing",
        ["Mission_Salvage"] = "salvage",
        ["Mission_Piracy"] = "piracy",
        ["Mission_PassengerBulk"] = "passenger",
        ["Mission_PassengerVIP"] = "VIP passenger",
        ["Mission_LongDistanceExpedition"] = "long-distance expedition",
        ["Mission_Rescue"] = "liberate or surface recovery",
        ["Mission_Smuggle"] = "smuggling",
        ["Mission_OnFoot_Massacre"] = "on-foot massacre",
        ["Mission_OnFoot_Onslaught"] = "on-foot onslaught",
        ["Mission_OnFoot_Assassination"] = "on-foot assassination",
        ["Mission_OnFoot_Defence"] = "on-foot defence",
        ["Mission_OnFoot_Delivery"] = "on-foot delivery",
        ["Mission_OnFoot_Collect"] = "on-foot collect",
        ["Mission_OnFoot_Salvage"] = "on-foot salvage",
        ["Mission_OnFoot_Reboot"] = "on-foot reboot",
        ["Mission_OnFoot_RebootRestore"] = "on-foot restore",
        ["Mission_OnFoot_Smuggle"] = "on-foot smuggling",
        ["Mission_OnFoot_Heist"] = "on-foot heist",
        ["Mission_OnFoot_ProductionHeist"] = "on-foot production heist",
        ["Mission_OnFoot_Sabotage"] = "on-foot sabotage",
        ["Mission_OnFoot_AssassinationIllegal"] = "illegal on-foot assassination",
        ["Mission_OnFoot_MassacreIllegal"] = "illegal on-foot massacre",
        ["Mission_OnFoot_OnslaughtIllegal"] = "illegal on-foot onslaught",
        ["Mission_OnFoot_SalvageIllegal"] = "illegal on-foot salvage",
    };

    /// <summary>The family's label — "courier" for <c>Mission_Courier</c>, "VIP passenger" for <c>Mission_PassengerVIP</c> — derived from the name when it has none; empty for no family.</summary>
    public static string Word(string? family)
    {
        if (string.IsNullOrWhiteSpace(family))
        {
            return string.Empty;
        }

        var rest = family.Trim();

        if (Labels.TryGetValue(rest, out var label))
        {
            return label;
        }

        if (rest.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
        {
            rest = rest[Prefix.Length..];
        }

        var words = new System.Text.StringBuilder();

        foreach (var character in rest.TrimEnd('_'))
        {
            if (character == '_')
            {
                words.Append(' ');
            }
            else
            {
                if (char.IsUpper(character) && words.Length > 0 && words[^1] != ' ')
                {
                    words.Append(' ');
                }

                words.Append(char.ToLowerInvariant(character));
            }
        }

        return words.ToString();
    }
}
