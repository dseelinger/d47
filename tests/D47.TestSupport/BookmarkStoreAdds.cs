namespace D47.Core.Conversation;

/// <summary>The short form tests use to add a system bookmark.</summary>
public static class BookmarkStoreAdds
{
    /// <summary>Adds a system bookmark. False, and no change, when this Commander already has that name.</summary>
    public static bool Add(this BookmarkStore store, string frontierId, string name, string system, DateTimeOffset at) =>
        store.Add(frontierId, new Bookmark(name, system, at));
}
