using Avalonia.Controls;
using D47.Core.Interface;

namespace D47.App.Panel;

/// <summary>What a tab's furnishing reads from the panel that draws it.</summary>
internal interface IPanelTabHost
{
    PanelNavigator Nav { get; }

    PanelPrompts Prompts { get; }

    PanelTab Tab { get; }

    PanelViewModel? Model { get; }

    bool Headset { get; }

    Func<string, Task<bool>>? Copy { get; }

    /// <summary>Opens Astrometrics › Galaxy map on a system on this surface, or null where there is no Galaxy map.</summary>
    Action<GalaxyMapStar>? ShowOnGalaxyMap => null;

    /// <summary>Opens an address in the Commander's browser, or null where this surface has none.</summary>
    Action<string>? Browse { get; }

    SpeakerPortraits? Portraits { get; }

    Func<string?>? CommanderName { get; }

    /// <summary>Where dragged pane widths are remembered, or null where the surface has no mouse.</summary>
    PaneWidthMemory? PaneWidths { get; }

    /// <summary>Where dragged column widths are remembered, or null where the surface has no mouse.</summary>
    ColumnWidthMemory? ColumnWidths { get; }

    /// <summary>Which columns each table shows, or null where the surface keeps none.</summary>
    ColumnArrangementMemory? ColumnArrangements { get; }

    /// <summary>Which fleet carrier model each carrier is drawn as, or null where the surface keeps none.</summary>
    CarrierHullMemory? CarrierHulls { get; }

    /// <summary>Runs a Search › Bodies search from any tab, or null where this surface has no search.</summary>
    BodySearchLink? BodySearch { get; }

    /// <summary>Runs a Search › Systems search, or opens Search › System, from any tab; null where this surface has no search.</summary>
    SystemSearchLink? SystemSearch => null;

    /// <summary>Opens Astrometrics › Market for a commodity and runs the search, or null where this surface has no Market.</summary>
    Action<string>? OpenMarket => null;

    void Furnish(PanelTab tab, Func<NavCrumb, Control> build, params NavCrumb[] roots);

    void Forget(PanelTab tab, Func<string, bool> match);

    bool ClearSearch();

    void ShowSearch();

    /// <summary>Opens one place of the settings page.</summary>
    void OpenSettingsPlace(string placeId);

    /// <summary>Puts <paramref name="query"/> in the search box, which filters the page showing.</summary>
    void Seek(string query);
}
