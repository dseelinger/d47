using System.Globalization;
using D47.Core.Audio;
using D47.Core.Journal;

namespace D47.Core.Callouts;

/// <summary>The Commander's fleet carrier, answering for itself (Phase 11, "Carrier Captain").</summary>
public sealed class CarrierCallout : ICallout
{
    public string Id => "carrier";

    /// <summary>
    /// Docked at the Commander's own carrier — the ship down and made fast, which is what the
    /// <c>Docked</c> event actually is (#220).
    /// </summary>
    public const string SecuredKey = "carrier.secured";

    public const string HomeKey = "carrier.home";

    public const string DepartureKey = "carrier.departure";

    public const string JumpKey = "carrier.jump";

    /// <summary>The Commander's own carrier has reached the system it was booked to.</summary>
    public const string ArrivalKey = "carrier.arrival";

    private static readonly TimeSpan ArrivalWindow = TimeSpan.FromMinutes(10);

    private string? _bookedSystem;

    private DateTimeOffset? _bookedDeparture;

    /// <summary>
    /// How long a <c>CarrierLocation</c> at the destination waits for the <c>CarrierJump</c> Elite writes about
    /// a minute later when the Commander is aboard.
    /// </summary>
    private static readonly TimeSpan JumpEndWait = TimeSpan.FromSeconds(75);

    /// <summary>The arrival waiting for its <c>CarrierJump</c>, its journal timestamp, whose carrier it is, and when to say it without one.</summary>
    private (string System, DateTimeOffset At, string FrontierId, DateTimeOffset Due)? _waiting;

    /// <summary>
    /// The Commander has dropped out of supercruise at their own carrier, and the tower tells the
    /// captain before the captain says anything to anyone (asked for 2026-08-21).
    /// </summary>
    public const string InboundKey = "carrier.inbound";

    public const string WelcomeKey = "carrier.welcome";

    /// <summary>
    /// The Commander's own name for the captain, read fresh at every line so a rename applies to the
    /// next one (#305).
    /// </summary>
    public Func<string?> CaptainName { get; set; } = () => null;

    /// <summary>And for the tower, separately.</summary>
    public Func<string?> TowerName { get; set; } = () => null;

    private string? _lastDockedAt;

    /// <summary>Which line of each key's pool is due next, so a replayed journal says the same lines.</summary>
    private readonly Dictionary<string, int> _nextLine = new();

    /// <summary>
    /// The next line of <paramref name="pool"/> for <paramref name="key"/>, cycling in order from a start
    /// set by <paramref name="at"/>, the timestamp of the journal event that first uses the key. Two
    /// consecutive fires never repeat, and a replay of the same journal always picks the same line.
    /// </summary>
    private string Pick(string key, string[] pool, DateTimeOffset at)
    {
        var index = _nextLine.TryGetValue(key, out var next) ? next : Start(key, at, pool.Length);
        _nextLine[key] = (index + 1) % pool.Length;
        return pool[index];
    }

    /// <summary>
    /// Where a key's pool starts: FNV-1a over the key and the second, the same in every process. The key
    /// is hashed too, so two keys fired by one event do not start as a fixed pair.
    /// </summary>
    private static int Start(string key, DateTimeOffset at, int count)
    {
        var hash = 2166136261u;

        foreach (var character in string.Create(CultureInfo.InvariantCulture, $"{key} {at.ToUnixTimeSeconds()}"))
        {
            hash = unchecked((hash ^ character) * 16777619u);
        }

        // The lowest bit of the hash is only the parity of the text, so the upper half is used.
        return (int)((hash >> 16) % (uint)count);
    }

    /// <summary>Tower: the ship set down and made fast. Names the carrier and the owner.</summary>
    private static readonly string[] SecuredLines =
    [
        "Ship secured aboard {0}, {1}.",
        "{0} log shows you docked and secured, {1}.",
        "Secured and clamped down, {1}. Welcome to {0}.",
        "You're secured on the deck, {1}. {0} confirms it.",
        "Deck crew confirms the ship secured aboard {0}, {1}.",
        "That's you secured, {1}. {0}'s deck log shows it.",
    ];

    /// <summary>Captain: the docked welcome. Addresses the owner only.</summary>
    private static readonly string[] HomeLines =
    [
        "Welcome home, {0}. I'll meet you in the hangar.",
        "Good to have you back, {0}. I'll be waiting in the hangar.",
        "Welcome aboard, {0}. Meet you down in the hangar.",
        "Glad you're back, {0}. I'll see you in the hangar.",
        "Home again, {0}. I'll meet you at the hangar.",
        "Welcome back, {0}. Down to the hangar — I'll be there.",
    ];

    /// <summary>Tower: the ship clear of the deck. Names the carrier and the owner.</summary>
    private static readonly string[] DepartureLines =
    [
        "{0} clear. Safe flying, {1}.",
        "You're clear of {0}, {1}. Fly safe.",
        "Clear of the deck, {1}. {0} wishes you safe flying.",
        "{0} confirms you clear, {1}. Safe flying out there.",
        "You're away clean, {1}. Safe flying from {0}.",
        "Clear of {0}'s deck, {1}. Fly safe.",
    ];

    /// <summary>
    /// Tower, addressed to the captain: the Commander dropping in from supercruise. {0} is the
    /// captain's name, with its own leading space, or empty for the bare rank.
    /// </summary>
    private static readonly string[] InboundLines =
    [
        "Captain{0}, our Commander is inbound. Just thought you'd like to know.",
        "Captain{0}, the Commander is inbound now.",
        "Captain{0}, heads up — the Commander is inbound.",
        "Captain{0}, inbound traffic: it's the Commander.",
        "Captain{0}, the Commander's dropping in, inbound.",
        "Captain{0}, inbound at range. It's the Commander.",
    ];

    /// <summary>
    /// Captain, answering the tower: the Commander welcomed home. {0} names the owner, {1} the tower —
    /// "Tower Control" where the Commander has given it no name.
    /// </summary>
    private static readonly string[] WelcomeLines =
    [
        "Priority routing, {1}. Welcome home, {0}.",
        "Copy that, {1}. Good to have you back, {0}.",
        "Acknowledged, {1}. Meet you on the deck, {0}.",
        "Understood, {1}. Coming down to greet you, {0}.",
        "Copy, {1}. On my way down to meet you, {0}.",
        "Received, {1}. Glad you're back, {0}.",
    ];

    /// <summary>Captain: a jump plotted. Names the destination and the owner.</summary>
    private static readonly string[] JumpLines =
    [
        "Jump plotted for {0}, {1}. We will be under way on your order.",
        "Course laid in for {0}, {1}. Ready when you give the word.",
        "Plotted and ready for {0}, {1}. Say the word and we go.",
        "{0} is plotted, {1}. Standing by for your order.",
        "Jump set for {0}, {1}. We'll move on your order.",
        "Ready to jump for {0}, {1}. Awaiting your word.",
    ];

    /// <summary>Captain: the carrier has arrived. Names the system and the owner.</summary>
    private static readonly string[] ArrivalLines =
    [
        "We've arrived at {0}, {1}.",
        "Jump complete. We're in {0}, {1}.",
        "{0} reached, {1}. The carrier is on station.",
        "We're in {0} now, {1}.",
        "Arrival confirmed at {0}, {1}.",
        "The carrier has arrived in {0}, {1}.",
    ];

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        if (context.State is not { Carrier.Owned: true } state)
        {
            _waiting = null;
            yield break;
        }

        foreach (var journalEvent in context.Events)
        {
            switch (journalEvent.Kind)
            {
                // Docking at the Commander's own carrier, rather than at any station.
                case "Docked" when IsOwnCarrier(journalEvent.String("StationName"), state.Carrier):
                    _lastDockedAt = journalEvent.String("StationName");

                    if (!context.IsPriming)
                    {
                        yield return Tower(
                            SecuredKey,
                            string.Format(Pick(SecuredKey, SecuredLines, journalEvent.Timestamp), Called(state.Carrier), Owner(state)));

                        yield return Captain(
                            HomeKey,
                            string.Format(Pick(HomeKey, HomeLines, journalEvent.Timestamp), Owner(state)));
                    }

                    break;

                case "Undocked" when IsOwnCarrier(journalEvent.String("StationName") ?? _lastDockedAt, state.Carrier):
                    _lastDockedAt = null;

                    if (!context.IsPriming)
                    {
                        yield return Tower(
                            DepartureKey,
                            string.Format(Pick(DepartureKey, DepartureLines, journalEvent.Timestamp), Called(state.Carrier), Owner(state)));
                    }

                    break;

                // Dropping out of supercruise at the Commander's own carrier. **`SupercruiseDestinationDrop`
                // is the event and `SupercruiseExit` is not.** Measured over the 920-journal corpus: not one
                // of 1,889 station-type SupercruiseExit events names a carrier, because the body a drop is
                // recorded against is whatever the carrier is orbiting.
                case "SupercruiseDestinationDrop" when !context.IsPriming
                                                       && IsOwnCarrier(
                                                           Target(journalEvent.String("Type"), state.Carrier),
                                                           state.Carrier):
                    yield return Tower(
                        InboundKey,
                        string.Format(Pick(InboundKey, InboundLines, journalEvent.Timestamp), CaptainSuffix()));

                    yield return Captain(
                        WelcomeKey,
                        string.Format(Pick(WelcomeKey, WelcomeLines, journalEvent.Timestamp), Owner(state), TowerAddress()));

                    break;

                // The captain's business rather than the tower's: this is about the carrier itself moving,
                // not about the Commander arriving.
                case "CarrierJumpRequest":
                    _waiting = null;

                    if (journalEvent.String("SystemName") is { Length: > 0 } destination)
                    {
                        _bookedSystem = destination;
                        _bookedDeparture = DepartureOf(journalEvent);

                        if (!context.IsPriming)
                        {
                            yield return Captain(
                                JumpKey,
                                string.Format(Pick(JumpKey, JumpLines, journalEvent.Timestamp), destination, Owner(state)));
                        }
                    }

                    break;

                case "CarrierJumpCancelled":
                    _bookedSystem = null;
                    _bookedDeparture = null;
                    break;

                case "CarrierJump" or "CarrierLocation" when IsOwnCarrierEvent(journalEvent, state.Carrier):
                    var arrivedAt = journalEvent.String("StarSystem");
                    var jumped = journalEvent.Kind == "CarrierJump";

                    if (!jumped
                        && (_bookedSystem is null
                            || !string.Equals(arrivedAt, _bookedSystem, StringComparison.OrdinalIgnoreCase)))
                    {
                        break;
                    }

                    var onTime = _bookedDeparture is not { } departure
                                 || journalEvent.Timestamp - departure <= ArrivalWindow;

                    _bookedSystem = null;
                    _bookedDeparture = null;

                    _waiting = null;

                    if (!context.IsPriming && onTime && arrivedAt is { Length: > 0 })
                    {
                        if (jumped)
                        {
                            yield return Arrived(arrivedAt, journalEvent.Timestamp, state);
                        }
                        else
                        {
                            _waiting = (arrivedAt, journalEvent.Timestamp, state.Identity.FrontierId, context.Now + JumpEndWait);
                        }
                    }

                    break;
            }
        }

        if (_waiting is { } waiting && context.Now >= waiting.Due)
        {
            _waiting = null;

            if (!context.IsPriming && waiting.FrontierId == state.Identity.FrontierId)
            {
                yield return Arrived(waiting.System, waiting.At, state);
            }
        }
    }

    private Announcement Arrived(string system, DateTimeOffset at, CommanderGameState state) =>
        Captain(ArrivalKey, string.Format(Pick(ArrivalKey, ArrivalLines, at), system, Owner(state)));

    /// <summary>
    /// The callsign out of a supercruise target, which Elite writes as the carrier's name and its
    /// callsign together — <c>"Arx Dei B0X-79X"</c>.
    /// </summary>
    private static string? Target(string? said, CarrierState carrier)
    {
        if (said is not { Length: > 0 } || carrier.CallSign is not { Length: > 0 })
        {
            return null;
        }

        var at = said.LastIndexOf(' ');

        return at < 0 ? said : said[(at + 1)..];
    }

    private static DateTimeOffset? DepartureOf(JournalEvent journalEvent) =>
        DateTimeOffset.TryParse(
            journalEvent.String("DepartureTime"),
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal,
            out var parsed)
            ? parsed
            : null;

    /// <summary>A fleet carrier event naming this carrier's id, or naming none.</summary>
    private static bool IsOwnCarrierEvent(JournalEvent journalEvent, CarrierState carrier)
    {
        if (string.Equals(journalEvent.String("CarrierType"), "SquadronCarrier", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var id = journalEvent.Long("CarrierID") ?? journalEvent.Long("MarketID");

        return id is null || id == carrier.CarrierId;
    }

    private static bool IsOwnCarrier(string? stationName, CarrierState carrier) =>
        stationName is { Length: > 0 }
        && carrier.CallSign is { Length: > 0 } callsign
        && string.Equals(stationName, callsign, StringComparison.OrdinalIgnoreCase);

    /// <summary>How the carrier's crew address the person who owns it.</summary>
    private static string Owner(CommanderGameState state) =>
        CommanderAddress.Said(state.Identity.Name);

    /// <summary>What to call it out loud: the name the Commander gave it, falling back to the callsign.</summary>
    private static string Called(CarrierState carrier) =>
        carrier.Name is { Length: > 0 } name ? name : carrier.CallSign ?? "Carrier";

    /// <summary>" {name}" where the Commander has named the captain, or nothing for the bare rank.</summary>
    private string CaptainSuffix() => CaptainName() is { Length: > 0 } name ? $" {name}" : string.Empty;

    /// <summary>The Commander's name for the tower, or "Tower Control" where they have not given it one.</summary>
    private string TowerAddress() => TowerName() is { Length: > 0 } name ? name : "Tower Control";

    private static Announcement Tower(string key, string text) => new(key, text)
    {
        Voice = VoiceRole.TowerControl,
        Cooldown = TimeSpan.FromSeconds(30),
    };

    private static Announcement Captain(string key, string text) => new(key, text)
    {
        Voice = VoiceRole.CarrierCaptain,
        Cooldown = TimeSpan.FromSeconds(30),
    };
}
