using Avalonia.Headless.XUnit;
using D47.App.Panel;
using D47.Core;
using D47.Core.Configuration;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.App.Tests.TheGalaxyMapDrawsWhereTheCommanderHasBeenTests;

namespace D47.App.Tests;

/// <summary>Choosing layers tells a story each kind put on the map or taken off it, once across surfaces, and nothing for a tick (#2980).</summary>
public class AGalaxyMapLayerMovedIsToldOnceTests
{
    [AvaloniaFact]
    public void AKindPutOnOrTakenOffIsToldOnceAndATickIsNot()
    {
        var game = Played();
        game.Layers = new GalaxyMapLayersMemory(new ViewStateStore(new AppPaths("memory"), new MemoryFileSystem(), NullLogger<ViewStateStore>.Instance));
        var (_, _, window) = InWindow(game);
        var (_, _, headset) = OnThePanel(game);
        var moved = new List<(StarChartKind, bool)>();
        window.LayerMoved += (kind, on) => moved.Add((kind, on));
        headset.LayerMoved += (kind, on) => moved.Add((kind, on));

        var chosen = game.Layers.Read().OnMap.Where(kind => kind != StarChartKind.Travels).Append(StarChartKind.GuardianBeacons).ToList();

        window.ChooseLayers(chosen);
        headset.ChooseLayers(chosen);

        Assert.Equal([(StarChartKind.GuardianBeacons, true), (StarChartKind.Travels, false)], moved);

        moved.Clear();
        window.ChooseLayers(chosen);

        Assert.Empty(moved);
    }
}
