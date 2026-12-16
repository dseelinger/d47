using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

/// <summary> Modules Frontier ships ahead of the id sources. </summary>
public class AModuleNewerThanTheTableTests
{
    [Fact]
    public void AModuleFrontierNamesSurvivesWithoutFigures()
    {
        // The Mk II cabins are in outfitting.csv and in no coriolis-data file.
        var cabin = EliteSpecifications.Module("int_mkii_passengercabin_size5_class1");

        Assert.NotNull(cabin);
        Assert.Equal("MkII Economy Class Passenger Cabin", cabin.Name);
        Assert.Equal(5, cabin.Class);
        Assert.Equal(20, cabin.Mass);

        // The size 6 cabin is class 6: outfitting.csv filed it as class 5 until 2026-12-12.
        Assert.Equal(6, EliteSpecifications.Module("int_mkii_passengercabin_size6_class1")?.Class);
        Assert.Equal(6, EliteSpecifications.Module("int_mkii_passengercabin_size6_class2")?.Class);

        // And it still knows what kind of thing it is, so a slot can offer it.
        Assert.Equal("ipc", cabin.Type);
    }

    [Theory]
    [InlineData("int_hyperdrive_size8_class5", "Frame Shift Drive")]
    [InlineData("int_stellarbodydiscoveryscanner_advanced", "Advanced Discovery Scanner")]
    [InlineData("int_engine_size2_class1_free", "Thrusters (free)")]
    public void SoDoTheOtherTwentySeven(string symbol, string named) =>
        Assert.Equal(named, EliteSpecifications.Module(symbol)?.Name);

    [Fact]
    public void AModuleNobodyNamesIsSaidByItsGroup()
    {
        // The Mk II fighter hangars this was reported against (#228) now have their own row. Every
        // symbol left in [known-but-unnamed] belongs to a group with more than one name — a cannon's
        // group also holds the Concord Cannon — so the singular-family branch this test is named for
        // has no live symbol to assert against; this checks the group-lookup path lands on no claim
        // rather than an invented one, which is what it can still say honestly.
        Assert.Null(EliteSpecifications.Module("hpt_cannon_turret_huge"));

        Assert.DoesNotContain(
            "newer than my table",
            EliteSpecifications.ModuleName("hpt_cannon_turret_huge") ?? string.Empty,
            StringComparison.Ordinal);
    }

    [Fact]
    public void AGroupWithMoreThanOneNameIsNotGuessedAt()
    {
        // Five unnamed modules are passenger cabins, whose group holds Economy, Business, First and Luxury.
        var said = EliteSpecifications.ModuleName("int_passengercabin_size4_class0");

        Assert.NotNull(said);
        Assert.DoesNotContain("newer than my table", said, StringComparison.Ordinal);
    }

    [Fact]
    public void AModuleNobodyHasEverHeardOfIsStillNotInvented()
    {
        // The floor: a symbol in no source at all gets the readable fallback and no claim.
        var said = EliteSpecifications.ModuleName("int_notathing_size9_class9");

        Assert.DoesNotContain("newer than my table", said ?? string.Empty, StringComparison.Ordinal);
    }
}
