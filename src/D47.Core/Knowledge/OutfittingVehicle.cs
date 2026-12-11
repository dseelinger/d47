namespace D47.Core.Knowledge;

/// <summary>
/// An SRV or ship-launched vehicle. No source reports who sells one, so a search for it asks for stations that
/// sell any of its hangars, and with <see cref="Economy"/> set, have any share of that economy.
/// </summary>
/// <param name="Name">The vehicle's name, which stands where a module name does.</param>
/// <param name="Display">The form offered and read back on the Outfitting page.</param>
/// <param name="Hangars">The hangars searched, by catalogue name.</param>
public sealed record OutfittingVehicle(string Name, string Display, IReadOnlyList<string> Hangars, string Searched)
{
    public string? Economy { get; init; }

    public static IReadOnlyList<OutfittingVehicle> All { get; } =
    [
        new("Nomad", "Nomad hangar", ["Fighter Hangar", "Mk II Vessel Hangar"], "a Vessel Hangar or Mk II Vessel Hangar"),
        new(
            "Rhino",
            "Rhino hangar",
            ["Large Planetary Vehicle Hangar", "Mk II Large Planetary Vehicle Hangar"],
            "a Large Planetary Vehicle Hangar or Mk II Large Planetary Vehicle Hangar"),
        new("Scarab", "Scarab hangar", ["Planetary Vehicle Hangar"], "a Planetary Vehicle Hangar"),
        new("Scorpion", "SRV Scorpion", ["Planetary Vehicle Hangar"], "a Planetary Vehicle Hangar at a Military economy")
        {
            Economy = "Military",
        },
    ];

    /// <summary>The vehicle named: its name or display, with or without "SRV" in front; null for anything else.</summary>
    public static OutfittingVehicle? Find(string? spoken)
    {
        var said = (spoken ?? string.Empty).Trim();

        if (said.StartsWith("SRV ", StringComparison.OrdinalIgnoreCase))
        {
            said = said[4..].TrimStart();
        }

        return All.FirstOrDefault(vehicle =>
            string.Equals(said, vehicle.Name, StringComparison.OrdinalIgnoreCase)
            || string.Equals(said, vehicle.Display, StringComparison.OrdinalIgnoreCase)
            || string.Equals(said, $"{vehicle.Name} hangar", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Whether a station's economies allow the vehicle; true where it needs none.</summary>
    public bool SoldAt(StationSummary station) =>
        Economy is null
        || station.Economies.Any(economy => economy.Share > 0 && string.Equals(economy.Name, Economy, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The sentences saying the vehicle's own stock is not reported; <paramref name="stations"/> adds what the
    /// listed stations have.
    /// </summary>
    public string Note(bool stations) =>
        $"No source reports who sells the {Name} itself."
        + (!stations ? string.Empty
            : Economy is null ? " These stations sell a hangar that carries it."
            : $" It is sold at {Economy} economies, and these stations have one.");

    /// <summary>The <see cref="Note"/> of each vehicle among <paramref name="names"/>, each with a space in front.</summary>
    public static string Notes(IEnumerable<string> names, bool stations) =>
        string.Concat(names.Select(Find).OfType<OutfittingVehicle>().Distinct().Select(vehicle => " " + vehicle.Note(stations)));
}
