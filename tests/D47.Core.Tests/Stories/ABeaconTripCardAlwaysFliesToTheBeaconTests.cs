using D47.Core.Stories;
using D47.Core.Tests.Conversation;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>A card with <c>beaconTrip</c> opens with the trip to a beacon even when an earlier story recorded a scan.</summary>
public sealed class ABeaconTripCardAlwaysFliesToTheBeaconTests
{
    private static Story OnRecord() => new()
    {
        Id = Other.Id,
        Title = Other.Title,
        PublicLayer = Other.Describe(),
        ClueCount = StoryPacing.OneYear.Clues,
        State = StoryState.Finished,
        PickedAt = Now.AddDays(-200),
        BeaconScanAt = Now.AddDays(-199),
        BeaconSystems = [BeaconAddress],
        StoppedAt = Now.AddDays(-1),
    };

    private static StoryFixtures Fixtures(StoryCard card) => new(
        new RoundScriptedLlmProvider(
        [
            RoundScriptedLlmProvider.Saying(Lines()),
            RoundScriptedLlmProvider.Saying(NothingObjected),
        ]),
        Paced(StoryPacing.ThreeMonths),
        card);

    [Fact]
    public async Task TheFlagMakesTheStoryFlyWithAScanOnRecord()
    {
        var card = Card with { BeaconTrip = true };
        using var fixtures = Fixtures(card);
        fixtures.Stories.Save("F1", OnRecord());

        Assert.False(fixtures.Director.Remembers("F1", card));
        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));

        var story = fixtures.Stories.Current("F1")!;

        Assert.Null(story.BeaconScanAt);
        Assert.Equal(0, story.BeaconsRemembered);
        Assert.False(fixtures.Asks[0].Story!.Remembered);
        Assert.NotNull(fixtures.Asks[0].Story!.Beacon);
    }

    [Fact]
    public async Task TheSameStoryWithoutTheFlagOpensRemembered()
    {
        using var fixtures = Fixtures(Card);
        fixtures.Stories.Save("F1", OnRecord());

        Assert.True(fixtures.Director.Remembers("F1", Card));
        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));

        Assert.Equal(Now, fixtures.Stories.Current("F1")!.BeaconScanAt);
    }

    [Fact]
    public void ACardWithoutTheFieldLoadsWithoutTheFlag()
    {
        Assert.False(Card.BeaconTrip);
    }

    [Fact]
    public void ABeaconTripOnAShortStoryIsAFault()
    {
        var card = Card with { BeaconTrip = true };
        var secret = Paced(StoryPacing.TwoWeeks);

        Assert.DoesNotContain(StoryCatalog.Faults(card, Secret), fault => fault.Contains("beaconTrip", StringComparison.Ordinal));
        Assert.Contains(StoryCatalog.Faults(card, secret), fault => fault.Contains("beaconTrip", StringComparison.Ordinal));
        Assert.DoesNotContain(
            StoryCatalog.Faults(card with { BeaconTrip = false }, secret),
            fault => fault.Contains("beaconTrip", StringComparison.Ordinal));
    }
}
