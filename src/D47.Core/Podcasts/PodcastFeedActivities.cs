using D47.Core.Adventures;

namespace D47.Core.Podcasts;

/// <summary>
/// Tells a podcast feed added to or removed from the settings as a story activity named by its show, whichever surface
/// changed them. A feed added before its show has been read is told once it has been; one removed before then is told
/// neither way.
/// </summary>
/// <param name="feeds">The feeds added when the app started, which are not told.</param>
/// <param name="titleOf">The title of the show last read from a feed, added or not; null when it was never read.</param>
public sealed class PodcastFeedActivities(IReadOnlyList<Uri> feeds, Func<Uri, string?> titleOf, Action<StoryActivity, string?> did)
{
    private readonly Lock _gate = new();

    private Dictionary<string, Uri> _feeds = ByAddress(feeds);

    /// <summary>Feeds added whose show has not been read yet, by address.</summary>
    private readonly Dictionary<string, Uri> _unread = new(StringComparer.Ordinal);

    /// <summary>Compares <paramref name="now"/> with the feeds last given and tells each one added or removed.</summary>
    public void FeedsAre(IReadOnlyList<Uri> now)
    {
        ArgumentNullException.ThrowIfNull(now);

        List<(StoryActivity, string?)> told = [];

        lock (_gate)
        {
            var current = ByAddress(now);

            foreach (var (address, feed) in current.Where(pair => !_feeds.ContainsKey(pair.Key)))
            {
                if (titleOf(feed) is { } title)
                {
                    told.Add((StoryActivities.PodcastAdded, title));
                }
                else
                {
                    _unread[address] = feed;
                }
            }

            foreach (var (address, feed) in _feeds.Where(pair => !current.ContainsKey(pair.Key)))
            {
                if (!_unread.Remove(address))
                {
                    told.Add((StoryActivities.PodcastRemoved, titleOf(feed)));
                }
            }

            _feeds = current;
        }

        Tell(told);
    }

    /// <summary>Tells each feed added before its show was read whose show has been read since; called after a feed is read.</summary>
    public void ShowsRead()
    {
        List<(StoryActivity, string?)> told = [];

        lock (_gate)
        {
            foreach (var (address, feed) in _unread.ToList())
            {
                if (titleOf(feed) is { } title)
                {
                    _unread.Remove(address);
                    told.Add((StoryActivities.PodcastAdded, title));
                }
            }
        }

        Tell(told);
    }

    private void Tell(List<(StoryActivity Activity, string? Show)> told)
    {
        foreach (var (activity, show) in told)
        {
            did(activity, show);
        }
    }

    private static Dictionary<string, Uri> ByAddress(IReadOnlyList<Uri> feeds)
    {
        ArgumentNullException.ThrowIfNull(feeds);

        var byAddress = new Dictionary<string, Uri>(StringComparer.Ordinal);

        foreach (var feed in feeds)
        {
            byAddress.TryAdd(feed.AbsoluteUri, feed);
        }

        return byAddress;
    }
}
