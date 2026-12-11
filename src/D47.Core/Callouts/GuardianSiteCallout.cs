using System.Globalization;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Callouts;

/// <summary>What a Guardian site holds, said on approach, once per site in a game session.</summary>
public sealed class GuardianSiteCallout(GuardianLogStore store) : ICallout
{
    private readonly HashSet<(string? FrontierId, long Address, string Body, string Site)> _sites = [];

    public string Id => "guardian-site";

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        // Another Commander's approaches are not the shown one's.
        if (context.AnotherFlying)
        {
            yield break;
        }

        foreach (var journalEvent in context.Events)
        {
            if (journalEvent.StartsSession)
            {
                _sites.Clear();
            }

            if (GuardianApproach.From(journalEvent) is not { } approach)
            {
                continue;
            }

            var frontierId = context.State?.Identity.FrontierId;

            // The journal's position for one site varies between approaches, so the table's is the identity.
            var site = GuardianSiteReport.SiteOf(approach) is { } known
                ? string.Create(CultureInfo.InvariantCulture, $"{known.Latitude},{known.Longitude}")
                : approach.Name;

            if (!_sites.Add((frontierId, approach.Address, approach.Body, site)) || context.IsPriming)
            {
                continue;
            }

            var live = RamTah.Live(context.State?.Missions ?? MissionBoard.Empty);

            yield return new Announcement(
                $"{Id}.{approach.Address}.{approach.Body}.{site}",
                GuardianSiteReport.Say(approach, live, store.Decoded(frontierId)));
        }
    }
}
