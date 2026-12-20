using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Knowledge;

/// <summary>
/// The markets the Commander has stood in themselves — read from the file the game writes,
/// kept in one beside the executable, and preferred over a report when they are newer.
/// </summary>
public class MarketBookTests
{
    private const string Root = @"C:\d47-test";

    private readonly MemoryFileSystem _files = new();

    private const string Board =
        """
        {
          "timestamp": "2026-08-19T10:00:00Z",
          "event": "Market",
          "MarketID": 128016640,
          "StationName": "Walz Depot",
          "StationType": "Coriolis",
          "StarSystem": "Sol",
          "Items": [
            {"id":1,"Name":"$gold_name;","Name_Localised":"Gold","BuyPrice":9400,"SellPrice":9300,
             "Stock":13148,"Demand":1,"Rare":false},
            {"id":2,"Name":"$painite_name;","BuyPrice":0,"SellPrice":52282,"Stock":0,"Demand":1200,"Rare":false}
          ]
        }
        """;

    private MarketBook Book() =>
        new(Path.Combine(Root, "data", "markets.json"), _files, NullLogger.Instance);

    [Fact]
    public void TheCommandersOwnBoardIsReadWithItsPricesAndItsPosition()
    {
        _files.WriteText(Path.Combine(Root, MarketReader.MarketFile), Board);

        var book = Book();
        var reader = new MarketReader(Root, book, _files, NullLogger.Instance);

        Assert.True(reader.Poll(new StarPosition(0, 0, 0)));

        var market = Assert.Single(book.Markets);

        Assert.Equal("Walz Depot", market.Station);
        Assert.Equal("Sol", market.System);
        Assert.Equal(PriceSource.Seen, market.Source);
        Assert.Equal(9_400, market.Quote("Gold")?.BuyPrice);
        Assert.Equal(13_148, market.Quote("Gold")?.Supply);

        // Elite calls supply "Stock" in this file and the index calls it "supply".
        Assert.Equal(1_200, market.Quote("Painite")?.Demand);

        // No _Localised on the second row, so the symbol is folded and cased rather than spoken as
        // "$painite_name;".
        Assert.Equal(52_282, market.Quote("Painite")?.SellPrice);

        // Nothing changed on disk, so nothing is filed again.
        Assert.False(reader.Poll(new StarPosition(0, 0, 0)));
    }

    [Fact]
    public void AMarketReadWithoutAPositionIsNotFiled()
    {
        // Market.json names the station and the system and stops.
        _files.WriteText(Path.Combine(Root, MarketReader.MarketFile), Board);

        var book = Book();
        var reader = new MarketReader(Root, book, _files, NullLogger.Instance);

        Assert.False(reader.Poll(position: null));
        Assert.Empty(book.Markets);
    }

    [Fact]
    public void TheBookSurvivesARestart()
    {
        _files.WriteText(Path.Combine(Root, MarketReader.MarketFile), Board);

        var written = Book();

        new MarketReader(Root, written, _files, NullLogger.Instance).Poll(new StarPosition(1, 2, 3));

        var read = Book();
        read.Load();

        var market = Assert.Single(read.Markets);

        Assert.Equal("Walz Depot", market.Station);
        Assert.Equal(1, market.X);
        Assert.Equal(3, market.Z);
        Assert.Equal(9_400, market.Quote("Gold")?.BuyPrice);
        Assert.Equal(PriceSource.Seen, market.Source);
    }

    [Fact]
    public void AnOlderReadingNeverReplacesANewerOne()
    {
        var book = Book();

        var newer = new MarketSnapshot
        {
            Station = "Walz Depot",
            System = "Sol",
            UpdatedAt = new DateTimeOffset(2026, 8, 19, 0, 0, 0, TimeSpan.Zero),
            Quotes = new Dictionary<string, MarketQuote>(StringComparer.OrdinalIgnoreCase)
            {
                ["Gold"] = new("Gold") { SellPrice = 9_300 },
            },
        };

        Assert.True(book.Remember(newer));
        Assert.False(book.Remember(newer with { UpdatedAt = newer.UpdatedAt?.AddDays(-1) }));
        Assert.Equal(9_300, Assert.Single(book.Markets).Quote("Gold")?.SellPrice);
    }

    [Fact]
    public void TheBookIsBoundedAndDropsTheOldestFirst()
    {
        // A market is a few hundred priced rows and the file is meant to stay readable.
        var book = Book();

        for (var index = 0; index <= MarketBook.Capacity; index++)
        {
            book.Remember(new MarketSnapshot
            {
                Station = $"Station {index}",
                System = $"System {index}",
                UpdatedAt = new DateTimeOffset(2026, 8, 19, 0, 0, 0, TimeSpan.Zero).AddMinutes(index),
                Quotes = new Dictionary<string, MarketQuote>(StringComparer.OrdinalIgnoreCase)
                {
                    ["Gold"] = new("Gold") { SellPrice = 9_300 },
                },
            });
        }

        Assert.Equal(MarketBook.Capacity, book.Markets.Count);
        Assert.Equal($"Station {MarketBook.Capacity}", book.Markets[0].Station);
        Assert.Null(book.At("System 0", "Station 0"));
    }

    /// <summary>The same board as Elite writes it, with its averages; 0 is a commodity with none.</summary>
    private const string BoardWithAverages =
        """
        {
          "StationName": "Walz Depot",
          "StarSystem": "Sol",
          "Items": [
            {"id":1,"Name":"$gold_name;","Name_Localised":"Gold","BuyPrice":9400,"SellPrice":9300,"MeanPrice":47609,
             "Stock":13148,"Demand":1},
            {"id":2,"Name":"$lowtemperaturediamond_name;","Name_Localised":"Low Temp. Diamonds","BuyPrice":0,
             "SellPrice":100000,"MeanPrice":96438,"Stock":0,"Demand":9},
            {"id":3,"Name":"$painite_name;","Name_Localised":"Painite","BuyPrice":0,"SellPrice":52282,"MeanPrice":0,
             "Stock":0,"Demand":1200}
          ]
        }
        """;

    [Fact]
    public void TheGalacticAverageIsReadAndSurvivesARestart()
    {
        _files.WriteText(Path.Combine(Root, MarketReader.MarketFile), BoardWithAverages);

        var written = Book();

        new MarketReader(Root, written, _files, NullLogger.Instance).Poll(new StarPosition(0, 0, 0));

        var read = Book();
        read.Load();

        foreach (var book in new[] { written, read })
        {
            var market = Assert.Single(book.Markets);

            Assert.Equal(47_609, market.Quote("Gold")?.MeanPrice);
            Assert.Equal("gold", market.Quote("Gold")?.Symbol);
            Assert.Null(market.Quote("Painite")?.MeanPrice);

            // Elite's name for this one is not the catalogue's, so it is joined by symbol.
            Assert.Equal(
                96_438,
                CommodityListing.List(null, book.Markets, "Minerals", "name", descending: false)
                    .Single(row => row.Name == "Low Temperature Diamonds").GalacticAverage);
        }
    }

    [Fact]
    public void ABookWrittenBeforeAveragesLoadsWithoutThem()
    {
        _files.WriteText(
            Path.Combine(Root, "data", "markets.json"),
            """
            {"markets":[{"station":"Walz Depot","system":"Sol","x":0,"y":0,"z":0,"largePad":true,
             "seen":"2026-08-19T10:00:00+00:00",
             "quotes":[{"commodity":"Gold","buy":9400,"sell":9300,"supply":13148,"demand":1}]}]}
            """);

        var book = Book();
        book.Load();

        var gold = Assert.Single(book.Markets).Quote("Gold");

        Assert.Equal(9_400, gold?.BuyPrice);
        Assert.Null(gold?.MeanPrice);
        Assert.Null(gold?.Symbol);
    }

    [Fact]
    public void TheSameReadingReplacesOneSavedWithoutAveragesOnce()
    {
        var bare = Seen(null);
        var averaged = Seen(47_609);
        var book = Book();

        Assert.True(book.Remember(bare));
        Assert.False(book.Remember(bare));
        Assert.True(book.Remember(averaged));
        Assert.Equal(47_609, Assert.Single(book.Markets).Quote("Gold")?.MeanPrice);

        Assert.False(book.Remember(averaged));
        Assert.False(book.Remember(bare));
        Assert.Equal(47_609, Assert.Single(book.Markets).Quote("Gold")?.MeanPrice);

        static MarketSnapshot Seen(int? average) => new()
        {
            Station = "Walz Depot",
            System = "Sol",
            UpdatedAt = new DateTimeOffset(2026, 8, 19, 0, 0, 0, TimeSpan.Zero),
            Quotes = new Dictionary<string, MarketQuote>(StringComparer.OrdinalIgnoreCase)
            {
                ["Gold"] = new("Gold") { Symbol = "gold", SellPrice = 9_300, MeanPrice = average },
            },
        };
    }
}
