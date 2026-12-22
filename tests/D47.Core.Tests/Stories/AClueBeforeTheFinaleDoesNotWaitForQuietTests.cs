using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Journal;
using D47.Core.Persona;
using D47.Core.Stories;
using D47.Core.Tests.Persona;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>
/// A clue before the finale is queued once its chapter's last line is said, in supercruise or not and with no quiet asked
/// for, but not in a fight; a finale line waits for quiet and for supercruise to end. A clue not spoken is offered again.
/// </summary>
public sealed class AClueBeforeTheFinaleDoesNotWaitForQuietTests
{
    private static readonly StoryClueDue Clue = new(Id, 0);

    private static readonly StoryClueDue Finale = new(Id, 14, Finale: true);

    private static CalloutContext At(DateTimeOffset now, StatusFlags flags = StatusFlags.Docked, ChatterSaid? last = null) =>
        new(now, false, null, GameStatus.Unknown with { Flags = flags | StatusFlags.InMainShip, ReadAt = now }, NavRoute.None, [], null) { LastChatter = last };

    private static StoryClueCallout Callout(StoryClueDue due, NearbyFight? fight = null) => new(fight ?? new NearbyFight()) { Due = () => due };

    [Fact]
    public void TheMarkerCarriesNoClueText()
    {
        var callout = Callout(Clue);
        callout.VoiceOf = _ => new StoryLineVoice(VoiceRole.Narrator, D47.Core.Messages.MessageStore.Narrator);

        var marker = Assert.Single(callout.Examine(At(Now)));

        Assert.Equal(string.Empty, marker.Text);
        Assert.Equal(VoiceRole.Narrator, marker.Voice);
        Assert.Equal(Clue, StoryClueCallout.Parse(marker.Key));
    }

    [Fact]
    public void AClueIsQueuedInSupercruiseAndAFinaleLineIsNot()
    {
        Assert.Single(Callout(Clue).Examine(At(Now, StatusFlags.Supercruise)));
        Assert.Empty(Callout(Finale).Examine(At(Now, StatusFlags.Supercruise)));
    }

    [Fact]
    public void AClueIsQueuedJustAfterAnUnpromptedLineAndAFinaleLineIsNot()
    {
        var last = new ChatterSaid(Now, TimeSpan.FromMinutes(2));

        Assert.Single(Callout(Clue).Examine(At(Now.AddSeconds(1), last: last)));
        Assert.Empty(Callout(Finale).Examine(At(Now.AddSeconds(1), last: last)));
        Assert.Single(Callout(Finale).Examine(At(Now.AddMinutes(3), last: last)));
    }

    [Fact]
    public void TheEngineQueuesAClueInsideTheQuietAndHoldsTheNextUnpromptedLineAfterIt()
    {
        var first = new Unprompted("first");
        var next = new Unprompted("next");
        var engine = new CalloutEngine(NullLogger<CalloutEngine>.Instance).Add(first).Add(Callout(Clue)).Add(next);

        engine.Tick(At(Now));

        Assert.Equal(["first", StoryClueCallout.Key(Clue)], engine.Drain().Select(line => line.Key));
    }

    [Fact]
    public void AClueWaitsOutAFight()
    {
        var fight = new NearbyFight();
        var callout = Callout(Clue, fight);

        fight.Fold(BeaconFixture.Event("""{ "timestamp":"2026-09-30T12:00:00Z", "event":"UnderAttack", "Target":"You" }"""), Now, priming: false);

        Assert.Empty(callout.Examine(At(Now.AddSeconds(1))));
        Assert.Single(callout.Examine(At(Now + NearbyFight.Holds + TimeSpan.FromSeconds(1))));
    }

    [Fact]
    public void AClueFollowsTheChaptersLastLine()
    {
        var telling = true;
        var callout = Callout(Clue);
        callout.Telling = () => telling;

        Assert.Empty(callout.Examine(At(Now)));
        Assert.Empty(callout.Examine(At(Now.AddSeconds(30))));

        telling = false;

        Assert.Single(callout.Examine(At(Now.AddSeconds(31))));
    }

    [Fact]
    public void ALineThatIsNeverSaidDoesNotHoldTheClueForGood()
    {
        var callout = Callout(Clue);
        callout.Telling = () => true;

        Assert.Empty(callout.Examine(At(Now)));
        Assert.Empty(callout.Examine(At(Now + WakingAfterTheBeat.Longest - TimeSpan.FromSeconds(1))));
        Assert.Single(callout.Examine(At(Now + WakingAfterTheBeat.Longest)));
    }

    [Fact]
    public void AClueOwedASecondTimeWaitsForItsChaptersLastLineAgain()
    {
        StoryClueDue? due = Clue;
        var telling = true;
        var callout = new StoryClueCallout(new NearbyFight()) { Due = () => due, Telling = () => telling };

        Assert.Empty(callout.Examine(At(Now)));
        telling = false;
        Assert.Single(callout.Examine(At(Now.AddSeconds(10))));

        // Given, then owed again after the story is rewound.
        due = null;
        Assert.Empty(callout.Examine(At(Now.AddMinutes(1))));

        due = Clue;
        telling = true;
        Assert.Empty(callout.Examine(At(Now.AddMinutes(30))));
        telling = false;
        Assert.Single(callout.Examine(At(Now.AddMinutes(31))));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AClueStillOwedIsOfferedAgain(bool finale)
    {
        var callout = Callout(finale ? Finale : Clue);

        Assert.Single(callout.Examine(At(Now)));
        Assert.Empty(callout.Examine(At(Now + callout.Retry - TimeSpan.FromSeconds(1))));
        Assert.Single(callout.Examine(At(Now + callout.Retry)));
    }

    private sealed class Unprompted(string key) : ICallout
    {
        public string Id => key;

        public IEnumerable<Announcement> Examine(CalloutContext context) =>
            [new Announcement(key, "A line.") { Chatter = TimeSpan.FromMinutes(2) }];
    }
}
