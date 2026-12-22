namespace D47.Core.Stories;

/// <summary>Which stock stories the Stories page lists: a least star rating, and optionally only stories in the black.</summary>
public sealed record StoryFilter(int? MinStars = null, bool InTheBlack = false)
{
    /// <summary>Whether the filter keeps every card.</summary>
    public bool IsDefault => MinStars is null && !InTheBlack;

    /// <summary>
    /// Whether the card is in the black, if <see cref="InTheBlack"/> is set, and has a rated <see cref="StoryRating.Stars"/> of
    /// at least <see cref="MinStars"/>, if that is set.
    /// </summary>
    public bool Matches(StoryCard card, StoryRatings ratings)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(ratings);

        if (MinStars is { } least && !(ratings.Get(card.Id) is { } rating && rating.Stars >= least))
        {
            return false;
        }

        return !InTheBlack || card.InTheBlack != StoryBlackAmount.None;
    }
}
