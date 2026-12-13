using D47.Core.Journal;

namespace D47.Core.Callouts;

/// <summary>A locked target's unconfirmed bounty, said once per lock (#2875).</summary>
public sealed class TargetBountyCallout : ICallout
{
    public string Id => "target-unconfirmed-bounty";

    public const string KeyPrefix = "target-unconfirmed-bounty.";

    private bool _told;

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        foreach (var journalEvent in context.Events)
        {
            if (journalEvent.StartsSession)
            {
                _told = false;
                continue;
            }

            if (journalEvent.Kind != "ShipTargeted")
            {
                continue;
            }

            if (TargetedShip.From(journalEvent) is not { } target)
            {
                _told = false;
                continue;
            }

            if (_told || context.IsPriming || target.UnconfirmedBounty is not > 0)
            {
                continue;
            }

            _told = true;

            yield return new Announcement(
                KeyPrefix + journalEvent.Timestamp.UtcTicks.ToString(System.Globalization.CultureInfo.InvariantCulture),
                $"Target carries an unconfirmed bounty, {SpokenCredits.Band(target.UnconfirmedBounty.Value)} credits.");
        }
    }
}
