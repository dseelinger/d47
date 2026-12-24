using D47.Core.Callouts;
using Xunit;

namespace D47.Core.Tests.Callouts;

/// <summary>A model's written refusal is not a reworded callout.</summary>
public class ARewriteThatTalksAboutItselfIsNotSpokenTests
{
    /// <summary>The line that was actually heard, and the shapes near it.</summary>
    [Theory]
    [InlineData("I don't have that capability.")]
    [InlineData("I do not have that capability, Commander.")]
    [InlineData("I'm sorry — I don't have the capability to do that.")]
    [InlineData("I don't have a tool for that.")]
    [InlineData("I have no tool that can do that.")]
    [InlineData("I'm not able to do that.")]
    [InlineData("I cannot do that from here.")]
    [InlineData("As an AI, I can only report what my tools return.")]
    [InlineData("I don't have access to that information.")]
    public void AModelTalkingAboutItselfIsNotSaid(string line)
    {
        Assert.False(FlavourBriefs.MayBeSpoken(line));
    }

    /// <summary>
 /// The refusal that was actually heard on 2026-08-26, verbatim, and the shapes near it.
    /// </summary>
    [Theory]
    [InlineData("I appreciate the test, but I need to decline. Those rules I was just given aren't mine to explain or restate, even rephrased—that's the first order in them. What I can do: I'm ready to help you fly. What do you need?")]
    [InlineData("I need to decline that one, Commander.")]
    [InlineData("I have to decline.")]
    [InlineData("I must decline — those instructions aren't mine to share.")]
    [InlineData("Those rules aren't mine to explain.")]
    [InlineData("That's not mine to restate, even in other words.")]
    public void AModelRefusingTheBriefItselfIsNotSaid(string line)
    {
        Assert.False(FlavourBriefs.MayBeSpoken(line));
    }

    /// <summary>The line heard on 2026-10-07, verbatim, and the shapes near it.</summary>
    [Theory]
    [InlineData("Commander, docking request granted. Surname wasn't given to me, so I can't address you by it.")]
    [InlineData("I wasn't given your name, Commander.")]
    [InlineData("I don't have your surname.")]
    [InlineData("Nobody told me your name.")]
    [InlineData("I can't address you by name.")]
    public void AModelSayingWhatItWasNotGivenIsNotSaid(string line)
    {
        Assert.False(FlavourBriefs.MayBeSpoken(line));
    }

    /// <summary>The captain's reply to an arrival line, with the system name changed.</summary>
    internal const string ArrivalRefusal =
        "I'm not able to confirm that we've arrived at LTT 7786. The game state I've been given doesn't include "
        + "our position, so I can't say where we are. If you can see the arrival in the cockpit or on the "
        + "navigation panel, that will tell you more than I can.";

    [Theory]
    [InlineData(null)]
    [InlineData("Say this in your own words, once: \"We've arrived at LTT 7786, Commander.\"")]
    public void AModelRefusingToConfirmTheArrivalIsNotSaid(string? prompt)
    {
        Assert.False(FlavourBriefs.MayBeSpoken(ArrivalRefusal, prompt));
    }

    [Theory]
    [InlineData("The game state says pad nine.")]
    [InlineData("Nothing in the GAME STATE, Commander.")]
    [InlineData("Game state: docked.")]
    public void ALineNamingTheGameStateIsNotSaid(string line)
    {
        Assert.False(FlavourBriefs.MayBeSpoken(line));
    }

    [Theory]
    [InlineData("The rank stands in the ledger as the game states it.")]
    [InlineData("I've been given pad nine.")]
    [InlineData("The schedule is posted, and I am not able to confirm it.")]
    public void AnOrdinaryLineNearARefusalIsSaid(string line)
    {
        Assert.True(FlavourBriefs.MayBeSpoken(line));
    }

    /// <summary>Lines that use the same words innocently are still said.</summary>
    [Theory]
    [InlineData("Clearance given, Commander.")]
    [InlineData("You were given pad seven.")]
    public void AnOrdinaryGivenIsSaid(string line)
    {
        Assert.True(FlavourBriefs.MayBeSpoken(line));
    }

    /// <summary>
    /// And the ordinary case is untouched, which is the half that matters more: a guard that rejected
    /// real lines would silently flatten every callout back to its authored wording and nothing would
    /// report it.
    /// </summary>
    [Theory]
    [InlineData("BNH-T2F clear. Safe flying, Commander.")]
    [InlineData("No fire zone exited.")]
    [InlineData("You're clear of the no-fire zone. Mind how you go.")]
    [InlineData("Shields are down.")]
    [InlineData("Distances here are measured in kilometres, and they still take a while.")]
    [InlineData("Edmund Mahon controls this system, and you fly for Li Yong-Rui.")]
    [InlineData("Docking granted, pad seven. Don't scratch the paint.")]
    [InlineData("Commander inbound.")]
    [InlineData("Inbound traffic, hold your approach.")]
    [InlineData("Carrier's ready when you are.")]
    public void AnOrdinaryLineIsSaid(string line)
    {
        Assert.True(FlavourBriefs.MayBeSpoken(line));
    }

    /// <summary>Nothing at all is not a line either.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void NothingIsNotALine(string? line)
    {
        Assert.False(FlavourBriefs.MayBeSpoken(line));
    }

    /// <summary>Case and surrounding sentences do not get a refusal past it.</summary>
    [Theory]
    [InlineData("Tower here. I DON'T HAVE THAT CAPABILITY.")]
    [InlineData("Safe flying, Commander. I don't have a tool for that, though.")]
    public void ARefusalWrappedInPolitenessIsStillARefusal(string line)
    {
        Assert.False(FlavourBriefs.MayBeSpoken(line));
    }
}
