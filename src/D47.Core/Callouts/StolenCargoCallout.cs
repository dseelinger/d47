using D47.Core.Adventures;
using D47.Core.Capabilities.Builtin;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Callouts;

/// <summary>Stolen cargo picked up in the ship, said once for each commodity until the hold has none.</summary>
public sealed class StolenCargoCallout : ICallout
{
    /// <summary>How long after the first stolen pickup the line waits for other commodities to join it.</summary>
    public static readonly TimeSpan JoinWindow = TimeSpan.FromSeconds(10);

    private const int NamedAtMost = 3;

    private readonly HashSet<string> _warned = new(StringComparer.Ordinal);
    private readonly List<string> _waiting = [];
    private DateTimeOffset _sayAt;
    private string? _commander;

    /// <summary>The manifest has shown stolen cargo since <see cref="_warned"/> was last emptied.</summary>
    private bool _aboard;

    public string Id => "stolen-cargo";

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        if (context.State is not { } state)
        {
            yield break;
        }

        if (context.IsPriming || _commander != state.Identity.FrontierId)
        {
            _commander = state.Identity.FrontierId;
            Forget();
        }

        if (state.Hold is { IsKnown: true, IsShip: true } hold)
        {
            var stolen = hold.Stolen();

            if (stolen.Count > 0)
            {
                _aboard = true;
            }
            else if (_aboard)
            {
                Forget();
            }

            if (context.IsPriming)
            {
                _warned.UnionWith(stolen.Select(item => item.Symbol));
            }
        }

        if (context.IsPriming)
        {
            yield break;
        }

        if (!state.Mining.InSrv)
        {
            foreach (var pickup in context.Events.Where(e => e.Kind == "CollectCargo" && e.Bool("Stolen")))
            {
                if (JournalJson.Symbol(pickup.String("Type")) is not { } symbol
                    || AskedFor(state.Missions, symbol)
                    || !_warned.Add(symbol))
                {
                    continue;
                }

                if (_waiting.Count == 0)
                {
                    _sayAt = context.Now + JoinWindow;
                }

                _waiting.Add(Name(symbol, pickup.String("Type_Localised")));
            }
        }

        if (_waiting.Count == 0 || context.Now < _sayAt)
        {
            yield break;
        }

        var line = Line(_waiting);
        _waiting.Clear();

        yield return new Announcement("stolen-cargo", line);
    }

    /// <summary>The commodity's name as said mid-sentence: lower case, except acronyms and rare goods.</summary>
    public static string Name(string symbol, string? localised)
    {
        var entry = MaterialCatalogue.Find(symbol);
        var name = localised ?? entry?.Name ?? symbol;

        return entry?.Ledger == MaterialLedger.RareCargo
            ? name
            : string.Join(' ', name.Split(' ').Select(word => word.Skip(1).Any(char.IsUpper) ? word : word.ToLowerInvariant()));
    }

    private void Forget()
    {
        _warned.Clear();
        _waiting.Clear();
        _aboard = false;
    }

    private static bool AskedFor(MissionBoard board, string symbol) =>
        board.Missions.Any(mission => mission.Commodity == symbol && CrimeObjectives.IsFamily(mission.Name));

    private static string Line(List<string> names)
    {
        if (names is [var only])
        {
            return only.EndsWith('s') && !only.EndsWith("ss", StringComparison.Ordinal)
                ? $"Those {only} are stolen. A security scan with them aboard can mean a fine."
                : $"That {only} is stolen. A security scan with it aboard can mean a fine.";
        }

        var said = names.Take(NamedAtMost).ToList();

        if (names.Count - NamedAtMost is > 0 and var more)
        {
            said.Add(more == 1 ? "1 other commodity" : $"{more} other commodities");
        }

        return $"The {MissionTypes.JoinAnd(said)} you picked up are stolen. A security scan with them aboard can mean a fine.";
    }
}
