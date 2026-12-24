using System.Collections.Concurrent;
using D47.Core.Audio;
using D47.Core.Journal;
using D47.Core.Knowledge;
using Microsoft.Extensions.Logging;

namespace D47.Core.Callouts;

/// <summary>A system targeted for a jump that the galaxy record lacks, or holds without a full scan, said before the jump.</summary>
public sealed class UnrecordedTargetCallout(ILogger<UnrecordedTargetCallout> logger) : ICallout
{
    private const string NoRecordSaid = "undiscovered system.";

    private enum Outcome
    {
        NoRecord,
        Recorded,
        Visited,
        Failed,
    }

    private readonly record struct Answer(Outcome Outcome, SystemSurvey? Survey = null);

    // Tick thread only.
    private readonly HashSet<long> _asked = [];
    private readonly HashSet<long> _visited = [];
    private readonly List<long> _pending = [];
    private long? _target;
    private long? _jumpingTo;

    // Written by the lookup, read on the tick.
    private readonly ConcurrentDictionary<long, Answer> _answers = new();

    public string Id => "unrecorded-target";

    /// <summary>The service to ask, or null when there is none.</summary>
    public Func<IStarSystemService?> StarSystems { get; set; } = () => null;

    /// <summary>Whether the Commander's visited-systems file lists a system; called only inside dispatched work.</summary>
    public Func<long, bool> Visited { get; set; } = _ => false;

    /// <summary>Whether the no-record line may be said.</summary>
    public Func<bool> SaysNoRecord { get; set; } = () => true;

    /// <summary>Whether the partly-scanned lines may be said.</summary>
    public Func<bool> SaysUnscanned { get; set; } = () => true;

    /// <summary>Starts the lookup off the tick thread; must return without waiting for it.</summary>
    public Action<Func<Task>> Dispatch { get; set; } = work => _ = Task.Run(work);

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        foreach (var journalEvent in context.Events)
        {
            switch (journalEvent.Kind)
            {
                case "FSDJump" or "CarrierJump" or "Location":
                    _jumpingTo = null;
                    if (journalEvent.Long("SystemAddress") is { } arrived)
                    {
                        _visited.Add(arrived);
                    }

                    break;

                case "StartJump" when journalEvent.String("JumpType") == "Hyperspace":
                    _jumpingTo = journalEvent.Long("SystemAddress");
                    if (_jumpingTo is { } leavingFor)
                    {
                        _pending.Remove(leavingFor);
                    }

                    break;

                case "FSDTarget":
                    _target = journalEvent.Long("SystemAddress");
                    if (!context.IsPriming && _target is { } targeted)
                    {
                        Ask(context.State, targeted);
                    }

                    break;
            }
        }

        if (context.IsPriming || context.State is not { } state)
        {
            yield break;
        }

        for (var i = 0; i < _pending.Count; i++)
        {
            var address = _pending[i];

            if (!_answers.TryGetValue(address, out var answer))
            {
                continue;
            }

            _pending.RemoveAt(i--);

            if (_target != address || state.Location.SystemAddress == address)
            {
                continue;
            }

            if (answer.Outcome == Outcome.NoRecord)
            {
                if (SaysNoRecord())
                {
                    var opening = _jumpingTo is null ? "Next jump" : "After this jump";

                    yield return new Announcement($"unrecorded-target.{address}", $"{opening}: {NoRecordSaid}")
                    {
                        Cue = AlertCue.NoRecord,
                    };
                }
            }
            else if (answer.Outcome == Outcome.Recorded && SaysUnscanned() && Unscanned(answer.Survey) is { } unscanned)
            {
                var system = _jumpingTo is null ? "Next system" : "The system after this jump";

                yield return new Announcement($"unscanned-target.{address}", $"{system} has {unscanned}.");
            }
        }
    }

    private static string? Unscanned(SystemSurvey? survey)
    {
        if (survey is null || survey.Population > 0 || survey.BodyCount is { } count && survey.KnownBodies >= count)
        {
            return null;
        }

        return (survey.BodyCount - survey.KnownBodies) switch
        {
            null => "unscanned bodies",
            1 => "1 unscanned body",
            var left => $"{left} unscanned bodies",
        };
    }

    private void Ask(CommanderGameState? state, long address)
    {
        if (state is null
            || state.Location.Population is > 0
            || state.Location.SystemAddress == address
            || _jumpingTo == address
            || _visited.Contains(address)
            || !(SaysNoRecord() || SaysUnscanned())
            || StarSystems() is not { } service
            || !_asked.Add(address))
        {
            return;
        }

        _pending.Add(address);
        Dispatch(() => LookUp(service, address));
    }

    private async Task LookUp(IStarSystemService service, long address)
    {
        try
        {
            if (Visited(address))
            {
                _answers[address] = new Answer(Outcome.Visited);
                return;
            }

            var survey = await service.SurveyAsync(address, CancellationToken.None).ConfigureAwait(false);
            _answers[address] = survey is null ? new Answer(Outcome.NoRecord) : new Answer(Outcome.Recorded, survey);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not ask the galaxy record about targeted system {SystemAddress}", address);
            _answers[address] = new Answer(Outcome.Failed);
        }
    }
}
