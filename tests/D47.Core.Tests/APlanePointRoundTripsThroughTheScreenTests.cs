using D47.Core.Journal;
using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests;

/// <summary>The point of the galactic plane under a screen point is the one <see cref="GalaxyViewport.ToScreen"/> draws there (#2788).</summary>
public class APlanePointRoundTripsThroughTheScreenTests
{
    public static TheoryData<double, double> Angles() => new()
    {
        { 0, 0 },
        { 30, 15 },
        { 90, 45 },
        { 135, 60 },
        { 200, 75 },
        { 330, 89 },
    };

    [Theory]
    [MemberData(nameof(Angles))]
    public void APointOnThePlaneDrawnOnScreenIsFoundAgainFromThatScreenPoint(double heading, double tilt)
    {
        var view = new GalaxyViewport(-120, 840, 1_600) { CentreY = 35, Heading = heading, Tilt = tilt };
        var at = new StarPosition(-310.5, 0, 1_102.25);

        var (x, y) = view.ToScreen(at, 800, 560);
        var found = view.OnPlane(x, y, 800, 560);

        Assert.NotNull(found);
        Assert.Equal(at.X, found.Value.X, 6);
        Assert.Equal(0, found.Value.Y);
        Assert.Equal(at.Z, found.Value.Z, 6);
    }

    [Theory]
    [MemberData(nameof(Angles))]
    public void APlanePointFromTheScreenIsDrawnAtThatScreenPoint(double heading, double tilt)
    {
        var view = new GalaxyViewport(400, -200, 6_400) { CentreY = -80, Heading = heading, Tilt = tilt };

        var found = view.OnPlane(123, 456, 900, 600);
        var (x, y) = view.ToScreen(found!.Value, 900, 600);

        Assert.Equal(123, x, 6);
        Assert.Equal(456, y, 6);
    }

    [Fact]
    public void TheCentreOfATopDownViewIsTheViewsCentre()
    {
        var view = new GalaxyViewport(25, 25_000, 400);

        Assert.Equal(new StarPosition(25, 0, 25_000), view.OnPlane(300, 200, 600, 400));
    }

    [Fact]
    public void EdgeOnThereIsNoPointOnThePlane()
    {
        var view = new GalaxyViewport(0, 0, 400) { Tilt = 90 };

        Assert.Null(view.OnPlane(250, 250, 500, 500));
    }
}
