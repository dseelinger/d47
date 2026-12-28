using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Conversation;
using Xunit;

namespace D47.Core.Tests.Callouts;

/// <summary>Which callouts a model is allowed to rewrite.</summary>
public class OnlySomeLinesAreSaidInCharacterTests
{
    private static Announcement Danger() =>
        new("danger.shields", "Shields are down.", CalloutUrgency.Urgent);

    [Fact]
    public void ADangerCalloutIsSaidExactlyAsWritten()
    {
        Assert.Null(FlavourBriefs.For(Danger(), personalityEnabled: true));
    }

    /// <summary>
    /// A routine callout with no brief of its own goes out as authored too.
    /// </summary>
    [Theory]
    [InlineData("fuel.low")]
    [InlineData("route.progress")]
    [InlineData("discovery.42")]
    [InlineData("materials.full")]
    [InlineData("prospector.content")]
    [InlineData("checklist.step")]
    public void TheAuthoredCalloutsAreNotRewritten(string key)
    {
        Assert.Null(FlavourBriefs.For(new Announcement(key, "As written."), personalityEnabled: true));
    }

    /// <summary>
    /// Personality off silences all of it, including the carrier — a captain improvising is personality
    /// by any reading.
    /// </summary>
    [Fact]
    public void PersonalityOffLeavesEveryLineAlone()
    {
        var ambient = new Announcement($"{AmbientCallout.KeyPrefix}Docked", "Quiet out here.");
        var carrier = new Announcement("carrier.jump", "Jump complete.") { Voice = VoiceRole.CarrierCaptain };

        Assert.Null(FlavourBriefs.For(ambient, personalityEnabled: false));
        Assert.Null(FlavourBriefs.For(carrier, personalityEnabled: false));
    }

    /// <summary>
    /// An ambient remark is the core's own, so it gets the persona block and the live game state: it is
    /// about where the Commander actually is.
    /// </summary>
    [Fact]
    public void AnAmbientRemarkIsTheCoresOwnAndKnowsWhereItIs()
    {
        var brief = FlavourBriefs.For(
            new Announcement($"{AmbientCallout.KeyPrefix}Docked", "Quiet out here."), personalityEnabled: true);

        Assert.NotNull(brief);
        Assert.True(brief.NeedsPersona);
        Assert.True(brief.NeedsGameState);
        Assert.Null(brief.Speaker);
    }

 /// <summary>Spoken to the Commander, never narrated.</summary>
    [Fact]
    public void AnAmbientRemarkSpeaksToTheCommanderWithTheAuthoredLineAsTone()
    {
        var brief = FlavourBriefs.For(
            new Announcement($"{AmbientCallout.KeyPrefix}Docked", "Quiet out here."), personalityEnabled: true);

        Assert.NotNull(brief);
        Assert.Contains("speaking to the Commander", brief.Instruction, StringComparison.Ordinal);
        Assert.Contains("No scene-setting", brief.Instruction, StringComparison.Ordinal);
        Assert.Contains("\"Quiet out here.\"", brief.Instruction, StringComparison.Ordinal);
    }

    [Fact]
    public void AnAmbientRemarkIsToldNoOrderWasGiven()
    {
        var brief = FlavourBriefs.For(
            new Announcement($"{AmbientCallout.KeyPrefix}Docked", "Quiet out here."), personalityEnabled: true);

        Assert.NotNull(brief);
        Assert.Contains("the Commander has given no order", brief.Instruction, StringComparison.Ordinal);
        Assert.Contains("do not acknowledge or confirm anything", brief.Instruction, StringComparison.Ordinal);
    }

    /// <summary>The carrier's two roles are other people entirely.</summary>
    [Theory]
    [InlineData(VoiceRole.CarrierCaptain)]
    [InlineData(VoiceRole.TowerControl)]
    public void TheCarriersRolesAreNotTheShipsAi(VoiceRole role)
    {
        var brief = FlavourBriefs.For(
            new Announcement("carrier.jump", "Jump complete.") { Voice = role }, personalityEnabled: true);

        Assert.NotNull(brief);
        Assert.False(brief.NeedsPersona);
        Assert.False(brief.NeedsGameState);

        // A brief of its own instead, so the slot the persona block would occupy is not empty.
        Assert.NotNull(brief.Speaker);
        Assert.Contains("Never mention being an AI", brief.Speaker, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCaptainAndTheTowerAreDescribedAsDifferentPeople()
    {
        var captain = FlavourBriefs.For(
            new Announcement("carrier.jump", "x") { Voice = VoiceRole.CarrierCaptain }, personalityEnabled: true);

        var tower = FlavourBriefs.For(
            new Announcement("carrier.jump", "x") { Voice = VoiceRole.TowerControl }, personalityEnabled: true);

        Assert.NotEqual(captain!.Speaker, tower!.Speaker);
    }

    /// <summary>
    /// The carrier is asked to reword the authored line, so the authored text has to reach the
    /// instruction.
    /// </summary>
    [Fact]
    public void TheCarriersBriefCarriesTheLineItIsRewording()
    {
        var brief = FlavourBriefs.For(
            new Announcement("carrier.jump", "Jump complete.") { Voice = VoiceRole.CarrierCaptain },
            personalityEnabled: true);

        Assert.Contains("Jump complete.", brief!.Instruction, StringComparison.Ordinal);
    }

    /// <summary>
    /// The situation is read back off the key, because a batch may hold more than one ambient callout
    /// and the callout itself only remembers the last.
    /// </summary>
    [Fact]
    public void TheSituationIsReadBackOffTheKey()
    {
        Assert.Equal(
            AmbientSituation.Docked, FlavourBriefs.SituationOf($"{AmbientCallout.KeyPrefix}Docked"));
    }

    /// <summary>A key naming a situation this build does not have is None rather than a throw.</summary>
    [Fact]
    public void AnUnknownSituationIsNoneRatherThanAFailure()
    {
        Assert.Equal(
            AmbientSituation.None, FlavourBriefs.SituationOf($"{AmbientCallout.KeyPrefix}Spelunking"));
    }
    /// <summary>A core's first line goes through the model too, as a rewording.</summary>
    [Fact]
    public void ACoresFirstLineIsRewordedRatherThanRead()
    {
        var brief = FlavourBriefs.Introducing("Systems answering, Commander.", personalityEnabled: true);

        Assert.NotNull(brief);
        Assert.True(brief.NeedsPersona);

        // The authored line is handed over, because this is a rewording and not a composition: a first line
        // carries things a Commander needs, and a model asked to improvise a greeting would lose them.
        Assert.Contains("Systems answering, Commander.", brief.Instruction, StringComparison.Ordinal);
        Assert.Contains("not the same sentences", brief.Instruction, StringComparison.Ordinal);
        Assert.Contains("add nothing you were not given", brief.Instruction, StringComparison.Ordinal);

        // And nothing about where the Commander is: the line is about the core.
        Assert.False(brief.NeedsGameState);
    }

    /// <summary>
    /// Personality off means said exactly as written — the same rule every announcement follows, and
    /// the reason a Commander who has turned it off hears the authored line unchanged.
    /// </summary>
    [Fact]
    public void WithPersonalityOffTheAuthoredFirstLineIsSaidAsWritten()
    {
        Assert.Null(FlavourBriefs.Introducing("Systems answering, Commander.", personalityEnabled: false));
    }

    /// <summary>A core with no authored line has nothing to reword, which is not an error.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ACoreWithNothingAuthoredIsNotAsked(string? intro)
    {
        Assert.Null(FlavourBriefs.Introducing(intro, personalityEnabled: true));
    }

    /// <summary>
 /// Every line the ship's AI says to the Commander knows who the Commander is: the
    /// ambient remarks, the opening line and a core's first words all carry the sheet.
    /// </summary>
    [Fact]
    public void TheShipsAiKnowsWhoItIsFlyingWith()
    {
        var ambient = FlavourBriefs.For(
            new Announcement($"{AmbientCallout.KeyPrefix}Docked", "Quiet out here.") { Variant = 1 },
            personalityEnabled: true);
        var greeting = FlavourBriefs.For(
            new Announcement(ContinuityCallout.Key, "Good evening, Commander. Ready to go."),
            personalityEnabled: true);
        var intro = FlavourBriefs.Introducing("Systems answering, Commander.", personalityEnabled: true);

        Assert.True(ambient!.NeedsAboutMe);
        Assert.True(greeting!.NeedsAboutMe);
        Assert.True(intro!.NeedsAboutMe);
    }

    /// <summary>
    /// A row of synonyms for "ready" is worse than one plain greeting (#64): the instruction forbids
    /// dressing the word up in a core's own vocabulary rather than relying on the model to notice.
    /// </summary>
    [Fact]
    public void TheGreetingIsToldNotToInventASynonymOfReady()
    {
        var greeting = FlavourBriefs.For(
            new Announcement(ContinuityCallout.Key, "Good evening, Commander. Ready to go."),
            personalityEnabled: true);

        Assert.Contains("without reaching for a synonym", greeting!.Instruction, StringComparison.Ordinal);
    }

    /// <summary>
    /// The carrier's tower does not, for the reason it gets no persona: a stranger on a comms channel
    /// does not know the Commander's history.
    /// </summary>
    [Theory]
    [InlineData(VoiceRole.CarrierCaptain)]
    [InlineData(VoiceRole.TowerControl)]
    public void AStrangerDoesNotKnowTheCommandersHistory(VoiceRole role)
    {
        var brief = FlavourBriefs.For(
            new Announcement("carrier.jump", "Jump complete.") { Voice = role }, personalityEnabled: true);

        Assert.False(brief!.NeedsAboutMe);
        Assert.False(brief.NeedsStory);
    }

    /// <summary>The two flags correlate and are not the same flag.</summary>
    [Fact]
    public void WhoseVoiceAndWhoItKnowsAreSeparateFlags()
    {
        var persona = typeof(FlavourBrief).GetProperty(nameof(FlavourBrief.NeedsPersona));
        var aboutMe = typeof(FlavourBrief).GetProperty(nameof(FlavourBrief.NeedsAboutMe));

        Assert.NotNull(persona);
        Assert.NotNull(aboutMe);
        Assert.NotEqual(persona, aboutMe);
    }

    /// <summary>
    /// The sheet always, the story sometimes — and which remark carries the story is read off the
    /// announcement's index, so it is decided by the same count that picked the stock line and never by
    /// a clock.
    /// </summary>
    [Fact]
    public void TheStoryRidesOnOneAmbientRemarkInEvery()
    {
        var carried = Enumerable.Range(0, CommanderStory.StoryEvery)
            .Select(variant => FlavourBriefs.For(
                new Announcement($"{AmbientCallout.KeyPrefix}Docked", "Quiet out here.") { Variant = variant },
                personalityEnabled: true)!)
            .Count(brief => brief.NeedsStory);

        Assert.Equal(1, carried);
    }

    /// <summary>Only the ambient remarks are written often enough for "sometimes" to mean anything.</summary>
    [Fact]
    public void TheGreetingAndTheIntroductionCarryTheSheetAndNotTheStory()
    {
        var greeting = FlavourBriefs.For(
            new Announcement(ContinuityCallout.Key, "Good evening, Commander. Ready to go."),
            personalityEnabled: true);
        var intro = FlavourBriefs.Introducing("Systems answering, Commander.", personalityEnabled: true);

        Assert.False(greeting!.NeedsStory);
        Assert.False(intro!.NeedsStory);
    }
}
