using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Callouts;

/// <summary>
/// A reminder to visit the material trader, on docking at one where trading a material down returns more
/// units than it takes.
/// </summary>
public sealed class MaterialTraderCallout : ICallout
{
    public const string CalloutId = "material-trader";

    public const string Key = "material-trader.useful";

    /// <summary>The <c>StationServices</c> token of a material trader.</summary>
    public const string Service = "materialtrader";

    public const string Line = "You can trade materials down for more here. Visit the material trader.";

    public string Id => CalloutId;

    /// <summary>The kind of trader at a MarketID, as <see cref="StationQuery.TraderTypes"/> spells it, or null when it is not known.</summary>
    public Func<long, string?> TraderType { get; init; } = _ => null;

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        if (context.State is not { } state || context.IsPriming)
        {
            yield break;
        }

        foreach (var journalEvent in context.Events)
        {
            if (journalEvent.Kind != "Docked" || !HasTrader(journalEvent))
            {
                continue;
            }

            var type = journalEvent.Long("MarketID") is { } marketId ? TraderType(marketId) : null;

            // With the kind unknown, the line is certain only when every kind of trader has a trade to offer.
            var useful = type is not null
                ? CanTradeDown(state.Materials, type)
                : StationQuery.TraderTypes.All(kind => CanTradeDown(state.Materials, kind));

            if (useful)
            {
                yield return new Announcement(Key, Line) { Cooldown = TimeSpan.FromMinutes(20) };
            }
        }
    }

    private static bool HasTrader(JournalEvent journalEvent) =>
        journalEvent.Items("StationServices")
            .Any(service => string.Equals(service.GetString(), Service, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Whether one exchange for a lower grade in this category can be paid for, returns more units than it
    /// takes, and fits under the cap.
    /// </summary>
    private static bool CanTradeDown(MaterialsInventory materials, string category)
    {
        var tradeable = MaterialCatalogue.All
            .Where(entry => entry.IsTradeable
                && string.Equals(entry.Category, category, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return tradeable.Any(paid => tradeable.Any(received => Counts(materials, paid, received)));
    }

    private static bool Counts(MaterialsInventory materials, MaterialEntry paid, MaterialEntry received) =>
        paid.Grade is { } from
        && received.Grade is { } to
        && to < from
        && EngineeringRules.TradeRate(
            from, to, string.Equals(paid.Line, received.Line, StringComparison.OrdinalIgnoreCase)) is { } exchange
        && exchange.Received > exchange.Paid
        && materials.CountOf(paid.Symbol) >= exchange.Paid
        && MaterialGrades.CapacityOf(received.Symbol) is { } capacity
        && materials.CountOf(received.Symbol) + exchange.Received <= capacity;
}
