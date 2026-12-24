using D47.Core.Adventures;
using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Persona;
using Xunit;

namespace D47.Core.Tests.Callouts;

/// <summary>The ship's lines about a moment that have a brief of their own, and what a reply to one may say.</summary>
public class AMomentIsSaidInTheCoresOwnWordsTests
{
    public static TheoryData<string, string, string> Moments => new()
    {
        { LongJumpCallout.Key, "A long crossing to Colonia. 24 seconds so far.", "Colonia is taking its time. 24 seconds in the tunnel and counting." },
        { ArrivalCallout.KeyPrefix + "home", "Home. Welcome back to Shinrarta Dezhra.", "Shinrarta Dezhra. It is good to be home, Commander." },
        { ArrivalCallout.KeyPrefix + "ships", "3 of your ships are stored here.", "You have 3 ships waiting for you here." },
        { RivalTerritoryCallout.KeyPrefix + "Lave", "Hostile territory. Be on guard.", "Stay sharp. This is enemy space." },
        { ShipTransferCallout.Key, "Your Python has arrived at Jameson Memorial.", "The Python just turned up at Jameson Memorial." },
        { OrganicsStarCallout.KeyPrefix + "42", "Class F star. Worth a full scan for organics.", "A class F star. Scan everything here, there may be organics." },
        { AdventureCallout.AckPrefix + "the-lantern-route.0", "That's it.", "Neatly handled, Commander." },
        { FootfallCallout.KeyPrefix + "42.7", "Congratulations. You are the first human to set foot on this body.", "Nobody has ever stood here before you. Congratulations, Commander." },
    };

    [Theory]
    [MemberData(nameof(Moments))]
    public void TheCoreIsAskedForItAndAnOrdinaryReplyMayBeSpoken(string key, string line, string reply)
    {
        var brief = FlavourBriefs.For(new Announcement(key, line), personalityEnabled: true);

        Assert.NotNull(brief);
        Assert.True(brief.NeedsPersona);
        Assert.Contains($"\"{line}\"", brief.Instruction, StringComparison.Ordinal);
        Assert.True(FlavourBriefs.MayBeSpoken(reply, brief.Instruction), reply);
    }

    [Theory]
    [MemberData(nameof(Moments))]
    public void WithPersonalityOffItIsSaidAsWritten(string key, string line, string reply)
    {
        Assert.Null(FlavourBriefs.For(new Announcement(key, line), personalityEnabled: false));
        Assert.NotEqual(line, reply);
    }

    [Fact]
    public void AWarningAboutRivalSpaceTakesNoHumor()
    {
        var warning = new Announcement(RivalTerritoryCallout.KeyPrefix + "Lave", "Hostile territory. Be on guard.");

        Assert.Null(FlavourBriefs.HumorGroupOf(warning, FlavourBriefs.For(warning, personalityEnabled: true)!));
    }

    [Theory]
    [InlineData("footfall-approach.42.7")]
    [InlineData("discovery.42")]
    [InlineData("unrecorded-target.42")]
    public void ItsNeighborsStayAsWritten(string key) =>
        Assert.Null(FlavourBriefs.For(new Announcement(key, "As written."), personalityEnabled: true));

    private static Announcement Notice(string key, bool onFoot, VoiceRole voice = VoiceRole.Comms) =>
        new("message.canned.STATION", "The standard line.") { MessageKey = key + ";", OnFoot = onFoot, Voice = voice, CommsChannel = "npc" };

    private static Task<Announcement?> Vary(Announcement notice, string reply) =>
        new Rewording(new RewordChance(new Random(1)), null).VaryAsync(
            notice,
            hasModel: true,
            personalityEnabled: true,
            rewordPercent: 100,
            () => ShipFacts.Unknown,
            commanderName: null,
            (_, _, _) => Task.FromResult(new FlavourReply(reply)));

    [Theory]
    [InlineData(false, "\"keep weapons stowed\"")]
    [InlineData(true, "\"keep weapons holstered\"")]
    public void ANoFireZoneIsBuiltOnHowWeaponsAreKept(bool onFoot, string order)
    {
        var brief = FlavourBriefs.For(Notice(StationNotices.Entered, onFoot), personalityEnabled: true);

        Assert.NotNull(brief);
        Assert.False(brief.NeedsPersona);
        Assert.Contains(order, brief.Instruction, StringComparison.Ordinal);
        Assert.Contains("traffic control", brief.Speaker, StringComparison.Ordinal);
        Assert.Null(FlavourBriefs.HumorGroupOf(Notice(StationNotices.Entered, onFoot), brief));
    }

    [Fact]
    public void YourOwnTowerSaysItsOwnNotice() =>
        Assert.Contains(
            "tower controller",
            FlavourBriefs.For(Notice(StationNotices.Entered, false, VoiceRole.TowerControl), personalityEnabled: true)!.Speaker,
            StringComparison.Ordinal);

    [Theory]
    [InlineData(StationNotices.Entered, false, "Pilot, you are in our no-fire zone. Weapons stowed, please.")]
    [InlineData(StationNotices.Entered, true, "This is a no-fire zone, pilot. Holster your weapon.")]
    [InlineData(StationNotices.Exited, false, "Pilot, you are clear of our no-fire zone.")]
    public async Task ANoticeThatKeepsItsMeaningIsSaid(string key, bool onFoot, string reply) =>
        Assert.Equal(reply, (await Vary(Notice(key, onFoot), reply))!.Text);

    [Theory]
    [InlineData(StationNotices.Entered, false, "Welcome to the station, pilot.")]
    [InlineData(StationNotices.Entered, false, "No-fire zone, pilot. Weapons holstered.")]
    [InlineData(StationNotices.Entered, true, "No-fire zone, pilot. Weapons stowed.")]
    [InlineData(StationNotices.Entered, false, "The no-fire zone is live, pilot. Weapons stowed.")]
    [InlineData(StationNotices.Entered, false, "Keep out of the no-fire zone and keep weapons stowed.")]
    [InlineData(StationNotices.Exited, false, "You are in the no-fire zone, pilot.")]
    [InlineData(StationNotices.Exited, false, "You have left the no-fire zone. Keep weapons stowed.")]
    public async Task ANoticeThatLosesItsMeaningIsSaidAsWritten(string key, bool onFoot, string reply) =>
        Assert.Equal("The standard line.", (await Vary(Notice(key, onFoot), reply))!.Text);
}
