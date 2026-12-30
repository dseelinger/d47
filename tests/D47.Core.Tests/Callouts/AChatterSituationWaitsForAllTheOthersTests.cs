using D47.Core.Callouts;
using D47.Core.Configuration;
using D47.Core.Journal;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Callouts;

public class AChatterSituationWaitsForAllTheOthersTests
{
    private static readonly JournalLocation AtWar = JournalLocation.Unknown with { SystemFactionState = "CivilWar" };

    private static ViewStateStore Store(MemoryFileSystem files) =>
        new(new AppPaths("memory"), files, NullLogger<ViewStateStore>.Instance);

    /// <summary>Draws in one place, skipping the exchanges that are about the system instead.</summary>
    private static List<string> Drawn(
        ChatterMemory memory, NpcChatterKind kind, bool docked, bool supercruise, JournalLocation? at, int count) =>
        [.. Enumerable.Range(0, int.MaxValue)
            .Select(exchange => memory.Draw(kind, exchange, docked, supercruise, at))
            .OfType<string>()
            .Take(count)];

    private static ChatterSituation Of(string text) => ChatterSituations.All.Single(situation => situation.Text == text);

    [Theory]
    [InlineData(NpcChatterKind.Passersby, true, false)]
    [InlineData(NpcChatterKind.Passersby, false, false)]
    [InlineData(NpcChatterKind.Passersby, false, true)]
    [InlineData(NpcChatterKind.Controller, true, false)]
    public void NoSituationReturnsBeforeEveryOtherThatFitsHasBeenDrawn(NpcChatterKind kind, bool docked, bool supercruise)
    {
        var fitting = ChatterSituations.Fitting(kind, docked, supercruise, AtWar).Select(situation => situation.Text).ToHashSet();
        var drawn = Drawn(new ChatterMemory(random: new Random(3072)), kind, docked, supercruise, AtWar, 1_000);

        Assert.True(fitting.Count >= 100);

        foreach (var round in drawn.Chunk(fitting.Count))
        {
            Assert.Equal(round.Length, round.Distinct().Count());
            Assert.Subset(fitting, round.ToHashSet());
        }

        Assert.Equal(fitting, drawn.Take(fitting.Count).ToHashSet());
        Assert.DoesNotContain(drawn.Zip(drawn.Skip(1)), pair => pair.First == pair.Second);
    }

    [Fact]
    public void UsingUpOnePlaceLeavesTheOtherPlacesUsedOnesUsed()
    {
        var files = new MemoryFileSystem();
        var memory = new ChatterMemory(Store(files), new Random(1));

        var controller = Of(Assert.Single(Drawn(memory, NpcChatterKind.Controller, true, false, null, 1))).Key;
        var crossing = ChatterSituations.Fitting(NpcChatterKind.Passersby, false, true, null).Count;
        Drawn(memory, NpcChatterKind.Passersby, false, true, null, crossing + 1);

        var used = Store(files).Load().Chatter.Situations;

        Assert.Equal(2, used.Count);
        Assert.Contains(controller, used);
    }

    [Fact]
    public void AFixedSeedRepeatsTheDraws() =>
        Assert.Equal(
            Drawn(new ChatterMemory(random: new Random(7)), NpcChatterKind.Passersby, true, false, null, 50),
            Drawn(new ChatterMemory(random: new Random(7)), NpcChatterKind.Passersby, true, false, null, 50));

    [Fact]
    public void WhatWasUsedSurvivesARestart()
    {
        var files = new MemoryFileSystem();
        var before = new ChatterMemory(Store(files), new Random(1));
        var fitting = ChatterSituations.Fitting(NpcChatterKind.Controller, true, false, null).Count;
        var first = Drawn(before, NpcChatterKind.Controller, true, false, null, fitting / 2);
        before.Invented([new NpcChatterLine("Vance", "Morning.")], NpcChatterRoster.None);

        var after = new ChatterMemory(Store(files), new Random(1));

        Assert.Equal(["Vance"], after.Names);
        Assert.Empty(first.Intersect(Drawn(after, NpcChatterKind.Controller, true, false, null, fitting - first.Count)));
    }

    [Fact]
    public void ASituationIsDrawnOnlyWhereItFits()
    {
        static HashSet<ChatterPlace> Places(bool docked, bool supercruise) =>
            [.. ChatterSituations.Fitting(NpcChatterKind.Passersby, docked, supercruise, AtWar).Select(situation => situation.Place)];

        Assert.Equal([ChatterPlace.Anywhere, ChatterPlace.Supercruise], Places(docked: false, supercruise: true));
        Assert.Equal([ChatterPlace.Anywhere, ChatterPlace.Docked, ChatterPlace.DockedOrOpenSpace], Places(docked: true, supercruise: false));
        Assert.Equal([ChatterPlace.Anywhere, ChatterPlace.OpenSpace, ChatterPlace.DockedOrOpenSpace], Places(docked: false, supercruise: false));
    }

    public static TheoryData<string, JournalLocation> Conditions => new()
    {
        { "s281", JournalLocation.Unknown with { SystemFactionState = "War" } },
        { "s282", JournalLocation.Unknown with { SystemFactionState = "CivilWar" } },
        { "s284", JournalLocation.Unknown with { SystemFactionState = "Election" } },
        { "s286", JournalLocation.Unknown with { SystemFactionState = "Boom" } },
        { "s287", JournalLocation.Unknown with { SystemFactionState = "Bust" } },
        { "s288", JournalLocation.Unknown with { SystemFactionState = "Outbreak" } },
        { "s289", JournalLocation.Unknown with { SystemFactionState = "Famine" } },
        { "s290", JournalLocation.Unknown with { SystemFactionState = "Lockdown" } },
        { "s291", JournalLocation.Unknown with { SystemFactionState = "Expansion" } },
        { "s292", JournalLocation.Unknown with { SystemEconomy = "Extraction" } },
        { "s293", JournalLocation.Unknown with { StationEconomy = "Extraction" } },
        { "s294", JournalLocation.Unknown with { SystemEconomy = "Agriculture" } },
        { "s295", JournalLocation.Unknown with { SystemEconomy = "Tourism" } },
        { "s296", JournalLocation.Unknown with { SystemEconomy = "High Tech" } },
        { "s297", JournalLocation.Unknown with { StationType = "Outpost" } },
        { "s298", JournalLocation.Unknown with { StationType = "CraterPort" } },
        { "s299", JournalLocation.Unknown with { StationType = "FleetCarrier" } },
        { "s300", JournalLocation.Unknown with { StationType = "MegaShip" } },
    };

    [Theory]
    [MemberData(nameof(Conditions))]
    public void AConditionalSituationFitsOnlyWhenItsConditionHolds(string key, JournalLocation holds)
    {
        static IEnumerable<string> Keys(JournalLocation? at) =>
            ChatterSituations.Fitting(NpcChatterKind.Passersby, docked: true, supercruise: false, at).Select(situation => situation.Key);

        Assert.Contains(key, Keys(holds));
        Assert.DoesNotContain(key, Keys(null));
        Assert.DoesNotContain(key, Keys(JournalLocation.Unknown with
        {
            SystemFactionState = "Investment", SystemEconomy = "Refinery", StationEconomy = "Refinery", StationType = "Coriolis",
        }));
    }

    [Fact]
    public void AnExchangeAboutTheSystemUsesNoSituation()
    {
        var place = JournalLocation.Unknown with { SystemEconomy = "Refinery" };
        var memory = new ChatterMemory(random: new Random(1));

        var system = Enumerable.Range(0, 300)
            .Where(exchange => memory.Draw(NpcChatterKind.Passersby, exchange, true, false, place) is null)
            .ToList();

        Assert.InRange(system.Count, 60, 140);
        Assert.All(system, exchange => Assert.Contains(
            "about how the Refinery trade here is going.",
            NpcChatter.Instruction(NpcChatterKind.Passersby, docked: true, exchangeIndex: exchange, place: place),
            StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(NpcChatterKind.Hail)]
    [InlineData(NpcChatterKind.Combat)]
    [InlineData(NpcChatterKind.Scene)]
    public void TheOtherKindsTakeNoSituation(NpcChatterKind kind) =>
        Assert.Null(new ChatterMemory().Draw(kind, 0, docked: false, supercruise: false, at: null));

    [Theory]
    [InlineData(NpcChatterKind.Passersby)]
    [InlineData(NpcChatterKind.Controller)]
    public void TheBriefSaysWhatTheExchangeIsAboutAndStartsInTheMiddle(NpcChatterKind kind)
    {
        var brief = NpcChatter.Instruction(kind, docked: true, situation: "a missing cone");

        Assert.Contains("about a missing cone.", brief, StringComparison.Ordinal);
        Assert.Contains("The first line starts in the middle of it", brief, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLastFortyInventedNamesAreRememberedAndRefused()
    {
        var memory = new ChatterMemory();

        for (var index = 0; index < 45; index++)
        {
            memory.Invented([new NpcChatterLine($"Pilot {index:00}", "Hello.")], NpcChatterRoster.None);
        }

        memory.Invented([new NpcChatterLine("pilot 05", "Hello again.")], NpcChatterRoster.None);

        Assert.Equal(40, memory.Names.Count);
        Assert.Equal("Pilot 06", memory.Names[0]);
        Assert.Equal("pilot 05", memory.Names[^1]);

        var brief = NpcChatter.Instruction(NpcChatterKind.Passersby, usedNames: memory.Names);

        Assert.Contains("give none of them to a new speaker: Pilot 06, ", brief, StringComparison.Ordinal);
    }

    [Fact]
    public void SomebodyAlreadyHeardHereKeepsTheirNameAndACarrierPostIsNoName()
    {
        var roster = new NpcChatterRoster([new NpcChatterSlot("A", "v1", null, Core.Audio.VoiceGender.Unlabelled, "Okafor")]);
        var memory = new ChatterMemory();

        memory.Invented(
            [
                new NpcChatterLine("Okafor", "Morning."),
                new NpcChatterLine(NpcChatter.TowerName, "Morning.", Core.Audio.VoiceRole.TowerControl),
                new NpcChatterLine("Brandt", "Morning."),
            ],
            roster);

        Assert.Equal(["Brandt"], memory.Names);
        Assert.DoesNotContain(
            "used lately",
            NpcChatter.Instruction(NpcChatterKind.Passersby, roster: roster, usedNames: ["Okafor"]),
            StringComparison.Ordinal);
    }

    [Fact]
    public void ASceneRefusesUsedNamesExceptTheOnesItIsAbout()
    {
        var beat = new SceneBeat(SceneBeatKind.Down, 1, "Camp", "Faction", "Democracy", "Planet") { Victim = "Osei" };

        var brief = NpcChatter.SceneInstruction(beat, "scenario", usedNames: ["Osei", "Brandt"]);

        Assert.Contains("give none of them to a new speaker: Brandt.", brief, StringComparison.Ordinal);
    }

    [Fact]
    public void CastAndMannerAndSystemTopicArePickedIndependently()
    {
        var place = JournalLocation.Unknown with
        {
            SystemEconomy = "Refinery",
            SystemFactionState = "Boom",
            Population = 5_000,
            ControllingPower = "Jerome Archer",
            PowerplayState = "Stronghold",
            SystemAllegiance = "Independent",
        };

        var pairs = Enumerable.Range(0, 2_000)
            .Select(exchange => (
                Cast: NpcChatter.Instruction(NpcChatterKind.Passersby, exchangeIndex: exchange, supercruise: true).Split(" — ")[1],
                First: NpcChatter.MannersFor(exchange, 2)[0],
                Second: NpcChatter.MannersFor(exchange, 2)[1]))
            .ToList();

        Assert.Equal(6 * 12, pairs.Select(pair => (pair.Cast, pair.First)).Distinct().Count());
        Assert.Equal(12 * 11, pairs.Select(pair => (pair.First, pair.Second)).Distinct().Count());
        Assert.Equal(
            SystemTopics.Known(place).ToHashSet(),
            Enumerable.Range(0, 300).Select(exchange => NpcChatter.LocalTopic(exchange, place)).OfType<string>().ToHashSet());
    }
}
