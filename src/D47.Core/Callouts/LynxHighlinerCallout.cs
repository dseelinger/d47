using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Callouts;

/// <summary>
/// Says once per Commander that the Lynx Highliner has been free in Elite's store, when no journal shows them
/// with one.
/// </summary>
public sealed class LynxHighlinerCallout(HullHistory hulls) : ICallout
{
    public string Id => "lynx-highliner";

    public const string Key = "lynx-highliner";

    public const string Symbol = "mediumtransport01";

    public const string Text =
        "The Lynx Highliner has been free in Elite's store, and I don't see one in your fleet. "
        + "If it is still offered, you can claim it there.";

    /// <summary>Whether a Commander, by Frontier id, has been told.</summary>
    public Func<string, bool> Told { get; set; } = _ => false;

    /// <summary>Keeps that a Commander, by Frontier id, has been told.</summary>
    public Action<string> RememberTold { get; set; } = _ => { };

    /// <summary>The Commander whose session has not been judged yet, or null.</summary>
    private string? _waiting;

    private bool _fleetKnown;

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        foreach (var journalEvent in context.Events)
        {
            if (journalEvent.StartsSession)
            {
                _waiting = journalEvent.String("FID");
            }
        }

        var fleetWasKnown = _fleetKnown;
        _fleetKnown = context.State?.Fleet.IsKnown == true;

        if (context.IsPriming
            || _waiting is not { } fid
            || context.State is not { } state
            || state.Identity.FrontierId != fid)
        {
            yield break;
        }

        // A first snapshot taken during the session is used from the next session on.
        if (!fleetWasKnown && context.Events.Any(journalEvent => journalEvent.Kind == "StoredShips"))
        {
            _waiting = null;
            yield break;
        }

        if (!_fleetKnown
            || !hulls.HistoryFolded
            || !context.GameRunning
            || context.InOperation
            || Threat.IsUnder(context))
        {
            yield break;
        }

        _waiting = null;

        if (Has(state, fid) || Told(fid))
        {
            yield break;
        }

        RememberTold(fid);

        yield return new Announcement(Key, Text);
    }

    private bool Has(CommanderGameState state, string fid) =>
        hulls.Contains(fid, Symbol)
        || IsHighliner(state.FlownShip.Type)
        || state.Fleet.Ships.Any(ship => IsHighliner(ship.Type));

    private static bool IsHighliner(string? hull) => EliteSpecifications.HullSymbol(hull) == Symbol;
}
