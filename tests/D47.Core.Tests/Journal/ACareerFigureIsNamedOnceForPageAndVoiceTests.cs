using D47.Core.Journal;
using Xunit;

namespace D47.Core.Tests.Journal;

/// <summary>The label and unit of a career figure, shared by the Statistics page and <c>get_commander_statistics</c> (#553).</summary>
public class ACareerFigureIsNamedOnceForPageAndVoiceTests
{
    [Theory]
    [InlineData("Bounties_Claimed", "Bounties Claimed")]
    [InlineData("Search_And_Rescue", "Search And Rescue")]
    [InlineData("NpcCrew_Hired", "Npc Crew Hired")]
    [InlineData("FLEETCARRIER", "Fleet carrier")]
    [InlineData("Material_Trader_Stats", "Material trader")]
    [InlineData("PP2_Fines", "Powerplay fines")]
    [InlineData("PP2_Total_Fines", "Powerplay total fines")]
    [InlineData("PP2_Bounties_Received", "Powerplay bounties received")]
    [InlineData("PP2_Total_Bounties", "Powerplay total bounties")]
    [InlineData("PP2_Highest_Bounty", "Powerplay highest bounty")]
    [InlineData("pfb_received", "Pilots' Federation bounties received")]
    [InlineData("pfb_total", "Pilots' Federation bounties total")]
    [InlineData("pfb_highest", "Pilots' Federation highest bounty")]
    [InlineData("Payoff_shipscan_Count", "Payoffs on a ship scan")]
    [InlineData("Payoff_shipscan_Total", "Payoffs on a ship scan total")]
    [InlineData("Payoff_contact_Count", "Payoffs to a contact")]
    [InlineData("Payoff_contact_Total", "Payoffs to a contact total")]
    [InlineData("Payoff_underworld_Count", "Payoffs to a Record Cleaner")]
    [InlineData("Payoff_underworld_Total", "Payoffs to a Record Cleaner total")]
    public void AKeyReadsAsWords(string key, string label) => Assert.Equal(label, CareerStatistics.Label(key));

    [Theory]
    [InlineData("MercCoins_Current", 46, "46 Merc Coins")]
    [InlineData("Greatest_Distance_From_Start", 21345.678, "21345.68 ly")]
    [InlineData("Multicrew_Time_Total", 7260, "2h 1m")]
    [InlineData("Time_Played", 60, "1 minute")]
    [InlineData("Market_Profits", 902440000, "902,440,000 cr")]
    [InlineData("Bounties_Claimed", 1842, "1,842")]
    public void AFigureTakesTheUnitItsKeyNames(string key, double value, string shown) =>
        Assert.Equal(shown, CareerStatistics.Format(key, value));
}
