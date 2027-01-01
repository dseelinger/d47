using System.Collections.Frozen;
using System.Globalization;
using D47.Core.Journal;

namespace D47.Core.Adventures;

/// <summary>What one <c>SuitLoadout</c> or <c>Loadout</c> changed against the last one seen for the same suit, weapon or ship.</summary>
public sealed record AdventureObservation(IReadOnlyDictionary<string, string> Seen, IReadOnlyList<string> NewMods, bool LiveryChanged, bool CarrierMoved = false, string? Discovered = null);

/// <summary>
/// Compares each loadout, and each fleet carrier position, with the previous one, for the <see cref="TriggerKind.SuitMod"/>,
/// <see cref="TriggerKind.Livery"/> and <see cref="TriggerKind.CarrierJump"/> beats.
/// </summary>
public static class AdventureWatch
{
    /// <summary>The ship module slots that are cosmetic, as <c>Loadout</c> names them.</summary>
    public static readonly FrozenSet<string> CosmeticSlots = FrozenSet.ToFrozenSet(
        new[] { "PaintJob", "ShipName0", "ShipName1", "ShipID0", "ShipID1", "EngineColour", "WeaponColour", "StringLights", "VesselVoice" }
            .Concat(Enumerable.Range(1, 3).Select(number => $"Decal{number}"))
            .Concat(Enumerable.Range(1, 10).Select(number => $"Bobble{number:00}")),
        StringComparer.OrdinalIgnoreCase);

    public static bool IsCosmetic(string? slot) =>
        slot is { Length: > 0 }
        && (CosmeticSlots.Contains(slot) || slot.StartsWith("ShipKit", StringComparison.OrdinalIgnoreCase));

    public static readonly IReadOnlyDictionary<string, string> Nothing = new Dictionary<string, string>();

    /// <summary>
    /// Folds one event into <paramref name="seen"/>. A suit, weapon or ship with no earlier loadout is only remembered: it has no changes.
    /// </summary>
    public static AdventureObservation Observe(IReadOnlyDictionary<string, string> seen, JournalEvent journalEvent)
    {
        ArgumentNullException.ThrowIfNull(seen);
        ArgumentNullException.ThrowIfNull(journalEvent);

        return journalEvent.Kind switch
        {
            "SuitLoadout" => ObserveSuit(seen, journalEvent.Raw),
            "Loadout" => ObserveShip(seen, journalEvent.Raw),
            "CarrierLocation" => ObserveCarrier(seen, journalEvent.Raw),
            "Scan" => ObserveScan(seen, journalEvent.Raw),
            "CodexEntry" => ObserveCodex(seen, journalEvent),
            "SAAScanComplete" => ObserveMap(seen, journalEvent),
            _ => new AdventureObservation(seen, [], false),
        };
    }

    /// <summary>How much an observation adds to a suit-mod or livery trigger's total.</summary>
    public static int Amount(AdventureTrigger trigger, AdventureObservation observation)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        ArgumentNullException.ThrowIfNull(observation);

        return trigger.Kind switch
        {
            TriggerKind.SuitMod => observation.NewMods.Count(mod => Same(trigger.Filter, mod)),
            TriggerKind.Livery => observation.LiveryChanged ? 1 : 0,
            TriggerKind.CarrierJump => observation.CarrierMoved ? 1 : 0,
            TriggerKind.Discover => observation.Discovered is { } body && (DiscoverKey(trigger.Filter) is not { } wanted || wanted == body) ? 1 : 0,
            _ => 0,
        };
    }

    /// <summary>A body class folded to lower case with spaces removed, so "Earthlike body" and "earthlikebody" are one.</summary>
    public static string? DiscoverKey(string? bodyClass) => JournalJson.Symbol(bodyClass)?.Replace(" ", string.Empty, StringComparison.Ordinal);

    private static bool Same(string? wanted, string mod) =>
        string.IsNullOrWhiteSpace(wanted) || string.Equals(wanted.Trim(), mod, StringComparison.OrdinalIgnoreCase);

    private static AdventureObservation ObserveSuit(IReadOnlyDictionary<string, string> seen, System.Text.Json.JsonElement raw)
    {
        var next = new Dictionary<string, string>(seen, StringComparer.Ordinal);
        List<string> added = [];

        void Compare(string key, IEnumerable<string> mods)
        {
            var current = mods.Select(mod => mod.ToLowerInvariant()).Distinct().Order(StringComparer.Ordinal).ToList();

            if (seen.TryGetValue(key, out var before))
            {
                var had = before.Split(';', StringSplitOptions.RemoveEmptyEntries);
                added.AddRange(current.Where(mod => !had.Contains(mod)));
            }

            next[key] = string.Join(';', current);
        }

        if (raw.Long("SuitID") is { } suit)
        {
            Compare("suit:" + suit.ToString(CultureInfo.InvariantCulture), Names(raw, "SuitMods"));
        }

        foreach (var module in raw.Items("Modules"))
        {
            if (module.Long("SuitModuleID") is { } id)
            {
                Compare("module:" + id.ToString(CultureInfo.InvariantCulture), Names(module, "WeaponMods"));
            }
        }

        return new AdventureObservation(next, added, false);
    }

    private static AdventureObservation ObserveShip(IReadOnlyDictionary<string, string> seen, System.Text.Json.JsonElement raw)
    {
        if (raw.Long("ShipID") is not { } ship)
        {
            return new AdventureObservation(seen, [], false);
        }

        var slots = raw.Items("Modules")
            .Where(module => IsCosmetic(module.String("Slot")))
            .Select(module => $"{module.String("Slot")}={module.String("Item")}")
            .Order(StringComparer.Ordinal);

        var key = "ship:" + ship.ToString(CultureInfo.InvariantCulture);
        var signature = string.Join(';', slots);
        var known = seen.TryGetValue(key, out var before);

        if (known && before == signature)
        {
            return new AdventureObservation(seen, [], false);
        }

        return new AdventureObservation(new Dictionary<string, string>(seen, StringComparer.Ordinal) { [key] = signature }, [], known);
    }

    /// <summary>A fleet carrier's first position is only remembered; a squadron carrier is ignored.</summary>
    private static AdventureObservation ObserveCarrier(IReadOnlyDictionary<string, string> seen, System.Text.Json.JsonElement raw)
    {
        if (string.Equals(raw.String("CarrierType"), "SquadronCarrier", StringComparison.OrdinalIgnoreCase)
            || raw.Long("CarrierID") is not { } carrier
            || raw.Long("SystemAddress") is not { } address)
        {
            return new AdventureObservation(seen, [], false);
        }

        var key = "carrier:" + carrier.ToString(CultureInfo.InvariantCulture);
        var here = address.ToString(CultureInfo.InvariantCulture);
        var known = seen.TryGetValue(key, out var before);

        if (known && before == here)
        {
            return new AdventureObservation(seen, [], false);
        }

        return new AdventureObservation(new Dictionary<string, string>(seen, StringComparer.Ordinal) { [key] = here }, [], false, known);
    }

    /// <summary>The system address and body id an event names, as one key, or null when it lacks either.</summary>
    public static string? BodyKey(System.Text.Json.JsonElement raw) =>
        raw.Long("SystemAddress") is { } address && raw.Int("BodyID") is { } body
            ? $"{address.ToString(CultureInfo.InvariantCulture)}:{body.ToString(CultureInfo.InvariantCulture)}"
            : null;

    /// <summary>When the body with this <see cref="BodyKey"/> was last mapped, or null.</summary>
    public static DateTimeOffset? MappedAt(IReadOnlyDictionary<string, string> seen, string body) =>
        seen.TryGetValue($"mapped:{body}", out var at) && DateTimeOffset.TryParse(at, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var when) ? when : null;

    /// <summary>A mapped body is remembered with the time it was mapped.</summary>
    private static AdventureObservation ObserveMap(IReadOnlyDictionary<string, string> seen, JournalEvent journalEvent) =>
        BodyKey(journalEvent.Raw) is { } body
            ? new AdventureObservation(
                new Dictionary<string, string>(seen, StringComparer.Ordinal) { [$"mapped:{body}"] = journalEvent.Timestamp.ToString("o", CultureInfo.InvariantCulture) }, [], false)
            : new AdventureObservation(seen, [], false);

    /// <summary>A scan of a body no one has discovered is counted once per body, and a navigation beacon's scan never; the body's class is its planet class, or "n" for a neutron star.</summary>
    private static AdventureObservation ObserveScan(IReadOnlyDictionary<string, string> seen, System.Text.Json.JsonElement raw)
    {
        if (!(raw.TryGetProperty("WasDiscovered", out var discovered) && discovered.ValueKind == System.Text.Json.JsonValueKind.False)
            || string.Equals(raw.String("ScanType"), "NavBeaconDetail", StringComparison.OrdinalIgnoreCase)
            || BodyKey(raw) is not { } body)
        {
            return new AdventureObservation(seen, [], false);
        }

        var key = $"discovered:{body}";

        if (seen.ContainsKey(key))
        {
            return new AdventureObservation(seen, [], false);
        }

        var bodyClass = DiscoverKey(raw.String("PlanetClass") ?? raw.String("StarType")) ?? string.Empty;

        return new AdventureObservation(new Dictionary<string, string>(seen, StringComparer.Ordinal) { [key] = bodyClass }, [], false, Discovered: bodyClass);
    }

    /// <summary>When an entry was last logged as new in a region, or null.</summary>
    public static DateTimeOffset? LoggedNewSince(IReadOnlyDictionary<string, string> seen, string? entry, string? region) =>
        seen.TryGetValue($"codexnew:{entry}:{region}", out var at) && DateTimeOffset.TryParse(at, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var when) ? when : null;

    /// <summary>A <c>CodexEntry</c> with <c>IsNewEntry</c> is remembered by entry and region, with the time it was logged.</summary>
    private static AdventureObservation ObserveCodex(IReadOnlyDictionary<string, string> seen, JournalEvent journalEvent)
    {
        var raw = journalEvent.Raw;

        if (!(raw.TryGetProperty("IsNewEntry", out var isNew) && isNew.ValueKind == System.Text.Json.JsonValueKind.True)
            || raw.Long("EntryID") is not { } entry
            || CodexLedger.RegionIdOf(raw.String("Region")) is not { } region)
        {
            return new AdventureObservation(seen, [], false);
        }

        var key = $"codexnew:{entry.ToString(CultureInfo.InvariantCulture)}:{region.ToString(CultureInfo.InvariantCulture)}";

        return new AdventureObservation(
            new Dictionary<string, string>(seen, StringComparer.Ordinal) { [key] = journalEvent.Timestamp.ToString("o", CultureInfo.InvariantCulture) }, [], false);
    }

    private static IEnumerable<string> Names(System.Text.Json.JsonElement element, string property) =>
        element.TryGetProperty(property, out var list) && list.ValueKind == System.Text.Json.JsonValueKind.Array
            ? list.EnumerateArray().Select(entry => entry.GetString()).OfType<string>().Where(name => name.Length > 0)
            : [];
}
