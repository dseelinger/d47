namespace D47.Core.Knowledge;

/// <summary>A station's last shipyard report: when it was made, when this copy of the list was produced, and the hulls in stock.</summary>
public sealed record ShipyardStock(DateTimeOffset ReportedAt, DateTimeOffset ListedAt, IReadOnlyList<string> Ships);

/// <summary>A second reading of a station's shipyard, checked against the station search's.</summary>
public interface IShipyardStock
{
    /// <summary>The station's last shipyard report, or null where it cannot be read.</summary>
    Task<ShipyardStock?> ReadAsync(long marketId, string systemName, CancellationToken cancellationToken);
}

/// <summary>Whether a hull the station search lists at a station is out of stock there.</summary>
public static class HullStock
{
    /// <summary>
    /// True only when <paramref name="stock"/> is at least as new as the search's shipyard report, its list was
    /// produced no earlier than that report, and it does not name the hull.
    /// </summary>
    public static bool OutOfStock(StationSummary station, string hull, ShipyardStock? stock) =>
        stock is not null
        && stock.ReportedAt >= (station.ShipyardLastSeen ?? DateTimeOffset.MinValue)
        && stock.ListedAt >= stock.ReportedAt
        && !OutfittingCatalogue.ShipNames(hull).Any(name => stock.Ships.Contains(name, StringComparer.OrdinalIgnoreCase));
}
