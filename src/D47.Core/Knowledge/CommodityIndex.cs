using System.Globalization;

namespace D47.Core.Knowledge;

/// <summary>
/// One commodity's published prices across the galaxy, in credits a tonne; a null price has no station behind it. A
/// sell price is what a station pays, a buy price what it charges.
/// </summary>
public sealed record CommodityIndexRow(string Symbol, int? AverageSell, int? HighestSell, int? AverageBuy, int? LowestBuy);

/// <summary>The commodity price index, <c>commodities.tsv</c>, parsed from its text.</summary>
public sealed class CommodityIndex
{
    public const string Header = "symbol\tavg_sell\tmax_sell\tsell_stations\tavg_buy\tmin_buy\tbuy_stations";

    private const string PricesLine = "# dump ";

    private readonly Dictionary<string, CommodityIndexRow> _rows;

    private CommodityIndex(DateTimeOffset? pricesAt, Dictionary<string, CommodityIndexRow> rows)
    {
        PricesAt = pricesAt;
        _rows = rows;
    }

    /// <summary>When the station data the prices were taken from was published.</summary>
    public DateTimeOffset? PricesAt { get; }

    public IReadOnlyCollection<CommodityIndexRow> Rows => _rows.Values;

    public CommodityIndexRow? Find(string symbol) => _rows.GetValueOrDefault(symbol);

    /// <summary>Parses the file's text; null when the header line is missing.</summary>
    public static CommodityIndex? Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        DateTimeOffset? pricesAt = null;
        Dictionary<string, CommodityIndexRow>? rows = null;

        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');

            if (rows is null)
            {
                if (line.StartsWith(PricesLine, StringComparison.Ordinal))
                {
                    pricesAt = Time(line[PricesLine.Length..]);
                }
                else if (line == Header)
                {
                    rows = new Dictionary<string, CommodityIndexRow>(StringComparer.OrdinalIgnoreCase);
                }
                else if (line.Length > 0 && !line.StartsWith('#'))
                {
                    return null;
                }

                continue;
            }

            var fields = line.Split('\t');

            if (fields.Length != 7 || fields[0].Length == 0)
            {
                continue;
            }

            rows[fields[0]] = new CommodityIndexRow(
                fields[0],
                Number(fields[1]),
                Number(fields[2]),
                Number(fields[4]),
                Number(fields[5]));
        }

        return rows is null ? null : new CommodityIndex(pricesAt, rows);
    }

    private static int? Number(string field) =>
        int.TryParse(field, NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : null;

    private static DateTimeOffset? Time(string field) =>
        DateTimeOffset.TryParse(field, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var value)
            ? value.ToUniversalTime()
            : null;
}
