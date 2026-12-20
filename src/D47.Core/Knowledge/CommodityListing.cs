namespace D47.Core.Knowledge;

/// <summary>One commodity as listed: its galactic average, and what the commodity index knows of it.</summary>
public sealed record CommodityListingRow(MaterialEntry Commodity, int? GalacticAverage, CommodityIndexRow? Index)
{
    public string Name => Commodity.Name;

    public string Category => Commodity.Category ?? string.Empty;

    public int? AverageSell => Index?.AverageSell;

    public int? AverageBuy => Index?.AverageBuy;

    public int? AverageProfit => AverageSell - AverageBuy;

    public int? HighestSell => Index?.HighestSell;

    public int? LowestBuy => Index?.LowestBuy;

    public int? HighestProfit => HighestSell - LowestBuy;
}

/// <summary>The answer to <c>list_commodities</c> as the Commodities page draws it.</summary>
/// <param name="Rows">Every commodity asked for, not one spoken page.</param>
/// <param name="PricesAt">When the station data behind the prices was published; null when the index is missing.</param>
/// <param name="NoIndex">Whether the commodity index could not be fetched.</param>
/// <param name="NoAverages">Whether no opened market gave any commodity a galactic average.</param>
/// <param name="Focus">The symbol of the one commodity asked about by name, for the page to bring into view.</param>
public sealed record CommoditySearchResult(
    IReadOnlyList<CommodityListingRow> Rows,
    DateTimeOffset? PricesAt,
    bool NoIndex,
    bool NoAverages,
    string? Focus = null);

/// <summary>The market commodities, with prices from across the galaxy, filtered and ordered.</summary>
public static class CommodityListing
{
    /// <summary>The order when none is asked for: category, then name.</summary>
    public const string DefaultOrder = "category";

    /// <summary>The <c>order_by</c> values.</summary>
    public static readonly string[] Orders =
    [
        DefaultOrder, "name", "galactic_average", "average_sell", "average_buy", "average_profit", "highest_sell",
        "lowest_buy", "highest_profit",
    ];

    private static readonly Lazy<IReadOnlyList<MaterialEntry>> Listed = new(() =>
    [
        .. MaterialCatalogue.All
            .Where(entry => entry is { Ledger: MaterialLedger.Cargo, Category: not (null or "NonMarketable") })
            .OrderBy(entry => entry.Category, StringComparer.Ordinal)
            .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase),
    ]);

    /// <summary>Every market commodity except rare goods and Limpets, by category, then name.</summary>
    private static IReadOnlyList<MaterialEntry> Commodities => Listed.Value;

    private static IEnumerable<MaterialEntry> Rares =>
        MaterialCatalogue.All.Where(entry => entry.Ledger == MaterialLedger.RareCargo);

    /// <summary>The categories the commodities fall into, in order.</summary>
    public static IReadOnlyList<string> Categories => [.. Commodities.Select(entry => entry.Category!).Distinct()];

    /// <summary>How many commodities <paramref name="category"/> holds; all of them for null.</summary>
    public static int Count(string? category) =>
        category is null ? Commodities.Count : Commodities.Count(entry => entry.Category == category);

    /// <summary>Whether any of <paramref name="markets"/> gives a commodity a galactic average.</summary>
    public static bool AnyGalacticAverage(IReadOnlyList<MarketSnapshot> markets)
    {
        var averages = GalacticAverages(markets);

        return Commodities.Any(entry => averages.ContainsKey(entry.Symbol));
    }

    /// <summary>Whether <paramref name="orderBy"/> sorts best-first by descending value.</summary>
    public static bool DescendingByDefault(string orderBy) =>
        orderBy is "galactic_average" or "average_sell" or "average_profit" or "highest_sell" or "highest_profit";

    /// <summary>
    /// The commodity or rare good a name means, or null. A part of a name means a commodity before it means a rare:
    /// "Onionhead" is the rare, and not the commodity Onionhead Gamma Strain.
    /// </summary>
    public static MaterialEntry? Find(string spoken)
    {
        MaterialEntry[] all = [.. Commodities, .. Rares];

        return Among(all) ?? Among(Commodities) ?? Among([.. Rares]);

        MaterialEntry? Among(IReadOnlyList<MaterialEntry> entries) =>
            Catalogue.Match([.. entries.Select(entry => entry.Name)], spoken) is { } name
                ? entries.First(entry => entry.Name == name)
                : null;
    }

    /// <summary>The commodities and rare goods named most like <paramref name="spoken"/>.</summary>
    public static IReadOnlyList<string> Near(string spoken) =>
        Catalogue.NearSpoken([.. Commodities.Concat(Rares).Select(entry => entry.Name)], spoken);

    /// <summary>
    /// Every commodity, or those of <paramref name="category"/>. One with no value under the chosen order sorts last
    /// whichever way the order runs.
    /// </summary>
    public static IReadOnlyList<CommodityListingRow> List(
        CommodityIndex? index,
        IReadOnlyList<MarketSnapshot> markets,
        string? category,
        string orderBy,
        bool descending)
    {
        var averages = GalacticAverages(markets);

        // Commodities come in category then name order, and every sort below is stable.
        var rows = Commodities
            .Where(entry => category is null || entry.Category == category)
            .Select(entry => new CommodityListingRow(
                entry,
                averages.TryGetValue(entry.Symbol, out var average) ? average : null,
                index?.Find(entry.Symbol)))
            .ToArray();

        if (orderBy is DefaultOrder or "name")
        {
            Func<CommodityListingRow, string> text = orderBy == "name" ? row => row.Name : row => row.Category;

            return descending
                ? [.. rows.OrderByDescending(text, StringComparer.OrdinalIgnoreCase)]
                : [.. rows.OrderBy(text, StringComparer.OrdinalIgnoreCase)];
        }

        Func<CommodityListingRow, int?> price = orderBy switch
        {
            "galactic_average" => row => row.GalacticAverage,
            "average_sell" => row => row.AverageSell,
            "average_buy" => row => row.AverageBuy,
            "average_profit" => row => row.AverageProfit,
            "highest_sell" => row => row.HighestSell,
            "lowest_buy" => row => row.LowestBuy,
            "highest_profit" => row => row.HighestProfit,
            _ => throw new ArgumentOutOfRangeException(nameof(orderBy), orderBy, "Not one of the orders."),
        };

        var known = rows.Where(row => price(row) is not null);

        return
        [
            .. descending ? known.OrderByDescending(price) : known.OrderBy(price),
            .. rows.Where(row => price(row) is null),
        ];
    }

    /// <summary>
    /// Elite's galactic average for each commodity, by symbol, from the newest of <paramref name="markets"/> that has
    /// it.
    /// </summary>
    private static Dictionary<string, int> GalacticAverages(IReadOnlyList<MarketSnapshot> markets)
    {
        var averages = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var quote in markets.OrderByDescending(market => market.UpdatedAt).SelectMany(market => market.Quotes.Values))
        {
            if (quote is { Symbol: { } symbol, MeanPrice: { } average and > 0 })
            {
                averages.TryAdd(symbol, average);
            }
        }

        return averages;
    }
}
