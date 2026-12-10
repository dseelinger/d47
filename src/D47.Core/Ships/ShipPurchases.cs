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
}

/// <summary>What a ship plan still needs bought, and whether module storage was checked to say so.</summary>
/// <param name="StorageChecked">False until a <c>StoredModules</c> snapshot has been seen.</param>
public sealed record ShipPurchases(IReadOnlyList<ShipPurchase> Items, bool StorageChecked)
{
    /// <summary>The names of planned modules the game no longer has, each once. None is in <see cref="Items"/>.</summary>
    public IReadOnlyList<string> Removed { get; init; } = [];
}
