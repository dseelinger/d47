namespace D47.Core.Journal;

/// <summary>
/// The Commander's current visit to a system: what has been scanned and seen since the latest jump into
/// it. A visit starts at an <c>FSDJump</c> or <c>CarrierJump</c>, or at a <c>Location</c> in another system.
/// </summary>
public sealed record SystemVisit(string? System, long? Address, bool BeaconScanned, bool TargetSignalSeen)
{
    public const string MissionTargetSignal = "$USS_Type_MissionTarget;";

    public static readonly SystemVisit None = new(null, null, false, false);

    /// <summary>Whether this visit is to the named system.</summary>
    public bool Is(string? system) =>
        System is { Length: > 0 } && string.Equals(System, system, StringComparison.OrdinalIgnoreCase);

    public SystemVisit Apply(JournalEvent journalEvent)
    {
        switch (journalEvent.Kind)
        {
            case "FSDJump" or "CarrierJump":
                return Begin(journalEvent);

            case "Location":
                return Is(journalEvent.String("StarSystem")) ? this : Begin(journalEvent);

            case "NavBeaconScan" when Here(journalEvent):
                return this with { BeaconScanned = true };

            case "FSSSignalDiscovered" when Here(journalEvent) && journalEvent.String("USSType") == MissionTargetSignal:
                return this with { TargetSignalSeen = true };

            case "USSDrop" when System is not null && journalEvent.String("USSType") == MissionTargetSignal:
                return this with { TargetSignalSeen = true };

            default:
                return this;
        }
    }

    private static SystemVisit Begin(JournalEvent journalEvent) =>
        new(journalEvent.String("StarSystem"), journalEvent.Long("SystemAddress"), false, false);

    private bool Here(JournalEvent journalEvent) =>
        System is not null && (journalEvent.Long("SystemAddress") is not { } address || Address is not { } here || address == here);
}
