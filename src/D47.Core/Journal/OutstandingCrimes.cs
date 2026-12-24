using D47.Core.Storage;
using Microsoft.Extensions.Logging;

namespace D47.Core.Journal;

/// <summary>What the Commander owes one faction, on one ship or on foot.</summary>
/// <param name="ShipId">The ship the debt is attached to, or null for an on-foot debt.</param>
public sealed record CrimeDebt(string Faction, int? ShipId, long Fines, long Bounties, DateTimeOffset LastCrime)
{
    public long Total => Fines + Bounties;
}

/// <summary>What one jurisdiction entry of a live <c>CommitCrime</c> changed in the session's unconfirmed totals.</summary>
/// <param name="Event">Which event of the tick it came from, so the notices of one event can be said together.</param>
/// <param name="Moment">The event's timestamp.</param>
public sealed record CrimeNotice(int Event, DateTimeOffset Moment, CrimeNoticeKind Kind, string Faction, bool IsFine, long Amount);

/// <summary>What a <see cref="CrimeNotice"/> reports.</summary>
public enum CrimeNoticeKind
{
    /// <summary>The first unconfirmed crime against a faction since the totals were last dropped.</summary>
    Unconfirmed,

    /// <summary>The first hostile entry for a faction since the totals were last dropped.</summary>
    Hostile,

    /// <summary>The game confirmed the crime as a debt.</summary>
    Confirmed,
}

/// <summary>What the session owes a faction in crimes the game has not confirmed.</summary>
public sealed record UnconfirmedCrime(string Faction, long Fines, long Bounties);

/// <summary>
/// Unpaid fines and bounties per Commander, across sessions (#639): a ledger per ship, keyed by <c>ShipID</c>
/// and faction, and an on-foot ledger keyed by faction. A payment clears the entry it names; it never
/// subtracts its <c>Amount</c>, which includes the broker's percentage.
/// </summary>
public sealed class OutstandingCrimes(IFileSystem fileSystem, ILogger logger)
{
    /// <summary><c>PayFines</c> and <c>PayBounties</c> name a suit loadout with a <c>ShipID</c> at or above this.</summary>
    public const long SuitLoadoutIds = 4_293_000_000;

    private enum Kind
    {
        Crime,
        Fines,
        Bounties,
        Payoff,
        Death,
        Sold,
    }

    /// <summary>A crime or a clearing, in journal order. A null <see cref="ShipId"/> on a crime is on foot.</summary>
    private sealed record Entry(DateTimeOffset At, int Order, Kind Kind, string? Faction, long? ShipId, long Fine, long Bounty, bool All);

    private sealed class Book
    {
        public Dictionary<string, Entry> Entries { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>What the walk tracks as it reads: whose journal, the ship flown, and how often each key has been met.</summary>
    private sealed class Reading
    {
        public string? Commander { get; set; }

        public int? Ship { get; set; }

        public Dictionary<string, int> Seen { get; } = new(StringComparer.Ordinal);
    }

    private readonly Lock _gate = new();

    private readonly Dictionary<string, Book> _books = new(StringComparer.Ordinal);

    private readonly Reading _live = new();

    private bool _historyFolded;

    private int _order;

    private readonly Dictionary<string, (long Fines, long Bounties)> _unconfirmed = new(StringComparer.OrdinalIgnoreCase);

    private readonly HashSet<string> _hostile = new(StringComparer.OrdinalIgnoreCase);

    private List<CrimeNotice> _notices = [];

    /// <summary>Whether the journals older than this session have been folded in.</summary>
    public bool HistoryFolded
    {
        get
        {
            lock (_gate)
            {
                return _historyFolded;
            }
        }
    }

    /// <summary>The ship the live journal last put the Commander in, or null before one is seen.</summary>
    public int? FlownShip
    {
        get
        {
            lock (_gate)
            {
                return _live.Ship;
            }
        }
    }

    /// <summary>What the last <see cref="Apply"/> changed in the unconfirmed totals, in event order.</summary>
    public IReadOnlyList<CrimeNotice> Notices
    {
        get
        {
            lock (_gate)
            {
                return _notices;
            }
        }
    }

    /// <summary>The crimes this session has committed that the game has not confirmed, largest first.</summary>
    public IReadOnlyList<UnconfirmedCrime> Unconfirmed()
    {
        lock (_gate)
        {
            return [.. _unconfirmed
                .Select(pair => new UnconfirmedCrime(pair.Key, pair.Value.Fines, pair.Value.Bounties))
                .OrderByDescending(crime => crime.Fines + crime.Bounties)];
        }
    }

    /// <summary>Folds a tick's events, in order, attributing them to <paramref name="commander"/> until one names another.</summary>
    public void Apply(IReadOnlyList<JournalEvent> events, string? commander = null)
    {
        lock (_gate)
        {
            _live.Commander ??= commander;
            _notices = [];

            for (var index = 0; index < events.Count; index++)
            {
                TrackUnconfirmed(events[index], index);
                Fold(events[index], _live);
            }
        }
    }

    private void TrackUnconfirmed(JournalEvent journalEvent, int index)
    {
        switch (journalEvent.Kind)
        {
            case "SupercruiseEntry" or "FSDJump" or "CarrierJump" or "Died" or "LoadGame":
                _unconfirmed.Clear();
                _hostile.Clear();
                return;

            case "CommitCrime":
                break;

            default:
                return;
        }

        foreach (var jurisdiction in journalEvent.Items("Jurisdictions"))
        {
            if (jurisdiction.String("Type") != "Faction" || jurisdiction.String("Name") is not { Length: > 0 } faction)
            {
                continue;
            }

            var fine = jurisdiction.Long("Fine") ?? 0;
            var bounty = jurisdiction.Long("Bounty") ?? 0;
            var isFine = bounty <= 0;
            var amount = isFine ? fine : bounty;

            if (jurisdiction.Bool("Confirmed"))
            {
                _ = _unconfirmed.Remove(faction);
                _notices.Add(new CrimeNotice(index, journalEvent.Timestamp, CrimeNoticeKind.Confirmed, faction, isFine, amount));
                continue;
            }

            var before = _unconfirmed.GetValueOrDefault(faction);

            if (!_unconfirmed.ContainsKey(faction))
            {
                _notices.Add(new CrimeNotice(index, journalEvent.Timestamp, CrimeNoticeKind.Unconfirmed, faction, isFine, amount));
            }

            _unconfirmed[faction] = (before.Fines + fine, before.Bounties + bounty);

            if (jurisdiction.Bool("Hostile") && _hostile.Add(faction))
            {
                _notices.Add(new CrimeNotice(index, journalEvent.Timestamp, CrimeNoticeKind.Hostile, faction, isFine, amount));
            }
        }
    }

    /// <summary>Folds journal files oldest first, on the calling thread; events already folded fold to no change.</summary>
    public void FoldHistory(IReadOnlyList<string> files, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(files);

        var reading = new Reading();

        foreach (var file in files)
        {
            cancellation.ThrowIfCancellationRequested();

            var events = JournalHistory.Parse(fileSystem, file, logger, "fines and bounties", warnIfMissing: true, Reads.Matches);

            // Each file starts the occurrence count again, as the live reading does for the file it follows.
            reading.Seen.Clear();

            lock (_gate)
            {
                foreach (var journalEvent in events)
                {
                    Fold(journalEvent, reading);
                }
            }
        }

        lock (_gate)
        {
            _historyFolded = true;
        }
    }

    /// <summary>
    /// Every unpaid debt <paramref name="commander"/> holds on <paramref name="shipId"/> and on foot, or the
    /// Commander last seen where null.
    /// </summary>
    public IReadOnlyList<CrimeDebt> Owed(string? commander, int? shipId) =>
        [.. Unpaid(commander).Where(debt => debt.ShipId is null || debt.ShipId == shipId).OrderByDescending(debt => debt.Total)];

    /// <summary>How many ships other than <paramref name="shipId"/> carry an unpaid debt.</summary>
    public int OtherShipsOwing(string? commander, int? shipId) =>
        Unpaid(commander).Where(debt => debt.ShipId is not null && debt.ShipId != shipId).Select(debt => debt.ShipId).Distinct().Count();

    private List<CrimeDebt> Unpaid(string? commander)
    {
        lock (_gate)
        {
            if ((string.IsNullOrEmpty(commander) ? _live.Commander : commander) is not { } fid
                || !_books.TryGetValue(fid, out var book))
            {
                return [];
            }

            var debts = new Dictionary<(long? Ship, string Faction), CrimeDebt>();

            foreach (var entry in book.Entries.Values.OrderBy(entry => entry.At).ThenBy(entry => entry.Order))
            {
                switch (entry.Kind)
                {
                    case Kind.Crime:
                        var key = (entry.ShipId, entry.Faction!);
                        var debt = debts.GetValueOrDefault(key)
                                   ?? new CrimeDebt(entry.Faction!, (int?)entry.ShipId, 0, 0, entry.At);

                        debts[key] = debt with
                        {
                            Fines = debt.Fines + entry.Fine,
                            Bounties = debt.Bounties + entry.Bounty,
                            LastCrime = entry.At,
                        };

                        break;

                    case Kind.Fines:
                        Clear(debts, entry, fines: true, bounties: false);
                        break;

                    case Kind.Bounties:
                        Clear(debts, entry, fines: false, bounties: true);
                        break;

                    case Kind.Payoff:
                        // CrimeBountyPayoff names no ship, so it clears the faction on every ship and on foot.
                        foreach (var owed in debts.Keys
                                     .Where(owed => string.Equals(owed.Faction, entry.Faction, StringComparison.OrdinalIgnoreCase))
                                     .ToList())
                        {
                            debts.Remove(owed);
                        }

                        break;

                    case Kind.Death or Kind.Sold:
                        foreach (var owed in debts.Keys.Where(owed => owed.Ship == entry.ShipId).ToList())
                        {
                            debts.Remove(owed);
                        }

                        break;
                }
            }

            return [.. debts.Values.Where(debt => debt.Total > 0)];
        }
    }

    private static void Clear(Dictionary<(long? Ship, string Faction), CrimeDebt> debts, Entry payment, bool fines, bool bounties)
    {
        var suit = payment.ShipId >= SuitLoadoutIds;

        foreach (var (key, debt) in debts.ToList())
        {
            var onFoot = key.Ship is null;
            var named = payment.Faction is not null && string.Equals(key.Faction, payment.Faction, StringComparison.OrdinalIgnoreCase);

            if (payment.All)
            {
                // AllFines from a suit loadout clears every on-foot fine; from a ship, every fine on that ship.
                if (suit ? onFoot : key.Ship == payment.ShipId)
                {
                    debts[key] = debt with { Fines = 0 };
                }

                continue;
            }

            if (!named)
            {
                continue;
            }

            if (onFoot)
            {
                // An on-foot debt follows the Commander, so a payment from any ship clears it. Paying a
                // faction's bounties also clears its on-foot fines.
                debts[key] = debt with
                {
                    Fines = fines || bounties ? 0 : debt.Fines,
                    Bounties = bounties ? 0 : debt.Bounties,
                };
            }
            else if (key.Ship == payment.ShipId)
            {
                debts[key] = debt with
                {
                    Fines = fines ? 0 : debt.Fines,
                    Bounties = bounties ? 0 : debt.Bounties,
                };
            }
        }
    }

    private static readonly JournalLineFilter Reads = JournalLineFilter.Events(
        "Commander", "NewCommander", "LoadGame", "Loadout", "ShipyardSwap", "ShipyardNew", "ShipyardSell",
        "CommitCrime", "PayFines", "PayBounties", "CrimeBountyPayoff", "Died");

    private void Fold(JournalEvent journalEvent, Reading reading)
    {
        switch (journalEvent.Kind)
        {
            case "Commander" or "LoadGame":
                if (journalEvent.String("FID") is { Length: > 0 } fid)
                {
                    reading.Commander = fid;
                }

                if (journalEvent.Kind == "LoadGame" && journalEvent.Int("ShipID") is { } loaded)
                {
                    reading.Ship = loaded;
                }

                return;

            case "NewCommander":
                if (journalEvent.String("FID") is { Length: > 0 } erased)
                {
                    _ = _books.Remove(erased);
                }

                return;

            case "Loadout" or "ShipyardSwap":
                reading.Ship = journalEvent.Int("ShipID") ?? reading.Ship;
                return;

            case "ShipyardNew":
                reading.Ship = journalEvent.Int("NewShipID") ?? reading.Ship;
                return;
        }

        if (reading.Commander is not { } commander)
        {
            return;
        }

        // The same event folded by the history walk and by the live tick has the same key, and is kept once.
        // Identical events in one second are told apart by how many came before them in the file.
        // An event with several jurisdictions adds the entry's index to the key.
        var key = journalEvent.Timestamp.UtcTicks + "|" + journalEvent.Raw.GetRawText();
        var seen = reading.Seen.GetValueOrDefault(key);
        reading.Seen[key] = seen + 1;

        var index = 0;

        foreach (var entry in EntriesOf(journalEvent, reading.Ship))
        {
            LedgerBooks.Open(_books, commander).Entries.TryAdd(key + "|" + seen + "|" + index++, entry);
        }
    }

    private IEnumerable<Entry> EntriesOf(JournalEvent journalEvent, int? ship)
    {
        if (journalEvent.Kind == "CommitCrime" && journalEvent.String("Faction") is not { Length: > 0 })
        {
            var onFoot = journalEvent.String("CrimeType")?.StartsWith("onFoot_", StringComparison.Ordinal) == true;

            if (!onFoot && ship is null)
            {
                yield break;
            }

            foreach (var jurisdiction in journalEvent.Items("Jurisdictions"))
            {
                if (jurisdiction.String("Type") != "Faction"
                    || !jurisdiction.Bool("Confirmed")
                    || jurisdiction.String("Name") is not { Length: > 0 } name)
                {
                    continue;
                }

                yield return new Entry(
                    journalEvent.Timestamp,
                    ++_order,
                    Kind.Crime,
                    name,
                    onFoot ? null : ship,
                    jurisdiction.Long("Fine") ?? 0,
                    jurisdiction.Long("Bounty") ?? 0,
                    All: false);
            }

            yield break;
        }

        if (journalEvent.Kind == "CrimeBountyPayoff")
        {
            foreach (var jurisdiction in journalEvent.Items("Jurisdictions"))
            {
                if (jurisdiction.String("Type") == "Faction" && jurisdiction.String("Name") is { Length: > 0 } paidTo)
                {
                    yield return new Entry(journalEvent.Timestamp, ++_order, Kind.Payoff, paidTo, null, 0, 0, All: false);
                }
            }

            yield break;
        }

        if (EntryOf(journalEvent, ship) is { } entry)
        {
            yield return entry;
        }
    }

    private Entry? EntryOf(JournalEvent journalEvent, int? ship)
    {
        var at = journalEvent.Timestamp;

        switch (journalEvent.Kind)
        {
            case "CommitCrime" when journalEvent.String("Faction") is { Length: > 0 } faction:
                var onFoot = journalEvent.String("CrimeType")?.StartsWith("onFoot_", StringComparison.Ordinal) == true;

                if (!onFoot && ship is null)
                {
                    return null;
                }

                return new Entry(
                    at,
                    ++_order,
                    Kind.Crime,
                    faction,
                    onFoot ? null : ship,
                    journalEvent.Long("Fine") ?? 0,
                    journalEvent.Long("Bounty") ?? 0,
                    All: false);

            case "PayFines" or "PayBounties" when journalEvent.Long("ShipID") is { } paidFrom:
                var all = journalEvent.Bool("AllFines") && journalEvent.Kind == "PayFines";
                var named = journalEvent.String("Faction") is { Length: > 0 } paid ? paid : null;

                if (!all && named is null)
                {
                    return null;
                }

                return new Entry(
                    at,
                    ++_order,
                    journalEvent.Kind == "PayFines" ? Kind.Fines : Kind.Bounties,
                    all ? null : named,
                    paidFrom,
                    0,
                    0,
                    all);

            case "Died" when ship is not null:
                return new Entry(at, ++_order, Kind.Death, null, ship, 0, 0, All: false);

            case "ShipyardSell" when journalEvent.Long("SellShipID") is { } sold:
                return new Entry(at, ++_order, Kind.Sold, null, sold, 0, 0, All: false);

            default:
                return null;
        }
    }
}
