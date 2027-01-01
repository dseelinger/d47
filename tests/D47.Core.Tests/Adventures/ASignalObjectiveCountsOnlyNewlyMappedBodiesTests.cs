using D47.Core.Adventures;
using D47.Core.Journal;
using Xunit;
using static D47.Core.Tests.Adventures.AdventureFixtures;

namespace D47.Core.Tests.Adventures;

public class ASignalObjectiveCountsOnlyNewlyMappedBodiesTests
{
    private static readonly AdventureTrigger TwoBodies = new() { Kind = TriggerKind.Signal, Count = 2 };

    private static JournalEvent Mapped(int body, int minute) =>
        Event($$"""{ "timestamp":"{{Stamp(Accepted.AddMinutes(minute))}}", "event":"SAAScanComplete", "SystemAddress":{{Lantern}}, "BodyID":{{body}}, "ProbesUsed":5, "EfficiencyTarget":6 }""");

    private static JournalEvent Signals(int body, int minute) =>
        Event($$"""{ "timestamp":"{{Stamp(Accepted.AddMinutes(minute))}}", "event":"SAASignalsFound", "SystemAddress":{{Lantern}}, "BodyID":{{body}}, "Signals":[{ "Type":"$SAA_SignalType_Biological;", "Count":2 }] }""");

    /// <summary>The signal objective becomes current at the arrival in the Lantern, ten minutes after acceptance.</summary>
    private static AdventureStanding Fold(params JournalEvent[] events) =>
        events.Append(Jump(Lantern, Accepted.AddMinutes(10)))
            .OrderBy(happened => happened.Timestamp)
            .Aggregate(
                AdventureFold.Start(LanternRoute(Accepted) with
                {
                    Beats = [Beat("The Lantern", "setup", ToLantern, "Scoop here."), Beat("The Count", "catalyst", TwoBodies, "Done.")],
                }),
                AdventureFold.Apply);

    [Fact]
    public void ABodyMappedWhileTheObjectiveIsCurrentCounts()
    {
        Assert.Equal(1, Fold(Mapped(4, 11), Signals(4, 11)).Counted);
        Assert.True(Fold(Mapped(4, 11), Signals(4, 11), Mapped(5, 12), Signals(5, 12)).IsDone);
    }

    [Fact]
    public void SignalsOfABodyNotSeenMappedCountNothing() =>
        Assert.Equal(0, Fold(Signals(4, 11), Signals(5, 11)).Counted);

    [Fact]
    public void SignalsRepeatedForABodyMappedBeforeTheObjectiveCountNothing() =>
        Assert.Equal(0, Fold(Mapped(4, 5), Signals(4, 5), Mapped(5, 6), Signals(5, 6), Signals(4, 20), Signals(5, 20)).Counted);

    [Fact]
    public void ABodyCountsOnceHoweverOftenItsSignalsOrMappingRepeat() =>
        Assert.Equal(1, Fold(Mapped(4, 11), Signals(4, 11), Signals(4, 20), Mapped(4, 21), Signals(4, 21)).Counted);

    [Fact]
    public void ABodyMappedEarlierCountsWhenItIsMappedAgain() =>
        Assert.Equal(1, Fold(Mapped(4, 5), Signals(4, 5), Signals(4, 11), Mapped(4, 12), Signals(4, 12)).Counted);
}
