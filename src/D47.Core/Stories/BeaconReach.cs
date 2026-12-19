using D47.Core.Journal;

namespace D47.Core.Stories;

/// <summary>Whether a ship can make the trip to a Guardian beacon.</summary>
public static class BeaconReach
{
    /// <summary>
    /// Whether the ship has a cargo rack, a fuel scoop and, when <paramref name="weaponNeeded"/>, a laser or railgun fitted;
    /// what the journal has not said counts against it.
    /// </summary>
    public static bool CanMakeTrip(ShipLoadout ship, bool weaponNeeded = true)
    {
        ArgumentNullException.ThrowIfNull(ship);

        return ship.CargoCapacity is >= 1
            && ship.Fitted(ShipLoadout.FuelScoop) is true
            && (!weaponNeeded || HasWeapon(ship));
    }

    /// <summary>Whether a laser or railgun is fitted; what the journal has not said counts against it.</summary>
    public static bool HasWeapon(ShipLoadout ship)
    {
        ArgumentNullException.ThrowIfNull(ship);

        return ship.FittedAny(ShipLoadout.BeaconWeapons) is true;
    }
}
