using D47.Core.Callouts;
using D47.Core.Journal;
using Microsoft.Extensions.Logging;

namespace D47.Core.Adventures;

/// <summary>
/// The author's lines of the scripted chapters, yielded once each in the order they are written: a line waits for every
/// line before it, those of an earlier chapter of the same story included. A line yielded and not recorded as said is
/// yielded again. Not thread-safe: one caller, the tick.
/// </summary>
internal sealed class ScriptedLines(AdventureBook book, Func<ILogger> log)
{
    /// <summary>How often the chapters are looked over when nothing has moved.</summary>
    private static readonly TimeSpan Check = TimeSpan.FromSeconds(5);

    /// <summary>How many times a session yields one line.</summary>
    private const int MostTimes = 3;

    /// <summary>The last line yielded of each chapter begun, when, and how many times its first unsaid line has been.</summary>
    private readonly Dictionary<string, (AdventureSaid Line, AdventureSaid From, DateTimeOffset At, int Times)> _yielded = new(StringComparer.Ordinal);

    /// <summary>The chapters that moved this session: their lines are said whether or not Elite runs.</summary>
    private readonly HashSet<string> _moved = new(StringComparer.Ordinal);

    private DateTimeOffset? _checked;

    private bool _owed;

    /// <summary>Notes that a scripted chapter began or reached a beat.</summary>
    public void Moved(AdventureMoment moment)
    {
        _moved.Add(Key(moment.FrontierId, moment.Adventure));
        _owed = true;
    }

    /// <summary>The lines due now. With <paramref name="openingsOnly"/>, another Commander flies and only an opening is.</summary>
    public IEnumerable<Announcement> Due(CalloutContext context, string? commander, TimeSpan settle, TimeSpan retry, bool openingsOnly)
    {
        if (!_owed && _checked is { } last && context.Now - last < Check)
        {
            yield break;
        }

        _checked = context.Now;
        _owed = false;

        if (context.InOperation || InDanger(context.Status))
        {
            _owed = true;
            yield break;
        }

        var who = commander ?? AdventureStore.NoCommander;
        var stories = book.Audible(commander, context.Now)
            .Where(standing => standing.Adventure.Scripted)
            .OrderBy(standing => standing.Adventure.AcceptedAt)
            .GroupBy(standing => standing.Adventure.StoryId ?? standing.Adventure.Key, StringComparer.OrdinalIgnoreCase);

        foreach (var chapters in stories)
        {
            foreach (var (standing, line) in Next(chapters, who, context, settle, retry, openingsOnly))
            {
                var moment = new AdventureMoment(who, standing.Adventure, line.Beat, context.Now);

                yield return new Announcement(moment.LineKey(line.Line), moment.Lines[line.Line].Text)
                {
                    Urgency = CalloutUrgency.Routine,
                    Variant = line.Beat,
                    WhileAnotherFlies = line.Beat < 0,
                    AsWritten = true,
                };
            }
        }
    }

    /// <summary>The lines of one story due now, in order, up to the first that must wait.</summary>
    private IEnumerable<(AdventureStanding Standing, AdventureSaid Line)> Next(
        IEnumerable<AdventureStanding> chapters, string commander, CalloutContext context, TimeSpan settle, TimeSpan retry, bool openingsOnly)
    {
        foreach (var standing in chapters)
        {
            var unsaid = standing.Unsaid();

            if (unsaid.Count == 0)
            {
                continue;
            }

            var key = Key(commander, standing.Adventure);

            if (!context.GameRunning && !_moved.Contains(key))
            {
                yield break;
            }

            var sent = _yielded.TryGetValue(key, out var known) ? known : ((AdventureSaid Line, AdventureSaid From, DateTimeOffset At, int Times)?)null;

            // Said lines move the first unsaid one on, and that starts the wait again.
            if (sent is { } moved && moved.From != unsaid[0])
            {
                sent = moved with { From = unsaid[0], At = context.Now, Times = 1 };
                _yielded[key] = sent.Value;
            }

            var overdue = sent is { } last && !unsaid[0].IsAfter(last.Line) && context.Now - last.At >= retry;

            if (overdue && sent!.Value.Times >= MostTimes)
            {
                // Nothing more is said this session, and the objective can still be marked done.
                book.Quiet(commander, standing.Adventure.Key);
            }
            else if (overdue && sent is { } waiting)
            {
                log().LogInformation("Saying beat {Beat}, line {Line} of {Story} again", unsaid[0].Beat + 1, unsaid[0].Line + 1, standing.Adventure.Key);
                _yielded[key] = waiting with { Line = new AdventureSaid(-1, -1), At = context.Now, Times = waiting.Times + 1 };
                sent = _yielded[key];
            }

            foreach (var line in unsaid.Where(line => line.IsAfter(sent?.Line)))
            {
                if ((openingsOnly && line.Beat >= 0) || (line.Beat >= 0 && context.Now - standing.Fired[line.Beat] < settle))
                {
                    _owed = true;
                    yield break;
                }

                _yielded[key] = (line, unsaid[0], context.Now, sent?.Times ?? 1);
                yield return (standing, line);
            }
        }
    }

    private static bool InDanger(GameStatus status) =>
        status.IsKnown && (status.Has(StatusFlags.InDanger) || status.Has(StatusFlags.BeingInterdicted));

    private static string Key(string commander, Adventure adventure) =>
        $"{commander}\n{adventure.Key}\n{adventure.AcceptedAt?.UtcTicks.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
}
