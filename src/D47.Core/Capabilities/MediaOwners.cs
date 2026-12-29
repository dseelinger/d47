using D47.Core.Books;
using D47.Core.Modules;
using D47.Core.Podcasts;
using D47.Core.Viewing;

namespace D47.Core.Capabilities;

/// <summary>What takes bare "play" and "pause" and the media keys.</summary>
public enum MediaOwner
{
    /// <summary>Nothing else is playing or paused; the ambient music takes them.</summary>
    Music,
    Story,
    Book,
    Podcast,
    Video,

    /// <summary>Audio an installed module plays itself.</summary>
    Module,
}

/// <summary>A media key, or the flyout button that does the same.</summary>
public enum MediaKey
{
    Play,
    Pause,
    Next,
    Previous,
}

public static class MediaOwners
{
    /// <summary>
    /// An open story playback first, then the podcast, video or book that is playing, then a module that is not
    /// paused, then a paused book, podcast or video, else the music. A paused module comes before the paused items when
    /// it played last, and otherwise after them.
    /// </summary>
    public static MediaOwner Of(
        Func<bool>? storyOpen,
        Func<BookDesk?>? books,
        Func<PodcastDesk?>? podcasts,
        Func<WatchDesk?>? videos,
        Func<ModuleMediaNow?>? modules = null)
    {
        if (storyOpen?.Invoke() == true)
        {
            return MediaOwner.Story;
        }

        var book = books?.Invoke();
        var podcast = podcasts?.Invoke();
        var video = videos?.Invoke();

        if (podcast?.Player.State is { Playing: true })
        {
            return MediaOwner.Podcast;
        }

        if (video?.Underway == true)
        {
            return MediaOwner.Video;
        }

        if (book?.Playing == true)
        {
            return MediaOwner.Book;
        }

        var module = modules?.Invoke();

        if (module is { Item.Paused: false } or { PlayedLast: true })
        {
            return MediaOwner.Module;
        }

        return book?.Active == true ? MediaOwner.Book
            : podcast?.Active == true ? MediaOwner.Podcast
            : video?.Active == true ? MediaOwner.Video
            : module is not null ? MediaOwner.Module
            : MediaOwner.Music;
    }
}
