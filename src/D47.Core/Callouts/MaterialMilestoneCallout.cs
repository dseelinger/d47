using D47.Core.Journal;

namespace D47.Core.Callouts;

/// <summary>
/// Progress towards filling a material: the first unit held, then 25/50/75% and full, each measured from
/// what the Commander held before the pickup. Lines close together are said fullest material first.
/// </summary>
public sealed class MaterialMilestoneCallout : ICallout
{
    public string Id => "materials";

    /// <summary>How many of a material can be held, or null when that is not known.</summary>
    public Func<string, int?> Capacity { get; set; } = _ => null;

    /// <summary>How long after the first line the callout waits for more before saying them in order.</summary>
    public static readonly TimeSpan Hold = TimeSpan.FromSeconds(2);

    /// <summary>
    /// The longest gap between two examinations that keeps the waiting lines. The engine does not examine a
    /// callout that is off, so a longer gap is taken to mean it was off, and its lines are dropped.
    /// </summary>
    private static readonly TimeSpan StaleAfter = TimeSpan.FromSeconds(1);

    private static readonly int[] Thresholds = [25, 50, 75];

    /// <summary>The highest milestone already announced per material, so each fires once.</summary>
    private readonly Dictionary<string, int> _announced = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>One entry per material with something to say, in journal order.</summary>
    private readonly List<Waiting> _waiting = [];

    private DateTimeOffset _due;

    private DateTimeOffset _lastExamined;

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        if (context.IsPriming || context.Now - _lastExamined > StaleAfter)
        {
            _waiting.Clear();
        }

        _lastExamined = context.Now;

        if (context.State is not { } state)
        {
            yield break;
        }

        // Before anything is announced, and on every tick rather than only on the ticks that carry a
        // collection: a material spent is a material whose milestones are ahead of it again.
        Follow(state);

        foreach (var journalEvent in context.Events)
        {
            if (journalEvent.Kind != "MaterialCollected" || journalEvent.String("Name") is not { } name)
            {
                continue;
            }

            var holding = state.Materials.Find(name);
            var count = holding?.Count ?? journalEvent.Int("Count") ?? 0;
            var spoken = holding?.Speak() ?? journalEvent.Named("Name") ?? name;

            var before = count - (journalEvent.Int("Count") ?? 0);

            // Priming folds without announcing.
            if (context.IsPriming)
            {
                RecordSilently(name, count);
                continue;
            }

            int? known = Capacity(name) is { } most and > 0 ? most : null;
            var fullness = (double)count / known;

            if (before <= 0)
            {
                Wait(context.Now, new Waiting(
                    name, fullness, new Announcement("materials.first." + name, $"First {spoken}."), null));
            }

            if (known is not { } capacity)
            {
                // No capacity, no percentages.
                continue;
            }

            var percent = (int)Math.Floor(count * 100.0 / capacity);

            if (!_announced.ContainsKey(name))
            {
                _announced[name] = Standing(before, capacity, (int)Math.Floor(before * 100.0 / capacity));
            }

            var already = _announced[name];

            if (count >= capacity && already < 100)
            {
                _announced[name] = 100;
                Wait(context.Now, new Waiting(
                    name,
                    fullness,
                    null,
                    new Announcement("materials.full." + name, $"{spoken} is full. {count} of {capacity}.")));
                continue;
            }

            var crossed = Thresholds.Where(threshold => percent >= threshold && already < threshold).ToArray();

            if (crossed.Length == 0)
            {
                continue;
            }

            // The highest crossed, not each one: collecting six units at once can cross two thresholds, and
            // announcing both is saying the same thing twice.
            var reached = crossed.Max();
            _announced[name] = reached;

            Wait(context.Now, new Waiting(
                name,
                fullness,
                null,
                new Announcement(
                    "materials.milestone." + name, $"{spoken} at {reached} percent. {count} of {capacity}.")));
        }

        if (_waiting.Count == 0 || context.Now < _due)
        {
            yield break;
        }

        // The sort is stable, so ties keep journal order, and a null fullness sorts last.
        var ordered = _waiting.OrderByDescending(waiting => waiting.Fullness).ToArray();
        _waiting.Clear();

        foreach (var (_, _, first, milestone) in ordered)
        {
            if (first is not null)
            {
                yield return first;
            }

            if (milestone is not null)
            {
                yield return milestone;
            }
        }
    }

    /// <summary>
    /// Adds a line, starting the wait when nothing is waiting. A material already waiting keeps its "First"
    /// line and its highest milestone, both placed by the higher fullness.
    /// </summary>
    private void Wait(DateTimeOffset now, Waiting line)
    {
        if (_waiting.Count == 0)
        {
            _due = now + Hold;
        }

        var index = _waiting.FindIndex(waiting => string.Equals(waiting.Name, line.Name, StringComparison.OrdinalIgnoreCase));

        if (index < 0)
        {
            _waiting.Add(line);
            return;
        }

        var earlier = _waiting[index];

        if (earlier.Fullness > line.Fullness)
        {
            _waiting[index] = earlier with
            {
                First = earlier.First ?? line.First,
                Milestone = earlier.Milestone ?? line.Milestone,
            };
            return;
        }

        _waiting.RemoveAt(index);
        _waiting.Add(line with
        {
            First = earlier.First ?? line.First,
            Milestone = line.Milestone ?? earlier.Milestone,
        });
    }

    /// <summary>What one material has to say when the wait ends.</summary>
    /// <param name="Fullness">Count over capacity, or null when the capacity is unknown.</param>
    private sealed record Waiting(string Name, double? Fullness, Announcement? First, Announcement? Milestone);

    /// <summary>Lowers each material's record to where the Commander's holding actually is now.</summary>
    private void Follow(CommanderGameState state)
    {
        foreach (var name in _announced.Keys.ToArray())
        {
            if (Capacity(name) is not { } capacity || capacity <= 0)
            {
                continue;
            }

            var held = state.Materials.Find(name)?.Count ?? 0;
            var standing = Standing(held, capacity, (int)Math.Floor(held * 100.0 / capacity));

            if (standing < _announced[name])
            {
                _announced[name] = standing;
            }
        }
    }

    /// <summary>The milestone a holding of this size is at, said or not.</summary>
    private static int Standing(int count, int capacity, int percent) =>
        count >= capacity
            ? 100
            : Thresholds.Where(threshold => percent >= threshold).DefaultIfEmpty(0).Max();

    /// <summary>
    /// Brings the tracker up to date with a backlog without saying any of it, so the first live
    /// collection is judged against where the Commander actually is.
    /// </summary>
    private void RecordSilently(string name, int count)
    {
        if (Capacity(name) is not { } capacity || capacity <= 0)
        {
            return;
        }

        _announced[name] = Standing(count, capacity, (int)Math.Floor(count * 100.0 / capacity));
    }
}
