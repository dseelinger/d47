using D47.Core.Journal;

namespace D47.Core.Knowledge;

/// <summary>A galaxy service whose ship searches leave out stations whose newer shipyard report no longer lists the hull.</summary>
public sealed class ShipStockCheck(IGalaxyService inner, IShipyardStock stock, TimeSpan? budget = null) : IGalaxyService
{
    private const int OverAsk = 3;

    private const int MostChecked = 5;

    private static readonly TimeSpan DefaultBudget = TimeSpan.FromSeconds(4);

    public IShipyardStock? ShipyardStock => stock;

    public async Task<StationSearchResult> FindStationsAsync(StationQuery query, CancellationToken cancellationToken)
    {
        if (query.Ship is not { Length: > 0 } hull)
        {
            return await inner.FindStationsAsync(query, cancellationToken).ConfigureAwait(false);
        }

        var later = query.Page > 1;

        var asked = await inner
            .FindStationsAsync(
                later ? query : query with { Size = Math.Min(GalaxyQuery.MaxSize, query.Size * OverAsk) },
                cancellationToken)
            .ConfigureAwait(false);

        if (later || asked.Refusal is not null)
        {
            return asked;
        }

        var checking = asked.Stations
            .Where(station => station.MarketId is not null)
            .Take(MostChecked)
            .ToList();

        var stocks = await ReadAsync(checking, cancellationToken).ConfigureAwait(false);

        var kept = new List<StationSummary>();
        var leftOut = 0;
        var read = 0;

        foreach (var station in asked.Stations)
        {
            if (kept.Count >= query.Size)
            {
                break;
            }

            read++;

            var index = checking.IndexOf(station);

            if (index >= 0 && HullStock.OutOfStock(station, hull, stocks[index]))
            {
                leftOut++;
            }
            else
            {
                kept.Add(station);
            }
        }

        return asked with
        {
            Total = leftOut == 0 ? asked.Total : Math.Max(kept.Count, asked.Total - leftOut),
            Stations = kept,
            StockLeftOut = leftOut,
            Uncounted = asked.Uncounted || leftOut > 0,
            More = asked.More || read < asked.Stations.Count,
        };
    }

    private async Task<ShipyardStock?[]> ReadAsync(IReadOnlyList<StationSummary> stations, CancellationToken cancellationToken)
    {
        using var window = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        window.CancelAfter(budget ?? DefaultBudget);

        async Task<ShipyardStock?> One(StationSummary station)
        {
            try
            {
                return await stock.ReadAsync(station.MarketId!.Value, station.SystemName, window.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                return null;
            }
        }

        try
        {
            return await Task.WhenAll(stations.Select(One)).WaitAsync(window.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new ShipyardStock?[stations.Count];
        }
    }

    public Task<GalaxySearchResult> SearchAsync(GalaxyQuery query, CancellationToken cancellationToken) =>
        inner.SearchAsync(query, cancellationToken);

    public Task<double?> DistanceAsync(string from, string to, CancellationToken cancellationToken) =>
        inner.DistanceAsync(from, to, cancellationToken);

    public Task<StarPosition?> PositionAsync(string system, CancellationToken cancellationToken) =>
        inner.PositionAsync(system, cancellationToken);

    public Task<IReadOnlyList<OutfitterStation>> FindOutfittersAsync(
        IReadOnlyList<OutfittingItem> items,
        string referenceSystem,
        double maxDistance,
        PadSize? minPad,
        int? maxReportAgeHours,
        CancellationToken cancellationToken) =>
        inner.FindOutfittersAsync(items, referenceSystem, maxDistance, minPad, maxReportAgeHours, cancellationToken);

    public Task<BodySearchResult> FindBodiesAsync(BodyQuery query, CancellationToken cancellationToken) =>
        inner.FindBodiesAsync(query, cancellationToken);

    public Task<ColonisationScan> ScanForColonisationAsync(
        ColonisationQuery query, CancellationToken cancellationToken) =>
        inner.ScanForColonisationAsync(query, cancellationToken);

    public Task<IReadOnlyList<BodySummary>> SystemBodiesAsync(long systemAddress, CancellationToken cancellationToken) =>
        inner.SystemBodiesAsync(systemAddress, cancellationToken);

    public Task<SystemBiology> SystemBiologyAsync(long systemAddress, CancellationToken cancellationToken) =>
        inner.SystemBiologyAsync(systemAddress, cancellationToken);

    public Task<MissionStationScan> FindMissionStationsAsync(
        MissionStationQuery query, CancellationToken cancellationToken) =>
        inner.FindMissionStationsAsync(query, cancellationToken);

    public Task<FactionReport> FactionAsync(string faction, CancellationToken cancellationToken, bool refresh = false, IProgress<FactionProgress>? progress = null) =>
        inner.FactionAsync(faction, cancellationToken, refresh, progress);
}
