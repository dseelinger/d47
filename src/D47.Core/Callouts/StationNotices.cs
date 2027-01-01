namespace D47.Core.Callouts;

/// <summary>
/// d47's own lines for Frontier's no-fire zone notices, spoken as written or put to a model as the line to vary.
/// Each line holds an <c>{0}</c> slot for the form of address; an entered line holds <c>{1}</c> for how weapons are kept.
/// </summary>
public static class StationNotices
{
    public const string Entered = "$STATION_NoFireZone_entered";

    /// <summary>Written in place of <see cref="Entered"/> when the weapons are out.</summary>
    private const string EnteredDeployed = "$STATION_NoFireZone_entered_deployed";

    public const string Exited = "$STATION_NoFireZone_exited";

    /// <summary>How a station addresses the Commander.</summary>
    public const string StationAddress = "pilot";

    public static readonly IReadOnlyList<string> EnteredLines =
    [
        "You are now inside the no-fire zone, {0}. Keep weapons {1}.",
        "You have entered the no-fire zone, {0}. Keep your weapons {1}.",
        "Inside the no-fire zone now, {0}. Weapons stay {1}.",
        "You've crossed into the no-fire zone, {0}. Keep all weapons {1}.",
        "Welcome inside the no-fire zone, {0}. Weapons are to stay {1}.",
        "No-fire zone entered, {0}. Keep weapons {1} until you leave it.",
        "{0}, that's the no-fire zone and you are inside it. Keep weapons {1}.",
        "You are inside the no-fire zone, {0}. Keep those weapons {1}.",
    ];

    public static readonly IReadOnlyList<string> ExitedLines =
    [
        "You have left the no-fire zone, {0}.",
        "You're out of the no-fire zone, {0}. Weapons are yours again.",
        "No-fire zone cleared, {0}. You have left it behind.",
        "You've left the no-fire zone, {0}.",
        "That's you out of the no-fire zone, {0}.",
        "You have cleared the no-fire zone, {0}. Fly safe.",
        "No-fire zone left behind, {0}. You are out of it.",
        "{0}, you are out of the no-fire zone now.",
    ];

    /// <summary>The key without its trailing semicolon, or null when it is not a no-fire zone notice.</summary>
    public static string? Normalise(string? messageKey)
    {
        if (string.IsNullOrEmpty(messageKey))
        {
            return null;
        }

        var key = messageKey.TrimEnd(';');

        if (string.Equals(key, Entered, StringComparison.OrdinalIgnoreCase))
        {
            return Entered;
        }

        return string.Equals(key, Exited, StringComparison.OrdinalIgnoreCase) ? Exited : null;
    }

    /// <summary>True for a notice of entering the zone, weapons out or not, false for leaving it, null for anything else.</summary>
    public static bool? Crossing(string? messageKey) => Normalise(messageKey) switch
    {
        Entered => true,
        Exited => false,
        _ => string.Equals(messageKey?.TrimEnd(';'), EnteredDeployed, StringComparison.OrdinalIgnoreCase) ? true : null,
    };

    public static bool IsNotice(string? messageKey) => Normalise(messageKey) is not null;

    /// <summary>
    /// The index of the line to speak: taken from the event's timestamp, and moved on by one
    /// when it would repeat <paramref name="previous"/>.
    /// </summary>
    public static int Pick(DateTimeOffset at, int count, int? previous)
    {
        var index = (int)(at.UtcTicks / TimeSpan.TicksPerSecond % count);

        return previous == index ? (index + 1) % count : index;
    }

    /// <summary>How weapons are kept inside the zone: holstered on foot, stowed in a ship or vehicle.</summary>
    public static string WeaponsKept(bool onFoot) => onFoot ? "holstered" : "stowed";

    /// <summary>Phrases that turn a notice into a different order, or say the opposite of what happened.</summary>
    private static readonly string[] Wrong =
        ["not entered", "live", "keep out", "keep clear", "not permitted", "no exit", "disengage"];

    private static readonly string[] Leaving = ["left", "leaving", "clear", "out of", "outside", "behind"];

    /// <summary>
    /// Whether a model's rewording still says which way the boundary was crossed and, on the way in, how weapons are kept.
    /// </summary>
    public static bool Keeps(string normalisedKey, bool onFoot, string said)
    {
        ArgumentNullException.ThrowIfNull(said);

        if (!Has(said, "fire zone") || Wrong.Any(wrong => Has(said, wrong)))
        {
            return false;
        }

        return normalisedKey == Entered
            ? Has(said, onFoot ? "holster" : "stow") && !Has(said, onFoot ? "stow" : "holster")
            : Leaving.Any(word => Has(said, word)) && !Has(said, "holster") && !Has(said, "stow");
    }

    private static bool Has(string said, string wanted) => said.Contains(wanted, StringComparison.OrdinalIgnoreCase);

    public static IReadOnlyList<string> PoolFor(string normalisedKey) =>
        normalisedKey == Entered ? EnteredLines : ExitedLines;
}
