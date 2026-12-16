using D47.Core.Conversation;
using D47.Core.Input;
using D47.Core.Journal;

namespace D47.Core.Listening;

/// <summary>
/// Names drawn from the journal to bias transcription with (Phase 6, "Bias transcription with proper
/// nouns from the journal").
/// </summary>
public static class ProperNouns
{
    /// <summary>
    /// How much of the list is kept for names d47 ships rather than names the journal wrote
    /// (remediation.md 10, item 17).
    /// </summary>
    public const int ShippedShare = 20;

    /// <summary>How much of the list is kept for the names of the game actions d47 can take.</summary>
    public const int CommandShare = 180;

    /// <summary>How many names the bookmarks may add, within the journal's part of the list.</summary>
    public const int BookmarkShare = 10;

    /// <summary>A cap on how many names are offered.</summary>
    public const int Limit = 60 + CommandShare;

    /// <summary>The names worth biasing towards, most relevant first.</summary>
    /// <param name="shipAi">The names that address the ship's AI, ahead of every other name.</param>
    /// <param name="speakers">The invented speakers the Commander can answer now, straight after <paramref name="shipAi"/>.</param>
    /// <param name="commands">Whether the names of the game actions are among them.</param>
    /// <param name="home">The Commander's Home system.</param>
    /// <param name="bookmarks">The Commander's bookmarks, newest first.</param>
    public static IReadOnlyList<string> From(
        CommanderGameState? state,
        NavRoute? route = null,
        IReadOnlyList<string>? shipAi = null,
        IReadOnlyList<string>? speakers = null,
        bool commands = true,
        string? home = null,
        IReadOnlyList<Bookmark>? bookmarks = null)
    {
        var addressing = (shipAi ?? [])
            .Concat(speakers ?? [])
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name.Trim());

        if (state is null)
        {
            return [.. addressing.Distinct(StringComparer.OrdinalIgnoreCase)];
        }

        var names = new List<string?>
        {
            // Where they are, first.
            state.Location.StarSystem,
            state.Location.StationName,
            state.Location.Body,

            home,

            // Where they are going.
            state.Location.JumpDestination,

            // What they are flying, by name and by type.
            state.Ship.Name,
            state.Ship.TypeName ?? state.Ship.Type,

            // Their carrier, which they will refer to by name rather than by callsign.
            state.Carrier.Name,
            state.Carrier.CallSign,
            state.Carrier.StarSystem,
            state.Carrier.DestinationSystem,
        };

        // The route ahead: systems they are about to arrive in and may ask about by name.
        if (route is not null)
        {
            names.AddRange(route.Ahead(state.Location.StarSystem).Take(10).Select(hop => hop.StarSystem));
        }

        // Their fleet — ship names they chose themselves, which are exactly the words a general-purpose
        // recogniser has never seen.
        names.AddRange(state.Fleet.Ships.Select(ship => ship.Name));
        names.AddRange(state.Fleet.Systems);

        names.AddRange((bookmarks ?? [])
            .SelectMany(bookmark => new[] { bookmark.Name, bookmark.Place, bookmark.System })
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(BookmarkShare));

        var journal = names
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name!.Trim())

            // A ship type the Commander never renamed appears twice otherwise, and a repeated name in a bias
            // list spends the budget without adding a word.
            .Distinct(StringComparer.OrdinalIgnoreCase)

            // Single common words are already in every recogniser's vocabulary and would displace a name that
            // is not. "Sol" is the notable exception and is short enough to be misheard, so length rather
            // than word count is the filter.
            .Where(name => name.Length >= 3)
            .Take(Limit - ShippedShare - CommandShare)
            .ToList();

        // Then what the Commander tells the ship to do, and the names d47 ships. A provider's own cap trims
        // from the end, so the engineer names are the first to be dropped.
        return
        [
            .. addressing
                .Concat(journal)
                .Concat(commands ? Commands() : [])
                .Concat(Shipped())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(Limit),
        ];
    }

    /// <summary>
    /// The names as the hotword list CrispASR reads. It splits the list at commas, reads <c>word^weight</c> as a
    /// weight and has no escape for either, so both become a space. Empty when there are no names.
    /// </summary>
    public static string Hotwords(IReadOnlyList<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);

        return string.Join(',', names.Select(Hotword).Where(name => name.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase));
    }

    private static string Hotword(string name)
    {
        var plain = string.Concat(name.Select(letter => letter is ',' or '^' || char.IsControl(letter) ? ' ' : letter));

        return string.Join(' ', plain.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>Every name the game actions declare, in catalogue order: "gear", "landing gear".</summary>
    private static IEnumerable<string> Commands() =>
        GameActions.All
            .Where(action => action.Group != GameActions.Weapons)
            .Where(action => !action.Id.StartsWith("ui_", StringComparison.Ordinal))
            .SelectMany(action => action.Names)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(CommandShare);

    /// <summary>
    /// Names that are facts about Elite rather than about this Commander (remediation.md 10, item 17).
    /// </summary>
    private static IEnumerable<string> Shipped() =>
        Knowledge.EngineerDirectory.All
            .Select(engineer => engineer.Name)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Take(ShippedShare);
}
