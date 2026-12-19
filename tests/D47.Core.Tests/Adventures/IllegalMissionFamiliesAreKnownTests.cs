using D47.Core.Adventures;
using Xunit;

namespace D47.Core.Tests.Adventures;

public sealed class IllegalMissionFamiliesAreKnownTests
{
    [Theory]
    [InlineData("Mission_OnFoot_AssassinationIllegal_Covert_MB")]
    [InlineData("Mission_OnFoot_Heist_Covert_MB")]
    [InlineData("Mission_OnFoot_Sabotage_Power_MB")]
    [InlineData("mission_onfoot_salvageillegal")]
    [InlineData("Mission_OnFoot_Heist")]
    public void ACrimeAgainstItsTargetIsIllegal(string name) => Assert.True(MissionFamilies.IsIllegal(name));

    [Theory]
    [InlineData("Mission_OnFoot_Assassination_MB")]
    [InlineData("Mission_OnFoot_Salvage_MB")]
    [InlineData("Mission_OnFoot")]
    [InlineData("Mission_Courier")]
    [InlineData(null)]
    public void AnyOtherMissionIsNot(string? name) => Assert.False(MissionFamilies.IsIllegal(name));
}
