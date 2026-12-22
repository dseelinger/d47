using System.Text.Json;
using D47.Core.Goals;
using D47.Core.Journal;
using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Goals;

/// <summary>What every arc is worth right now.</summary>
public class GoalEvaluatorTests
{
    private static readonly DateTimeOffset Now = new(3311, 6, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset Long = Now.AddDays(-400);

    [Fact]
    public void LiveStateIsPreferredToTheMine()
    {
        var state = State(Event("Rank", "\"Combat\":6"));
        var mine = Mine(new GoalMark { Key = "rank.combat", Have = 2, AsOf = Long, Started = Long });

        var standing = Evaluate("rank.combat", state, mine);

        Assert.Equal(6, standing.Have);
        Assert.Equal(GoalSource.Live, standing.Source);

        // The start still comes from the mine, because live state cannot know it.
        Assert.Equal(Long, standing.Started);
    }

    [Fact]
    public void WithoutLiveStateTheMinedFigureStandsAndSaysWhenItWasTrue()
    {
        var standing = Evaluate(
            "rank.combat",
            null,
            Mine(new GoalMark { Key = "rank.combat", Have = 2, AsOf = Long, Started = Long }));

        Assert.Equal(2, standing.Have);
        Assert.Equal(GoalSource.Mined, standing.Source);
        Assert.Equal(Long, standing.AsOf);
        Assert.Contains("as of", standing.Describe(Now), StringComparison.Ordinal);
    }

    /// <summary>Item 2's whole sentence, as one assertion.</summary>
    [Fact]
    public void NothingKnownIsNotNothingAchieved()
    {
        var standing = Evaluate(GoalCatalogue.Engineers, null, null);

        Assert.Null(standing.Have);
        Assert.Equal(GoalSource.Unknown, standing.Source);
        Assert.Null(standing.Fraction);
        Assert.Contains("cannot say", standing.Describe(Now), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("0 of", standing.Describe(Now), StringComparison.Ordinal);
    }

    [Fact]
    public void EliteIsNamedButNotYetDone()
    {
        var standing = Evaluate("rank.trade", State(Event("Rank", "\"Trade\":8")), null);

        Assert.False(standing.IsDone);
        Assert.Contains("Elite", standing.Describe(Now), StringComparison.Ordinal);
    }

    [Fact]
    public void ACareerGoalIsDoneAtEliteVRatherThanElite()
    {
        var standing = Evaluate("rank.trade", State(Event("Rank", "\"Trade\":13")), null);

        Assert.True(standing.IsDone);
        Assert.Contains("Elite V", standing.Note, StringComparison.Ordinal);
    }

    [Fact]
    public void ANavyGoalIsDoneAtTheTopOfItsOwnLadder()
    {
        var standing = Evaluate("rank.empire", State(Event("Promotion", "\"Empire\":14")), null);

        Assert.True(standing.IsDone);
    }

    [Fact]
    public void UnlockedEngineersAreCountedAgainstTheDirectory()
    {
        var state = State(Event(
            "EngineerProgress",
            "\"Engineers\":[{\"Engineer\":\"A\",\"EngineerID\":1,\"Progress\":\"Unlocked\"},"
            + "{\"Engineer\":\"B\",\"EngineerID\":2,\"Progress\":\"Invited\"}]"));

        var standing = Evaluate(GoalCatalogue.Engineers, state, null);

        Assert.Equal(1, standing.Have);
        Assert.Equal(D47.Core.Knowledge.EngineerDirectory.All.Count, standing.Need);
        Assert.Equal(GoalSource.Live, standing.Source);
    }

    /// <summary>
    /// The fleet snapshot is taken at a shipyard and does not list the hull the Commander arrived in,
    /// so counting only the snapshot loses one hull for as long as they are sitting in it.
    /// </summary>
    [Fact]
    public void TheHullBeingFlownCountsTowardsTheCollection()
    {
        var state = State(
            Event("StoredShips", "\"ShipsHere\":[{\"ShipID\":1,\"ShipType\":\"adder\",\"StarSystem\":\"Sol\"}],\"ShipsRemote\":[]"),
            Event("Loadout", "\"Ship\":\"krait_mkii\",\"ShipID\":2"));

        Assert.Equal(2, Evaluate(GoalCatalogue.Ships, state, null).Have);
    }

    [Fact]
    public void HullsTheJournalNamesInEitherFormEachCountOnce()
    {
        var state = State(
            Event(
                "StoredShips",
                "\"ShipsHere\":["
                + "{\"ShipID\":1,\"ShipType\":\"type6\",\"ShipType_Localised\":\"Type-6 Transporter\",\"StarSystem\":\"Sol\"},"
                + "{\"ShipID\":2,\"ShipType\":\"empire_explorer\",\"ShipType_Localised\":\"Asp Explorer\",\"StarSystem\":\"Sol\"},"
                + "{\"ShipID\":3,\"ShipType\":\"eagle\",\"StarSystem\":\"Sol\"},"
                + "{\"ShipID\":4,\"ShipType\":\"type6\",\"ShipType_Localised\":\"Type-6 Transporter\",\"StarSystem\":\"Sol\"}],"
                + "\"ShipsRemote\":[]"));

        Assert.Equal(3, Evaluate(GoalCatalogue.Ships, state, null).Have);
    }

    [Fact]
    public void TheHullBeingFlownIsNotCountedTwiceWhenTheFleetHoldsAnother()
    {
        var state = State(
            Event(
                "StoredShips",
                "\"ShipsHere\":[{\"ShipID\":1,\"ShipType\":\"type6\",\"ShipType_Localised\":\"Type-6 Transporter\",\"StarSystem\":\"Sol\"}],\"ShipsRemote\":[]"),
            Event("Loadout", "\"Ship\":\"type6\",\"ShipID\":2"));

        Assert.Equal(1, Evaluate(GoalCatalogue.Ships, state, null).Have);
    }

    [Fact]
    public void AgeIsMeasuredFromTheStartAndReadsInTheUnitThatFits()
    {
        var standing = Evaluate(
            "rank.combat",
            null,
            Mine(new GoalMark { Key = "rank.combat", Have = 2, AsOf = Now, Started = Now.AddDays(-45) }));

        Assert.Equal(45, standing.Age(Now)?.Days);
        Assert.Contains("6 weeks", standing.Describe(Now), StringComparison.Ordinal);
    }

    /// <summary>
    /// PowerplayRank is why the arc is worth having live: it is the only event between two startup
    /// snapshots that says the ladder moved.
    /// </summary>
    [Fact]
    public void APowerplayPromotionMovesTheFigureWithoutAFreshSnapshot()
    {
        var state = State(
            Event("Powerplay", "\"Power\":\"Li Yong-Rui\",\"Rank\":8,\"Merits\":45263"),
            Event("PowerplayRank", "\"Power\":\"Li Yong-Rui\",\"Rank\":9"));

        var standing = Evaluate(GoalCatalogue.Powerplay, state, null);

        Assert.Equal(9, standing.Have);
        Assert.Equal(GoalCatalogue.PowerplayTop, standing.Need);
        Assert.Equal(GoalSource.Live, standing.Source);
        Assert.Contains("Li Yong-Rui", standing.Note, StringComparison.Ordinal);
    }

    [Fact]
    public void DefectingStartsThePowerplayLadderAgainUnderTheNewPower()
    {
        var state = State(
            Event("Powerplay", "\"Power\":\"Li Yong-Rui\",\"Rank\":8"),
            Event("PowerplayDefect", "\"FromPower\":\"Li Yong-Rui\",\"ToPower\":\"Denton Patreus\""));

        var standing = Evaluate(GoalCatalogue.Powerplay, state, null);

        Assert.Equal(0, standing.Have);
        Assert.Contains("Denton Patreus", standing.Note, StringComparison.Ordinal);
    }

    [Fact]
    public void ACommanderWithoutACobraMkIvNeedsTheOtherHulls()
    {
        var standing = Evaluate(GoalCatalogue.Ships, FleetOf(Obtainable()), null);

        Assert.Equal(EliteSpecifications.Ships.Count - 1, standing.Need);
        Assert.Equal(standing.Need, standing.Have);
        Assert.True(standing.IsDone);
    }

    [Fact]
    public void ACobraMkIvCountsWhenTheCommanderOwnsOne()
    {
        var standing = Evaluate(GoalCatalogue.Ships, FleetOf([.. Obtainable(), "cobramkiv"]), null);

        Assert.Equal(EliteSpecifications.Ships.Count, standing.Need);
        Assert.Equal(standing.Need, standing.Have);
        Assert.True(standing.IsDone);
    }

    [Fact]
    public void AHullOutsideTheShipTableDoesNotCountTowardsTheCollection()
    {
        var standing = Evaluate(GoalCatalogue.Ships, FleetOf(["adder", "notinthetable"]), null);

        Assert.Equal(1, standing.Have);
    }

    [Fact]
    public void TheMinedCollectionNeedsOnlyTheHullsACommanderCanObtain()
    {
        var standing = Evaluate(GoalCatalogue.Ships, null, Mine(new GoalMark { Key = GoalCatalogue.Ships, Have = 12 }));

        Assert.Equal(EliteSpecifications.Ships.Count - 1, standing.Need);
    }

    private static string[] Obtainable() =>
        [.. EliteSpecifications.Ships.Where(ship => ship.Requirement != "early-adoption").Select(ship => ship.Symbol)];

    private static CommanderGameState FleetOf(IEnumerable<string> hulls) =>
        State(Event(
            "StoredShips",
            "\"ShipsHere\":[" + string.Join(",", hulls.Select((hull, id) =>
                $"{{\"ShipID\":{id},\"ShipType\":\"{hull}\",\"StarSystem\":\"Sol\"}}")) + "],\"ShipsRemote\":[]"));

    private static GoalStanding Evaluate(string key, CommanderGameState? state, GoalMine? mine) =>
        GoalEvaluator.Evaluate(GoalCatalogue.Find(key)!, state, mine);

    private static GoalMine Mine(params GoalMark[] marks) =>
        new() { FrontierId = "F1", MinedAt = Now, Journals = 900, From = Long, To = Now, Marks = marks };

    private static CommanderGameState State(params JournalEvent[] events)
    {
        var state = new CommanderGameState(new CommanderIdentity("F1", "Jameson"));

        foreach (var journalEvent in events)
        {
            state.Apply(journalEvent);
        }

        return state;
    }

    private static JournalEvent Event(string kind, string fields)
    {
        var text = $"{{ \"timestamp\":\"{Now.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}\", \"event\":\"{kind}\", {fields} }}";

        return new JournalEvent(Now, kind, JsonDocument.Parse(text).RootElement);
    }

    [Theory]
    [InlineData("Now: refuel a stranded pilot.")]
    [InlineData("Now: refuel a stranded pilot")]
    public void ANoteIsSaidWithOnePeriod(string note)
    {
        var standing = new GoalStanding
        {
            Arc = new GoalArc { Key = "story.test", Name = "Test story", Done = "Its last chapter is finished.", Kind = GoalKind.Story, Unit = "clues" },
            Source = GoalSource.Live,
            Note = note,
        };

        Assert.Equal("Test story: Now: refuel a stranded pilot.", standing.Describe(Now));
    }
}
