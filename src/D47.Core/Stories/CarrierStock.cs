using System.Globalization;
using D47.Core.Adventures;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Stories;

/// <summary>A good an engineer's unlock asks for, sold from a carrier parked in that engineer's system.</summary>
/// <param name="Symbol">The commodity as the journal spells it, lower case.</param>
/// <param name="Engineer">The engineer's name as <see cref="EngineerDirectory"/> has it.</param>
public sealed record StockGood(string Symbol, string Engineer)
{
    /// <summary>The one station that sells it, or null for a good that is mined.</summary>
    public RareEntry? Rare => RareCatalogue.Find(Symbol);

    public string Name => Rare?.Name ?? RingMaterials.For(Symbol).FirstOrDefault()?.Name ?? Symbol;

    /// <summary>The engineer's system, where the carrier is parked.</summary>
    public string? System => EngineerDirectory.ByName(Engineer)?.System;

    /// <summary>What a ship needs to get it and load it.</summary>
    public ActivityGate Gates => Rare is null ? ActivityGate.MiningKit | ActivityGate.Cargo : ActivityGate.Cargo;
}

/// <summary>The objective that stocks the Commander's fleet carrier for engineer unlocks: get the goods, load them, park the carrier, open a sell order.</summary>
public static class CarrierStock
{
    /// <summary>The longest one jump of a fleet carrier is, in light years.</summary>
    public const double JumpRange = 500;

    public static IReadOnlyList<StockGood> Goods { get; } =
    [
        new("painite", "Selene Jean"),
        new("kamitracigars", "Hera Tani"),
        new("lavianbrandy", "Didi Vatermann"),
        new("fujintea", "Broo Tarquin"),
        new("xihecompanions", "Zacariah Nemo"),
    ];

    /// <summary>The good with this symbol, or null.</summary>
    public static StockGood? For(string? commodity) =>
        JournalJson.Symbol(commodity) is { } symbol ? Goods.FirstOrDefault(good => good.Symbol == symbol) : null;

    /// <summary>The goods in <paramref name="goods"/> that one entry of <paramref name="held"/>, the gates each ship passes, can get; no mined good when mining is refused.</summary>
    public static IReadOnlyList<StockGood> Drawable(IReadOnlyList<StockGood>? goods, IReadOnlyList<ActivityGate> held, IReadOnlyList<string>? refused) =>
        [.. (goods ?? []).Where(good => held.Any(each => (good.Gates & ~each) == ActivityGate.None) && (good.Rare is not null || !RefusedActivities.Refuses(refused, TriggerKind.Mine, null)))];

    /// <summary>Whether a step is part of a stock objective. Its first step, a dock or mining, is marked by <see cref="AdventureTrigger.Carrier"/>.</summary>
    public static bool IsStep(AdventureTrigger trigger)
    {
        ArgumentNullException.ThrowIfNull(trigger);

        return trigger.Kind is TriggerKind.CarrierLoad or TriggerKind.CarrierPark or TriggerKind.CarrierSell || IsSource(trigger);
    }

    /// <summary>Whether a step is the first of a stock objective, which gets the goods.</summary>
    public static bool IsSource(AdventureTrigger trigger)
    {
        ArgumentNullException.ThrowIfNull(trigger);

        return trigger is { Kind: TriggerKind.Dock or TriggerKind.Mine, Carrier: true };
    }

    /// <summary>The four steps for <paramref name="tons"/> of <paramref name="good"/>, in order; <paramref name="ship"/> is the hull to name when the ship aboard cannot do it.</summary>
    public static IReadOnlyList<AdventureTrigger> Steps(StockGood good, int tons, string? ship)
    {
        ArgumentNullException.ThrowIfNull(good);

        var source = good.Rare is { } rare
            ? new AdventureTrigger { Kind = TriggerKind.Dock, System = rare.System, Station = rare.Station, MarketId = rare.MarketId }
            : new AdventureTrigger { Kind = TriggerKind.Mine };

        return
        [
            source with { Commodity = good.Symbol, Count = tons, Carrier = true, Ship = ship },
            new AdventureTrigger { Kind = TriggerKind.CarrierLoad, Commodity = good.Symbol, Count = tons },
            new AdventureTrigger { Kind = TriggerKind.CarrierPark, System = good.System },
            new AdventureTrigger { Kind = TriggerKind.CarrierSell, Commodity = good.Symbol },
        ];
    }

    /// <summary>The activity a stock objective of a chapter was drawn as, read back from its sell step and the objective's other steps.</summary>
    public static DrawnActivity Slot(DrawableActivity row, AdventureTrigger sell, AdventureBeat beat)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(sell);
        ArgumentNullException.ThrowIfNull(beat);

        var steps = beat.Steps.Select(step => step.Trigger).ToList();

        return new DrawnActivity(row.Kind, null, steps.FirstOrDefault(step => step.Kind == TriggerKind.CarrierLoad)?.Count ?? row.Min)
        {
            Commodity = JournalJson.Symbol(sell.Commodity),
            Ship = steps.FirstOrDefault(IsSource)?.Ship,
        };
    }

    /// <summary>
    /// How to do a step of a stock objective, or null for any other step. The sell step says to open the carrier's docking when
    /// <paramref name="carrier"/> says it is not open to all.
    /// </summary>
    public static string? HowTo(AdventureTrigger trigger, CarrierState? carrier = null)
    {
        ArgumentNullException.ThrowIfNull(trigger);

        if (!IsStep(trigger))
        {
            return null;
        }

        var name = For(trigger.Commodity)?.Name ?? trigger.Commodity;
        var tons = $"{(trigger.Count ?? 0).ToString(CultureInfo.InvariantCulture)} t";

        return trigger.Kind switch
        {
            TriggerKind.Dock => $"{name} is sold only at {trigger.Station} in {trigger.System}. The station may not have {tons} in stock at once, so buying it may take more than one visit.",
            TriggerKind.Mine => RingMaterials.Phrase(RingMaterials.For(trigger.Commodity ?? string.Empty)) is { } rings ? $"{name} is mined with a laser in {rings}." : null,
            TriggerKind.CarrierLoad => $"Dock at your fleet carrier, open Inventory in the right panel, choose Transfer, and move the {name} to the carrier.",
            TriggerKind.CarrierPark => $"In Carrier Management, open Navigation and the galaxy map, and set {trigger.System} as the carrier's destination. If the carrier is there already, there is nothing to do.",
            _ => $"In Carrier Management, open Commodity Trading, then Manage Market, choose {name}, and set it to sell."
                + (carrier?.DockingAccess is { Length: > 0 } access && !string.Equals(access, "all", StringComparison.OrdinalIgnoreCase)
                    ? " Set the carrier's docking access to All, or other Commanders cannot dock to buy it."
                    : string.Empty),
        };
    }
}
