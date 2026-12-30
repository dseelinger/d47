using D47.Core.Configuration;
using D47.Core.Journal;

namespace D47.Core.Callouts;

/// <summary>What invented chatter has used, kept between runs.</summary>
public sealed record ChatterUse
{
    /// <summary>The keys of the situations used, oldest first.</summary>
    public IReadOnlyList<string> Situations { get; init; } = [];

    /// <summary>The last names invented, oldest first.</summary>
    public IReadOnlyList<string> Names { get; init; } = [];
}

/// <summary>
/// Draws the situation each invented exchange is about, none again until the others that fit the place have been used,
/// and remembers the names invented. With no store it forgets when d47 closes. A draw writes to disk: never call it on
/// the tick thread.
/// </summary>
public sealed class ChatterMemory(ViewStateStore? store = null, Random? random = null)
{
    /// <summary>The most invented names remembered.</summary>
    public const int MostNames = 40;

    private readonly Random _random = random ?? Random.Shared;
    private readonly Lock _gate = new();
    private ChatterUse _use = store?.Load().Chatter ?? new ChatterUse();

    /// <summary>The last names invented, oldest first.</summary>
    public IReadOnlyList<string> Names
    {
        get
        {
            lock (_gate)
            {
                return _use.Names;
            }
        }
    }

    /// <summary>The situation for one exchange, now used, or null for an exchange that takes none.</summary>
    public string? Draw(NpcChatterKind kind, int exchangeIndex, bool docked, bool supercruise, JournalLocation? at)
    {
        if (!NpcChatter.TakesASituation(kind, exchangeIndex, at))
        {
            return null;
        }

        var fitting = ChatterSituations.Fitting(kind, docked, supercruise, at);

        lock (_gate)
        {
            var used = _use.Situations;
            var unused = fitting.Where(situation => !used.Contains(situation.Key, StringComparer.Ordinal)).ToList();

            if (unused.Count == 0)
            {
                // The last one used is left out of this draw, so it is not heard twice running.
                unused = [.. fitting.Where(situation => situation.Key != used[^1])];
                used = [.. used.Except(fitting.Select(situation => situation.Key), StringComparer.Ordinal)];
            }

            var drawn = unused[_random.Next(unused.Count)];
            Save(_use with { Situations = [.. used, drawn.Key] });

            return drawn.Text;
        }
    }

    /// <summary>Remembers the names an exchange invented: not the carrier's posts, nor an NPC the roster named.</summary>
    public void Invented(IEnumerable<NpcChatterLine> lines, NpcChatterRoster roster)
    {
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(roster);

        var names = lines
            .Where(line => line.Role is null)
            .Select(line => line.Name)
            .Except(roster.Slots.Select(slot => slot.Name).OfType<string>(), StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (names.Count == 0)
        {
            return;
        }

        lock (_gate)
        {
            Save(_use with
            {
                Names = [.. _use.Names.Except(names, StringComparer.OrdinalIgnoreCase).Concat(names).TakeLast(MostNames)],
            });
        }
    }

    private void Save(ChatterUse use)
    {
        _use = use;
        store?.Save(store.Load() with { Chatter = use });
    }
}
