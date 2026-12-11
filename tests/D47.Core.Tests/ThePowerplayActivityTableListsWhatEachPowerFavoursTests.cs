using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests;

public sealed class ThePowerplayActivityTableListsWhatEachPowerFavoursTests
{
    [Fact]
    public void EveryPowerTheTableNamesIsAPowerTheRankTableKnows()
    {
        var named = PowerplayActivities.All.SelectMany(a => a.FavouredBy.Concat(a.Weak)).Distinct();

        Assert.All(named, power => Assert.Contains(power, PowerplayRanks.Powers));
    }

    [Theory]
    [InlineData(PowerplayTarget.Acquisition)]
    [InlineData(PowerplayTarget.AcquisitionConflict)]
    [InlineData(PowerplayTarget.Reinforcement)]
    [InlineData(PowerplayTarget.Undermining)]
    [InlineData(PowerplayTarget.StrongholdCarrier)]
    public void EveryTargetHasRows(PowerplayTarget target)
    {
        Assert.NotEmpty(PowerplayActivities.ActivitiesFor(target));
    }

    [Fact]
    public void ARowFavouredByEveryPowerNamesAllTwelve()
    {
        var transport = PowerplayActivities.ActivitiesFor(PowerplayTarget.Acquisition)
            .Single(a => a.Id == "transport-commodities");

        Assert.Equal(12, transport.FavouredBy.Count);
    }

    [Fact]
    public void FavouredActivitiesAreTheOnesThePowerIsListedOn()
    {
        var favoured = PowerplayActivities.FavouredBy(PowerplayTarget.Acquisition, "archon delaine")
            .Select(a => a.Id)
            .ToList();

        Assert.Contains("upload-malware", favoured);
        Assert.Contains("retrieve-goods", favoured);
        Assert.DoesNotContain("bounty-hunting", favoured);
    }

    [Fact]
    public void APowerIsWeakToTwoActivities()
    {
        var weak = PowerplayActivities.WeakTo("Aisling Duval").Select(a => a.Id).ToList();

        Assert.Equal(["holoscreen-hacking", "transfer-political-data"], weak);
    }

    [Fact]
    public void EveryPowerIsWeakToTwoActivities()
    {
        Assert.All(PowerplayRanks.Powers, power => Assert.Equal(2, PowerplayActivities.WeakTo(power).Count));
    }

    [Fact]
    public void BountyHuntingUnderminesOnlyAgainstThePowersWeakToIt()
    {
        var bounty = PowerplayActivities.ActivitiesFor(PowerplayTarget.Undermining).Single(a => a.Id == "bounty-hunting");

        Assert.True(bounty.WeakOnly);
        Assert.Equal(["Archon Delaine"], bounty.Weak);
    }

    [Fact]
    public void OnlyTheAidMissionsRowForAConflictIsUnconfirmed()
    {
        var unconfirmed = PowerplayActivities.All.Where(a => a.Unconfirmed).ToList();

        var row = Assert.Single(unconfirmed);
        Assert.Equal(PowerplayTarget.AcquisitionConflict, row.Target);
        Assert.Equal("aid-missions", row.Id);
    }

    [Fact]
    public void AtAStrongholdCarrierOnlyThreeOrdinaryUnderminingRowsCount()
    {
        var rows = PowerplayActivities.AtStrongholdCarrier("Zemina Torval");
        var ordinary = rows.Where(a => a.Target == PowerplayTarget.Undermining).Select(a => a.Id).ToList();

        Assert.Equal(["holoscreen-hacking", "power-kills"], ordinary.Order(StringComparer.Ordinal));
        Assert.Equal(
            PowerplayActivities.ActivitiesFor(PowerplayTarget.StrongholdCarrier).Count,
            rows.Count(a => a.Target == PowerplayTarget.StrongholdCarrier));
    }

    [Fact]
    public void AtArchonDelainesStrongholdCarrierBountyHuntingCountsToo()
    {
        var ordinary = PowerplayActivities.AtStrongholdCarrier("Archon Delaine")
            .Where(a => a.Target == PowerplayTarget.Undermining)
            .Select(a => a.Id)
            .ToList();

        Assert.Contains("bounty-hunting", ordinary);
        Assert.Equal(3, ordinary.Count);
    }
}
