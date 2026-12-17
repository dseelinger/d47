using D47.Core.Interface;
using D47.Core.Storage;
using Xunit;

namespace D47.Core.Tests.Interface;

public sealed class EachHudMatrixRowIsTheColourOneInputBecomesTests
{
    private const string _path = "C:/d47-test/hud/GraphicsConfigurationOverride.xml";

    private readonly MemoryFileSystem _files = new();

    [Fact]
    public void MatrixRedSuppliesTheRedPartOfEveryOutputChannel()
    {
        _files.WriteText(_path, Override("0.15, 0.63, 0.94", "0.05, 0, 0", "0.86, 0.43, 0.12"));

        var matrix = ElitePalette.Read(_files, _path);

        Assert.NotNull(matrix);
        Assert.Equal(new GuiColourMatrix(0.15, 0.05, 0.86, 0.63, 0, 0.43, 0.94, 0, 0.12), matrix);
        Assert.Equal((0x43, 0xAC, 0xF3), matrix.Transform(0xFF, 0x7A, 0x1A));
    }

    [Fact]
    public void AMissingFileIsNull()
    {
        Assert.Null(ElitePalette.Read(_files, _path));
    }

    [Fact]
    public void AMissingGuiColourSectionIsNull()
    {
        _files.WriteText(_path, "<GraphicsConfig><Other/></GraphicsConfig>");

        Assert.Null(ElitePalette.Read(_files, _path));
    }

    [Fact]
    public void AnUnreadableRowIsNull()
    {
        _files.WriteText(_path, Override("0.15, 0.63", "0.05, 0, 0", "0.86, 0.43, 0.12"));

        Assert.Null(ElitePalette.Read(_files, _path));
    }

    private static string Override(string red, string green, string blue) => $"""
        <GraphicsConfig><GUIColour><Default>
        <MatrixRed>{red}</MatrixRed><MatrixGreen>{green}</MatrixGreen><MatrixBlue>{blue}</MatrixBlue>
        </Default></GUIColour></GraphicsConfig>
        """;
}
