using System.Text.Json;
using D47.Core.Callouts;
using D47.Core.Journal;
using D47.Core.Knowledge;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Callouts;

/// <summary>The material trader reminder.</summary>
public class ATraderWorthVisitingIsSaidOnDockingTests
{
    private const long Market = 128000001;

    private static JournalEvent Event(object payload)
    {
        Assert.True(JournalEvent.TryParse(JsonSerializer.Serialize(payload), NullLogger.Instance, out var parsed));
        return parsed!;
    }

    private static JournalEvent Docked(bool trader = true, string kind = "Docked") =>
        Event(new
        {
            timestamp = "2026-12-22T17:00:00Z",
            @event = kind,
            StationName = "Fixture Port",
            MarketID = Market,
            StationServices = trader ? new[] { "dock", "materialtrader" } : ["dock", "refuel"],
        });

    /// <summary>A Commander with these material counts, by journal symbol.</summary>
    private static CommanderGameState Commander(params (string Symbol, int Count)[] materials)
    {
        object[] In(string category) =>
        [
            .. materials
                .Where(material => MaterialCatalogue.Find(material.Symbol)!.Category == category)
                .Select(material => new { Name = material.Symbol, material.Count }),
        ];

        var store = new GameStateStore();

        store.Apply(Event(new
        {
            timestamp = "2026-12-22T16:00:00Z",
            @event = "Commander",
            FID = "F1",
            Name = "Fixture",
        }));
        store.Apply(Event(new
        {
            timestamp = "2026-12-22T16:00:01Z",
            @event = "Materials",
            Raw = In("Raw"),
            Manufactured = In("Manufactured"),
            Encoded = In("Encoded"),
        }));

        return store.Active!;
    }

    private static IReadOnlyList<Announcement> Said(
        string? trader, CommanderGameState state, JournalEvent? journalEvent = null, bool priming = false) =>
        [
            .. new MaterialTraderCallout { TraderType = id => id == Market ? trader : null }.Examine(
                new CalloutContext(
                    DateTimeOffset.UnixEpoch, priming, state, GameStatus.Unknown, NavRoute.None, [journalEvent ?? Docked()])),
        ];

    /// <summary>Every tradeable Raw material of these grades at its cap, except those named.</summary>
    private static (string Symbol, int Count)[] FullRaw(int highestGrade, params (string Symbol, int Count)[] except) =>
    [
        .. MaterialCatalogue.All
            .Where(entry => entry is { IsTradeable: true, Category: "Raw" }
                && entry.Grade <= highestGrade
                && except.All(named => named.Symbol != entry.Symbol))
            .Select(entry => (entry.Symbol, MaterialGrades.CapacityOf(entry.Symbol)!.Value)),
        .. except,
    ];

    [Fact]
    public void ATradeInTheSameLineCounts()
    {
        var said = Assert.Single(Said("Raw", Commander(("vanadium", 1))));

        Assert.Equal("You can trade materials down for more here. Visit the material trader.", said.Text);
        Assert.Equal(TimeSpan.FromMinutes(20), said.Cooldown);
    }

    /// <summary>Two grades down in another line returns three units for two.</summary>
    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    public void ATradeInAnotherLineCountsWhenOneExchangeCanBePaidFor(int niobium, int times)
    {
        // Only phosphorus (grade 1) and chromium (grade 2) have room, both in a line niobium is not in.
        var state = Commander(FullRaw(2, ("phosphorus", 0), ("chromium", 0), ("niobium", niobium)));

        Assert.Equal(times, Said("Raw", state).Count);
    }

    /// <summary>One grade down in another line returns one unit for two.</summary>
    [Fact]
    public void OneGradeDownInAnotherLineDoesNotCount() =>
        Assert.Empty(Said("Raw", Commander(FullRaw(2, ("phosphorus", 0), ("chromium", 0)))));

    [Fact]
    public void NothingIsSaidWhenEveryLowerGradeIsFull() =>
        Assert.Empty(Said("Raw", Commander(FullRaw(5))));

    [Theory]
    [InlineData(297, 1)]
    [InlineData(298, 0)]
    public void TheUnitsReceivedHaveToFitUnderTheCap(int carbon, int times)
    {
        // Vanadium, the grade above carbon in its line, is the only material to pay with.
        var state = Commander(FullRaw(1, ("carbon", carbon), ("vanadium", 250)));

        Assert.Equal(times, Said("Raw", state).Count);
    }

    [Fact]
    public void ATraderOfAnotherKindIsNotMentioned() =>
        Assert.Empty(Said("Encoded", Commander(("vanadium", 100))));

    [Fact]
    public void AnUnknownKindOfTraderNeedsATradeInEveryCategory()
    {
        (string, int)[] two = [("vanadium", 10), ("scanarchives", 10)];
        var manufactured = MaterialCatalogue.All.First(
            entry => entry is { IsTradeable: true, Category: "Manufactured", Grade: 2 });

        Assert.Empty(Said(null, Commander(two)));
        Assert.Single(Said(null, Commander([.. two, (manufactured.Symbol, 10)])));
    }

    [Fact]
    public void AStationWithNoTraderIsNotMentioned() =>
        Assert.Empty(Said("Raw", Commander(("vanadium", 100)), Docked(trader: false)));

    [Fact]
    public void LoadingTheGameAlreadyDockedSaysNothing() =>
        Assert.Empty(Said("Raw", Commander(("vanadium", 100)), Docked(kind: "Location")));

    [Fact]
    public void NothingIsSaidWhilePriming() =>
        Assert.Empty(Said("Raw", Commander(("vanadium", 100)), priming: true));
}
