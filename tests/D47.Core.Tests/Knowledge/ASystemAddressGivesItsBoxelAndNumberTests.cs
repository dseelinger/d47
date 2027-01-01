using D47.Core.Journal;
using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

/// <summary>Addresses, names and coordinates are real systems near Colonia, as Spansh records them.</summary>
public sealed class ASystemAddressGivesItsBoxelAndNumberTests
{
    public static TheoryData<string, long, double, double, double> Recorded => new()
    {
        { "Eol Prou CE-P a37-0", 4344884791616, -9523.78125, -902.90625, 19817.09375 },
        { "Eol Prou YD-W b17-3", 7139977544857, -9536.25, -910.40625, 19810.6875 },
        { "Eol Prou LW-L c8-197", 54218827539018, -9530.34375, -913.03125, 19807.25 },
        { "Eol Prou PX-T d3-908", 31207123144995, -9532.875, -904.1875, 19802.53125 },
        { "Eol Prou IW-W e1-3213", 13800788936852, -9526.5, -915.5, 19807.75 },
        { "Eol Prou EL-Y f1561", 838188127309, -9541.78125, -910.53125, 19808.59375 },
    };

    [Theory]
    [MemberData(nameof(Recorded))]
    public void TheMassCodeAndNumberAreTheOnesInTheName(string name, long address, double x, double y, double z)
    {
        _ = (x, y, z);
        var read = SystemName.Read(name);

        Assert.Equal(read.MassCode, Boxel.Of(address).Letter);
        Assert.Equal(read.SystemNumber, Boxel.NumberOf(address));
        Assert.Equal(read.BoxLightYears, Boxel.Of(address).Side);
    }

    [Theory]
    [MemberData(nameof(Recorded))]
    public void TheBoxHoldsTheSystem(string name, long address, double x, double y, double z)
    {
        var box = Boxel.Of(address);

        Assert.True(x >= box.Corner.X && x <= box.Corner.X + box.Side, name);
        Assert.True(y >= box.Corner.Y && y <= box.Corner.Y + box.Side, name);
        Assert.True(z >= box.Corner.Z && z <= box.Corner.Z + box.Side, name);
    }

    [Theory]
    [MemberData(nameof(Recorded))]
    public void TheBoxAndNumberGiveTheAddressBack(string name, long address, double x, double y, double z)
    {
        _ = (name, x, y, z);

        Assert.Equal(address, Boxel.Of(address).Address(Boxel.NumberOf(address)));
    }

    [Fact]
    public void AnotherNumberInTheBoxIsAnotherAddressInTheSameBox()
    {
        var box = Boxel.Of(54218827539018);

        Assert.Equal(34977374052938, box.Address(127));
        Assert.Equal(box, Boxel.Of(34977374052938));
    }

    [Fact]
    public void TheFarthestCornerIsMeasuredFromInsideAndOutsideTheBox()
    {
        var box = new Boxel(1, 2500, 2050, 1206);
        var corner = box.Corner;

        Assert.Equal(new StarPosition(15, 15, 15), corner);
        Assert.Equal(new StarPosition(15, 15, 15).DistanceTo(new StarPosition(35, 35, 35)), box.FarthestFrom(corner), 9);
        Assert.Equal(new StarPosition(0, 0, 0).DistanceTo(new StarPosition(35, 35, 35)), box.FarthestFrom(new StarPosition(0, 0, 0)), 9);
        Assert.Equal(new StarPosition(50, 50, 50).DistanceTo(corner), box.FarthestFrom(new StarPosition(50, 50, 50)), 9);
    }

    [Theory]
    [InlineData("Eol Prou LW-L c8-197", 4, "Eol Prou LW-L c8-4")]
    [InlineData("Eol Prou EL-Y f1561", 0, "Eol Prou EL-Y f0")]
    [InlineData("Colonia", 4, "Colonia")]
    public void ANameIsBuiltWithTheNumberReplaced(string known, int number, string built) =>
        Assert.Equal(built, SystemName.Read(known).Renumbered(number));
}
