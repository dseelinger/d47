using D47.Core.Adventures;
using Xunit;

namespace D47.Core.Tests.Adventures;

/// <summary>A minutes activity counts the time a medium plays, across pauses, and not paused, stalled, loading or skipped time (#2981).</summary>
public sealed class AMinutesActivityCountsOnlyTimePlayedTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.Parse("2026-12-21T20:00:00Z", System.Globalization.CultureInfo.InvariantCulture);

    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

    private readonly MediaMinutes _minutes = new();

    private DateTimeOffset _now = Start;

    private readonly List<(StoryActivity Activity, string? Subject)> _told = [];

    private static MediaPlaying Podcast(TimeSpan at, string show = "Deep Space Hour", string episode = "e1") =>
        new(StoryActivities.PodcastListened, show, episode, at);

    /// <summary>One tick a second for <paramref name="seconds"/> seconds, with what plays at each.</summary>
    private void Ticks(int seconds, Func<int, MediaPlaying[]> playing)
    {
        for (var second = 1; second <= seconds; second++)
        {
            _now += Second;
            _told.AddRange(_minutes.Tick(_now, playing(second)));
        }
    }

    [Fact]
    public void FiveMinutesWithAPauseInTheMiddleAreFiveMinutes()
    {
        _minutes.Tick(_now, [Podcast(TimeSpan.Zero)]);
        Ticks(150, second => [Podcast(second * Second)]);
        Ticks(90, _ => []);
        Ticks(149, second => [Podcast((150 + second) * Second)]);

        Assert.Equal(4, _told.Count);

        Ticks(1, _ => [Podcast(300 * Second)]);

        Assert.Equal(5, _told.Count);
        Assert.All(_told, minute => Assert.Equal((StoryActivities.PodcastListened, "Deep Space Hour"), minute));
    }

    [Fact]
    public void TimeTheMediumDoesNotMoveDoesNotCount()
    {
        _minutes.Tick(_now, [Podcast(TimeSpan.FromMinutes(12))]);
        Ticks(600, _ => [Podcast(TimeSpan.FromMinutes(12))]);

        Assert.Empty(_told);
    }

    [Fact]
    public void ASkipForwardCountsNoMoreThanTheTickAndABackwardSkipCountsNothing()
    {
        _minutes.Tick(_now, [Podcast(TimeSpan.Zero)]);
        Ticks(1, _ => [Podcast(TimeSpan.FromMinutes(10))]);
        Ticks(1, _ => [Podcast(TimeSpan.FromMinutes(5))]);
        Ticks(58, second => [Podcast(TimeSpan.FromMinutes(5) + (second * Second))]);

        Assert.Empty(_told);

        Ticks(1, _ => [Podcast(TimeSpan.FromMinutes(5) + (60 * Second))]);

        Assert.Single(_told);
    }

    [Fact]
    public void ANewEpisodeCountsFromItsPlaceNotFromItsStart()
    {
        _minutes.Tick(_now, [Podcast(TimeSpan.FromMinutes(30))]);
        Ticks(1, _ => [Podcast(TimeSpan.FromMinutes(40), episode: "e2")]);

        Ticks(58, second => [Podcast(TimeSpan.FromMinutes(40) + (second * Second), episode: "e2")]);
        Assert.Empty(_told);

        Ticks(1, _ => [Podcast(TimeSpan.FromMinutes(40) + (59 * Second), episode: "e2")]);
        Assert.Single(_told);
    }

    [Fact]
    public void APositionThatMovesInStepsStillCountsEveryMinute()
    {
        var tick = TimeSpan.FromMilliseconds(100);
        var step = TimeSpan.FromMilliseconds(30);

        _minutes.Tick(_now, [Podcast(TimeSpan.Zero)]);

        for (var ticks = 1; ticks <= 601; ticks++)
        {
            _now += tick;
            _told.AddRange(_minutes.Tick(_now, [Podcast(step * Math.Floor(ticks * tick / step))]));
        }

        Assert.Single(_told);
    }

    [Fact]
    public void ALongGapBetweenTicksCountsAtMostFiveSeconds()
    {
        _minutes.Tick(_now, [Podcast(TimeSpan.Zero)]);
        _now += TimeSpan.FromMinutes(3);
        _told.AddRange(_minutes.Tick(_now, [Podcast(TimeSpan.FromMinutes(3))]));

        Ticks(54, second => [Podcast(TimeSpan.FromMinutes(3) + (second * Second))]);
        Assert.Empty(_told);

        Ticks(1, _ => [Podcast(TimeSpan.FromMinutes(3) + (55 * Second))]);
        Assert.Single(_told);
    }

    [Fact]
    public void EachShowAndEachMediumAddsUpOnItsOwn()
    {
        _minutes.Tick(_now, [Podcast(TimeSpan.Zero), new(StoryActivities.MusicListened, null, "berth", TimeSpan.Zero)]);
        Ticks(40, second => [Podcast(second * Second), new(StoryActivities.MusicListened, null, "berth", second * Second)]);
        Ticks(40, second => [Podcast(second * Second, "Another show", "x1")]);

        Assert.Empty(_told);

        Ticks(20, second => [Podcast((40 + second) * Second), new(StoryActivities.MusicListened, null, "berth", (40 + second) * Second)]);

        Assert.Equal(
            [(StoryActivities.PodcastListened, "Deep Space Hour"), (StoryActivities.MusicListened, null)],
            _told);
    }
}
