using D47.App.Voice;
using D47.Core.Adventures;
using D47.Core.Audio;
using D47.Core.Podcasts;
using D47.Core.Viewing;

namespace D47.App.Media;

/// <summary>What each medium is playing now, for <see cref="MediaMinutes"/>. Reads the players' state and does no I/O, so it runs on the tick.</summary>
internal static class MediaPlayingNow
{
    /// <param name="title">The title of the video loaded, or null.</param>
    public static IEnumerable<MediaPlaying> Of(AudioArbiter audio, PodcastPlayer? podcast, BookPlayer book, VideoPlayback video, VideoTitle? title, AmbientMusic music)
    {
        if (podcast?.State is { Playing: true } episode)
        {
            yield return new MediaPlaying(StoryActivities.PodcastListened, episode.Show, $"{episode.Feed.AbsoluteUri} {episode.Episode.Id}", episode.Position);
        }

        if (book.Now is { IsPaused: false, Waiting: false } reading && audio.SpeechProgress(BookPlayer.Group) is { } sentence)
        {
            yield return new MediaPlaying(
                StoryActivities.BookListened,
                reading.Book.Title,
                $"{reading.Book.Source.Id} {reading.Place.Chapter} {reading.Place.Paragraph} {reading.Sentence}",
                sentence.Elapsed);
        }

        if (video.State == VideoState.Playing && video.Source is { } source)
        {
            yield return new MediaPlaying(StoryActivities.VideoWatched, title?.Title, source, video.Position);
        }

        if (music.State is { Playing: true, Paused: false, Idle: false } state && music.Progress() is { } track)
        {
            yield return new MediaPlaying(StoryActivities.MusicListened, null, state.Track ?? string.Empty, track.Elapsed);
        }
    }
}
