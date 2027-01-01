using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Ships;
using D47.Core.Speech;

namespace D47.Core.Callouts;

/// <summary>
/// After a <c>Loadout</c>, says when the ship draws more than its plant makes with the hardpoints out and a
/// module needed in a fight would shut down. Said once per ship and loadout.
/// </summary>
public sealed class PowerOverdrawCallout : ICallout
{
    public const string CalloutId = "power-overdraw";

    public const int MostNamed = 3;

    /// <summary>The smallest overdraw worth saying, in megawatts: the last digit of Elite's own figures.</summary>
    private const double Smallest = 0.01;

    /// <summary>Name words that keep their capital in the middle of a sentence. Words in capitals always do.</summary>
    private static readonly HashSet<string> Proper = ["Guardian", "Imperial", "Thargoid", "Mk"];

    public string Id => CalloutId;

    /// <summary>The loadout last spoken about, by Commander and ship, or null.</summary>
    public Func<string, string?> SaidFor { get; set; } = _ => null;

    /// <summary>Keeps the loadout spoken about, by Commander and ship.</summary>
    public Action<string, string> RememberSaid { get; set; } = (_, _) => { };

    /// <summary>Whether a <c>Loadout</c> has arrived that has not been judged.</summary>
    private bool _waiting;

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        if (context.Events.Any(journalEvent => journalEvent.Kind == "Loadout"))
        {
            _waiting = true;
        }

        if (!_waiting || context.IsPriming || context.State is not { Ship: { ShipId: { } shipId } loadout } state)
        {
            yield break;
        }

        _waiting = false;

        if (context.Status.Has2(StatusFlags2.InMulticrew)
            || context.Status.Has2(StatusFlags2.InTaxi)
            || Line(loadout) is not { } text)
        {
            yield break;
        }

        var ship = $"{state.Identity.FrontierId}:{shipId.ToString(CultureInfo.InvariantCulture)}";
        var signature = Signature(loadout);

        if (SaidFor(ship) == signature)
        {
            yield break;
        }

        RememberSaid(ship, signature);

        yield return new Announcement(CalloutId, text);
    }

    /// <summary>The line for a loadout, or null when there is nothing to say or a figure is not known.</summary>
    private static string? Line(ShipLoadout loadout)
    {
        if (!loadout.IsKnown)
        {
            return null;
        }

        // A module switched off in the right-hand panel draws nothing.
        var running = loadout with { Modules = [.. loadout.Modules.Where(module => module.Powered)] };

        if (running.Modules.Any(IsUnmeasured)
            || ShipGauges.Read(new ShipBuild(string.Empty, string.Empty, loadout.Type!), running).Power is not
            {
                Kind: FigureKind.Measured, Capacity: { } capacity, Overage: { } overage and >= Smallest,
            } power
            || power.Modules.Any(module => module.Priority is not (>= 1 and <= PowerPriorities.Lowest)))
        {
            return null;
        }

        var off = PowerPriorities.Of(power.Modules, capacity).Bands
            .Where(band => !band.PoweredAt[0])
            .Select(band => band.Priority)
            .ToHashSet();

        var lost = power.Modules
            .Where(module => off.Contains(module.Priority!.Value))
            .OrderBy(module => Rank(module.Role))
            .ThenBy(module => module.IsHardpoint)
            .ToList();

        if (!lost.Any(module => Rank(module.Role) == 0))
        {
            return null;
        }

        var megawatts = overage.ToString(overage < 0.095 ? "0.00" : "0.0", CultureInfo.InvariantCulture);

        return $"With hardpoints out this ship draws {megawatts} megawatts more than its plant makes. {Lost(lost)} will shut down.";
    }

    /// <summary>0 for a module needed in a fight, then the order the rest are named in.</summary>
    private static int Rank(PowerRole role) => role switch
    {
        PowerRole.Core or PowerRole.Life or PowerRole.Keep => 0,
        PowerRole.Depends => 1,
        PowerRole.None => 2,
        _ => 3,
    };

    /// <summary>Whether a module may draw power d47 has no figure for.</summary>
    private static bool IsUnmeasured(ShipModule module) =>
        module is { IsEngineered: true, Modifiers.Count: 0 }
        || (EliteSpecifications.Module(module.Item) is null
            && (module.Item.StartsWith("hpt_", StringComparison.OrdinalIgnoreCase)
                || module.Item.StartsWith("int_", StringComparison.OrdinalIgnoreCase)));

    private static string Lost(IReadOnlyList<PowerModule> modules)
    {
        var said = modules.Take(MostNamed)
            .GroupBy(module => Said(module.Name))
            .Select(same => same.Count() == 1
                ? $"the {same.Key}"
                : $"{SpokenNumber.UpTo999(same.Count())} {(same.Key.EndsWith('s') ? same.Key : same.Key + "s")}")
            .ToList();

        if (modules.Count > MostNamed)
        {
            said.Add($"{SpokenNumber.UpTo999(modules.Count - MostNamed)} more");
        }

        var line = said.Count == 1 ? said[0] : string.Join(", ", said.Take(said.Count - 1)) + " and " + said[^1];

        return char.ToUpperInvariant(line[0]) + line[1..];
    }

    private static string Said(string name)
    {
        var bracket = name.IndexOf(" (", StringComparison.Ordinal);
        var words = (bracket < 0 ? name : name[..bracket]).Split(' ');

        return string.Join(' ', words.Select(word =>
            Proper.Contains(word) || (word.Count(char.IsAsciiLetterUpper) > 1 && !word.Contains('-'))
                ? word
                : word.ToLowerInvariant()));
    }

    /// <summary>What decides a loadout's power: each running module, its priority and its engineered figures.</summary>
    private static string Signature(ShipLoadout loadout)
    {
        var parts = loadout.Modules
            .Where(module => module.Powered)
            .OrderBy(module => module.Slot, StringComparer.OrdinalIgnoreCase)
            .Select(module => string.Create(
                CultureInfo.InvariantCulture,
                $"{module.Slot}|{module.Item}|{module.Priority}|{Figure(module, "PowerDraw")}|{Figure(module, "PowerCapacity")}"));

        var text = $"{loadout.Type}\n{string.Join('\n', parts)}".ToLowerInvariant();

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];
    }

    private static double? Figure(ShipModule module, string label) =>
        module.Modifiers.FirstOrDefault(modifier =>
            string.Equals(modifier.Label, label, StringComparison.OrdinalIgnoreCase))?.Value;
}
