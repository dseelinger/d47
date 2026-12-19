namespace D47.Core.Stories;

/// <summary>How the Stories page orders the cards.</summary>
public enum StorySort
{
    Catalogue,
    HighestRated,
    Genre,
}

/// <summary>Which stock stories the Stories page lists and in what order: a least star rating and a sort.</summary>
public sealed record StoryFilter(int? MinStars = null, StorySort Sort = StorySort.Catalogue)
{
    /// <summary>Whether the filter keeps every card in catalogue order.</summary>
    public bool IsDefault => MinStars is null && Sort == StorySort.Catalogue;

    /// <summary>Whether the card has a rated <see cref="StoryRating.Stars"/> at least <see cref="MinStars"/>, if that is set.</summary>
    public bool Matches(StoryCard card, StoryRatings ratings)
    {
        ArgumentNullException.ThrowIfNull(ratings);

        return MinStars is not { } least || (ratings.Get(card.Id) is { } rating && rating.Stars >= least);
    }

    /// <summary>
    /// The cards in <see cref="Sort"/> order: by genre name, then catalogue order, under <see cref="StorySort.Genre"/>; unrated cards
    /// last, in catalogue order, under <see cref="StorySort.HighestRated"/>.
    /// </summary>
    public IEnumerable<StoryCard> Order(IEnumerable<StoryCard> cards, StoryRatings ratings)
    {
        ArgumentNullException.ThrowIfNull(cards);
        ArgumentNullException.ThrowIfNull(ratings);

        if (Sort == StorySort.Genre)
        {
            return cards.OrderBy(card => card.Genre, StringComparer.OrdinalIgnoreCase);
        }

        if (Sort != StorySort.HighestRated)
        {
            return cards;
        }

        var all = cards.ToList();

        return all.Where(card => ratings.Get(card.Id) is not null)
            .OrderByDescending(card => ratings.Get(card.Id)!.Stars)
            .ThenByDescending(card => ratings.Get(card.Id)!.Count)
            .Concat(all.Where(card => ratings.Get(card.Id) is null));
    }
}
