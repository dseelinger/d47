using D47.Core.Adventures;
using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Journal;
using D47.Core.Storage;
using D47.Core.Stories;
using D47.Core.Tests.Adventures;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.Core.Tests.Adventures.AdventureFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>A chapter's later objectives say what ship they need, and nothing else about themselves.</summary>
public sealed class AShipClueSaysWhatALaterObjectiveNeedsTests
{
    private const string FightAfterLantern = "Bring a ship that can fight: you need it after Ossen's Lantern.";

    private static readonly AdventureTrigger Bounty = new() { Kind = TriggerKind.Bounty, Count = 7 };
    private static readonly AdventureTrigger Map = new() { Kind = TriggerKind.Map, Count = 2 };
    private static readonly AdventureTrigger ToHome = new() { Kind = TriggerKind.Arrive, SystemAddress = Home, System = "Tavell's Reach" };

    private static AdventureTrigger Mission(string family) => new() { Kind = TriggerKind.Mission, MissionFamily = family, Count = 2 };

    private static AdventureTrigger Happens(string name) => new() { Kind = TriggerKind.Event, Event = name, Count = 1, Task = "do it" };

    private static Adventure Chapter(params AdventureTrigger[] triggers) => LanternRoute(Accepted) with
    {
        StoryId = "a-stock-story",
        Beats = [.. triggers.Select((trigger, index) => Beat($"Secret title {index}", null, trigger, $"Secret line {index}."))],
    };

    private static AdventureStanding Standing(params AdventureTrigger[] triggers) => AdventureFold.Start(Chapter(triggers));

    private static IReadOnlyList<string> Clues(params AdventureTrigger[] triggers) => [.. ShipClues.Of(Standing(triggers)).Select(ShipClues.Said)];

    [Fact]
    public void AFightAfterAnArrivalNamesTheArrivalsSystem() => Assert.Equal([FightAfterLantern], Clues(ToLantern, Bounty));

    [Fact]
    public void APassengerMissionNeedsCabins() =>
        Assert.Equal(["Bring a ship that has passenger cabins: you need it after Ossen's Lantern."], Clues(ToLantern, Mission("Mission_PassengerVIP")));

    [Fact]
    public void ArrivalsAloneNeedNothing() => Assert.Empty(Clues(ToLantern, ToHome));

    [Fact]
    public void TheCurrentObjectivesNeedIsSaidAsNow() => Assert.Equal(["This needs a ship that can fight."], Clues(Bounty, ToLantern));

    [Fact]
    public void ANeedAfterAnObjectiveWithNoSystemIsLaterInTheChapter() =>
        Assert.Equal(
            ["This needs a ship that can fight.", "Bring a ship that has a detailed surface scanner: you need it later in this chapter."],
            Clues(Bounty, Map));

    [Fact]
    public void ANeedMetTwiceIsGivenOnceForTheNearest() => Assert.Equal([FightAfterLantern], Clues(ToLantern, Bounty, ToHome, Bounty));

    [Theory]
    [InlineData("Mission_Massacre")]
    [InlineData("Mission_MassacreThargoid")]
    [InlineData("Mission_Assassinate")]
    [InlineData("Mission_Piracy")]
    public void ACombatMissionNeedsAFight(string family) => Assert.Contains(FightAfterLantern, Clues(ToLantern, Mission(family)));

    [Theory]
    [InlineData(TriggerKind.Bond)]
    [InlineData(TriggerKind.Conflict)]
    public void ABondAndAConflictNeedAFight(TriggerKind kind) => Assert.Equal([FightAfterLantern], Clues(ToLantern, new AdventureTrigger { Kind = kind, Count = 1 }));

    [Theory]
    [InlineData("Bounty")]
    [InlineData("FactionKillBond")]
    [InlineData("CapShipBond")]
    [InlineData("Interdicted")]
    [InlineData("EscapeInterdiction")]
    [InlineData("Interdiction")]
    public void ACombatEventNeedsAFight(string name) => Assert.Equal([FightAfterLantern], Clues(ToLantern, Happens(name)));

    [Theory]
    [InlineData("Mission_OnFoot_Massacre")]
    [InlineData("Mission_OnFoot_Assassination")]
    [InlineData("Mission_OnFoot_Onslaught")]
    public void AnOnFootMissionNeedsNoShip(string family) => Assert.Empty(Clues(ToLantern, Mission(family)));

    [Fact]
    public void AnOnFootBondNeedsNoShip() => Assert.Empty(Clues(ToLantern, new AdventureTrigger { Kind = TriggerKind.OnFootBond, Count = 5 }));

    [Fact]
    public void AMissionsLaterStepsKeepTheNeedOfTheOneTaken()
    {
        var taken = new AdventureTrigger { Kind = TriggerKind.MissionTaken, MissionFamily = "Mission_Massacre", Handle = "the job" };
        var standing = Standing(taken, new AdventureTrigger { Kind = TriggerKind.MissionComplete, Handle = "the job" });

        standing = standing with { Fired = [Accepted], StepFires = [new StepFire(0, 0, Accepted, "MissionAccepted")] };

        Assert.Equal(["This needs a ship that can fight."], ShipClues.Of(standing).Select(ShipClues.Said));
    }

    [Fact]
    public void StockingACarrierNeedsItsGoodsShipAndSellingFromItNeedsNone()
    {
        var steps = CarrierStock.Steps(CarrierStock.For("painite")!, 10, null);

        Assert.Equal([ShipAbility.MiningKit, ShipAbility.Cargo], ShipClues.Of(Standing([.. steps])).Select(need => need.Ability));
        Assert.Empty(ShipClues.Of(Standing(steps[^1])));
    }

    [Fact]
    public void AnOptionNotChosenGivesNoClueAndAChosenOneDoes()
    {
        var choice = new BeatStep
        {
            Trigger = new AdventureTrigger { Kind = TriggerKind.Choice },
            Options =
            [
                new BeatOption { Label = "fight", Steps = [new BeatStep { Trigger = Bounty }], Ending = "Fought" },
                new BeatOption { Label = "leave" },
            ],
        };
        var chapter = Chapter(ToLantern, ToHome, Map);
        var open = AdventureFold.Start(chapter with { Beats = [chapter.Beats[0] with { Steps = [choice] }, .. chapter.Beats.Skip(1)] });

        Assert.Equal([ShipAbility.SurfaceScanner], ShipClues.Of(open).Select(need => need.Ability));

        // This option ends the chapter, so what follows the choice is not still to come.
        Assert.Equal([ShipAbility.Fight], ShipClues.Of(open with { Chosen = new Dictionary<int, int> { [0] = 0 } }).Select(need => need.Ability));
    }

    [Fact]
    public void NoClueTellsWhatTheLaterObjectiveIs()
    {
        var later = Bounty with { Station = "Maren Anchorage", Faction = "The Brothers", System = "Cairn of Veyl" };
        var said = Assert.Single(Clues(ToLantern, later));

        foreach (var hidden in new[] { "Secret", "7", "bount", "Maren", "Brothers", "Cairn" })
        {
            Assert.DoesNotContain(hidden, said, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void OnlyTheCastIsToldTheClue()
    {
        var standing = Standing(ToLantern, Bounty);

        Assert.EndsWith($"What ship to bring: {FightAfterLantern}", AdventureContext.StoryNowLine([standing]), StringComparison.Ordinal);
        Assert.DoesNotContain("a ship that", AdventureContext.NowLine(standing), StringComparison.Ordinal);
        Assert.DoesNotContain("a ship that", AdventureContext.Describe([standing], _ => null, Accepted.AddHours(1)), StringComparison.Ordinal);
    }

    private static (AdventureBook Book, AdventureCallout Callout) Wired(Adventure adventure, string? speaker = "mara")
    {
        var store = new AdventureStore(Path.Combine(MemoryInstall.FakeRoot, "ship-clues", "adventures.json"), new MemoryFileSystem(), NullLogger<AdventureStore>.Instance);
        var book = new AdventureBook(store, NullLogger<AdventureBook>.Instance);

        book.Write("F1", adventure);
        book.CatchUp([]);

        return (book, new AdventureCallout(book) { Settle = TimeSpan.FromSeconds(20), ShipClueSpeaker = (_, _, _) => speaker });
    }

    private static CalloutContext At(DateTimeOffset now, int? cargo, params JournalEvent[] events)
    {
        var state = new CommanderGameState(new CommanderIdentity("F1", "Tester"));

        if (cargo is { } tons)
        {
            state.Apply(Event($$"""{ "timestamp":"{{Stamp(Accepted)}}", "event":"Loadout", "Ship":"sidewinder", "ShipID":1, "CargoCapacity":{{tons}}, "Modules":[] }"""));
        }

        return new(now, false, state, GameStatus.Unknown, NavRoute.None, events);
    }

    /// <summary>What is said after arriving at the Lantern, with this much cargo space aboard or no loadout known.</summary>
    private static List<Announcement> Arriving(AdventureCallout callout, int? cargo = null)
    {
        var reached = Accepted.AddMinutes(1);

        return [.. callout.Examine(At(reached, cargo, Jump(Lantern, reached))), .. callout.Examine(At(reached.AddSeconds(20), cargo))];
    }

    private static bool IsClue(Announcement announcement) => announcement.Key.StartsWith(AdventureCallout.ShipPrefix, StringComparison.Ordinal);

    [Fact]
    public void TheClueFollowsTheHandOffToAPlaceInTheCharactersVoice()
    {
        var said = Arriving(Wired(Chapter(ToLantern, ToHome, Bounty)).Callout);

        Assert.True(IsClue(said[^1]));
        Assert.Equal("Bring a ship that can fight: you need it after Tavell's Reach.", said[^1].Text);
        Assert.Equal(VoiceRole.Crew, said[^1].Voice);
        Assert.Equal("mara", said[^1].Cast);
        Assert.StartsWith(AdventureCallout.HandOffPrefix, said[^2].Key, StringComparison.Ordinal);
        Assert.Null(FlavourBriefs.For(said[^1], personalityEnabled: true));
    }

    [Fact]
    public void AHandOffToTheObjectiveItselfHasNoClue() => Assert.DoesNotContain(Arriving(Wired(Chapter(ToLantern, Bounty, ToHome)).Callout), IsClue);

    [Fact]
    public void AStepsHandOffToAPlaceHasTheClue()
    {
        var chapter = Chapter(ToLantern, Bounty);
        var steps = chapter.Beats[0] with { Steps = [new BeatStep { Trigger = ToLantern }, new BeatStep { Trigger = ToHome }] };
        var said = Arriving(Wired(chapter with { Beats = [steps, chapter.Beats[1]] }).Callout);

        Assert.Equal("Bring a ship that can fight: you need it after Tavell's Reach.", Assert.Single(said, IsClue).Text);
    }

    [Fact]
    public void TheOpeningGivesTheClueAfterItsHandOff()
    {
        var (book, callout) = Wired(Chapter(ToLantern, Bounty));
        book.Abandon("F1", "the-lantern-route", Accepted);
        book.Begin("F1", "the-lantern-route", Accepted.AddMinutes(1));

        var said = callout.Examine(At(Accepted.AddMinutes(1), null)).ToList();

        Assert.Equal(FightAfterLantern, said[^1].Text);
        Assert.True(IsClue(said[^1]));
        Assert.True(said[^1].WhileAnotherFlies);
    }

    [Fact]
    public void TwoNeedsAreTwoLinesOnThePageAndOneSpoken()
    {
        AdventureTrigger[] triggers = [ToLantern, ToHome, Map, Bounty];

        Assert.Equal(2, Clues(triggers).Count);
        Assert.Contains("detailed surface scanner", Assert.Single(Arriving(Wired(Chapter(triggers)).Callout), IsClue).Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(0, true)]
    [InlineData(null, true)]
    public void ACargoNeedIsSpokenOnlyWithoutCargoSpaceAboard(int? cargo, bool spoken)
    {
        AdventureTrigger[] triggers = [ToLantern, ToHome, Mission("Mission_Delivery")];

        Assert.Equal(["Bring a ship that has cargo space: you need it after Tavell's Reach."], Clues(triggers));
        Assert.Equal(spoken, Arriving(Wired(Chapter(triggers)).Callout, cargo).Any(IsClue));
    }

    [Fact]
    public void ANeedTheShipMeetsIsPassedOverForTheNextItLacks()
    {
        var said = Arriving(Wired(Chapter(ToLantern, ToHome, Mission("Mission_Delivery"), Bounty)).Callout, cargo: 4);

        Assert.Equal("Bring a ship that can fight: you need it later in this chapter.", Assert.Single(said, IsClue).Text);
    }

    [Fact]
    public void WithNoCharacterOrInAShortStoryNothingIsSpoken()
    {
        var chapter = Chapter(ToLantern, ToHome, Bounty);

        Assert.DoesNotContain(Arriving(Wired(chapter, speaker: null).Callout), IsClue);
        Assert.DoesNotContain(Arriving(Wired(chapter with { StoryId = null }).Callout), IsClue);
        Assert.Single(ShipClues.Of(AdventureFold.Start(chapter with { StoryId = null })));
    }
}
