namespace D47.Core.Knowledge;

/// <summary>What can be bought, by name.</summary>
public static class OutfittingCatalogue
{
    public static IReadOnlyList<string> Ships { get; } =
    [
        "Adder", "Alliance Challenger", "Alliance Chieftain", "Alliance Crusader", "Anaconda",
        "Anaconda Mk II", "Asp Explorer", "Asp Scout", "Beluga Liner", "Caspian Explorer", "Cobra MkIII",
        "Cobra MkIV", "Cobra MkV", "Corsair", "Diamondback Explorer", "Diamondback Scout",
        "Dolphin", "Eagle", "Federal Assault Ship", "Federal Corvette", "Federal Dropship",
        "Federal Gunship", "Fer-de-Lance", "Hauler", "Imperial Clipper", "Imperial Courier",
        "Imperial Cutter", "Imperial Eagle", "Keelback", "Kestrel Mk II", "Krait MkII",
        "Krait Phantom", "Lynx Highliner", "Mamba", "Mandalay", "Orca", "Panther Clipper MkII",
        "Python", "Python MkII", "Sidewinder", "Type-10 Defender", "Type-11 Prospector",
        "Type-6 Transporter", "Type-7 Transporter", "Type-8 Transporter", "Type-9 Heavy",
        "Viper MkIII", "Viper MkIV", "Vulture",
    ];

    public static IReadOnlyList<string> Modules { get; } =
    [
        "Abrasion Blaster", "Advanced Docking Computer", "Advanced Missile Rack",
        "Advanced Multi-Cannon", "Advanced Planetary Approach Suite", "Advanced Plasma Accelerator",
        "Auto Field-Maintenance Unit", "AX Missile Rack", "AX Multi-Cannon", "Beam Laser",
        "Bi-Weave Shield Generator", "Burst Laser", "Business Class Passenger Cabin", "Cannon",
        "Cargo Rack", "Cargo Scanner", "Caustic Sink Launcher", "Chaff Launcher",
        "Collector Limpet Controller", "Concord Cannon", "Corrosion Resistant Cargo Rack",
        "Cytoscrambler Burst Laser", "Decontamination Limpet Controller", "Detailed Surface Scanner",
        "Economy Class Passenger Cabin", "Electronic Countermeasure", "Enforcer Cannon",
        "Enhanced AX Missile Rack", "Enhanced AX Multi-Cannon", "Enhanced Performance Thrusters",
        "Enhanced Xeno Scanner", "Enzyme Missile Rack", "Experimental Weapon Stabiliser",
        "Fighter Hangar", "First Class Passenger Cabin", "Fragment Cannon", "Frame Shift Drive",
        "Frame Shift Drive (SCO)", "Frame Shift Drive Interdictor", "Frame Shift Wake Scanner",
        "Fuel Scoop", "Fuel Tank", "Fuel Transfer Limpet Controller", "Guardian FSD Booster",
        "Guardian Gauss Cannon", "Guardian Hull Reinforcement", "Guardian Hybrid Power Distributor",
        "Guardian Hybrid Power Plant", "Guardian Module Reinforcement", "Guardian Nanite Torpedo Pylon",
        "Guardian Plasma Charger", "Guardian Shard Cannon", "Guardian Shield Reinforcement",
        "Hatch Breaker Limpet Controller", "Heat Sink Launcher", "Hull Reinforcement Package",
        "Imperial Hammer Rail Gun", "Kill Warrant Scanner", "Large Planetary Vehicle Hangar", "Life Support",
        "Lightweight Alloy", "Luxury Class Passenger Cabin", "Meta Alloy Hull Reinforcement", "Military Grade Composite",
        "Mine Launcher", "Mining Lance", "Mining Laser", "Mining Multi Limpet Controller",
        "Mining Volley Repeater", "Mirrored Surface Composite", "Missile Rack",
        "Mk II Ablative Lightweight Alloys", "Mk II Ablative Military Grade Composite",
        "Mk II Ablative Mirrored Surface Composite", "Mk II Ablative Reactive Surface Composite",
        "Mk II Ablative Reinforced Alloys", "Mk II Agile Boost Thrusters",
        "Mk II Business Class Passenger Cabin", "Mk II Cargo Rack",
        "Mk II Economy Class Passenger Cabin", "Mk II Gravity Optimised Thrusters",
        "Mk II Large Planetary Vehicle Hangar",
        "Mk II Mining Multi-Limpet Controller", "Mk II Plasma Shock Accelerator",
        "Mk II Supercharge Optimised Frame Shift Drive (SCO)", "Mk II Vessel Hangar",
        "Module Reinforcement Package", "Multi-Cannon", "Operations Multi Limpet Controller",
        "Pacifier Frag-Cannon", "Pack-Hound Missile Rack", "Planetary Approach Suite",
        "Planetary Vehicle Hangar", "Plasma Accelerator", "Point Defence", "Power Distributor",
        "Power Plant", "Prismatic Shield Generator", "Prospector Limpet Controller",
        "Pulse Disruptor Laser", "Pulse Laser", "Pulse Wave Analyser", "Pulse Wave Xeno Scanner",
        "Rail Gun", "Reactive Surface Composite", "Recon Limpet Controller", "Refinery",
        "Reinforced Alloy", "Remote Release Flak Launcher", "Remote Release Flechette Launcher",
        "Repair Limpet Controller", "Rescue Multi Limpet Controller", "Research Limpet Controller",
        "Retributor Beam Laser", "Rocket Propelled FSD Disruptor", "Seeker Missile Rack",
        "Seismic Charge Launcher", "Sensors", "Shield Booster", "Shield Cell Bank",
        "Shield Generator", "Shock Cannon", "Shock Mine Launcher", "Shutdown Field Neutraliser",
        "Standard Docking Computer", "Sub-Surface Displacement Missile",
        "Sub-Surface Extraction Missile", "Supercruise Assist", "Thargoid Pulse Neutraliser",
        "Thrusters", "Torpedo Pylon", "Universal Multi Limpet Controller",
        "Xeno Multi Limpet Controller", "Xeno Scanner",
    ];

    /// <summary>Other names Spansh lists a module under, by catalogue name.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> OtherNames { get; } =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["Abrasion Blaster"] = ["Far-Reaching Abrasion Blaster"],
            ["Beam Laser"] = ["Overloaded Beam Laser"],
            ["Burst Laser"] = ["Regenerative Burst Laser"],
            ["Cannon"] = ["Force Impact Cannon"],
            ["Cargo Rack"] = ["Extended Cargo Rack"],
            ["Detailed Surface Scanner"] = ["Long Range Detailed Surface Scanner"],
            ["Enzyme Missile Rack"] = ["High-Yield Enzyme Missile Rack"],
            ["Fighter Hangar"] = ["Vessel Hangar"],
            ["Fragment Cannon"] = ["Double Screaming Fragment Cannon"],
            ["Mining Laser"] = ["Long Range Mining Laser"],
            ["Mk II Business Class Passenger Cabin"] = ["MkII Business Class Passenger Cabin"],
            ["Mk II Economy Class Passenger Cabin"] = ["MkII Economy Class Passenger Cabin"],
            ["Module Reinforcement Package"] = ["Heavy Duty Module Reinforcement Package"],
            ["Multi-Cannon"] = ["Rapid Phase Multi-Cannon"],
            ["Plasma Accelerator"] = ["Rapid Plasma Accelerator"],
            ["Power Distributor"] = ["Support Focused Power Distributor", "Balanced Power Distributor"],
            ["Power Plant"] = ["Heat Efficient Power Plant"],
            ["Rail Gun"] = ["Enduring Feedback Rail Gun"],
            ["Seeker Missile Rack"] = ["Lockdown Seeker Missile Rack", "Exposing Missiles"],
        };

    /// <summary>Other names Spansh lists a ship under, by catalogue name.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> OtherShipNames { get; } =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

    /// <summary>Module sizes, as the service spells them.</summary>
    public static IReadOnlyList<string> Classes { get; } = ["0", "1", "2", "3", "4", "5", "6", "7", "8"];

    /// <summary>Module ratings.</summary>
    public static IReadOnlyList<string> Ratings { get; } = ["A", "B", "C", "D", "E", "F", "G", "H", "I"];

    public static string? MatchShip(string spoken) => Catalogue.Match(Ships, spoken);

    public static string? MatchModule(string spoken) => ByOtherName(spoken) ?? Catalogue.Match(Modules, spoken);

    /// <summary>
    /// The catalogue name, then every other name Spansh lists the module under. For a vehicle, those of each of
    /// its hangars.
    /// </summary>
    public static IReadOnlyList<string> ModuleNames(string module) =>
        OutfittingVehicle.All.FirstOrDefault(vehicle => vehicle.Name == module) is { } vehicle
            ? [.. vehicle.Hangars.SelectMany(ModuleNames)]
            : OtherNames.TryGetValue(module, out var others) ? [module, .. others] : [module];

    /// <summary>The catalogue name, then every other name Spansh lists the ship under.</summary>
    public static IReadOnlyList<string> ShipNames(string ship) =>
        OtherShipNames.TryGetValue(ship, out var others) ? [ship, .. others] : [ship];

    private static string? ByOtherName(string spoken)
    {
        var wanted = Catalogue.Relax(spoken);

        return wanted.Length == 0
            ? null
            : OtherNames.FirstOrDefault(pair => pair.Value.Any(name => Catalogue.Relax(name) == wanted)).Key;
    }

    /// <summary>Names close enough to be worth offering back.</summary>
    public static IReadOnlyList<string> Near(IReadOnlyList<string> catalogue, string spoken) =>
        Catalogue.Near(catalogue, spoken);
}
