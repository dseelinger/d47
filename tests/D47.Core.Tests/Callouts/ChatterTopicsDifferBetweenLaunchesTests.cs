using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Journal;
using Xunit;

namespace D47.Core.Tests.Callouts;

public class ChatterTopicsDifferBetweenLaunchesTests
{
    private static readonly DateTimeOffset T0 = new(3311, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly string[] Removed =
    [
        "a pilot's licence exam",
        "a shift that will not end",
        "a manifest flagged for review",
        "a beacon out of sync",
        "clearances and pad assignments",
        "a delayed pad assignment and a docking request",
        "a customs check and a paperwork snag",
        "a fuel allocation and a queue dispute",
        "a maintenance hold and a curt correction",
        "a beacon check and a pad swap",
        "a telling-off over a sloppy approach",
        "a lost landing slot and a patient apology",
        "a cargo scan and a short argument over a seal",
        "a pad closed for cleaning and a reshuffled queue",
        "a medical flag and a quick all-clear",
        "a noise complaint and a polite reminder",
        "a queue backing up",
        "a pad running late",
        "a pad mix-up",
        "a hold nobody wants",
        "a shift change running behind",
        "a lift stuck between pads",
        "a scanner reading twice",
        "a clearance given to the wrong callsign",
        "a pad light that will not stay green",
        "a schedule nobody can find",
        "a tug late to the apron",
        "a request read back wrong",
        "a cargo manifest",
        "prices at the last stop",
        "a bad landing somebody else made",
        "a rumour going around",
        "food",
        "weather on a planet nobody has been to",
        "a bet",
        "a cousin's wedding",
        "which station has the worst coffee",
        "a rumoured new engine design",
        "an old ship someone used to fly",
        "a game of cards that ran too long",
        "a delivery running late",
        "a manifest that has come up short",
        "a rumour just heard",
        "a bet neither of them has settled",
        "the weather rolling in",
        "a sandwich gone missing",
        "a joke that did not land",
        "a long night of sleeping badly",
        "a price that looks wrong",
        "a song stuck in somebody's head",
        "a spare part nobody can find",
        "a question about the shortest route",
    ];

    private static int FirstVariant(int offset)
    {
        var callout = new NpcChatterCallout(new NearbyFight())
        {
            Interval = TimeSpan.FromMinutes(20),
            Longest = TimeSpan.FromMinutes(20),
            Settle = TimeSpan.Zero,
            VariantOffset = offset,
        };

        CalloutContext At(DateTimeOffset now) =>
            new(now, false, null, GameStatus.Unknown with { Flags = StatusFlags.Docked | StatusFlags.InMainShip }, NavRoute.None, []);

        Assert.Empty(callout.Examine(At(T0)));
        var marker = Assert.Single(callout.Examine(At(T0 + TimeSpan.FromMinutes(21))));

        return marker.Variant!.Value;
    }

    /// <summary>The worn lines <c>NpcChatter</c> tells the model not to write.</summary>
    private static readonly string[] Banned =
    [
        "not my problem", "not my run", "just here for the", "third time this week", "is this shift ever going to end", "I could be wrong",
    ];

    [Fact]
    public void TheSituationListsAreLongAndDistinctAndHoldNoneOfTheRemovedOnes()
    {
        var all = ChatterSituations.All;

        Assert.True(all.Count(situation => situation.Place != ChatterPlace.Controller) >= 300);
        Assert.True(all.Count(situation => situation.Place == ChatterPlace.Controller) >= 100);
        Assert.Equal(all.Count, all.Select(situation => situation.Key).Distinct().Count());
        Assert.Equal(all.Count, all.Select(situation => situation.Text).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Empty(all.Select(situation => situation.Text).Intersect(Removed));
        Assert.DoesNotContain(all, situation => string.IsNullOrWhiteSpace(situation.Text));
        Assert.DoesNotContain(all, situation => Banned.Any(phrase => situation.Text.Contains(phrase, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void NoOffsetLeavesTheFirstExchangeAtVariantZero()
    {
        Assert.Equal(0, FirstVariant(0));
    }

    [Fact]
    public void AnOffsetMovesTheFirstExchangeToADifferentCast()
    {
        Assert.Equal(12345, FirstVariant(12345));

        string Brief(int offset) => NpcChatter.Instruction(NpcChatterKind.Passersby, exchangeIndex: FirstVariant(offset));

        Assert.NotEqual(Brief(0), Brief(12345));
    }

    [Fact]
    public void TheOverusedLinesAreBannedFromPassersbyChatter()
    {
        var text = NpcChatter.Instruction(NpcChatterKind.Passersby);

        Assert.All(Banned, phrase => Assert.Contains(phrase, text, StringComparison.Ordinal));
    }
}
