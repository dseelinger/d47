namespace D47.Core.Interface;

public sealed record ThemeInfo(string Id, string Name, string Summary);

/// <summary>The themes d47 ships.</summary>
public static class ThemeCatalog
{
    public const string Dark = "dark";

    public const string Light = "light";

    public const string Elite = "elite";

    /// <summary>Derived from the Commander's own HUD matrix — see <see cref="ElitePalette"/>.</summary>
    public const string ElitePaletteId = "elite-palette";

    /// <summary>Derived from the Commander's current EDHM theme — see <see cref="EdhmTheme"/>.</summary>
    public const string Edhm = "edhm";

    public static IReadOnlyList<ThemeInfo> All { get; } =
    [
        new(Elite, "Elite", "Amber on near-black. The default, and the one that matches the cockpit."),
        new(Dark, "Dark", "Neutral dark. No colour opinion."),
        new(Light, "Light", "Neutral light, for a desktop that is not in a dark room."),
        new(ElitePaletteId, "My HUD colours", "Elite, recoloured by your own HUD colour matrix if you have one."),
        new(Edhm, "EDHM colours", "Elite, recoloured to match your current EDHM theme if you have one."),
    ];

    public static IReadOnlyList<string> Ids { get; } = [.. All.Select(t => t.Id)];

    public static ThemeInfo Selected(string? id) =>
        All.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase)) ?? All[0];
}
