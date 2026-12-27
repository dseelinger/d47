using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Panel;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;
using Xunit;

namespace D47.App.Tests;

/// <summary>Where Fleet › Materials names a system it links it and draws the copy and map glyphs (#2880).</summary>
public class TheMaterialPagesGiveEverySystemCopyAndMapGlyphsTests
{
    private static readonly List<string> Copied = [];
    private static readonly List<GalaxyMapStar> Mapped = [];

    private static MaterialDetailPage Page(string symbol, bool clipboard = true, bool map = true)
    {
        var root = TestSurface.MemoryFolder("d47-material-glyph-tests");
        CommanderGameState? State() => null;

        var (checklists, _, _, ships, kit, _) = PlanBench.Over(root, State);
        var gap = new GapSource(() => D47.Core.Loadout.PlanGap.Of(ships.Mine, kit.Mine, State(), true, checklists.SlotFor), State);

        var page = new MaterialDetailPage(
            gap,
            new PanelNavigator(),
            MaterialCatalogue.Find(symbol)!,
            new JournalClock(() => null),
            copy: clipboard ? value => { Copied.Add(value); return Task.FromResult(true); } : null,
            showOnMap: map ? Mapped.Add : null);

        var window = new Window { Content = page, Width = 1280, Height = 1000 };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        return page;
    }

    private static List<Button> Glyphs(Control page, string name) =>
        [.. page.GetVisualDescendants().OfType<Button>().Where(button => AutomationProperties.GetName(button) == name)];

    [AvaloniaFact]
    public void PoloniumsShardStepIsItsOwnLineWithCopyAndMapGlyphsForItsSystem()
    {
        Copied.Clear();
        Mapped.Clear();
        var page = Page("polonium");
        var site = FarmingSites.FastestFor(MaterialCatalogue.Find("polonium")!.Line)!;

        var copy = Assert.Single(Glyphs(page, CopyGlyph.Name));
        var map = Assert.Single(Glyphs(page, MapGlyph.Name));

        Assert.Equal(site.System, CopyGlyph.GetCopies(copy));

        map.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

        Assert.Equal(new GalaxyMapStar(site.System, site.Position), Assert.Single(Mapped));
    }

    [AvaloniaFact]
    public void TechnetiumGivesTheFastestAndTheNearerSiteTheirOwnGlyphs()
    {
        var page = Page("technetium");

        Assert.Equal(["HIP 36601", "HR 3230"], Glyphs(page, CopyGlyph.Name).Select(CopyGlyph.GetCopies));
        Assert.Equal(2, Glyphs(page, MapGlyph.Name).Count);
    }

    [AvaloniaFact]
    public void AGradeFourManufacturedMaterialGivesDavsHopeItsOwnGlyphs()
    {
        var page = Page("guardian_powercell");

        Assert.Contains(Glyphs(page, CopyGlyph.Name), glyph => CopyGlyph.GetCopies(glyph) == FarmingSites.DavsHope.System);
        Assert.Contains(Glyphs(page, MapGlyph.Name), _ => true);
    }

    [AvaloniaFact]
    public void WithoutAGalaxyMapNoMapGlyphIsDrawn()
    {
        var page = Page("polonium", map: false);

        Assert.Empty(Glyphs(page, MapGlyph.Name));
        Assert.NotEmpty(Glyphs(page, CopyGlyph.Name));
    }

    [AvaloniaFact]
    public void WithoutAClipboardNoCopyGlyphIsDrawn()
    {
        var page = Page("polonium", clipboard: false);

        Assert.Empty(Glyphs(page, CopyGlyph.Name));
        Assert.NotEmpty(Glyphs(page, MapGlyph.Name));
    }
}
