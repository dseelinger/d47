using D47.Core.Journal;

namespace D47.Core.Callouts;

/// <summary>A crime the game has not yet confirmed, said when it is committed, and its confirmation (#2873).</summary>
public sealed class CrimeCommittedCallout(OutstandingCrimes crimes) : ICallout
{
    public string Id => "crime-committed";

    public const string KeyPrefix = "crime-committed.";

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        if (context.IsPriming)
        {
            yield break;
        }

        foreach (var notices in crimes.Notices.GroupBy(notice => notice.Event))
        {
            var lines = notices.Select(Line).ToList();

            yield return new Announcement(
                KeyPrefix + notices.First().Moment.UtcTicks.ToString(System.Globalization.CultureInfo.InvariantCulture),
                string.Join(' ', lines));
        }
    }

    private static string Line(CrimeNotice notice)
    {
        var what = notice.IsFine ? "fine" : "bounty";
        var credits = SpokenCredits.Band(notice.Amount);

        return notice.Kind switch
        {
            CrimeNoticeKind.Hostile => $"{notice.Faction} is now hostile.",
            CrimeNoticeKind.Confirmed => $"{(notice.IsFine ? "Fine" : "Bounty")} confirmed with {notice.Faction}, {credits} credits.",
            _ => $"Unconfirmed {what} with {notice.Faction}, {credits} credits. Leave unreported and it lapses.",
        };
    }
}
