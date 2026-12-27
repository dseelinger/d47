using System.Globalization;
using D47.Core.Journal;

namespace D47.Core.Knowledge;

public enum TradeDirection
{
    /// <summary>To the next grade up, in the same trade line.</summary>
    Up,

    /// <summary>To the next grade down, in the same trade line.</summary>
    Down,

    /// <summary>To the same grade in another line of the same category.</summary>
    Across,
}

/// <summary>
/// One material trader exchange that gives this material: <see cref="Give"/> of <see cref="From"/>, or of
/// any grade-<see cref="FromGrade"/> material in another line of the category when <see cref="From"/> is
/// null, for <see cref="Get"/>.
/// </summary>
public sealed record MaterialTradeIn(TradeDirection Direction, MaterialEntry? From, int FromGrade, int Give, int Get);

/// <summary>Everything the material detail answer says about one material.</summary>
/// <param name="Held">What the Commander holds, or null before the journal's materials snapshot.</param>
/// <param name="Capacity">The most the Commander can hold, or null for a material with no grade.</param>
/// <param name="HowToFarm">One step per line, best first.</param>
public sealed record MaterialDetail(
    MaterialEntry Entry,
    MaterialLedger Ledger,
    string? Category,
    int? Grade,
    int? Held,
    int? Capacity,
    IReadOnlyList<FarmingStep> HowToFarm);

public enum MaterialPlaceKind
{
    Body,
    System,
}

/// <summary>One place a search found a material, with a note such as a share or a population.</summary>
public sealed record MaterialPlace(string Place, string System, string Note, double? Distance, StarPosition? Position);

/// <summary>
/// The places a galaxy search found, nearest or richest first. <see cref="Message"/> says why there are
/// none when a search ran and came back empty or could not run.
/// </summary>
public sealed record MaterialPlaces(
    MaterialPlaceKind Kind,
    string Heading,
    IReadOnlyList<MaterialPlace> Places,
    string? Message)
{
    public static readonly MaterialPlaces None = new(MaterialPlaceKind.Body, string.Empty, [], null);

    /// <summary>The system a clipboard offer should name.</summary>
    public string? FirstSystem => Places.Count > 0 ? Places[0].System : null;
}

public static class MaterialGuide
{
    /// <summary>The detail for a material by symbol or name, or null where the catalogue does not know it.</summary>
    public static MaterialDetail? For(string symbol, CommanderGameState? state)
    {
        if (MaterialCatalogue.Find(symbol) is not { } entry)
        {
            return null;
        }

        int? held = state?.Materials is { SnapshotSeen: true } inventory ? inventory.CountOf(entry.Symbol) : null;
        int? capacity = entry.Grade is { } grade ? MaterialGrades.CapacityOfGrade(grade) : null;

        return new MaterialDetail(
            entry,
            entry.Ledger,
            entry.Category,
            entry.Grade,
            held,
            capacity,
            FarmingAdvice.HowToObtain(entry));
    }

    /// <summary>
    /// The trades that end in this material: up from the grade below, down from the grade above, and
    /// across from another line at the same grade. Empty for a material no trader deals in.
    /// </summary>
    public static IReadOnlyList<MaterialTradeIn> TradesInto(MaterialEntry entry)
    {
        var trades = new List<MaterialTradeIn>();

        if (!entry.IsTradeable || entry.Grade is not { } grade)
        {
            return trades;
        }

        var line = MaterialCatalogue.InLine(entry.Line);

        void Add(TradeDirection direction, int from, bool sameLine)
        {
            if (EngineeringRules.TradeRate(from, grade, sameLine) is not { } exchange)
            {
                return;
            }

            var source = sameLine ? line.FirstOrDefault(material => material.Grade == from) : null;

            if (sameLine && source is null)
            {
                return;
            }

            trades.Add(new MaterialTradeIn(direction, source, from, exchange.Paid, exchange.Received));
        }

        Add(TradeDirection.Up, grade - 1, sameLine: true);
        Add(TradeDirection.Down, grade + 1, sameLine: true);
        Add(TradeDirection.Across, grade, sameLine: false);

        return trades;
    }

    /// <summary>Whether <see cref="NearestAsync"/> has a search for this material.</summary>
    public static bool Searchable(MaterialEntry entry) =>
        string.Equals(entry.Category, "Raw", StringComparison.OrdinalIgnoreCase)
        || EmissionRules.Holding(entry.Symbol) is not null;

    /// <summary>
    /// The nearest places for a raw material (landable bodies, richest first) or a high-grade-emission
    /// material (systems). Makes no request and returns <see cref="MaterialPlaces.None"/> when
    /// <paramref name="galaxy"/> is null. Throws
    /// <see cref="GalaxyUnavailableException"/> when the search fails. Not for a tick.
    /// </summary>
    public static async Task<MaterialPlaces> NearestAsync(
        string symbol,
        CommanderGameState? state,
        IGalaxyService? galaxy,
        CancellationToken cancellationToken,
        string? near = null)
    {
        if (galaxy is null || MaterialCatalogue.Find(symbol) is not { } material)
        {
            return MaterialPlaces.None;
        }

        near ??= state?.Location.StarSystem;

        if (string.Equals(material.Category, "Raw", StringComparison.OrdinalIgnoreCase))
        {
            return await BodiesAsync(galaxy, material, near, cancellationToken).ConfigureAwait(false);
        }

        if (EmissionRules.Holding(material.Symbol) is { } group)
        {
            return await SystemsAsync(galaxy, group, near, cancellationToken).ConfigureAwait(false);
        }

        return MaterialPlaces.None;
    }

    private static MaterialPlaces Said(MaterialPlaceKind kind, string message) => new(kind, string.Empty, [], message);

    private static async Task<MaterialPlaces> BodiesAsync(
        IGalaxyService galaxy,
        MaterialEntry material,
        string? near,
        CancellationToken cancellationToken)
    {
        if (BodyCatalogue.MatchSurfaceMaterial(material.Name) is not { } indexed)
        {
            return Said(
                MaterialPlaceKind.Body,
                $"The body index does not carry {material.Name}, so I cannot search for it — that is a "
                + "gap in the index rather than a shortage in the galaxy.");
        }

        var result = await galaxy
            .FindBodiesAsync(BodyQuery.ForMaterial(near, indexed, maxDistance: 500, size: 20), cancellationToken)
            .ConfigureAwait(false);

        if (result.Bodies.Count == 0)
        {
            return Said(
                MaterialPlaceKind.Body,
                $"No landable body within 500 light years is recorded as carrying {material.Name}.");
        }

        // The index cannot sort or filter on share, so the ranking is over the bodies fetched.
        var ranked = result.Bodies
            .Select(body => (Body: body, Share: body.Materials
                .Where(entry => string.Equals(entry.Name, indexed, StringComparison.OrdinalIgnoreCase))
                .Select(entry => entry.Share)
                .DefaultIfEmpty(0)
                .Max()))
            .OrderByDescending(pair => pair.Share)
            .Take(5)
            .Select(pair => new MaterialPlace(
                pair.Body.Name,
                pair.Body.SystemName,
                pair.Share.ToString("0.0", CultureInfo.InvariantCulture) + "%",
                pair.Body.Distance,
                pair.Body.Position))
            .ToArray();

        return new MaterialPlaces(
            MaterialPlaceKind.Body,
            $"Richest of the {result.Bodies.Count} nearest landable bodies carrying it"
            + (result.Reference is { } reference ? $", from {reference}:" : ":"),
            ranked,
            null);
    }

    /// <summary>The most systems an emission material's answer names.</summary>
    private const int SystemsNamed = 5;

    private static async Task<MaterialPlaces> SystemsAsync(
        IGalaxyService galaxy,
        EmissionGroup group,
        string? near,
        CancellationToken cancellationToken)
    {
        // A confirmed state is checked on the rows, and the service is read until the page is full, so that page holds
        // only the systems named.
        var size = group.States.Count > 0 ? SystemsNamed : 50;

        // The population floor is applied afterwards as well, against what each system reports.
        if (!GalaxyQuery.TryParse(near, EmissionRules.SearchArguments(group), size, out var query, out var failure))
        {
            return Said(MaterialPlaceKind.System, failure);
        }

        var reportAge = EmissionRules.MaxReportAgeHours(group);
        var result = await galaxy
            .SearchAsync(query with { MaxReportAgeHours = reportAge }, cancellationToken)
            .ConfigureAwait(false);

        var populous = result.Systems
            .Where(system => system.Population is { } people && people >= EmissionRules.MinimumPopulation)
            .Take(SystemsNamed)
            .ToList();

        var conditions = EmissionRules.Conditions(group);
        var described =
            string.Join(" or ", group.Allegiances.Select(allegiance => $"{allegiance}-aligned"))
            + (conditions.Count > 1 ? $", controlling faction in {conditions[1]}" : string.Empty)
            + $", over {EmissionRules.MinimumPopulation.ToString("N0", CultureInfo.InvariantCulture)} people"
            + $", {EmissionRules.MinimumBodies} or more bodies"
            + $", the furthest at least {EmissionRules.MinimumFurthestBody.ToString("N0", CultureInfo.InvariantCulture)} ls out"
            + (reportAge is null ? string.Empty : $", in reports from the last {EmissionRules.StateReportAgeDays} days");

        var limit = result.CheckedOnly is { } matches ? GalaxyQuery.SayChecked(matches) + " " : string.Empty;

        if (populous.Count == 0)
        {
            return Said(
                MaterialPlaceKind.System,
                limit.Length > 0
                    ? $"{limit}None of them is {described}."
                    : $"No system within 500 light years is {described}.");
        }

        return new MaterialPlaces(
            MaterialPlaceKind.System,
            $"{limit}Nearest systems reported {described}:",
            [.. populous.Select(system => new MaterialPlace(
                system.Name,
                system.Name,
                system.Population is { } population
                    ? "population " + population.ToString("N0", CultureInfo.InvariantCulture)
                    : string.Empty,
                system.Distance,
                system.Position))],
            null);
    }
}
