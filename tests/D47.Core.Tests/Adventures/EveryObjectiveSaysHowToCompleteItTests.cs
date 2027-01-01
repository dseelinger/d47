using D47.Core.Adventures;
using D47.Core.Knowledge;
using D47.Core.Stories;
using Xunit;
using static D47.Core.Tests.Adventures.AdventureFixtures;

namespace D47.Core.Tests.Adventures;

/// <summary>Every kind of objective has a description of how to complete it, except the kinds whose own words are the instruction.</summary>
public sealed class EveryObjectiveSaysHowToCompleteItTests
{
    private const string Promoted = " The promotion completes the objective.";

    private const string OnFootSeen = " An on-foot engineer's progress is seen the next time you load into the game.";

    /// <summary>An objective of <paramref name="kind"/> with the fields its description is made from.</summary>
    private static AdventureTrigger Sample(TriggerKind kind)
    {
        var trigger = new AdventureTrigger { Kind = kind, System = "Sol", Count = AdventureTrigger.IsCountedKind(kind) ? 2 : null };

        return kind switch
        {
            TriggerKind.Mission or TriggerKind.MissionTaken => trigger with { MissionFamily = "Mission_Collect" },
            TriggerKind.Rank => trigger with { Career = "Combat", Rank = 3 },
            TriggerKind.Engineer => trigger with { Engineer = "Felicity Farseer", Stage = "Invited" },
            TriggerKind.Unlock => trigger with { Filter = TechBrokerCatalogue.Joined[0].Name },
            TriggerKind.CarrierLoad or TriggerKind.CarrierSell => trigger with { Commodity = "painite" },
            TriggerKind.Event => trigger with { Event = "Interdiction", Task = "resist an interdiction" },
            _ => trigger,
        };
    }

    private static string? How(TriggerKind kind, string? filter = null) => ObjectiveHowTo.For(new AdventureTrigger { Kind = kind, Filter = filter, Count = 1 });

    private static string? Engineer(string name, string stage) =>
        ObjectiveHowTo.For(new AdventureTrigger { Kind = TriggerKind.Engineer, Engineer = name, Stage = stage });

    public static TheoryData<TriggerKind> Kinds() => [.. Enum.GetValues<TriggerKind>()];

    [Theory]
    [MemberData(nameof(Kinds))]
    public void AKindHasADescriptionUnlessItsOwnWordsAreTheInstruction(TriggerKind kind) =>
        Assert.Equal(ObjectiveHowTo.Plain.Contains(kind), string.IsNullOrWhiteSpace(ObjectiveHowTo.For(Sample(kind))));

    /// <summary>A mission of no family, and one of a family <see cref="MissionHowTo"/> has no line for.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("Mission_Disable")]
    public void AMissionWhoseFamilyHasNoLineIsDescribedInGeneral(string? family)
    {
        const string Complete = "Take a mission from a station's mission board, do what it asks and hand it in where it says. Each one handed in counts.";
        const string Take = "Open the mission board at a station and accept the mission. It counts when you accept it.";
        const string ForFaction = " It has to be a mission for Lantern Combine.";

        var complete = new AdventureTrigger { Kind = TriggerKind.Mission, MissionFamily = family, Count = 2 };
        var take = new AdventureTrigger { Kind = TriggerKind.MissionTaken, MissionFamily = family, Handle = "parcel" };

        Assert.Null(MissionHowTo.For(family));
        Assert.Equal(Complete, ObjectiveHowTo.For(complete));
        Assert.Equal(Take, ObjectiveHowTo.For(take));
        Assert.Equal(Complete + ForFaction, ObjectiveHowTo.For(complete with { Faction = "Lantern Combine" }));
        Assert.Equal(Take + ForFaction, ObjectiveHowTo.For(take with { Faction = "Lantern Combine" }));

        Assert.Equal($"Next: {complete.Describe()}, counted from now. {complete.Progress(0)}.", complete.HandOff());
        Assert.Equal($"Next: {take.Describe()}.", take.HandOff());
    }

    [Theory]
    [InlineData(TriggerKind.Mission)]
    [InlineData(TriggerKind.MissionTaken)]
    public void AMissionFamilyWithALineKeepsIt(TriggerKind kind) =>
        Assert.Equal(MissionHowTo.For("Mission_Collect"), ObjectiveHowTo.For(Sample(kind) with { Faction = "Lantern Combine" }));

    [Fact]
    public void EveryDrawableActivityHasADescription() =>
        Assert.DoesNotContain(ChapterActivities.All, row =>
            ObjectiveHowTo.For(new AdventureTrigger { Kind = row.Kind, MissionFamily = row.Family, Organic = row.Organic, Commodity = "painite", Count = row.Min }) is null);

    [Fact]
    public void EveryCareerHasARankDescription() =>
        Assert.DoesNotContain(Careers.Keys, career => ObjectiveHowTo.For(new AdventureTrigger { Kind = TriggerKind.Rank, Career = career, Rank = 2 }) is null);

    [Theory]
    [InlineData("Combat", "Combat rank rises as you destroy ships: bounties, kill bonds and combat missions.")]
    [InlineData("Empire", "Navy rank rises with missions for factions of the Empire. At 100 percent, a navy mission from one of those factions gives the promotion.")]
    [InlineData("Federation", "Navy rank rises with missions for factions of the Federation. At 100 percent, a navy mission from one of those factions gives the promotion.")]
    public void ARankDescriptionEndsWithThePromotion(string career, string says) =>
        Assert.Equal(says + Promoted, ObjectiveHowTo.For(new AdventureTrigger { Kind = TriggerKind.Rank, Career = career, Rank = 2 }));

    /// <summary>The hand-off is spoken after the chapter's own lines and adds a description only for these kinds.</summary>
    [Theory]
    [MemberData(nameof(Kinds))]
    public void TheHandOffDoesNotGainTheDescription(TriggerKind kind)
    {
        if (kind is TriggerKind.Mission or TriggerKind.MissionTaken or TriggerKind.Rescue or TriggerKind.Bond
            or TriggerKind.CarrierLoad or TriggerKind.CarrierPark or TriggerKind.CarrierSell
            or TriggerKind.Scan or TriggerKind.Beacon or TriggerKind.Reach or TriggerKind.Site)
        {
            return;
        }

        var trigger = Sample(kind);

        Assert.Equal(
            trigger.IsCounted ? $"Next: {trigger.Describe()}, counted from now. {trigger.Progress(0)}." : $"Next: {trigger.Describe()}.",
            trigger.HandOff());
    }

    [Theory]
    [MemberData(nameof(Kinds))]
    public void TheNowLineEndsWithTheDescription(TriggerKind kind)
    {
        var trigger = Sample(kind);
        var adventure = LanternRoute() with { Beats = [Beat("The Work", null, trigger, "Done.")], AcceptedAt = Accepted };
        var line = AdventureContext.NowLine(AdventureFold.Start(adventure))!;

        Assert.EndsWith(
            ObjectiveHowTo.For(trigger) is { } how ? $"waiting to {trigger.Describe()}. {how}" : $"waiting to {trigger.Describe()}.",
            line,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("war")]
    [InlineData("civilwar")]
    public void AWarIsFoughtInAConflictZone(string war) =>
        Assert.Equal(
            "Fight for one side in a conflict zone in that system. Each kill bond counts, in a ship or on foot. Every one has to be for the side you helped first.",
            How(TriggerKind.Conflict, war));

    [Fact]
    public void AnElectionIsWonWithMissionsAndAnUnnamedConflictSaysBoth()
    {
        Assert.Equal(
            "Complete missions for one side that raise its influence in the system holding the election. Each mission counts. Every one has to be for the side you helped first.",
            How(TriggerKind.Conflict, "election"));
        Assert.Equal(
            "In a war or civil war, fight for one side in a conflict zone: each kill bond counts. In an election, complete missions for one side that raise its influence there: each mission counts. Every one has to be for the side you helped first.",
            How(TriggerKind.Conflict));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Unknown")]
    public void ACrashedThargoidShipIsGivenAPlace(string? filter) =>
        Assert.Equal(
            "Land your ship beside a crashed Thargoid ship on a planet's surface. Each touchdown counts. There is one on A 4 a in HIP 17403, at -7.3, -6.3.",
            How(TriggerKind.Wreck, filter));

    [Fact]
    public void AnyOtherWreckIsGivenNone() =>
        Assert.Equal("Land your ship beside the wreck on a planet's surface. Each touchdown counts.", How(TriggerKind.Wreck, "Anaconda"));

    [Fact]
    public void ASaleAtAStationSaysTheStationIsTheOnlyOneThatCounts()
    {
        var sell = new AdventureTrigger { Kind = TriggerKind.Sell, Count = 10 };

        Assert.EndsWith("Each ton sold counts, wherever it came from.", ObjectiveHowTo.For(sell), StringComparison.Ordinal);
        Assert.EndsWith("a sale anywhere else does not.", ObjectiveHowTo.For(sell with { Station = "Lave Station" }), StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnlockNamesItsBrokerAndEveryIngredient()
    {
        foreach (var row in TechBrokerCatalogue.Joined)
        {
            var how = How(TriggerKind.Unlock, row.Name)!;
            var broker = row.BrokerType == TechBrokerCatalogue.Guardian ? "Guardian" : "human";

            Assert.StartsWith($"Take the materials to a station with a {broker} technology broker and unlock it there: ", how, StringComparison.Ordinal);
            Assert.NotEmpty(row.Blueprint.Ingredients);
            Assert.All(row.Blueprint.Ingredients, each => Assert.Contains($"{each.Size} {each.Material?.Name ?? each.Symbol}", how, StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData("Felicity Farseer", "Felicity Farseer works at Farseer Inc in Deciat. For the invitation: Gain exploration rank Scout or higher.")]
    [InlineData("Lei Cheung", "Lei Cheung works at Trader's Rest in Laksak. Reach grade 3 with The Dweller first. For the invitation: You have traded in over 50 markets.")]
    [InlineData("Tod 'The Blaster' McQuinn", "Tod 'The Blaster' McQuinn works at Trophy Camp in Wolf 397. For the invitation: Earn more than 15 bounty vouchers.")]
    [InlineData("Kit Fowler", "Kit Fowler works at The Last Call in Capoya. Domino Green has to refer you first. For the invitation: Sell 5 Opinion polls to bartenders." + OnFootSeen)]
    [InlineData("Yi Shen", "Yi Shen works at Eidolon Hold in Einheriar. Baltanos, Eleanor Bresa and Rosa Dayette have to refer you first. For the invitation: Complete referral tasks for Baltanos, Eleanor Bresa and Rosa Dayette." + OnFootSeen)]
    public void AnInvitationNamesThePlaceTheReferrerAndTheTask(string name, string says) => Assert.Equal(says, Engineer(name, "Invited"));

    [Theory]
    [InlineData("Felicity Farseer", "Felicity Farseer works at Farseer Inc in Deciat. To unlock them: Provide 1 unit of Meta Alloys.")]
    [InlineData("Oden Geiger", "Oden Geiger works at Ankh's Promise in Candiaei. I have no record of what they ask for." + OnFootSeen)]
    public void AnUnlockedStageSaysWhatTheEngineerAsksFor(string name, string says) => Assert.Equal(says, Engineer(name, "Unlocked"));

    [Fact]
    public void ABeaconAndAScanSayWhatTheirHandOffSays()
    {
        var beacon = new AdventureTrigger { Kind = TriggerKind.Beacon, System = "Sol", JumpRange = 28 };

        Assert.StartsWith("Charge its three pylons", ObjectiveHowTo.For(beacon), StringComparison.Ordinal);
        Assert.EndsWith(" " + ObjectiveHowTo.For(beacon), beacon.HandOff(), StringComparison.Ordinal);
        Assert.Equal(
            "The ship's own scanner from supercruise does it, or a close pass; no surface scanner is needed, and simply going there counts if you have scanned it before.",
            How(TriggerKind.Scan));
    }

    [Fact]
    public void ReachingTheBeaconSaysWhatTheShipNeeds()
    {
        var reach = new AdventureTrigger { Kind = TriggerKind.Reach, System = "Sol", JumpRange = 28 };
        const string Easier = " It is easier with a jump range of 28.0 light years or more.";

        Assert.Equal("The ship needs a fuel scoop and a cargo rack. Arriving there in any ship also counts." + Easier, ObjectiveHowTo.For(reach));
        Assert.Equal(
            "The ship needs a fuel scoop, a cargo rack and a laser or railgun. Arriving there in any ship also counts." + Easier,
            ObjectiveHowTo.For(reach with { Unarmed = false }));
        Assert.Equal("The ship needs a fuel scoop, a cargo rack and a laser or railgun." + Easier, ObjectiveHowTo.For(reach with { Unarmed = true }));
        Assert.Equal("Its pylons are charged by weapon fire before it can be scanned.", ObjectiveHowTo.For(reach with { Carrier = true }));
    }

    [Fact]
    public void AMiningStepThatStocksTheCarrierFallsBackToItsKind()
    {
        var mine = new AdventureTrigger { Kind = TriggerKind.Mine, Commodity = "notacommodity", Count = 4, Carrier = true };

        Assert.Null(CarrierStock.HowTo(mine));
        Assert.Equal(How(TriggerKind.Mine), ObjectiveHowTo.For(mine));
    }
}
