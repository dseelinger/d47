using D47.Core.Adventures;
using D47.Core.Stories;
using Xunit;

namespace D47.Core.Tests.Adventures;

public sealed class AMissionFamilyHasOneLabelTests
{
    [Fact]
    public void EveryDrawableFamilyLabelOpensItsHowToLine()
    {
        var mismatched = ChapterActivities.All
            .Where(row => row.Kind == TriggerKind.Mission && row.Family is not null)
            .Select(row => (row.Family, Opening: MissionFamilies.Word(row.Family) + " missions", Line: MissionHowTo.For(row.Family)))
            .Where(entry => entry.Line is null || !entry.Line.StartsWith(entry.Opening, StringComparison.OrdinalIgnoreCase))
            .Select(entry => entry.Family)
            .ToList();

        Assert.Empty(mismatched);
    }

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
        Assert.Equal("complete liberate or surface recovery missions", RefusedActivities.Phrase("mission:Mission_Rescue"));
    }

    [Fact]
    public void AVipPassengerObjectiveHasNoSingleLetterWords() =>
        Assert.Equal("VIP passenger missions: 0 of 2", new AdventureTrigger { Kind = TriggerKind.Mission, Count = 2, MissionFamily = "Mission_PassengerVIP" }.Progress(0));
}
