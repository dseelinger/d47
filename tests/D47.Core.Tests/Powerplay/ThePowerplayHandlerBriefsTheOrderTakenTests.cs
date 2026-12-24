using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Capabilities.Builtin;
using D47.Core.Configuration;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Powerplay;
using D47.Core.Stories;
using D47.Core.Tests.Journal;
using D47.Core.Storage;
using D47.TestSupport;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Powerplay;

/// <summary>The pledged Power's handler briefs the order the Commander takes, in a part and manner written in code.</summary>
public sealed class ThePowerplayHandlerBriefsTheOrderTakenTests
{
    private const string Me = "Li Yong-Rui";

    private static readonly DateTimeOffset Now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    private readonly PowerplayOrderStore _store =
        new("powerplay-order.json", new MemoryFileSystem(), NullLogger<PowerplayOrderStore>.Instance);

    private readonly PowerplayHandlerCallout _handler;

    private CommanderGameState _state = JournalScript.Commander("F7", "Fixture", Pledge(Me));

    private PowerplayOrdersSnapshot _snapshot;

    private DateTimeOffset _clock = Now;

    public ThePowerplayHandlerBriefsTheOrderTakenTests()
    {
        _snapshot = Snapshot(Order(OrderKind.Defend, "Deciat"), Order(OrderKind.Contest, "Wolf 359"), Order(OrderKind.Acquire, "Sol"));
        _handler = new PowerplayHandlerCallout(new NearbyFight())
        {
            Store = _store,
            Orders = () => _snapshot,
            Voice = power => new PinnedVoice("edge", "en-GB-RyanNeural") { Link = 1 },
        };
    }

    private static string Pledge(string power) =>
        $$"""{"timestamp":"2026-12-11T09:00:00Z","event":"Powerplay","Power":"{{power}}","Rank":8,"Merits":100}""";

    private static PowerplayOrder Order(OrderKind kind, string system) =>
        new(kind, system, system.Length, $"Reason for {system}.", null, Now.AddHours(-2), false);

    private static PowerplayOrdersSnapshot Snapshot(params PowerplayOrder[] orders) =>
        new("F7", Me, "Sol", [], [], Now.AddHours(-1), orders, Now.AddHours(-1), null, null);

    private void Take(OrderKind kind, string system, string frontierId = "F7") =>
        Assert.True(_store.Take(
            frontierId,
            new TakenOrder(Me, kind, system, system.Length, _clock, PowerplayCapability.CycleStart(_clock))));

    private List<Announcement> Examine(bool priming = false, StatusFlags flags = StatusFlags.Docked) =>
        [.. _handler.Examine(new CalloutContext(_clock, priming, _state, new GameStatus { Flags = flags }, NavRoute.None, []))];

    private PowerplayHandlerCallout Started()
    {
        Examine(priming: true);
        Assert.Empty(Examine());

        return _handler;
    }

    [Fact]
    public void AnOrderTakenAfterStartIsBriefedInTheCommsRoleAsTheHandler()
    {
        Started();
        Take(OrderKind.Defend, "Deciat");

        var said = Assert.Single(Examine());

        Assert.Equal(PowerplayHandlerCallout.Key, said.Key);
        Assert.Equal(VoiceRole.Comms, said.Voice);
        Assert.Equal("Handler", said.Speaker);
        Assert.True(said.InRoleVoice);
        Assert.Equal("en-GB-RyanNeural", said.Pinned!.VoiceId);
        Assert.NotNull(said.Handler);
        Assert.Equal(said.Handler.Text, said.Text);
        Assert.StartsWith("The order is to defend Deciat. Reason for Deciat.", said.Text, StringComparison.Ordinal);
        Assert.Empty(Examine());
    }

    [Fact]
    public void AnOrderAlreadyTakenAtStartupIsNotBriefed()
    {
        Take(OrderKind.Defend, "Deciat");

        Assert.Empty(Examine(priming: true));
        Assert.Empty(Examine());
    }

    [Fact]
    public void AChangeOfCommanderIsNotBriefedAsAChangeOfOrder()
    {
        Started();
        Take(OrderKind.Defend, "Deciat");
        Assert.Single(Examine());

        _state = JournalScript.Commander("F8", "Other", Pledge(Me));
        Take(OrderKind.Contest, "Wolf 359", "F8");

        Assert.Empty(Examine());
        Assert.Empty(Examine());
    }

    [Fact]
    public void ARepeatedTakeOfTheSameOrderAndADropSaySomethingOnlyForANewOrder()
    {
        Started();
        Take(OrderKind.Defend, "Deciat");
        Assert.Single(Examine());

        _clock = _clock.AddMinutes(5);
        Take(OrderKind.Defend, "Deciat");
        Assert.Empty(Examine());

        Assert.True(_store.Drop("F7"));
        Assert.Empty(Examine());

        Take(OrderKind.Contest, "Wolf 359");

        Assert.Contains("contest Wolf 359", Assert.Single(Examine()).Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(StatusFlags.Supercruise)]
    [InlineData(StatusFlags.FsdJump)]
    [InlineData(StatusFlags.FsdCharging)]
    public void TheBriefingWaitsInSupercruiseOrAJumpAndIsSaidAfterwards(StatusFlags flags)
    {
        Started();
        Take(OrderKind.Acquire, "Sol");

        Assert.Empty(Examine(flags: flags));
        Assert.Empty(Examine(flags: flags));
        Assert.Contains("acquire Sol", Assert.Single(Examine()).Text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheBriefingWaitsInAnOperation()
    {
        Started();
        Take(OrderKind.Acquire, "Sol");

        var home = _state;

        _state = JournalScript.Commander(
            "F7",
            "Fixture",
            Pledge(Me),
            """{ "timestamp":"2026-12-11T11:00:00Z", "event":"GameModeChange", "GameMode":"Operation" }""");

        Assert.Empty(Examine());
        Assert.Empty(Examine());

        _state = home;

        Assert.Single(Examine());
    }

    [Fact]
    public void NothingIsSaidWithoutAPledgeOrForAnOrderThatIsNoLongerRanked()
    {
        Started();
        Take(OrderKind.Defend, "Lave");

        Assert.Empty(Examine());

        _state = JournalScript.Commander("F7", "Fixture");

        Assert.Empty(Examine());
    }

    [Fact]
    public void ADefendOrderNamesReinforcementActivitiesWithTheFavouredOnesFirstAndCountsTheRest()
    {
        var line = PowerplayHandler.Briefing(Order(OrderKind.Defend, "Deciat"), Me);
        var reinforcement = PowerplayActivities.ActivitiesFor(PowerplayTarget.Reinforcement).Where(a => !a.WeakOnly).ToList();
        var favoured = reinforcement.Where(a => PowerplayActivities.IsFavoured(a, Me)).ToList();
        var first = favoured[0];

        Assert.Equal("defence coordinator", line.Part);
        Assert.Equal(4, line.Facts.Count);
        Assert.Equal("The order is to defend Deciat.", line.Facts[0]);
        Assert.Equal("Reason for Deciat.", line.Facts[1]);
        Assert.StartsWith($"These activities count there: {first.Name}, ", line.Facts[2], StringComparison.Ordinal);
        Assert.EndsWith($", and {reinforcement.Count - 3} more.", line.Facts[2], StringComparison.Ordinal);
        Assert.Equal($"{first.Name}: {first.Does}", line.Facts[3]);
        Assert.DoesNotContain(PowerplayActivities.ActivitiesFor(PowerplayTarget.Acquisition)[0].Does, line.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(OrderKind.Contest, "field coordinator")]
    [InlineData(OrderKind.Acquire, "expansion coordinator")]
    public void ContestAndAcquireOrdersNameAcquisitionActivities(OrderKind kind, string part)
    {
        var line = PowerplayHandler.Briefing(Order(kind, "Sol"), "Yuri Grom");
        var acquisition = PowerplayActivities.ActivitiesFor(PowerplayTarget.Acquisition);
        var favoured = acquisition.Where(a => PowerplayActivities.IsFavoured(a, "Yuri Grom")).ToList();

        Assert.Equal(part, line.Part);
        Assert.Contains(favoured[0].Name, line.Facts[2], StringComparison.Ordinal);
        Assert.Equal($"{favoured[0].Name}: {favoured[0].Does}", line.Facts[3]);
        Assert.DoesNotContain(PowerplayActivities.ActivitiesFor(PowerplayTarget.Reinforcement).First(a => !acquisition.Any(b => b.Name == a.Name)).Name, line.Text, StringComparison.Ordinal);
    }

    private static PowerplayOrder Undermine(string system, string rival, string state) =>
        Assert.Single(PowerplayOrders.Of(
            Me,
            [],
            [],
            null,
            Now.AddDays(-1),
            [new PowerSystem(system, system.Length, 12, rival, state, 0.063, null, null, [rival], [], Now.AddHours(-2))]));

    [Fact]
    public void AnUndermineOrderIsBriefedByTheStrikeCoordinatorWithUnderminingActivitiesFavouredFirst()
    {
        var order = Undermine("Ross 128", "Aisling Duval", PowerplayTiers.Fortified);
        var line = PowerplayHandler.Briefing(order, Me);
        var undermining = PowerplayActivities.ActivitiesFor(PowerplayTarget.Undermining).Where(a => !a.WeakOnly).ToList();
        var first = undermining.First(a => PowerplayActivities.IsFavoured(a, Me));

        Assert.Equal("strike coordinator", line.Part);
        Assert.Equal("strike coordinator", PowerplayHandler.PartFor(OrderKind.Undermine));
        Assert.Equal("The order is to undermine Ross 128.", line.Facts[0]);
        Assert.Equal(order.Reason, line.Facts[1]);
        Assert.StartsWith($"These activities count there: {first.Name}, ", line.Facts[2], StringComparison.Ordinal);
        Assert.EndsWith($", and {undermining.Count - 3} more.", line.Facts[2], StringComparison.Ordinal);
        Assert.Equal($"{first.Name}: {first.Does}", line.Facts[3]);
        Assert.DoesNotContain(PowerplayActivities.ActivitiesFor(PowerplayTarget.Undermining).First(a => a.WeakOnly).Name, line.Facts[2], StringComparison.Ordinal);
        Assert.DoesNotContain(line.Facts, fact => fact.Contains("Stronghold Carrier", StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Rivals))]
    public void AnUndermineBriefingNamesUpToTwoActivitiesTheRivalIsWeakTo(string rival)
    {
        var line = PowerplayHandler.Briefing(Undermine("Ross 128", rival, PowerplayTiers.Exploited), Me);
        var weak = PowerplayActivities.WeakTo(rival).Take(2).Select(a => a.Name).ToList();

        Assert.NotEmpty(weak);
        Assert.Equal(
            weak.Count == 1 ? $"{rival} is weak to {weak[0]}." : $"{rival} is weak to {weak[0]} and {weak[1]}.",
            Assert.Single(line.Facts, fact => fact.StartsWith($"{rival} is weak to ", StringComparison.Ordinal)));
    }

    public static TheoryData<string> Rivals() => [.. PowerplayRanks.Powers.Where(power => power != Me)];

    [Fact]
    public void AStrongholdUndermineBriefingGivesTheStrongholdCarrierRule()
    {
        var line = PowerplayHandler.Briefing(Undermine("Ross 128", "Aisling Duval", PowerplayTiers.Stronghold), Me);

        Assert.Equal(
            "At Aisling Duval's Stronghold Carrier only Holoscreen hacking, Power kills and the activities particular to the carrier count; other undermining does not count against the carrier.",
            line.Facts[^1]);
    }

    [Fact]
    public void AgainstArchonDelaineTheStrongholdCarrierRuleAddsBountyHunting()
    {
        var line = PowerplayHandler.Briefing(Undermine("Ross 128", "Archon Delaine", PowerplayTiers.Stronghold), Me);

        Assert.Equal(
            "At Archon Delaine's Stronghold Carrier only Bounty hunting, Holoscreen hacking, Power kills and the activities particular to the carrier count; other undermining does not count against the carrier.",
            line.Facts[^1]);
    }

    [Theory]
    [InlineData(PowerplayTiers.Exploited)]
    [InlineData(PowerplayTiers.Fortified)]
    [InlineData(PowerplayTiers.Stronghold)]
    public void NoUndermineFactSaysTheCommandersWorkDroppedTheSystem(string state)
    {
        var line = PowerplayHandler.Briefing(Undermine("Ross 128", "Aisling Duval", state), Me);

        Assert.DoesNotContain(line.Facts, fact => System.Text.RegularExpressions.Regex.IsMatch(
            fact,
            @"\byour?\b.*\b(drop|dropped|took|fell)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase));
    }

    [Fact]
    public void TheCalloutsPageQuotesAnUndermineBriefingAsWritten()
    {
        var order = Assert.Single(PowerplayOrders.Of(
            "Edmund Mahon",
            [],
            [],
            null,
            Now.AddDays(-1),
            [new PowerSystem("Ross 128", 8, 12, "Aisling Duval", PowerplayTiers.Fortified, 0.063, null, null, ["Aisling Duval"], [], Now.AddHours(-2))]));

        Assert.Equal(
            "The order is to undermine Ross 128. Aisling Duval controls it as a Fortified system. At these figures about 41,000 control points of undermining drop it to Exploited at the cycle end. "
            + "These activities count there: Aid missions, Salvage and Transfer political data, and 11 more. Aid missions: Complete aid missions in the system. "
            + "Aisling Duval is weak to Holoscreen hacking and Transfer political data.",
            PowerplayHandler.Briefing(order, "Edmund Mahon").Text);
    }

    [Fact]
    public void TakingAnUndermineOrderIsBriefedLikeAnyOther()
    {
        _snapshot = Snapshot(Order(OrderKind.Defend, "Deciat"), Undermine("Ross 128", "Aisling Duval", PowerplayTiers.Fortified));
        Started();
        Take(OrderKind.Undermine, "Ross 128");

        var said = Assert.Single(Examine());

        Assert.Equal("strike coordinator", said.Handler!.Part);
        Assert.StartsWith("The order is to undermine Ross 128. Aisling Duval controls it as a Fortified system.", said.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Aisling Duval", "warm and idealistic; you speak of the people and of freedom")]
    [InlineData("Archon Delaine", "blunt and menacing; you speak of territory, tribute and the Kumo Crew")]
    [InlineData("A. Lavigny-Duval", "formal and martial; you speak of honour, law and the Empire")]
    [InlineData("Denton Patreus", "smooth and calculating; you speak of debts, leverage and the fleet")]
    [InlineData("Edmund Mahon", "courteous and diplomatic; you speak of trade, treaties and the Alliance")]
    [InlineData("Felicia Winters", "earnest and compassionate; you speak of aid, citizens and reform")]
    [InlineData("Jerome Archer", "firm and orderly; you speak of security and the Federation")]
    [InlineData("Li Yong-Rui", "brisk and commercial; you speak of contracts, margins and Sirius")]
    [InlineData("Nakato Kaine", "plain and principled; you speak of fairness and the Alliance's member worlds")]
    [InlineData("Pranav Antal", "calm and visionary; you speak of Utopia and the common good")]
    [InlineData("Yuri Grom", "terse and guarded; you speak of discipline and sovereignty")]
    [InlineData("Zemina Torval", "patrician and exacting; you speak of tradition, property and dues owed")]
    [InlineData("Somebody Else", "professional and courteous")]
    public void EachPowerHasItsMannerAndAnyOtherNameHasTheDefault(string power, string manner) =>
        Assert.Equal(manner, PowerplayHandler.MannerFor(power));

    [Fact]
    public void EveryPowerTheTableNamesHasAManner() =>
        Assert.All(PowerplayRanks.Powers, power => Assert.NotEqual("professional and courteous", PowerplayHandler.MannerFor(power)));

    [Fact]
    public void TheBriefGivesTheSpeakerTheFactsAndTheRuleAndNeedsNothingElse()
    {
        var line = PowerplayHandler.Briefing(Order(OrderKind.Contest, "Wolf 359"), Me);
        var brief = PowerplayHandler.Brief(line);

        Assert.Equal(
            "You are the field coordinator for \"Li Yong-Rui\", a galactic Power, speaking over comms to the Commander, a pilot pledged to \"Li Yong-Rui\". "
            + "Your manner is brisk and commercial; you speak of contracts, margins and Sirius.",
            brief.Speaker);
        Assert.Contains(line.Text, brief.Instruction, StringComparison.Ordinal);
        Assert.Contains("Use these facts and no others: add no number, name, place or event you were not given.", brief.Instruction, StringComparison.Ordinal);
        Assert.Contains("two or three short sentences", brief.Instruction, StringComparison.Ordinal);
        Assert.False(brief.NeedsPersona);
        Assert.False(brief.NeedsGameState);
        Assert.False(brief.NeedsAboutMe);
        Assert.False(brief.NeedsScenario);
    }

    [Fact]
    public void TheAnnouncementReachesTheBriefAndIsAlwaysPutToTheModel()
    {
        Started();
        Take(OrderKind.Defend, "Deciat");

        var said = Assert.Single(Examine());

        Assert.Equal(PowerplayHandler.Brief(said.Handler!).Instruction, FlavourBriefs.For(said, personalityEnabled: true)!.Instruction);
        Assert.True(new RewordChance(new Random(1)).ShouldReword(said, 0));
    }

    [Fact]
    public void TheVoiceIsPickedByThePowersNameAndIsTheSameInANewSession()
    {
        var speech = D47Settings.Defaults.Speech with { Provider = "edge", VoicesProvider = "edge" };
        string[] pool = ["en-US-AriaNeural", "en-GB-RyanNeural", "en-AU-NatashaNeural", "en-IE-ConnorNeural"];

        var first = PowerplayHandler.Voice(Me, speech, _ => new VoiceCast { Pool = pool });
        var second = PowerplayHandler.Voice(Me, speech, _ => new VoiceCast { Pool = pool });

        Assert.NotNull(first);
        Assert.Equal(first, second);
        Assert.Contains(first.VoiceId, pool);
    }

    [Fact]
    public void ThePowerplayHandlerRowIsOnByDefaultAndSwitchesTheCallout()
    {
        Assert.True(new CalloutSettings().PowerplayHandler);

        var engine = new CalloutEngine(NullLogger<CalloutEngine>.Instance);
        engine.Add(new PowerplayHandlerCallout(new NearbyFight()));

        Assert.True(engine.IsEnabled(PowerplayHandlerCallout.CalloutId));

        engine.SetEnabled(PowerplayHandlerCallout.CalloutId, false);

        Assert.False(engine.IsEnabled(PowerplayHandlerCallout.CalloutId));
    }
}
