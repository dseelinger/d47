using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;
using D47.Core.Journal;
using D47.Core.Knowledge;
using Microsoft.Extensions.Logging;

namespace D47.Knowledge;

/// <summary><see cref="IGalaxyService"/> against spansh.co.uk.</summary>
public sealed class SpanshGalaxyService : IGalaxyService, IDisposable
{
    /// <summary>
    /// The one host this capability reaches, named here and in <see
    /// cref="D47.Core.Configuration.EgressDisclosure"/> — a destination that exists in code and not in
    /// the disclosure is the failure that section exists to prevent.
    /// </summary>
    public const string Host = "spansh.co.uk";

    private readonly HttpClient _http;

    private readonly ILogger<SpanshGalaxyService> _logger;

    private readonly bool _ownsClient;

    private readonly Func<DateTimeOffset> _now;

    public SpanshGalaxyService(
        ILogger<SpanshGalaxyService> logger,
        HttpClient? http = null,
        Func<DateTimeOffset>? now = null)
    {
        _logger = logger;
        _now = now ?? (() => DateTimeOffset.UtcNow);
        _ownsClient = http is null;

        _http = KnowledgeHttp.Client(http, Host, TimeSpan.FromSeconds(45));
    }

    /// <summary>How long a Commander waits for an answer before being told there is not one.</summary>
    private static readonly TimeSpan Ordinary = TimeSpan.FromSeconds(15);

    public Task<GalaxySearchResult> SearchAsync(GalaxyQuery query, CancellationToken cancellationToken) =>
        query.ConfirmedStates is { } states
            ? SearchConfirmedAsync(query, states, cancellationToken)
            : SearchListedAsync(query, cancellationToken);

    /// <summary>
    /// A search for systems whose controlling faction lists one of <paramref name="states"/> as active, which the
    /// service cannot filter. <see cref="GalaxySearchResult.Total"/> counts the rows kept.
    /// </summary>
    private async Task<GalaxySearchResult> SearchConfirmedAsync(
        GalaxyQuery query,
        IReadOnlyList<string> states,
        CancellationToken cancellationToken)
    {
        var wanted = query.Page * query.Size;

        var (reference, kept, unread) = await ReadCheckedAsync(
            wanted,
            async read =>
            {
                var page = await SearchListedAsync(query with { Page = read, Size = GalaxyQuery.MaxSize }, cancellationToken)
                    .ConfigureAwait(false);

                return (page.Reference, page.Total, page.Systems);
            },
            system => FactionPresence.Controlling(system) is { } controlling && states.Any(controlling.Confirms))
            .ConfigureAwait(false);

        return new GalaxySearchResult(reference, kept.Count, [.. kept.Skip(wanted - query.Size).Take(query.Size)])
        {
            More = kept.Count > wanted || (unread && kept.Count >= wanted),
            Uncounted = true,
            CheckedOnly = unread && kept.Count < wanted ? MountReads * GalaxyQuery.MaxSize : null,
        };
    }

    private async Task<GalaxySearchResult> SearchListedAsync(GalaxyQuery query, CancellationToken cancellationToken)
    {
        using var content = new StringContent(SpanshRequest.Search(query, _now()), Encoding.UTF8, "application/json");
        using var document = await SendAsync(
            _logger,
            token => _http.PostAsync("api/systems/search", content, token),
            "the galaxy search",
            cancellationToken,
            unknownReference: query.ReferencePosition is null ? query.ReferenceSystem : null).ConfigureAwait(false);

        // Only null where a rejection was asked to mean "missing", which this call does not.
        var result = SpanshResponse.ReadSearch(document!);

        return result with { More = GalaxyQuery.HasMore(query.Page, query.Size, result.Systems.Count, result.Total) };
    }

    public async Task<StationSearchResult> FindStationsAsync(
        StationQuery query,
        CancellationToken cancellationToken)
    {
        if (query.TechnologyBroker == StationQuery.HumanBroker)
        {
            return await FindHumanBrokersAsync(query, cancellationToken).ConfigureAwait(false);
        }

        if (query.Modules.Any(module => module.MountChecked))
        {
            return await FindCheckedAsync(query, MountsListed(query), cancellationToken).ConfigureAwait(false);
        }

        return await FindListedAsync(query, cancellationToken).ConfigureAwait(false);
    }

    private async Task<StationSearchResult> FindListedAsync(StationQuery query, CancellationToken cancellationToken)
    {
        using var document = await PostStationsAsync(query, null, cancellationToken).ConfigureAwait(false);

        var result = SpanshResponse.ReadStations(document);

        return result with { More = GalaxyQuery.HasMore(query.Page, query.Size, result.Stations.Count, result.Total) };
    }

    /// <summary>
    /// A Human technology broker search. The service's own label is wrong in a colonised system, so the rows are read
    /// by the Technology Broker service and kept where <see cref="StationSummary.TechnologyBroker"/> is Human, and the
    /// total is the stations with the service in a colonised system plus those labelled Human outside one.
    /// </summary>
    private async Task<StationSearchResult> FindHumanBrokersAsync(StationQuery query, CancellationToken cancellationToken)
    {
        var listed = query with
        {
            TechnologyBroker = null,
            Services = query.Services.Contains(BrokerService) ? query.Services : [.. query.Services, BrokerService],
        };

        var mounted = query.Modules.Any(module => module.MountChecked);

        if (query.InColonisedSystems)
        {
            return mounted
                ? await FindCheckedAsync(listed, MountsListed(query), cancellationToken).ConfigureAwait(false)
                : await FindListedAsync(listed, cancellationToken).ConfigureAwait(false);
        }

        var mountsListed = MountsListed(query);
        var result = await FindCheckedAsync(
            listed,
            row => row.Station.TechnologyBroker == StationQuery.HumanBroker && mountsListed(row),
            cancellationToken).ConfigureAwait(false);

        if (mounted)
        {
            return result;
        }

        var inColonies = await CountAsync(listed, colonised: true, cancellationToken).ConfigureAwait(false);
        var elsewhere = await CountAsync(query, colonised: false, cancellationToken).ConfigureAwait(false);

        return result with { Total = inColonies + elsewhere, Uncounted = false };
    }

    private const string BrokerService = "Technology Broker";

    private async Task<int> CountAsync(StationQuery query, bool colonised, CancellationToken cancellationToken)
    {
        using var document = await PostStationsAsync(query with { Page = 1, Size = 1 }, colonised, cancellationToken)
            .ConfigureAwait(false);

        return SpanshResponse.ReadStations(document).Total;
    }

    private async Task<JsonDocument> PostStationsAsync(StationQuery query, bool? colonised, CancellationToken cancellationToken)
    {
        using var content = new StringContent(SpanshRequest.Stations(query, _now(), colonised), Encoding.UTF8, "application/json");

        // Only null where a rejection was asked to mean "missing", which this call does not.
        return (await SendAsync(
            _logger,
            token => _http.PostAsync("api/stations/search", content, token),
            "the station search",
            cancellationToken,
            unknownReference: query.ReferencePosition is null ? query.ReferenceSystem : null).ConfigureAwait(false))!;
    }

    private static Func<(StationSummary Station, StationStock Stock), bool> MountsListed(StationQuery query) =>
        row => query.Modules.All(module => !module.MountChecked || row.Stock.Lists(module));

    /// <summary>The most requests one answer makes when the rows are checked after the service returns them.</summary>
    public const int MountReads = 3;

    /// <summary>
    /// A station search the service cannot filter fully: reads its rows <see cref="GalaxyQuery.MaxSize"/> at a time
    /// and keeps those <paramref name="keep"/> accepts, until the page is filled, the service has no more, or
    /// <see cref="MountReads"/> requests are made. <see cref="StationSearchResult.Total"/> counts the rows kept.
    /// </summary>
    private async Task<StationSearchResult> FindCheckedAsync(
        StationQuery query,
        Func<(StationSummary Station, StationStock Stock), bool> keep,
        CancellationToken cancellationToken)
    {
        var wanted = query.Page * query.Size;

        var (reference, kept, unread) = await ReadCheckedAsync(
            wanted,
            async read =>
            {
                using var document = await PostStationsAsync(
                    query with { Page = read, Size = GalaxyQuery.MaxSize },
                    null,
                    cancellationToken).ConfigureAwait(false);

                var page = SpanshResponse.ReadStations(document);

                return (page.Reference, page.Total, SpanshResponse.ReadOutfitters(document));
            },
            keep).ConfigureAwait(false);

        var shown = kept.Skip(wanted - query.Size).Take(query.Size).Select(row => row.Station).ToList();

        return new StationSearchResult(reference, kept.Count, shown)
        {
            More = kept.Count > wanted || (unread && kept.Count >= wanted),
            Uncounted = true,
        };
    }

    /// <summary>
    /// Reads the service's pages from the first, <see cref="GalaxyQuery.MaxSize"/> rows each, and keeps the rows
    /// <paramref name="keep"/> accepts, until <paramref name="wanted"/> are kept, the service has no more, or
    /// <see cref="MountReads"/> requests are made. <c>Unread</c> is whether the service has rows past the last page read.
    /// </summary>
    private static async Task<(string? Reference, List<T> Kept, bool Unread)> ReadCheckedAsync<T>(
        int wanted,
        Func<int, Task<(string? Reference, int Total, IReadOnlyList<T> Rows)>> readPage,
        Func<T, bool> keep)
    {
        var kept = new List<T>();
        string? reference = null;
        var unread = false;

        for (var read = 1; read <= MountReads; read++)
        {
            var page = await readPage(read).ConfigureAwait(false);

            reference ??= page.Reference;
            kept.AddRange(page.Rows.Where(keep));

            unread = GalaxyQuery.HasMore(read, GalaxyQuery.MaxSize, page.Rows.Count, page.Total);

            if (kept.Count >= wanted || !unread)
            {
                break;
            }
        }

        return (reference, kept, unread);
    }

    public async Task<IReadOnlyList<OutfitterStation>> FindOutfittersAsync(
        IReadOnlyList<OutfittingItem> items,
        string referenceSystem,
        double maxDistance,
        PadSize? minPad,
        int? maxReportAgeHours,
        CancellationToken cancellationToken)
    {
        var wanted = items.Distinct().ToList();
        var byMarket = new Dictionary<long, (StationSummary Station, StationStock Stock, HashSet<OutfittingItem> Asked)>();

        foreach (var item in wanted)
        {
            var query = StationQuery.Selling(item, referenceSystem, maxDistance, minPad, maxReportAgeHours);

            using var content = new StringContent(SpanshRequest.Stations(query, _now()), Encoding.UTF8, "application/json");
            using var document = await SendAsync(
                _logger,
                token => _http.PostAsync("api/stations/search", content, token),
                "the station search",
                cancellationToken,
                unknownReference: query.ReferenceSystem).ConfigureAwait(false);

            foreach (var (station, stock) in SpanshResponse.ReadOutfitters(document!))
            {
                if (station.MarketId is not { } market)
                {
                    continue;
                }

                if (!byMarket.TryGetValue(market, out var seen))
                {
                    seen = (station, stock, []);
                    byMarket[market] = seen;
                }

                seen.Asked.Add(item);
            }
        }

        return
        [
            .. byMarket.Values
                .Where(found => !MarketSnapshot.IsCarrierType(found.Station.Type ?? string.Empty))
                .Select(found => new OutfitterStation(
                    found.Station,
                    [.. wanted.Where(item => (found.Asked.Contains(item) && !item.MountChecked) || SoldBy(found.Station, found.Stock, item))]))
                .Where(found => found.Sells.Count > 0)
                .OrderBy(found => found.Station.Distance ?? double.MaxValue)
                .ThenBy(found => found.Station.Name, StringComparer.OrdinalIgnoreCase),
        ];
    }

    /// <summary>Whether a station another item's search returned also sells this one.</summary>
    private static bool SoldBy(StationSummary station, StationStock stock, OutfittingItem item) =>
        stock.Sells(item) && (item.Vehicle?.SoldAt(station) ?? true);

    public async Task<BodySearchResult> FindBodiesAsync(BodyQuery query, CancellationToken cancellationToken)
    {
        using var content = new StringContent(SpanshRequest.Bodies(query), Encoding.UTF8, "application/json");
        using var document = await SendAsync(
            _logger,
            token => _http.PostAsync("api/bodies/search", content, token),
            "the body search",
            cancellationToken,
            budget: TimeSpan.FromSeconds(35),
            unknownReference: query.ReferencePosition is null ? query.ReferenceSystem : null).ConfigureAwait(false);

        var result = SpanshResponse.ReadBodies(document!);

        return result with { More = GalaxyQuery.HasMore(query.Page, query.Size, result.Bodies.Count, result.Total) };
    }

    /// <summary>The candidate scan.</summary>
    public async Task<ColonisationScan> ScanForColonisationAsync(
        ColonisationQuery query,
        CancellationToken cancellationToken)
    {
        using var content = new StringContent(SpanshRequest.Colonisation(query), Encoding.UTF8, "application/json");
        using var document = await SendAsync(
            _logger,
            token => _http.PostAsync("api/systems/search", content, token),
            "the galaxy search",
            cancellationToken,
            budget: TimeSpan.FromSeconds(35)).ConfigureAwait(false);

        return SpanshResponse.ReadColonisation(document!);
    }

    public async Task<ColonisationScan> ScanSphereAsync(SystemSphere sphere, CancellationToken cancellationToken)
    {
        using var content = new StringContent(SpanshRequest.Sphere(sphere), Encoding.UTF8, "application/json");
        using var document = await SendAsync(
            _logger,
            token => _http.PostAsync("api/systems/search", content, token),
            "the galaxy search",
            cancellationToken,
            budget: TimeSpan.FromSeconds(35)).ConfigureAwait(false);

        return SpanshResponse.ReadColonisation(document!);
    }

    public async Task<MissionStationScan> FindMissionStationsAsync(
        MissionStationQuery query,
        CancellationToken cancellationToken)
    {
        using var content = new StringContent(SpanshRequest.MissionStations(query), Encoding.UTF8, "application/json");
        using var document = await SendAsync(
            _logger,
            token => _http.PostAsync("api/systems/search", content, token),
            "the galaxy search",
            cancellationToken,
            budget: TimeSpan.FromSeconds(35)).ConfigureAwait(false);

        return SpanshResponse.ReadMissionStations(document!);
    }

    /// <summary>How long a faction report is answered from memory.</summary>
    public static readonly TimeSpan FactionReportLifetime = TimeSpan.FromMinutes(60);

    private readonly ConcurrentDictionary<string, (DateTimeOffset At, FactionReport Report)> _factions =
        new(StringComparer.Ordinal);

    public async Task<FactionReport> FactionAsync(string faction, CancellationToken cancellationToken, bool refresh = false, IProgress<FactionProgress>? progress = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(faction);

        if (!refresh && _factions.TryGetValue(faction, out var held) && _now() - held.At < FactionReportLifetime)
        {
            return held.Report;
        }

        var seen = new HashSet<long>();
        var found = new List<FactionPageSystem>();
        var taken = 0;

        for (var page = 0; ; page++)
        {
            using var content = new StringContent(SpanshRequest.Faction(faction, page), Encoding.UTF8, "application/json");
            using var document = await SendAsync(
                _logger,
                token => _http.PostAsync("api/systems/search", content, token),
                "the faction search",
                cancellationToken,
                budget: TimeSpan.FromSeconds(35)).ConfigureAwait(false);

            var read = SpanshResponse.ReadFactionPage(document!, faction);

            found.AddRange(read.Systems.Where(entry => entry.System.SystemAddress is not { } address || seen.Add(address)));

            taken += read.Read;
            progress?.Report(new FactionProgress(Math.Min(taken, read.Total), read.Total));

            if (read.Read == 0 || taken >= read.Total)
            {
                break;
            }
        }

        var latest = found.OrderByDescending(entry => entry.System.ReportedAt ?? DateTimeOffset.MinValue).FirstOrDefault();

        var report = new FactionReport(
            latest?.Faction ?? faction,
            latest?.Government,
            latest?.Allegiance,
            [.. found.Select(entry => entry.System)],
            [.. found.SelectMany(entry => entry.Stations)])
        {
            FetchedAt = _now(),
        };

        _factions[faction] = (_now(), report);

        return report;
    }

    public async Task<SystemBiology> SystemBiologyAsync(long systemAddress, CancellationToken cancellationToken)
    {
        using var document = await SendAsync(
            _logger,
            token => _http.GetAsync($"api/system/{systemAddress}", token),
            "the system lookup",
            cancellationToken,
            missingWhen: HttpStatusCode.NotFound).ConfigureAwait(false);

        return document is null
            ? new SystemBiology(systemAddress, [])
            : SpanshResponse.ReadSystemBiology(document, systemAddress);
    }

    public async Task<IReadOnlyList<BodySummary>> SystemBodiesAsync(long systemAddress, CancellationToken cancellationToken)
    {
        using var dump = await SendAsync(
            _logger,
            token => _http.GetAsync($"api/dump/{systemAddress}", token),
            "the system lookup",
            cancellationToken,
            missingWhen: HttpStatusCode.NotFound).ConfigureAwait(false);

        if (dump is null)
        {
            return [];
        }

        using var system = await SendAsync(
            _logger,
            token => _http.GetAsync($"api/system/{systemAddress}", token),
            "the system lookup",
            cancellationToken,
            missingWhen: HttpStatusCode.NotFound).ConfigureAwait(false);

        return SpanshResponse.ReadSystemBodies(dump, system);
    }

    public async Task<double?> DistanceAsync(string from, string to, CancellationToken cancellationToken)
    {
        var origin = await PositionAsync(from, cancellationToken).ConfigureAwait(false);

        if (origin is null)
        {
            return null;
        }

        var destination = await PositionAsync(to, cancellationToken).ConfigureAwait(false);

        if (destination is null)
        {
            return null;
        }

        // Computed here rather than asked for, so that "how far" has one answer regardless of which endpoint
        // happens to be able to express the question (Phase 14).
        return origin.Value.DistanceTo(destination.Value);
    }

    public async Task<StarPosition?> PositionAsync(string system, CancellationToken cancellationToken)
    {
        if (!GalaxyQuery.TryParse(system, Nearest, size: 1, out var probe, out _))
        {
            return null;
        }

        using var content = new StringContent(SpanshRequest.Search(probe), Encoding.UTF8, "application/json");

        using var document = await SendAsync(
            _logger,
            token => _http.PostAsync("api/systems/search", content, token),
            "the galaxy search",
            cancellationToken,
            missingWhen: HttpStatusCode.BadRequest).ConfigureAwait(false);

        return document is null || SpanshResponse.ReadReferenceCoordinates(document) is not { } at
            ? null
            : new StarPosition(at.X, at.Y, at.Z);
    }

    /// <summary>The narrowest search that still resolves a reference: one system, within one light year.</summary>
    private static readonly Dictionary<string, string> Nearest =
        new(StringComparer.Ordinal) { ["distance"] = "0-1" };

    /// <summary>One request to Spansh, with every way it can go wrong turned into a sentence.</summary>
    /// <param name="missingWhen">The status that means "there is no such record" rather than a fault.</param>
    /// <param name="budget">How long to wait, defaulting to <see cref="Ordinary"/>.</param>
    /// <param name="unknownReference">The system the search was measured from by name; a 400 then means it is unknown.</param>
    internal static async Task<JsonDocument?> SendAsync(
        ILogger logger,
        Func<CancellationToken, Task<HttpResponseMessage>> send,
        string what,
        CancellationToken cancellationToken,
        HttpStatusCode? missingWhen = null,
        TimeSpan? budget = null,
        string? unknownReference = null)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(budget ?? Ordinary);

        HttpResponseMessage response;

        try
        {
            response = await send(deadline.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("{What} did not answer within the timeout", what);
            throw new GalaxyUnavailableException($"{Capitalise(what)} took too long to answer.");
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "{What} could not be reached", what);
            throw new GalaxyUnavailableException($"I couldn't reach {what} — check the network connection.");
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("{What} answered {Status}", what, (int)response.StatusCode);

                if (response.StatusCode == missingWhen)
                {
                    return null;
                }

                throw new GalaxyUnavailableException(response.StatusCode switch
                {
                    HttpStatusCode.NotFound => "The galaxy search has no record of that.",
                    HttpStatusCode.BadRequest when !string.IsNullOrWhiteSpace(unknownReference) =>
                        $"The galaxy search has no record of {unknownReference}.",
                    HttpStatusCode.TooManyRequests =>
                        "The galaxy search is rate limiting me. It should clear shortly.",
                    >= HttpStatusCode.InternalServerError =>
                        $"{Capitalise(what)} reported a server error. It should clear shortly.",
                    _ => $"{Capitalise(what)} refused that request.",
                });
            }

            try
            {
                // The deadline rather than the caller's token, because the body is where the time actually
                // goes on the largest of these responses and a read left unbounded would put the whole budget
                // back where it was.
                var stream = await response.Content.ReadAsStreamAsync(deadline.Token).ConfigureAwait(false);

                return await JsonDocument.ParseAsync(stream, cancellationToken: deadline.Token)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (OperationCanceledException)
            {
                logger.LogWarning("{What} did not finish answering within the timeout", what);
                throw new GalaxyUnavailableException($"{Capitalise(what)} took too long to answer.");
            }
            catch (JsonException ex)
            {
                logger.LogWarning(ex, "{What} answered with something that was not JSON", what);
                throw new GalaxyUnavailableException($"{Capitalise(what)} answered with something I couldn't read.");
            }
        }
    }

    private static string Capitalise(string text) => char.ToUpperInvariant(text[0]) + text[1..];

    public void Dispose()
    {
        if (_ownsClient)
        {
            _http.Dispose();
        }
    }
}
