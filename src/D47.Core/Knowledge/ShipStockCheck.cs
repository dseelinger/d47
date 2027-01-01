using D47.Core.Journal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace D47.Core.Knowledge;

/// <summary>A galaxy service whose ship searches leave out stations whose newer shipyard report no longer lists the hull.</summary>
public sealed class ShipStockCheck(
    IGalaxyService inner,
    IShipyardStock stock,
    ILogger<ShipStockCheck>? logger = null,
    TimeSpan? budget = null,
    TimeProvider? time = null) : IGalaxyService
{
    private const int OverAsk = 3;

    private const int FirstRound = 5;

    private const int MostChecked = 15;

    private static readonly TimeSpan DefaultBudget = TimeSpan.FromSeconds(8);

    private readonly ILogger _logger = logger ?? NullLogger<ShipStockCheck>.Instance;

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
                later
                    ? query
                    : query with { Size = Math.Min(GalaxyQuery.MaxSize, Math.Max(query.Size * OverAsk, query.Size + MostChecked)) },
                cancellationToken)
            .ConfigureAwait(false);

        if (later || asked.Refusal is not null)
        {
            return asked;
        }

        var outOfStock = await OutOfStockAsync(asked.Stations, hull, cancellationToken).ConfigureAwait(false);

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

            if (outOfStock.Contains(station))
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

    /// <summary>The stations read as out of stock: five reads, then one more for each station the last round dropped.</summary>
    private async Task<HashSet<StationSummary>> OutOfStockAsync(
        IReadOnlyList<StationSummary> stations, string hull, CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(budget ?? DefaultBudget, time ?? TimeProvider.System);
        using var window = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);

        var listed = stations.Where(station => station.MarketId is not null).Take(MostChecked).ToList();
        var dropped = new HashSet<StationSummary>(ReferenceEqualityComparer.Instance);
        var read = 0;
        var next = FirstRound;

        while (next > 0 && read < listed.Count)
        {
            var round = listed.GetRange(read, Math.Min(next, listed.Count - read));

            if (window.IsCancellationRequested
                || await ReadAsync(round, window.Token, cancellationToken).ConfigureAwait(false) is not { } stocks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                _logger.LogWarning(
                    "The shipyard stock check ran out of time after {Read} stations; the rest are kept as listed", read);
                break;
            }

            read += round.Count;
            next = 0;

            for (var i = 0; i < round.Count; i++)
            {
                if (HullStock.OutOfStock(round[i], hull, stocks[i]))
                {
                    dropped.Add(round[i]);
                    next++;
                }
            }
        }

        return dropped;
    }

    /// <summary>One round of concurrent reads, or null where the time ran out before it finished.</summary>
    private async Task<ShipyardStock?[]?> ReadAsync(
        IReadOnlyList<StationSummary> stations, CancellationToken window, CancellationToken cancellationToken)
    {
        async Task<ShipyardStock?> One(StationSummary station)
        {
            try
            {
                return await stock.ReadAsync(station.MarketId!.Value, station.SystemName, window).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                return null;
            }
        }

        try
        {
            var stocks = await Task.WhenAll(stations.Select(One)).WaitAsync(window).ConfigureAwait(false);

            return window.IsCancellationRequested ? null : stocks;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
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

    public Task<ColonisationScan> ScanSphereAsync(SystemSphere sphere, CancellationToken cancellationToken) =>
        inner.ScanSphereAsync(sphere, cancellationToken);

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
