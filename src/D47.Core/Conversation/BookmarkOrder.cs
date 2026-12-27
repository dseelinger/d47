using D47.Core.Journal;

namespace D47.Core.Conversation;

/// <summary>The order every list of bookmarks is shown and read in.</summary>
public static class BookmarkOrder
{
    /// <summary>
    /// The bookmarks this Commander sees, the most visited system first and equal counts newest first. Newest first
    /// throughout until <paramref name="travel"/> has folded its history.
    /// </summary>
    public static IReadOnlyList<Bookmark> MostVisitedFirst(this BookmarkStore store, string frontierId, TravelLog? travel)
    {
        ArgumentNullException.ThrowIfNull(store);

        var newestFirst = store.For(frontierId);

        if (newestFirst.Count < 2 || travel is not { HistoryFolded: true })
        {
            return newestFirst;
        }

        var visits = travel.Visits(frontierId);

        return [.. newestFirst.OrderByDescending(bookmark => visits.To(bookmark.SystemAddress, bookmark.System))];
    }
}
