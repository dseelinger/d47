namespace D47.Core.Callouts;

/// <summary>
/// Whether one line with a <see cref="FlavourBriefs"/> brief is put to the model, or spoken as
/// written without asking it (#214).
/// </summary>
public sealed class RewordChance(Random? choice = null)
{
    private readonly Random _choice = choice ?? Random.Shared;

    /// <summary>
    /// True if this announcement should be reworded. An ambient remark, a narration, a promotion, a region first, a domain remark, a recap, a line
    /// carrying a story aside and a canned line from the Commander's own carrier and a speaker's remark on repeating itself always are; every other line is decided
    /// independently against <paramref name="rewordPercent"/> (0-100, clamped).
    /// </summary>
    public bool ShouldReword(Announcement announcement, int rewordPercent)
    {
        ArgumentNullException.ThrowIfNull(announcement);

        return announcement.Key.StartsWith(AmbientCallout.KeyPrefix, StringComparison.Ordinal)
            || announcement.Key.StartsWith(NarratorCallout.KeyPrefix, StringComparison.Ordinal)
            || announcement.Key.StartsWith(PromotionCallout.KeyPrefix, StringComparison.Ordinal)
            || announcement.Key.StartsWith(RegionFirstCallout.KeyPrefix, StringComparison.Ordinal)
            || announcement.Key.StartsWith(DomainCallout.KeyPrefix, StringComparison.Ordinal)
            || announcement.Key.StartsWith(NotableShipCallout.KeyPrefix, StringComparison.Ordinal)
            || announcement.Key.StartsWith(RecapCallout.KeyPrefix, StringComparison.Ordinal)
            || announcement.StoryAside is not null
            || announcement.Liaison is not null
            || announcement.Handler is not null
            || announcement.Arc is not null
            || announcement.Key.StartsWith(IncomingMessages.QuipKeyPrefix, StringComparison.Ordinal)
            || string.Equals(announcement.Key, IncomingMessages.CarrierCannedKey, StringComparison.Ordinal)
            || _choice.Next(100) < Math.Clamp(rewordPercent, 0, 100);
    }
}
