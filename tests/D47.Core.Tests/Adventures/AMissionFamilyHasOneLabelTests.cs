using D47.Core.Adventures;
using D47.Core.Stories;
using Xunit;

namespace D47.Core.Tests.Adventures;

public sealed class AMissionFamilyHasOneLabelTests
{
    [Theory]
    [InlineData("Mission_Rescue", "liberate or surface recovery")]
    [InlineData("Mission_Assassinate", "assassination")]
    [InlineData("Mission_PassengerBulk", "passenger")]
    [InlineData("Mission_PassengerVIP", "VIP passenger")]
    [InlineData("Mission_LongDistanceExpedition", "long-distance expedition")]
    [InlineData("Mission_Smuggle", "smuggling")]
    [InlineData("Mission_OnFoot_Smuggle", "on-foot smuggling")]
    [InlineData("Mission_OnFoot_RebootRestore", "on-foot restore")]
    [InlineData("Mission_OnFoot_AssassinationIllegal", "illegal on-foot assassination")]
    [InlineData("Mission_OnFoot_MassacreIllegal", "illegal on-foot massacre")]
    [InlineData("Mission_OnFoot_OnslaughtIllegal", "illegal on-foot onslaught")]
    [InlineData("Mission_OnFoot_SalvageIllegal", "illegal on-foot salvage")]
    [InlineData("Mission_OnFoot_Heist", "on-foot heist")]
    [InlineData("Mission_Courier", "courier")]
    [InlineData("Mission_Collect", "collect")]
    [InlineData("Mission_Disable", "disable")]
    public void AFamilyReadsAsItsLabel(string family, string label) =>
        Assert.Equal(label, MissionFamilies.Word(family));

    [Fact]
    public void ARescueMissionObjectiveUsesTheBoardsWords()
    {
        var counted = new AdventureTrigger { Kind = TriggerKind.Mission, Count = 3, MissionFamily = "Mission_Rescue" };
        var taken = new AdventureTrigger { Kind = TriggerKind.MissionTaken, Handle = "parcel", MissionFamily = "Mission_Rescue" };

        Assert.Equal("Liberate or surface recovery missions: 0 of 3", counted.Progress(0));
        Assert.Contains("complete 3 liberate or surface recovery missions", counted.Describe(), StringComparison.Ordinal);
        Assert.StartsWith("take one liberate or surface recovery mission", taken.Describe(), StringComparison.Ordinal);
    }

    [Fact]
    public void AVipPassengerObjectiveHasNoSingleLetterWords() =>
        Assert.Equal("VIP passenger missions: 0 of 2", new AdventureTrigger { Kind = TriggerKind.Mission, Count = 2, MissionFamily = "Mission_PassengerVIP" }.Progress(0));
}
