using D47.Core.Knowledge;

namespace D47.Core.Ships;

/// <summary>One thing a ship plan still needs bought.</summary>
/// <param name="Item">The form <c>search_outfitting</c> parses.</param>
/// <param name="Symbol">The journal symbol where the plan has one: the exact module, or the hull.</param>
/// <param name="Slot">The slot that plans it; null for the hull.</param>
public sealed record ShipPurchase(OutfittingItem Item, string? Symbol, string? Slot)
{
    /// <summary>An ARX early-access hull the Commander does not own, so it has no credit price to total.</summary>
    public bool ArxOnly { get; init; }

    /// <summary>The plan is for the "(free)" variant; <see cref="Item"/> is the standard module, which is what is searched for.</summary>
    public bool Free { get; init; }

    /// <summary>What the plan asks for, by name: "5D Mk II Vessel Hangar (free)".</summary>
    public string Name => Free ? $"{Item.Display} {FreeSuffix}" : Item.Display;

    /// <summary>What the specification table ends a free variant's name with.</summary>
    internal const string FreeSuffix = "(free)";
}

/// <summary>A planned module the outfitting search has no name for.</summary>
/// <param name="Name">The size and rating where it has them, and the specification's name.</param>
/// <param name="Symbol">The journal symbol where the plan has one.</param>
/// <param name="Slot">The slot that plans it.</param>
public sealed record UnsearchablePurchase(string Name, string? Symbol, string Slot);

/// <summary>What a ship plan still needs bought, and whether module storage was checked to say so.</summary>
/// <param name="StorageChecked">False until a <c>StoredModules</c> snapshot has been seen.</param>
public sealed record ShipPurchases(IReadOnlyList<ShipPurchase> Items, bool StorageChecked)
{
    /// <summary>The names of planned modules the game no longer has, each once. None is in <see cref="Items"/>.</summary>
    public IReadOnlyList<string> Removed { get; init; } = [];

    /// <summary>What is still to buy and cannot be searched for. None is in <see cref="Items"/>.</summary>
    public IReadOnlyList<UnsearchablePurchase> Unsearchable { get; init; } = [];

    /// <summary>The names in <see cref="Unsearchable"/>, each once.</summary>
    public IReadOnlyList<string> CannotSearchFor =>
        [.. Unsearchable.Select(module => module.Name).Distinct(StringComparer.Ordinal)];

    /// <summary>The name of everything still to buy, searchable first, with a repeat for each slot.</summary>
    public IReadOnlyList<string> Names =>
        [.. Items.Select(purchase => purchase.Name), .. Unsearchable.Select(module => module.Name)];
}
