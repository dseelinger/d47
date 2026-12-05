using System.Globalization;
using System.Net;
using System.Text.Json;
using D47.Core.Knowledge;
using Microsoft.Extensions.Logging;

namespace D47.Knowledge;

/// <summary><see cref="IShipyardStock"/> from EDSM's station and shipyard lists.</summary>
public sealed class EdsmShipyardStock : IShipyardStock, IDisposable
{
    /// <summary>The one host this reader reaches.</summary>
    public const string Host = "www.edsm.net";

    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(4);

    private static readonly TimeSpan Held = TimeSpan.FromHours(1);

    private static readonly TimeSpan QuietAfterRefusal = TimeSpan.FromMinutes(10);

    private const long MostBytes = 4 * 1024 * 1024;

    private static readonly IReadOnlyDictionary<string, string> ByRelaxedName =
        OutfittingCatalogue.Ships.ToDictionary(Relax, ship => ship, StringComparer.Ordinal);

    private readonly HttpClient _http;

    private readonly ILogger<EdsmShipyardStock> _logger;

    private readonly bool _ownsClient;

    private readonly TimeProvider _time;

    private readonly Lock _gate = new();

    private readonly Dictionary<string, (DateTimeOffset Read, IReadOnlyDictionary<long, DateTimeOffset> Shipyards)> _systems =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<long, (DateTimeOffset Read, ShipyardList? List)> _shipyards = [];

    private DateTimeOffset _quietUntil = DateTimeOffset.MinValue;

    public EdsmShipyardStock(ILogger<EdsmShipyardStock> logger, HttpClient? http = null, TimeProvider? time = null)
    {
        _logger = logger;
        _time = time ?? TimeProvider.System;
        _ownsClient = http is null;
        _http = KnowledgeHttp.Client(http, Host, TimeSpan.FromSeconds(10));
    }

    public async Task<ShipyardStock?> ReadAsync(long marketId, string systemName, CancellationToken cancellationToken)
    {
        if (await ShipyardTimesAsync(systemName, cancellationToken).ConfigureAwait(false) is not { } times
            || !times.TryGetValue(marketId, out var reportedAt))
        {
            return null;
        }

        if (await ShipyardAsync(marketId, cancellationToken).ConfigureAwait(false) is not { } list)
        {
            return null;
        }

        return new ShipyardStock(reportedAt, list.ListedAt, list.Ships);
    }

    /// <summary>The catalogue name for EDSM's spelling of a hull, or null where none matches.</summary>
    internal static string? CatalogueName(string edsmName) =>
        ByRelaxedName.TryGetValue(Relax(edsmName), out var ship) ? ship : null;

    private static string Relax(string text) =>
        new([.. text.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant)]);

    private async Task<IReadOnlyDictionary<long, DateTimeOffset>?> ShipyardTimesAsync(string systemName, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_systems.TryGetValue(systemName, out var held) && _time.GetUtcNow() - held.Read < Held)
            {
                return held.Shipyards;
            }
        }

        using var reply = await GetAsync(
            $"api-system-v1/stations?systemName={Uri.EscapeDataString(systemName)}", cancellationToken)
            .ConfigureAwait(false);

        if (reply is null)
        {
            return null;
        }

        var times = new Dictionary<long, DateTimeOffset>();

        if (reply.Document.RootElement.ValueKind == JsonValueKind.Object
            && reply.Document.RootElement.TryGetProperty("stations", out var stations)
            && stations.ValueKind == JsonValueKind.Array)
        {
            foreach (var station in stations.EnumerateArray())
            {
                if (station.ValueKind == JsonValueKind.Object
                    && station.TryGetProperty("marketId", out var id)
                    && id.ValueKind == JsonValueKind.Number
                    && id.TryGetInt64(out var market)
                    && station.TryGetProperty("updateTime", out var updated)
                    && updated.ValueKind == JsonValueKind.Object
                    && updated.TryGetProperty("shipyard", out var shipyard)
                    && shipyard.ValueKind == JsonValueKind.String
                    && DateTimeOffset.TryParseExact(
                        shipyard.GetString(),
                        "yyyy-MM-dd HH:mm:ss",
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                        out var reported))
                {
                    times[market] = reported;
                }
            }
        }

        lock (_gate)
        {
            _systems[systemName] = (_time.GetUtcNow(), times);
        }

        return times;
    }

    private async Task<ShipyardList?> ShipyardAsync(long marketId, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_shipyards.TryGetValue(marketId, out var held) && _time.GetUtcNow() - held.Read < Held)
            {
                return held.List;
            }
        }

        using var reply = await GetAsync(
            $"api-system-v1/stations/shipyard?marketId={marketId.ToString(CultureInfo.InvariantCulture)}", cancellationToken)
            .ConfigureAwait(false);

        if (reply is null)
        {
            return null;
        }

        ShipyardList? list = null;

        if (reply.ListedAt is { } listedAt
            && reply.Document.RootElement.ValueKind == JsonValueKind.Object
            && reply.Document.RootElement.TryGetProperty("ships", out var ships)
            && ships.ValueKind == JsonValueKind.Array)
        {
            var names = new List<string>();

            foreach (var ship in ships.EnumerateArray())
            {
                if (ship.ValueKind != JsonValueKind.Object
                    || !ship.TryGetProperty("name", out var name)
                    || name.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                if (CatalogueName(name.GetString()!) is { } known)
                {
                    names.Add(known);
                }
                else
                {
                    _logger.LogWarning("EDSM lists a hull that matches no catalogue hull: {Ship}", name.GetString());
                }
            }

            list = new ShipyardList(listedAt, names);
        }

        lock (_gate)
        {
            _shipyards[marketId] = (_time.GetUtcNow(), list);
        }

        return list;
    }

    /// <summary>The reply, or null where it was refused, failed, timed out or is quieted after a 429.</summary>
    private async Task<Reply?> GetAsync(string path, CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            if (_time.GetUtcNow() < _quietUntil)
            {
                return null;
            }
        }

        using var timeout = new CancellationTokenSource(RequestTimeout, _time);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);

        try
        {
            using var response = await _http
                .GetAsync(path, HttpCompletionOption.ResponseHeadersRead, deadline.Token)
                .ConfigureAwait(false);

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                lock (_gate)
                {
                    _quietUntil = _time.GetUtcNow() + QuietAfterRefusal;
                }

                _logger.LogWarning("EDSM answered 429; no shipyard is read from it for {Minutes} minutes", QuietAfterRefusal.TotalMinutes);
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("EDSM answered {Status} for a shipyard read", (int)response.StatusCode);
                return null;
            }

            var listedAt = response.Content.Headers.LastModified
                ?? (response.Headers.Date is { } date ? date - (response.Headers.Age ?? TimeSpan.Zero) : null);

            var document = await KnowledgeHttp.ReadJsonAtMostAsync(response, MostBytes, deadline.Token).ConfigureAwait(false);

            if (document is null)
            {
                _logger.LogWarning("EDSM sent a shipyard reply over {Bytes} bytes", MostBytes);
                return null;
            }

            return new Reply(document, listedAt);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("EDSM did not answer a shipyard read within {Seconds} seconds", RequestTimeout.TotalSeconds);
            return null;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "EDSM could not be reached for a shipyard read");
            return null;
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "EDSM answered a shipyard read with something that was not JSON");
            return null;
        }
    }

    public void Dispose()
    {
        if (_ownsClient)
        {
            _http.Dispose();
        }
    }

    private sealed record ShipyardList(DateTimeOffset ListedAt, IReadOnlyList<string> Ships);

    private sealed record Reply(JsonDocument Document, DateTimeOffset? ListedAt) : IDisposable
    {
        public void Dispose() => Document.Dispose();
    }
}
