using System.Globalization;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Callouts;

/// <summary>Says each stop of the active expedition that a jump has just arrived at.</summary>
public sealed class ExpeditionStopCallout(ExpeditionBook book) : ICallout
{
    private readonly Dictionary<string, DateTimeOffset> _spokenTo = new(StringComparer.Ordinal);

    public string Id => "expedition-stop";

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        if (book.Active() is not { } expedition)
        {
            yield break;
        }

        var jumps = context.Events
            .Where(e => e.Kind is "FSDJump" or "CarrierJump")
            .Select(e => e.Timestamp)
            .ToHashSet();

        var spoken = _spokenTo.GetValueOrDefault(expedition.Id);
        var latest = spoken;
        var lines = new List<Announcement>();

        for (var index = 0; index < expedition.Stops.Count; index++)
        {
            if (expedition.Stops[index].ArrivedAt is not { } arrivedAt || arrivedAt <= spoken)
            {
                continue;
            }

            if (arrivedAt > latest)
            {
                latest = arrivedAt;
            }

            if (!context.IsPriming && jumps.Contains(arrivedAt))
            {
                lines.Add(Line(expedition, index));
            }
        }

        _spokenTo[expedition.Id] = latest;

        foreach (var line in lines)
        {
            yield return line;
        }
    }

    private static Announcement Line(Expedition expedition, int index)
    {
        var stop = expedition.Stops[index];
        var text = $"Stop {Number(index + 1)} of {Number(expedition.Stops.Count)}.";

        if (stop.Note is { Length: > 0 } note)
        {
            text += " " + Sentence(note);
        }

        var next = Enumerable.Range(index + 1, expedition.Stops.Count - index - 1)
            .Select(i => expedition.Stops[i])
            .FirstOrDefault(s => s.IsOpen) ?? expedition.Next;

        if (next is null)
        {
            text += " That completes the expedition.";
        }
        else
        {
            text += $" Next is {next.System}";

            if (stop.Position is { } from && next.Position is { } to)
            {
                text += ", " + Math.Round(from.DistanceTo(to)).ToString("N0", CultureInfo.InvariantCulture) + " light years";
            }

            text += ".";
        }

        return new Announcement($"expedition-stop.{expedition.Id}.{index}", text);
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Sentence(string note)
    {
        var trimmed = note.Trim();

        return trimmed.EndsWith('.') || trimmed.EndsWith('!') || trimmed.EndsWith('?') ? trimmed : trimmed + ".";
    }
}
