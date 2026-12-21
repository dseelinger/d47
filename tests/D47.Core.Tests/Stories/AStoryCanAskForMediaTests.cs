using D47.Core.Adventures;
using D47.Core.Stories;
using Xunit;

namespace D47.Core.Tests.Stories;

/// <summary>A written story's activity objective for minutes of a podcast, book, video or music, a pause, or a podcast, book or video added or removed (#2981).</summary>
public sealed class AStoryCanAskForMediaTests
{
    private const string Commander = WrittenStoryWorld.Commander;

    private static string Asking(string objective) => WrittenStories.With("do: bounty\ncount: 3", objective);

    private static AdventureTrigger TriggerOf(string document) =>
        StoryDocument.Parse(document).Story.Chapters[0].Objectives[0].Steps[0].Trigger;

    private static async Task<WrittenStoryWorld> PickedAsync(string document)
    {
        var world = new WrittenStoryWorld(document);

        Assert.Null(await world.PickAsync());

        for (var tick = 0; tick < 4; tick++)
        {
            await world.TickAsync();
        }

        Assert.Equal(0, world.Chapter.Current);
        return world;
    }

    private static async Task DidAsync(WrittenStoryWorld world, StoryActivity activity, string? subject = null)
    {
        world.Book.Record(Commander, D47Event.Did(activity, world.Now, subject));
        await world.TickAsync();
    }

    [Fact]
    public void EveryMediaActivityIsOneAStoryCanName()
    {
        foreach (var name in new[]
        {
            "listen to a podcast", "listen to a book", "watch a video", "listen to music",
            "pause a podcast", "pause a book", "pause a video", "pause the music",
            "add a podcast", "remove a podcast", "add a book", "remove a book", "add a video",
        })
        {
            var document = Asking($"do: activity\nactivity: {name}");

            Assert.Empty(StoryDocument.Parse(document).Faults);
            Assert.Equal(name, TriggerOf(document).Activity);
        }
    }

    [Fact]
    public async Task FiveMinutesOfThePodcastWithAPauseInTheMiddleDoIt()
    {
        var world = await PickedAsync(Asking("do: activity\nactivity: listen to a podcast\ncount: 5\nname: Deep Space Hour"));
        var minutes = new MediaMinutes();
        var at = world.Now;

        async Task PlayAsync(int fromSecond, int seconds)
        {
            for (var second = 1; second <= seconds; second++)
            {
                at += TimeSpan.FromSeconds(1);
                var position = TimeSpan.FromSeconds(fromSecond + second);

                foreach (var (activity, subject) in minutes.Tick(at, [new MediaPlaying(StoryActivities.PodcastListened, "Deep Space Hour", "e1", position)]))
                {
                    await DidAsync(world, activity, subject);
                }
            }
        }

        minutes.Tick(at, [new MediaPlaying(StoryActivities.PodcastListened, "Deep Space Hour", "e1", TimeSpan.Zero)]);
        await PlayAsync(0, 150);
        minutes.Tick(at += TimeSpan.FromMinutes(2), []);
        await PlayAsync(150, 149);

        Assert.Equal(0, world.Chapter.Current);

        await PlayAsync(299, 1);
        await world.TickAsync();

        Assert.Equal(1, world.Chapter.Current);
    }

    [Fact]
    public async Task AnotherShowsMinutesDoNotCountForANamedShow()
    {
        var world = await PickedAsync(Asking("do: activity\nactivity: listen to a podcast\ncount: 1\nname: Deep Space Hour"));

        await DidAsync(world, StoryActivities.PodcastListened, "Another show");
        await DidAsync(world, StoryActivities.PodcastPaused);
        Assert.Equal(0, world.Chapter.Current);

        await DidAsync(world, StoryActivities.PodcastListened, "deep space hour");
        await world.TickAsync();

        Assert.Equal(1, world.Chapter.Current);
    }

    [Fact]
    public async Task APauseOfTheMusicDoesIt()
    {
        var world = await PickedAsync(Asking("do: activity\nactivity: pause the music"));

        await DidAsync(world, StoryActivities.VideoPaused);
        Assert.Equal(0, world.Chapter.Current);

        await DidAsync(world, StoryActivities.MusicPaused);
        await world.TickAsync();

        Assert.Equal(1, world.Chapter.Current);
    }

    [Fact]
    public void TheProgressIsInMinutes()
    {
        var trigger = TriggerOf(Asking("do: activity\nactivity: listen to a podcast\ncount: 5"));

        Assert.Equal("Listen to a podcast: 3 of 5 minutes", trigger.Progress(3));
        Assert.Equal("3 of 5 minutes, listen to a podcast.", trigger.Spoken(3));
        Assert.Equal("You listened to a podcast for 5 minutes.", trigger.Done());
        Assert.False(trigger.SpeaksAt(0, 1));
        Assert.True(trigger.SpeaksAt(1, 2));
    }

    [Fact]
    public void TheCheckRefusesMoreThanSixtyMinutes()
    {
        Assert.Empty(StoryDocument.Parse(Asking("do: activity\nactivity: watch a video\ncount: 60")).Faults);

        var fault = Assert.Single(StoryDocument.Parse(Asking("do: activity\nactivity: watch a video\ncount: 61")).Faults);

        Assert.Contains("counts to 61 minutes; \"watch a video\" counts to at most 60.", fault.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void AnActivityCountedInTimesIsNotLimitedToSixty() =>
        Assert.Empty(StoryDocument.Parse(Asking("do: activity\nactivity: pause a book\ncount: 61")).Faults);

    [Fact]
    public void TheCheckReportsANameForAnActivityThatTakesNone() =>
        Assert.Contains(
            StoryDocument.Parse(Asking("do: activity\nactivity: listen to music\nname: Berth")).Faults,
            fault => fault.Text.Contains("gives a \"name\", which \"listen to music\" does not take.", StringComparison.Ordinal));
}
