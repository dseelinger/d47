using System.Globalization;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Checklists;

/// <summary>The journal condition a watched line waits for.</summary>
public enum ChecklistWatchKind
{
    /// <summary><c>Docked</c> at a station, optionally in a named system.</summary>
    Dock,

    /// <summary><c>FSDJump</c> or <c>CarrierJump</c> into a system.</summary>
    Arrive,

    /// <summary><c>MarketBuy</c> of a commodity, optionally at a named station.</summary>
    Buy,

    /// <summary><c>MarketSell</c> of a commodity, optionally at a named station.</summary>
    Sell,

    /// <summary><c>CarrierTradeOrder</c> setting a buy order for a commodity.</summary>
    BuyOrder,

    /// <summary>The Commander holding at least the quantity of a ship material.</summary>
    Have,

    /// <summary>A tech broker row being unlocked.</summary>
    Unlock,

    /// <summary>A system's primary port being finished. Only a colony chain sets it.</summary>
    PrimaryPort,
}

/// <summary>One journal condition on an authored line; the line ticks when it is met.</summary>
/// <param name="Subject">
/// The station, system or commodity. A system is compared with <see cref="ChecklistKeys.SameSystem"/>, the others
/// after <see cref="ChecklistKeys.Compact"/>.
/// </param>
public sealed record ChecklistWatch(ChecklistWatchKind Kind, string Subject)
{
    /// <summary>The system for <see cref="ChecklistWatchKind.Dock"/>, the station for a buy or a sale.</summary>
    public string? Place { get; init; }

    /// <summary>How many for a buy, a sale or a buy order.</summary>
    public int? Quantity { get; init; }

    /// <summary>When the watch was set; an earlier event never counts.</summary>
    public DateTimeOffset Since { get; init; }

    /// <summary>The running count for a buy, a sale or a holding.</summary>
    public int Progress { get; init; }

    /// <summary>The timestamp of the last event counted; only a later one counts.</summary>
    public DateTimeOffset? CountedTo { get; init; }

    /// <summary>The same watch with nothing counted, starting from <paramref name="now"/>.</summary>
    public ChecklistWatch Rearmed(DateTimeOffset now) => this with { Since = now, Progress = 0, CountedTo = null };
}

/// <summary>What one tick's events did to a watch.</summary>
/// <param name="Watch">The watch afterwards.</param>
/// <param name="Done">Whether the condition is now met.</param>
/// <param name="Happened">What the Commander did, as a clause — "you bought 5 Hydrogen Fuel".</param>
public sealed record ChecklistWatchOutcome(ChecklistWatch Watch, bool Done, string? Happened);

/// <summary>Matches journal events against a <see cref="ChecklistWatch"/>.</summary>
public static class ChecklistWatching
{
    /// <summary>
    /// Counts this batch's events against the watch, or returns null when none counted.
    /// </summary>
    /// <param name="here">Where the Commander is after the batch, for a market event no dock in the batch names.</param>
    public static ChecklistWatchOutcome? Count(
        ChecklistWatch watch,
        IEnumerable<JournalEvent> events,
        JournalLocation? here)
    {
        ArgumentNullException.ThrowIfNull(watch);
        ArgumentNullException.ThrowIfNull(events);

        var floor = watch.CountedTo;
        var stations = new Dictionary<long, string>();
        var progress = watch.Progress;
        DateTimeOffset? counted = null;
        string? happened = null;
        var done = false;

        foreach (var journalEvent in events)
        {
            if (journalEvent.Long("MarketID") is { } market
                && journalEvent.Named("StationName") is { Length: > 0 } station
                && (journalEvent.Kind == "Docked" || journalEvent.Bool("Docked")))
            {
                stations[market] = station;
            }

            if (done
                || journalEvent.Timestamp < watch.Since
                || (floor is { } after && journalEvent.Timestamp <= after))
            {
                continue;
            }

            var adds = Adds(watch, journalEvent, StationOf);

            if (adds is not { } amount)
            {
                continue;
            }

            counted = journalEvent.Timestamp;

            switch (watch.Kind)
            {
                case ChecklistWatchKind.Buy or ChecklistWatchKind.Sell:
                    progress += amount;
                    done = progress >= (watch.Quantity ?? 1);
                    happened = Traded(watch, journalEvent, progress);
                    break;

                default:
                    done = true;
                    happened = Met(watch, journalEvent, amount);
                    break;
            }
        }

        return counted is { } latest
            ? new ChecklistWatchOutcome(watch with { Progress = progress, CountedTo = latest }, done, happened)
            : null;

        string? StationOf(JournalEvent marketEvent)
        {
            var id = marketEvent.Long("MarketID");

            if (id is { } known && stations.TryGetValue(known, out var named))
            {
                return named;
            }

            return here is { Docked: true } docked && (id is null || docked.MarketId == id)
                ? docked.StationName
                : null;
        }
    }

    /// <summary>
    /// What the Commander holds against a <see cref="ChecklistWatchKind.Have"/> watch, or null when nothing
    /// changed, the watch is another kind, or no <c>Materials</c> snapshot has arrived.
    /// </summary>
    public static ChecklistWatchOutcome? Holding(ChecklistWatch watch, MaterialsInventory materials)
    {
        ArgumentNullException.ThrowIfNull(watch);
        ArgumentNullException.ThrowIfNull(materials);

        if (watch.Kind != ChecklistWatchKind.Have
            || !materials.SnapshotSeen
            || MaterialCatalogue.Find(watch.Subject) is not { Ledger: MaterialLedger.Material } entry)
        {
            return null;
        }

        var wanted = watch.Quantity ?? 1;
        var held = materials.CountOf(entry.Symbol);
        var done = held >= wanted;
        var progress = Math.Min(held, wanted);

        return done || progress != watch.Progress
            ? new ChecklistWatchOutcome(
                watch with { Progress = progress },
                done,
                done ? $"you held {entry.Name} ×{wanted.ToString(CultureInfo.InvariantCulture)}" : null)
            : null;
    }

    /// <summary>
    /// A tick for an <see cref="ChecklistWatchKind.Unlock"/> watch whose row the Commander is known to have
    /// unlocked, or null when it is another kind or the row is not known to be unlocked.
    /// </summary>
    public static ChecklistWatchOutcome? Unlocked(ChecklistWatch watch, TechBrokerUnlocks unlocks)
    {
        ArgumentNullException.ThrowIfNull(watch);
        ArgumentNullException.ThrowIfNull(unlocks);

        return watch.Kind == ChecklistWatchKind.Unlock
               && TechBrokerCatalogue.ForName(watch.Subject) is { } row
               && unlocks.IsKnownUnlocked(row)
            ? new ChecklistWatchOutcome(watch, true, $"you unlocked {row.Name}")
            : null;
    }

    /// <summary>
    /// A tick for a <see cref="ChecklistWatchKind.PrimaryPort"/> watch whose system has a finished construction
    /// site, or null. Nothing else can be built in a system before its primary port.
    /// </summary>
    public static ChecklistWatchOutcome? PortFinished(ChecklistWatch watch, ColonisationSites sites)
    {
        ArgumentNullException.ThrowIfNull(watch);
        ArgumentNullException.ThrowIfNull(sites);

        return watch.Kind == ChecklistWatchKind.PrimaryPort
               && sites.All.Any(site => site.Complete && ChecklistKeys.SameSystem(site.StarSystem, watch.Subject))
            ? new ChecklistWatchOutcome(watch, true, PortIsFinished(watch))
            : null;
    }

    private static string PortIsFinished(ChecklistWatch watch) => $"the primary port in {watch.Subject} is finished";

    /// <summary>
    /// What one event adds: the count for a buy or a sale, the order size for a buy order, 1 for a dock
    /// or an arrival; null when it does not match.
    /// </summary>
    private static int? Adds(ChecklistWatch watch, JournalEvent journalEvent, Func<JournalEvent, string?> stationOf)
    {
        switch (watch.Kind, journalEvent.Kind)
        {
            case (ChecklistWatchKind.Dock, "Docked"):
                return (Same(journalEvent.String("StationName"), watch.Subject)
                        || Same(journalEvent.Named("StationName"), watch.Subject))
                       && (watch.Place is null || ChecklistKeys.SameSystem(journalEvent.String("StarSystem"), watch.Place))
                    ? 1
                    : null;

            case (ChecklistWatchKind.Arrive, "FSDJump" or "CarrierJump"):
                return ChecklistKeys.SameSystem(journalEvent.String("StarSystem"), watch.Subject) ? 1 : null;

            case (ChecklistWatchKind.Buy, "MarketBuy") or (ChecklistWatchKind.Sell, "MarketSell"):
                return (Same(journalEvent.String("Type"), watch.Subject)
                        || Same(journalEvent.String("Type_Localised"), watch.Subject))
                       && (watch.Place is null || Same(stationOf(journalEvent), watch.Place))
                       && journalEvent.Int("Count") is { } count and > 0
                    ? count
                    : null;

            case (ChecklistWatchKind.Unlock, "TechnologyBroker"):
                return TechBrokerCatalogue.ForName(watch.Subject) is { } row
                       && journalEvent.Items("ItemsUnlocked")
                           .Any(item => TechBrokerCatalogue.ForSymbol(item.String("Name"))?.Name == row.Name)
                    ? 1
                    : null;

            case (ChecklistWatchKind.BuyOrder, "CarrierTradeOrder"):
                return (Same(journalEvent.String("Commodity"), watch.Subject)
                        || Same(journalEvent.String("Commodity_Localised"), watch.Subject))
                       && journalEvent.Int("PurchaseOrder") is { } order
                       && order >= (watch.Quantity ?? 1)
                    ? order
                    : null;

            default:
                return null;
        }
    }

    /// <summary>The condition as a clause — "you buy 5 Hydrogen Fuel at Jameson Memorial".</summary>
    public static string Condition(ChecklistWatch watch)
    {
        ArgumentNullException.ThrowIfNull(watch);

        var what = watch.Quantity is { } quantity
            ? $"{quantity.ToString(CultureInfo.InvariantCulture)} {watch.Subject}"
            : watch.Subject;

        return watch.Kind switch
        {
            ChecklistWatchKind.Dock => $"you dock at {watch.Subject}{In(watch.Place)}",
            ChecklistWatchKind.Arrive => $"you arrive in {watch.Subject}",
            ChecklistWatchKind.Buy => $"you buy {what}{At(watch.Place)}",
            ChecklistWatchKind.Sell => $"you sell {what}{At(watch.Place)}",
            ChecklistWatchKind.Have => $"you hold {watch.Subject}{Times(watch.Quantity)}",
            ChecklistWatchKind.Unlock => $"you unlock {watch.Subject}",
            ChecklistWatchKind.PrimaryPort => PortIsFinished(watch),
            _ => $"your carrier has a buy order for {what}",
        };

        static string Times(int? quantity) => quantity is { } n ? $" ×{n.ToString(CultureInfo.InvariantCulture)}" : string.Empty;

        static string In(string? place) => place is { Length: > 0 } ? $" in {place}" : string.Empty;

        static string At(string? place) => place is { Length: > 0 } ? $" at {place}" : string.Empty;
    }

    /// <summary>The condition as the Commander reads it — "Ticks when you buy 5 Hydrogen Fuel at Jameson Memorial".</summary>
    public static string Describe(ChecklistWatch watch, bool open = true)
    {
        var said = $"Ticks when {Condition(watch)}";

        return open && watch.Progress > 0 && watch.Quantity is { } wanted
               && watch.Kind is ChecklistWatchKind.Buy or ChecklistWatchKind.Sell or ChecklistWatchKind.Have
            ? $"{said} · {watch.Progress.ToString(CultureInfo.InvariantCulture)} of "
              + $"{wanted.ToString(CultureInfo.InvariantCulture)} so far"
            : said;
    }

    private static bool Same(string? journal, string? wanted) =>
        ChecklistKeys.Compact(journal) is { Length: > 0 } compact
        && string.Equals(compact, ChecklistKeys.Compact(wanted), StringComparison.Ordinal);

    private static string Traded(ChecklistWatch watch, JournalEvent journalEvent, int total)
    {
        var verb = watch.Kind == ChecklistWatchKind.Buy ? "bought" : "sold";

        return $"you {verb} {total.ToString(CultureInfo.InvariantCulture)} "
               + $"{journalEvent.String("Type_Localised") ?? watch.Subject}";
    }

    private static string Met(ChecklistWatch watch, JournalEvent journalEvent, int amount) => watch.Kind switch
    {
        ChecklistWatchKind.Dock => $"you docked at {journalEvent.Named("StationName") ?? watch.Subject}",
        ChecklistWatchKind.Arrive => $"you arrived in {journalEvent.String("StarSystem") ?? watch.Subject}",
        ChecklistWatchKind.Unlock => $"you unlocked {TechBrokerCatalogue.ForName(watch.Subject)?.Name ?? watch.Subject}",
        ChecklistWatchKind.PrimaryPort => PortIsFinished(watch),
        _ => $"your carrier has a buy order for {amount.ToString(CultureInfo.InvariantCulture)} "
             + $"{journalEvent.String("Commodity_Localised") ?? watch.Subject}",
    };
}
