using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Tests.Knowledge;

namespace D47.Core.Tests.Adventures;

/// <summary>A galaxy of the systems below, with four stations and one landable body.</summary>
internal sealed class StoryGalaxy : StubGalaxyService
{
    private static readonly Dictionary<string, long> Systems = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Oppi"] = 3382387380970,
        ["Ossen's Lantern"] = AdventureFixtures.Lantern,
        ["Dyson's Hollow"] = AdventureFixtures.Hollow,
        ["Colonia"] = 3238296097059,
        ["IC 2391 Sector MX-T b3-6"] = 13872878396833,
        ["Shinrarta Dezhra"] = 3932277478106,
        ["HIP 97950"] = 3932277478107,
    };

    public List<StationQuery> StationQueries { get; } = [];

    /// <summary>
    /// Whether stations and bodies carry star positions, about Oppi at x = 3.7: the Lantern 8 light years on, the Hollow 12 and
    /// the two closed systems 30.
    /// </summary>
    public bool Positioned { get; set; }

    private static StarPosition Along(double lightYears) => new(3.6875 + lightYears, -44.625, 131);

    /// <summary>How many system searches report the search down before one answers.</summary>
    public int SystemOutages { get; set; }

    public override Task<GalaxySearchResult> SearchAsync(GalaxyQuery query, CancellationToken cancellationToken)
    {
        if (SystemOutages > 0)
        {
            SystemOutages--;
            throw new GalaxyUnavailableException("The system search reported a server error.");
        }

        var reference = query.ReferenceSystem ?? string.Empty;
        var canonical = Systems.Keys.FirstOrDefault(name => string.Equals(name, reference, StringComparison.OrdinalIgnoreCase));

        return Task.FromResult(canonical is null
            ? new GalaxySearchResult(reference, 0, [])
            : new GalaxySearchResult(canonical, 1, [new SystemSummary { Name = canonical, SystemAddress = Systems[canonical], Distance = 0 }]));
    }

    public override Task<double?> DistanceAsync(string from, string to, CancellationToken cancellationToken) =>
        Task.FromResult<double?>(
            string.Equals(from, "Colonia", StringComparison.OrdinalIgnoreCase) || string.Equals(to, "Colonia", StringComparison.OrdinalIgnoreCase)
                ? 21886
                : 12);

    /// <summary>Whether every station search wider than a named system's reports the search down.</summary>
    public bool WideStationsUnavailable { get; set; }

    public override Task<StationSearchResult> FindStationsAsync(StationQuery query, CancellationToken cancellationToken)
    {
        StationQueries.Add(query);

        if (query.MaxDistance > 1 && WideStationsUnavailable)
        {
            throw new GalaxyUnavailableException("The station search reported a server error.");
        }

        IReadOnlyList<StationSummary> all =
        [
            new() { Name = "Lantern Dock", SystemName = "Ossen's Lantern", SystemAddress = AdventureFixtures.Lantern, MarketId = 1001, Distance = 8, HasLargePad = false, Type = "Outpost", Position = Positioned ? Along(8) : null },
            new() { Name = "Maren Anchorage", SystemName = "Dyson's Hollow", SystemAddress = AdventureFixtures.Hollow, MarketId = AdventureFixtures.Anchorage, Distance = 12, HasLargePad = true, Type = "Coriolis Starport", Position = Positioned ? Along(12) : null },
            new() { Name = "Jameson Memorial", SystemName = "Shinrarta Dezhra", SystemAddress = 3932277478106, MarketId = 128666762, Distance = 30, HasLargePad = true, Type = "Orbis Starport", Position = Positioned ? Along(30) : null },
            new() { Name = "Starter Port", SystemName = "HIP 97950", SystemAddress = 3932277478107, MarketId = 128666763, Distance = 30, HasLargePad = true, Type = "Orbis Starport", Position = Positioned ? Along(30) : null },
        ];

        // Within a light year of a named system is the resolver's question; wider is the candidate list.
        var stations = query.MaxDistance <= 1
            ? all.Where(station => string.Equals(station.SystemName, query.ReferenceSystem, StringComparison.OrdinalIgnoreCase)).ToList()
            : all;

        return Task.FromResult(new StationSearchResult(query.ReferenceSystem, stations.Count, stations));
    }

    public override Task<BodySearchResult> FindBodiesAsync(BodyQuery query, CancellationToken cancellationToken)
    {
        IReadOnlyList<BodySummary> all =
        [
            new() { Name = "Ossen's Lantern 2 a", SystemName = "Ossen's Lantern", SystemAddress = AdventureFixtures.Lantern, BodyId = 6, Distance = 8, IsLandable = true, Position = Positioned ? Along(8) : null },
        ];

        var bodies = query.SystemNames.Count > 0
            ? all.Where(body => query.SystemNames.Contains(body.SystemName, StringComparer.OrdinalIgnoreCase)).ToList()
            : all;

        return Task.FromResult(new BodySearchResult(query.ReferenceSystem, bodies.Count, bodies));
    }
}
