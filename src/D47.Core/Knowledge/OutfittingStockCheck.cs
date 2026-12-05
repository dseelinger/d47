namespace D47.Core.Knowledge;

/// <summary>An outfitting route and the hull stops left out of it for being out of stock.</summary>
public sealed record CheckedOutfittingRoute(OutfittingRoute Route, IReadOnlyList<string> LeftOut);

/// <summary>Plans an outfitting route, then re-plans without the hulls a station's newer shipyard report no longer lists.</summary>
public static class OutfittingStockCheck
{
    /// <summary>The most stations read for one plan.</summary>
    public const int MostChecked = 5;

    /// <summary>The most times the plan is made again.</summary>
    public const int MostRounds = 3;

    public static readonly TimeSpan DefaultBudget = TimeSpan.FromSeconds(4);

    public static async Task<CheckedOutfittingRoute> PlanAsync(
        IReadOnlyList<OutfittingItem> items,
        IReadOnlyList<OutfitterStation> stations,
        string? reference,
        IShipyardStock? stock,
        CancellationToken cancellationToken,
        TimeSpan? budget = null)
    {
        var route = OutfittingRoutePlanner.Plan(items, stations, reference);
        var leftOut = new List<string>();

        if (stock is null || !items.Any(item => item.IsShip))
        {
            return new CheckedOutfittingRoute(route, leftOut);
        }

        using var window = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        window.CancelAfter(budget ?? DefaultBudget);

        var read = new Dictionary<long, ShipyardStock?>();
        var remaining = stations;

        for (var round = 0; round < MostRounds; round++)
        {
            var asked = route.Stops
                .Select(stop => Find(remaining, stop))
                .OfType<OutfitterStation>()
                .Where(station => station.Station.MarketId is { } market
                                  && !read.ContainsKey(market)
                                  && station.Sells.Any(item => item.IsShip))
                .Take(MostChecked - read.Count)
                .ToList();

            if (asked.Count == 0)
            {
                break;
            }

            var results = await ReadAsync(stock, asked, window.Token, cancellationToken).ConfigureAwait(false);

            for (var i = 0; i < asked.Count; i++)
            {
                read[asked[i].Station.MarketId!.Value] = results[i];
            }

            var changed = false;
            var next = new List<OutfitterStation>();

            foreach (var station in remaining)
            {
                var report = station.Station.MarketId is { } market && read.TryGetValue(market, out var seen) ? seen : null;
                var missing = report is null
                    ? []
                    : station.Sells.Where(item => item.IsShip && HullStock.OutOfStock(station.Station, item.Name, report)).ToList();

                if (missing.Count == 0)
                {
                    next.Add(station);
                    continue;
                }

                changed = true;

                foreach (var item in missing)
                {
                    leftOut.Add(LeftOutSaid(station.Station.Name, item.Display));
                }

                var kept = station.Sells.Where(item => !missing.Contains(item)).ToList();

                if (kept.Count > 0)
                {
                    next.Add(station with { Sells = kept });
                }
            }

            if (!changed)
            {
                break;
            }

            remaining = next;
            route = OutfittingRoutePlanner.Plan(items, remaining, reference);
        }

        return new CheckedOutfittingRoute(route, leftOut);
    }

    private static string LeftOutSaid(string station, string hull) =>
        $"{station} was left out for the {hull}: its last shipyard report on EDSM has it out of stock.";

    private static OutfitterStation? Find(IReadOnlyList<OutfitterStation> stations, OutfittingStop stop) =>
        stations.FirstOrDefault(station => Matches(station, stop));

    private static bool Matches(OutfitterStation station, OutfittingStop stop) =>
        string.Equals(station.Station.Name, stop.Station, StringComparison.OrdinalIgnoreCase)
        && string.Equals(station.Station.SystemName, stop.System, StringComparison.OrdinalIgnoreCase);

    private static async Task<ShipyardStock?[]> ReadAsync(
        IShipyardStock stock,
        IReadOnlyList<OutfitterStation> stations,
        CancellationToken window,
        CancellationToken caller)
    {
        async Task<ShipyardStock?> One(OutfitterStation station)
        {
            try
            {
                return await stock
                    .ReadAsync(station.Station.MarketId!.Value, station.Station.SystemName, window)
                    .ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !caller.IsCancellationRequested)
            {
                return null;
            }
        }

        try
        {
            return await Task.WhenAll(stations.Select(One)).WaitAsync(window).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!caller.IsCancellationRequested)
        {
            return new ShipyardStock?[stations.Count];
        }
    }
}
