using D47.Core.Interface;
using D47.Core.Storage;
using Xunit;

namespace D47.Core.Tests.Interface;

/// <summary>Each element d47 reads from an EDHM theme, and which colour each mode gives it.</summary>
public sealed class AnEdhmThemeGivesEachElementItsColourByModeTests
{
    private const string _path = "C:/d47-test/EDHM_UI/ODYSS/EDHM/EDHM-Ini/ThemeSettings.json";

    private static readonly (byte R, byte G, byte B) Elite = (0xFF, 0x7A, 0x1A);

    private readonly MemoryFileSystem _files = new();

    public static TheoryData<string, string> Elements => new()
    {
        { nameof(EdhmElement.PanelIcons), "x53|y53|z53" },
        { nameof(EdhmElement.HighlightedText), "x143|y143|z143|w143" },
        { nameof(EdhmElement.SecondaryPanelIcons), "x178|y178|z178" },
        { nameof(EdhmElement.TargetAlignment), "x51|y51|z51" },
        { nameof(EdhmElement.HostileTargets), "x247|y247|z247|w247" },
        { nameof(EdhmElement.SpeedingWarning), "x172|y172|z172" },
        { nameof(EdhmElement.Stars), "x243|y243|z243|w243" },
    };

    private static EdhmElement Named(string name) =>
        (EdhmElement)typeof(EdhmElement).GetProperty(name)!.GetValue(null)!;

    private EdhmTheme Theme(EdhmThemeFile file)
    {
        _files.WriteText(_path, file.Json());
        return EdhmTheme.Read(_files, _path)!;
    }

    [Theory]
    [MemberData(nameof(Elements))]
    public void EachElementIsReadFromItsAdvancedColourKey(string name, string colourKey)
    {
        var element = Named(name);
        var theme = Theme(new EdhmThemeFile().Element("Advanced", colourKey, EdhmThemeFile.Argb(0x12AB34)));

        Assert.Equal(colourKey, element.ColourKey);
        Assert.Equal((0x12, 0xAB, 0x34), theme.Colour(element, Elite));
    }

    [Theory]
    [InlineData(nameof(EdhmElement.PanelIcons), "z75")]
    [InlineData(nameof(EdhmElement.HighlightedText), "z87")]
    [InlineData(nameof(EdhmElement.SecondaryPanelIcons), "z75")]
    [InlineData(nameof(EdhmElement.TargetAlignment), "x140")]
    [InlineData(nameof(EdhmElement.SpeedingWarning), "y104")]
    [InlineData(nameof(EdhmElement.HostileTargets), null)]
    [InlineData(nameof(EdhmElement.Stars), null)]
    public void EachElementHasItsStartupProfileModeKey(string name, string? modeKey)
    {
        Assert.Equal(modeKey, Named(name).ModeKey);
    }

    [Fact]
    public void ModeOneHundredGivesTheEdhmColour()
    {
        var theme = Theme(new EdhmThemeFile()
            .Colour(EdhmElement.PanelIcons, 0x20E0FF)
            .Mode(EdhmElement.PanelIcons, 100));

        Assert.Equal((0x20, 0xE0, 0xFF), theme.Colour(EdhmElement.PanelIcons, Elite));
    }

    [Fact]
    public void AModeKeyMissingFromTheFileGivesTheEdhmColour()
    {
        var theme = Theme(new EdhmThemeFile().Colour(EdhmElement.SpeedingWarning, 0xC040FF));

        Assert.Equal((0xC0, 0x40, 0xFF), theme.Colour(EdhmElement.SpeedingWarning, Elite));
    }

    [Fact]
    public void AnElementWithNoModeKeyGivesTheEdhmColour()
    {
        var theme = Theme(new EdhmThemeFile().Colour(EdhmElement.Stars, 0xFFCB00));

        Assert.Equal((0xFF, 0xCB, 0x00), theme.Colour(EdhmElement.Stars, Elite));
    }

    [Fact]
    public void ModeOneNinetyNineGivesTheEliteColourThroughTheThemesMatrix()
    {
        // Rows that are not symmetric, so a transposed read would give another colour.
        var theme = Theme(new EdhmThemeFile()
            .Colour(EdhmElement.PanelIcons, 0x20E0FF)
            .Mode(EdhmElement.PanelIcons, 199)
            .Matrix(0.15, 0.63, 0.94, 0.05, 0, 0, 0.86, 0.43, 0.12));

        Assert.Equal(new GuiColourMatrix(0.15, 0.05, 0.86, 0.63, 0, 0.43, 0.94, 0, 0.12), theme.Matrix);
        Assert.Equal((0x43, 0xAC, 0xF3), theme.Colour(EdhmElement.PanelIcons, Elite));
    }

    [Fact]
    public void ModeOneNinetyNineWithNoMatrixGivesTheEliteColour()
    {
        var theme = Theme(new EdhmThemeFile()
            .Colour(EdhmElement.PanelIcons, 0x20E0FF)
            .Mode(EdhmElement.PanelIcons, 199));

        Assert.Null(theme.Matrix);
        Assert.Equal(Elite, theme.Colour(EdhmElement.PanelIcons, Elite));
    }

    [Theory]
    [InlineData(200)]
    [InlineData(0)]
    [InlineData(150)]
    public void ModeTwoHundredOrAnyOtherGivesTheEliteColour(double mode)
    {
        var theme = Theme(new EdhmThemeFile()
            .Colour(EdhmElement.TargetAlignment, 0x00FF00)
            .Mode(EdhmElement.TargetAlignment, mode)
            .Matrix(0, 0, 1, 0, 1, 0, 1, 0, 0));

        Assert.Equal(Elite, theme.Colour(EdhmElement.TargetAlignment, Elite));
    }

    [Fact]
    public void AnElementMissingFromTheFileGivesTheEliteColour()
    {
        var theme = Theme(new EdhmThemeFile().Colour(EdhmElement.Stars, 0xFFCB00));

        Assert.Equal(Elite, theme.Colour(EdhmElement.HostileTargets, Elite));
    }

    [Fact]
    public void AColourIsMatchedOnItsFileAndKeyTogether()
    {
        var theme = Theme(new EdhmThemeFile().Element("Startup-Profile", EdhmElement.Stars.ColourKey, EdhmThemeFile.Argb(0x00FF00)));

        Assert.Equal(Elite, theme.Colour(EdhmElement.Stars, Elite));
    }

    [Fact]
    public void TheAlphaByteIsIgnored()
    {
        var theme = Theme(new EdhmThemeFile().Element("Advanced", EdhmElement.Stars.ColourKey, 0x40FFCB00));

        Assert.Equal((0xFF, 0xCB, 0x00), theme.Colour(EdhmElement.Stars, Elite));
    }

    [Fact]
    public void AMissingFileIsNull()
    {
        Assert.Null(EdhmTheme.Read(_files, _path));
    }

    [Fact]
    public void AFileCutShortIsNull()
    {
        var json = new EdhmThemeFile().Colour(EdhmElement.Stars, 0xFFCB00).Json();
        _files.WriteText(_path, json[..(json.Length / 2)]);

        Assert.Null(EdhmTheme.Read(_files, _path));
    }

    [Fact]
    public void JsonThatIsNotAThemeIsNull()
    {
        _files.WriteText(_path, """{ "language": "en" }""");

        Assert.Null(EdhmTheme.Read(_files, _path));
    }

    [Fact]
    public void TheDefaultPathIsEdhmsOdysseyThemeFile()
    {
        Assert.EndsWith(
            Path.Combine("EDHM_UI", "ODYSS", "EDHM", "EDHM-Ini", "ThemeSettings.json"),
            EdhmTheme.DefaultPath(),
            StringComparison.Ordinal);
    }
}
