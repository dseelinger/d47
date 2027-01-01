using D47.Core.Callouts;

namespace D47.Core.Journal;

/// <summary>Whether the Commander is inside a station's no-fire zone; <see cref="Inside"/> is false when it is not known.</summary>
public sealed record NoFireZone(bool Inside)
{
    public static readonly NoFireZone Outside = new(false);

    /// <summary>Station types that have a pad and no zone: Elite writes no notice on the way in or out.</summary>
    private static readonly string[] WithoutZone =
        ["OnFootSettlement", "PlanetaryConstructionDepot", "SpaceConstructionDepot"];

    /// <summary>Folds one event in. Undocking changes nothing: the ship leaves the pad still inside the zone.</summary>
    public NoFireZone Apply(JournalEvent journalEvent)
    {
        ArgumentNullException.ThrowIfNull(journalEvent);

        var inside = journalEvent.Kind switch
        {
            "ReceiveText" when journalEvent.String("Channel") == "npc" =>
                StationNotices.Crossing(journalEvent.String("Message")) ?? Inside,
            "Docked" => HasZone(journalEvent),
            "Location" when journalEvent.Bool("Docked") => HasZone(journalEvent),
            "CarrierJump" => journalEvent.Bool("Docked") && HasZone(journalEvent),
            "FSDJump" or "SupercruiseEntry" or "Died" or "LoadGame" => false,
            _ => Inside,
        };

        return inside == Inside ? this : new NoFireZone(inside);
    }

    private static bool HasZone(JournalEvent journalEvent) =>
        journalEvent.String("StationType") is { Length: > 0 } type && !WithoutZone.Contains(type, StringComparer.Ordinal);
}
