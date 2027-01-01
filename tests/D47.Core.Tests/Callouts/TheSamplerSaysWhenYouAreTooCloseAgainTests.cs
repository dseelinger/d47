using D47.Core.Callouts;
using D47.Core.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Callouts;

/// <summary>
/// "Too close again" and the repeated "Far enough". Stratum needs 500 metres; on the equator 0.0042 degrees is
/// 467 metres, 0.0044 is 489, 0.0046 is 511 and 0.0048 is 534.
/// </summary>
public class TheSamplerSaysWhenYouAreTooCloseAgainTests
{
    private const double Radius = 6_371_000;

    private const string FarEnough = "Far enough for the next Stratum Paleas sample.";

    private const string TooClose = "Too close again for Stratum Paleas.";

    private readonly GameStateStore _store = new();

    private readonly SamplingRangeCallout _callout = new();

    public TheSamplerSaysWhenYouAreTooCloseAgainTests()
    {
        Apply("""{"timestamp":"2026-08-16T09:00:00Z","event":"Commander","FID":"F1","Name":"Fixture"}""");
        Scan("Log", 0);
    }

    private void Apply(string json, SurfaceFix? at = null)
    {
        Assert.True(JournalEvent.TryParse(json, NullLogger.Instance, out var parsed));
        _store.Apply(parsed!, at);
    }

    private void Scan(string scanType, double longitude, string genus = "Stratum", int minute = 0, bool named = true)
    {
        var species = named
            ? $$""","Species":"$Codex_Ent_{{genus}}_02_Name;","Species_Localised":"{{genus}} Paleas" """
            : "";

        Apply(
            $$"""
              {"timestamp":"2026-08-16T10:{{minute:00}}:00Z","event":"ScanOrganic","ScanType":"{{scanType}}",
               "Genus":"$Codex_Ent_{{genus}}_Genus_Name;","Genus_Localised":"{{genus}}"{{species}},
               "SystemAddress":2175107336563,"Body":37}
              """,
            new SurfaceFix(0, longitude, Radius));
    }

    private List<string> SaidAt(
        int seconds,
        double? longitude,
        StatusFlags flags = StatusFlags.None,
        StatusFlags2 flags2 = StatusFlags2.None,
        bool nomad = false)
    {
        var status = new GameStatus
        {
            Latitude = longitude is null ? null : 0,
            Longitude = longitude,
            PlanetRadius = Radius,
            Flags = flags,
            Flags2 = (uint)flags2,
            InNomad = nomad,
            ReadAt = DateTimeOffset.UnixEpoch,
        };

        var context = new CalloutContext(
            DateTimeOffset.UnixEpoch.AddSeconds(seconds), IsPriming: false, _store.Active, status, NavRoute.None, []);

        return [.. _callout.Examine(context).Select(announcement => announcement.Text)];
    }

    [Fact]
    public void ComingBackInsideAndGoingOutAgainAreEachSaidPastTheMargin()
    {
        Assert.Equal([FarEnough], SaidAt(0, 0.0046));
        Assert.Empty(SaidAt(60, 0.0044));
        Assert.Equal([TooClose], SaidAt(61, 0.0042));
        Assert.Empty(SaidAt(100, 0.0042));
        Assert.Empty(SaidAt(120, 0.0046));
        Assert.Equal([FarEnough], SaidAt(121, 0.0048));
    }

    [Fact]
    public void ComingBackToAnEarlierSpecimenOfTheSetIsTooClose()
    {
        Scan("Sample", 0.005, minute: 5);

        Assert.Equal([FarEnough], SaidAt(0, -0.005));

        // 222 metres from the first specimen, 778 from the second.
        Assert.Equal([TooClose], SaidAt(60, -0.002));
    }

    [Fact]
    public void EachLineWaitsOutItsGapAndIsThenSaidIfItIsStillTrue()
    {
        Assert.Equal([FarEnough], SaidAt(0, 0.005));
        Assert.Equal([TooClose], SaidAt(5, 0.004));
        Assert.Empty(SaidAt(29, 0.005));
        Assert.Equal([FarEnough], SaidAt(30, 0.005));
        Assert.Empty(SaidAt(34, 0.004));
        Assert.Equal([TooClose], SaidAt(35, 0.004));
    }

    [Fact]
    public void TooCloseIsNotSaidUntilTheCommanderHasBeenFarEnoughFromTheLatestSpecimen()
    {
        Assert.Empty(SaidAt(0, 0.004));
        Assert.Equal([FarEnough], SaidAt(1, 0.005));

        Scan("Sample", 0.005, minute: 5);

        Assert.Empty(SaidAt(60, 0.004));
        Assert.Equal([FarEnough], SaidAt(61, 0.010));
        Assert.Equal([TooClose], SaidAt(62, 0.006));
    }

    [Fact]
    public void NothingIsSaidForAFinishedSet()
    {
        Assert.Equal([FarEnough], SaidAt(0, 0.005));

        Scan("Analyse", 0.005, minute: 5);

        Assert.Empty(SaidAt(60, 0.001));
    }

    [Fact]
    public void NothingIsSaidForALostSet()
    {
        Assert.Equal([FarEnough], SaidAt(0, 0.005));

        Scan("Log", 0.005, "Bacterium", minute: 5);

        Assert.Empty(SaidAt(60, 0.001));
    }

    [Fact]
    public void NothingIsSaidWhileThereIsNoPosition()
    {
        Assert.Equal([FarEnough], SaidAt(0, 0.005));
        Assert.Empty(SaidAt(60, null));
        Assert.Equal([TooClose], SaidAt(61, 0.001));
    }

    [Theory]
    [InlineData(StatusFlags.InMainShip, StatusFlags2.None, false)]
    [InlineData(StatusFlags.InFighter, StatusFlags2.None, false)]
    [InlineData(StatusFlags.None, StatusFlags2.InTaxi, false)]
    [InlineData(StatusFlags.InSrv, StatusFlags2.None, true)]
    public void InFlightOnlyTheFirstFarEnoughIsSaid(StatusFlags flags, StatusFlags2 flags2, bool nomad)
    {
        Assert.Equal([FarEnough], SaidAt(0, 0.005, flags, flags2, nomad));
        Assert.Empty(SaidAt(60, 0.001, flags, flags2, nomad));
        Assert.Equal([TooClose], SaidAt(61, 0.001, flags | StatusFlags.Landed, flags2, nomad));
        Assert.Empty(SaidAt(120, 0.005, flags, flags2, nomad));
        Assert.Equal([FarEnough], SaidAt(121, 0.005, flags | StatusFlags.Landed, flags2, nomad));
    }

    [Theory]
    [InlineData(StatusFlags.InSrv, StatusFlags2.None)]
    [InlineData(StatusFlags.InMainShip, StatusFlags2.OnFoot)]
    public void BothLinesAreSaidDrivingAndOnFoot(StatusFlags flags, StatusFlags2 flags2)
    {
        Assert.Equal([FarEnough], SaidAt(0, 0.005, flags, flags2));
        Assert.Equal([TooClose], SaidAt(60, 0.001, flags, flags2));
    }

    /// <summary>A scan that names no species abandons nothing, so both sets stay open.</summary>
    [Fact]
    public void TwoOpenGeneraEachKeepTheirOwnState()
    {
        Scan("Log", 0.005, "Bacterium", minute: 5, named: false);

        Assert.Equal([FarEnough], SaidAt(0, 0.006));
        Assert.Equal(["Far enough for the next Bacterium sample."], SaidAt(1, 0.010));
        Assert.Equal(["Too close again for Bacterium."], SaidAt(2, 0.006));
        Assert.Equal([TooClose], SaidAt(3, 0.0005));
    }
}
