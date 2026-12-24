using D47.Core.Callouts;
using D47.Core.Campaigns;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using D47.TestSupport;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.Core.Tests.Campaigns.CampaignReports;

namespace D47.Core.Tests.Callouts;

/// <summary>The Liaison briefs the campaign faction's closest wars, civil wars and elections once per BGS tick.</summary>
public sealed class TheLiaisonBriefsEveryWarAndElectionTests
{
    private readonly MemoryFileSystem _files = new();

    private readonly CampaignStore _store;

    private readonly CommanderGameState _state = new(new CommanderIdentity("F1", "Fixture"));

    private CampaignFrontsSnapshot? _snapshot;

    private DateTimeOffset _clock = Now;

    private DateTimeOffset? _tick = Now.AddHours(-2);

    public TheLiaisonBriefsEveryWarAndElectionTests()
    {
        _store = new CampaignStore("campaigns.json", _files, NullLogger<CampaignStore>.Instance);
        _store.SetFaction("F1", Us, clearIntents: false);
    }

    private static FactionNeighbour Rival(string state, bool active = true) =>
        new("Lave Purple Gang", 0.2)
        {
            ActiveStates = active ? [state] : [],
            PendingStates = active ? [] : [state],
        };

    private void Hold(params FactionSystem[] systems)
    {
        var report = Report(systems);

        _snapshot = new CampaignFrontsSnapshot("F1", Us, report, _clock, [], _clock, null, null);
    }

    private void AllThree() => Hold(
        Place("Diso", 0.4, active: ["War"], others: [Rival("War")]),
        Place("Lave", 0.4, pending: ["Civil war"], others: [Rival("Civil war", active: false)]),
        Place("Leesti", 0.4, pending: ["Election"], others: [Rival("Election", active: false)]));

    private CampaignLiaisonCallout Liaison(CampaignStore? store = null) => new(new NearbyFight())
    {
        Campaigns = store ?? _store,
        Fronts = () => _snapshot,
        LastTick = () => _tick,
        TopicOn = topic => topic != BgsTopic.War || _wars,
    };

    private bool _wars = true;

    private List<Announcement> Examine(CampaignLiaisonCallout liaison, bool priming = false, StatusFlags flags = StatusFlags.Docked) =>
        [.. liaison.Examine(new CalloutContext(_clock, priming, _state, new GameStatus { Flags = flags }, NavRoute.None, []))];

    private CampaignLiaisonCallout Started(CampaignStore? store = null)
    {
        var liaison = Liaison(store);
        Examine(liaison, priming: true);
        return liaison;
    }

    /// <summary>A system in conflict <paramref name="x"/> light years from the origin, or with no known position.</summary>
    private static FactionSystem Fight(string name, double? x, string state = "War", bool active = true) =>
        Place(name, 0.4, active: active ? [state] : [], pending: active ? [] : [state], others: [Rival(state, active)]) with
        {
            Position = x is { } along ? new StarPosition(along, 0, 0) : null,
        };

    private void Arrive(string system, int x = 0)
    {
        var line = $$"""{ "timestamp":"2026-11-09T11:00:00Z", "event":"FSDJump", "StarSystem":"{{system}}", "SystemAddress":1, "StarPos":[{{x}},0,0] }""";

        Assert.True(JournalEvent.TryParse(line, NullLogger.Instance, out var jump));
        _state.Apply(jump!);
    }

    private string Briefing() => Assert.Single(Examine(Started())).Text;

    private static void AssertInOrder(string text, params string[] parts)
    {
        var at = parts.Select(part => text.IndexOf(part, StringComparison.Ordinal)).ToList();

        Assert.True(!at.Contains(-1) && at.SequenceEqual(at.Order()), text);
    }

    [Fact]
    public void OneLineNamesEveryConflictActiveBeforePendingThenTheNearest()
    {
        Arrive("Sol");
        Hold(Fight("Diso", 30), Fight("Lave", 5, "Civil war", active: false), Fight("Leesti", 12, "Election"));

        var said = Assert.Single(Examine(Started()));

        Assert.Equal(CampaignLiaisonCallout.KeyPrefix + "conflicts", said.Key);
        Assert.Equal(
            "Kestrel Reach Compact is in 3 conflicts. "
            + "In Leesti, 12 light years away: active election against Lave Purple Gang. "
            + "In Diso, 30 light years away: active war against Lave Purple Gang. "
            + "In Lave, 5 light years away: pending civil war against Lave Purple Gang. "
            + "All 3 are on the BGS page of the Commander tab, under Fronts.",
            said.Text);
    }

    [Fact]
    public void WithMoreThanThreeTheLineGivesTheTotalAndNamesTheClosestThree()
    {
        Arrive("Sol");
        Hold(Fight("Diso", 40), Fight("Lave", 12.4), Fight("Leesti", 17.6, "Election"), Fight("Zaonce", 23));

        var said = Assert.Single(Examine(Started()));

        Assert.StartsWith("Kestrel Reach Compact is in 4 conflicts. The closest three: In Lave, 12 light years away:", said.Text, StringComparison.Ordinal);
        AssertInOrder(said.Text, "In Lave, 12", "In Leesti, 18", "In Zaonce, 23");
        Assert.DoesNotContain("Diso", said.Text, StringComparison.Ordinal);
        Assert.EndsWith("All 4 are on the BGS page of the Commander tab, under Fronts.", said.Text, StringComparison.Ordinal);
        Assert.Equal(["Lave", "Leesti", "Zaonce"], said.Liaison!.Systems);
    }

    [Fact]
    public void ANearerPendingConflictIsNotNamedWhenThreeAreActive()
    {
        Arrive("Sol");
        Hold(Fight("Diso", 40), Fight("Lave", 2, active: false), Fight("Leesti", 17), Fight("Zaonce", 23));

        var said = Briefing();

        AssertInOrder(said, "The closest three active ones: ", "In Leesti", "In Zaonce", "In Diso");
        Assert.DoesNotContain("In Lave", said, StringComparison.Ordinal);
    }

    [Fact]
    public void TwoActiveAreFollowedByTheNearerOfTwoPending()
    {
        Arrive("Sol");
        Hold(Fight("Diso", 40), Fight("Lave", 9, active: false), Fight("Leesti", 17), Fight("Zaonce", 3, active: false));

        var said = Briefing();

        AssertInOrder(said, "Three of them: ", "In Leesti", "In Diso", "In Zaonce");
        Assert.DoesNotContain("In Lave", said, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCommandersOwnSystemIsThisSystemAndOneWithNoPositionComesLastWithNoDistance()
    {
        Arrive("Lave", 9);
        Hold(Fight("Diso", null), Fight("Leesti", 10), Fight("Lave", 9));

        AssertInOrder(Briefing(), "In this system, Lave: active war", "In Leesti, 1 light year away: active war", "In Diso: active war");
    }

    [Fact]
    public void WithTheCommandersPositionNotKnownTheOrderIsStatusThenNameWithNoDistances()
    {
        Hold(Fight("Zaonce", 3), Fight("Diso", 1, active: false), Fight("Lave", 40), Fight("Ateni", 2, active: false));

        var said = Briefing();

        AssertInOrder(said, "Three of them: In Lave: active", "In Zaonce: active", "In Ateni: pending");
        Assert.DoesNotContain("light year", said, StringComparison.Ordinal);
        Assert.DoesNotContain("Diso", said, StringComparison.Ordinal);
    }

    [Fact]
    public void ABriefingThatWaitedMeasuresFromWhereTheCommanderIsWhenItIsSaid()
    {
        Arrive("Sol");
        Hold(Fight("Diso", 10), Fight("Lave", 20), Fight("Leesti", 30), Fight("Zaonce", 40));
        var liaison = Started();

        Assert.Empty(Examine(liaison, flags: StatusFlags.Supercruise));

        Arrive("Riedquat", 45);
        var said = Assert.Single(Examine(liaison)).Text;

        AssertInOrder(said, "In Zaonce, 5 light", "In Leesti, 15 light", "In Lave, 25 light");
        Assert.DoesNotContain("Diso", said, StringComparison.Ordinal);
    }

    [Fact]
    public void ATopicTurnedOffWhileTheBriefingWaitsIsNeitherCountedNorNamed()
    {
        Hold(Fight("Diso", 10), Fight("Lave", 20, "Election"));
        var liaison = Started();
        Assert.Empty(Examine(liaison, flags: StatusFlags.Supercruise));

        _wars = false;

        Assert.Equal(
            "Kestrel Reach Compact is in 1 conflict. In Lave: active election against Lave Purple Gang. "
            + "It is on the BGS page of the Commander tab, under Fronts.",
            Assert.Single(Examine(liaison)).Text);
    }

    [Fact]
    public void WithWarCalloutsOffTheBriefingNamesTheElectionAndNotTheWar()
    {
        Hold(
            Place("Diso", 0.4, active: ["War"], others: [Rival("War")]),
            Place("Leesti", 0.4, pending: ["Election"], others: [Rival("Election", active: false)]));
        _wars = false;

        var said = Assert.Single(Examine(Started()));

        Assert.Contains("Leesti", said.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Diso", said.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void WithWarAndElectionCalloutsOffTheBriefingIsNotSaid()
    {
        AllThree();
        var liaison = Liaison();
        liaison.TopicOn = topic => topic == BgsTopic.Other;
        Examine(liaison, priming: true);

        Assert.Empty(Examine(liaison));
    }

    [Fact]
    public void ATickNotYetBriefedIsBriefedOnTheFirstPassWithAReportAndNotAgain()
    {
        AllThree();

        var liaison = Started();

        Assert.Single(Examine(liaison));
        Assert.Empty(Examine(liaison));
    }

    [Fact]
    public void ATickBriefedAndSavedIsNotBriefedAgainAfterARestart()
    {
        AllThree();
        Assert.Single(Examine(Started()));

        var reloaded = new CampaignStore("campaigns.json", _files, NullLogger<CampaignStore>.Instance);
        reloaded.Load();

        Assert.Equal(_tick, reloaded.For("F1").ConflictsBriefed);
        Assert.Empty(Examine(Started(reloaded)));
    }

    [Fact]
    public void ABriefingBeforeATickIsGivenAgainAfterTheNextTick()
    {
        AllThree();
        var liaison = Started();
        Assert.Single(Examine(liaison));

        _tick = Now.AddMinutes(-5);

        Assert.Single(Examine(liaison));
        Assert.Empty(Examine(liaison));
    }

    [Fact]
    public void AnOpponentThatIsOneOfSeveralIsNotYetKnown()
    {
        Hold(Place("Diso", 0.4, active: ["War"], others: [Rival("War"), new FactionNeighbour("Second Rival", 0.1) { ActiveStates = ["War"] }]));

        var said = Assert.Single(Examine(Started()));

        Assert.Contains("opponent not yet known", said.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void NothingIsSaidWithoutConflictsAndTheBriefingWaitsOutSupercruise()
    {
        Hold(Place("Diso", 0.4));

        var quiet = Started();

        Assert.Empty(Examine(quiet));

        AllThree();
        _tick = Now.AddMinutes(-5);

        Assert.Empty(Examine(quiet, flags: StatusFlags.Supercruise));
        Assert.Single(Examine(quiet, flags: StatusFlags.InMainShip));
    }
}
