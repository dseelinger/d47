using D47.Core.Adventures;
using D47.Core.Stories;
using Xunit;

namespace D47.Core.Tests.Stories;

/// <summary>An add or remove activity that names its subject is done when the subject is already there, or already gone (#2982).</summary>
public sealed class AnActivityAlreadyDoneFinishesItsObjectiveTests
{
    private const string Commander = WrittenStoryWorld.Commander;

    private const string BookmarkTionisla = "do: activity\nactivity: add a bookmark\nsystem: Tionisla";

    /// <summary>The subjects there now, by activity name and subject; a subject in <see cref="_unknown"/> cannot be told.</summary>
    private readonly HashSet<(string Activity, string Subject)> _there = [];

    private readonly HashSet<string> _unknown = new(StringComparer.OrdinalIgnoreCase);

    private readonly List<string?> _askedFor = [];

    private static string Asking(string objective) => WrittenStories.With("do: bounty\ncount: 3", objective);

    private WrittenStoryWorld World(string objective)
    {
        var world = new WrittenStoryWorld(Asking(objective));

        world.Director.SubjectIsThere = (frontierId, activity, subject, _) =>
        {
            lock (_askedFor)
            {
                _askedFor.Add(frontierId);
            }

            return _unknown.Contains(subject) ? null : _there.Contains((activity.Name, subject.ToUpperInvariant()));
        };
        return world;
    }

    private void Put(StoryActivity activity, string subject) => _there.Add((activity.Name, subject.ToUpperInvariant()));

    private static async Task TicksAsync(WrittenStoryWorld world, int count = 4)
    {
        for (var tick = 0; tick < count; tick++)
        {
            await world.TickAsync();
        }
    }

    private async Task<WrittenStoryWorld> PickedAsync(string objective)
    {
        var world = World(objective);

        Assert.Null(await world.PickAsync());
        await TicksAsync(world);

        return world;
    }

    [Fact]
    public async Task ABookmarkAlreadyThereFinishesItAfterItsOpeningLines()
    {
        Put(StoryActivities.BookmarkAdded, "Tionisla");

        var world = await PickedAsync(BookmarkTionisla);

        Assert.Equal(1, world.Chapter.Current);
        Assert.Equal(AdventureFold.AlreadyDoneSource, Assert.Single(world.Chapter.FiredBy));
        Assert.Equal(["story starts", "B1 starts", "C1 starts", "O1 starts", "O1 ends", "O2 starts"], world.Said);
        Assert.All(_askedFor, asked => Assert.Equal(Commander, asked));
    }

    [Fact]
    public async Task NothingIsDoneUntilItsOpeningLinesAreSaid()
    {
        Put(StoryActivities.BookmarkAdded, "Tionisla");

        var world = World(BookmarkTionisla);
        world.Records = false;
        Assert.Null(await world.PickAsync());
        await TicksAsync(world);

        Assert.Equal(0, world.Chapter.Current);
    }

    [Fact]
    public async Task ABookmarkAddedLaterIsLookedUpAgain()
    {
        var world = await PickedAsync(BookmarkTionisla);
        Assert.Equal(0, world.Chapter.Current);

        Put(StoryActivities.BookmarkAdded, "Tionisla");
        await TicksAsync(world);

        Assert.Equal(1, world.Chapter.Current);
    }

    [Fact]
    public async Task WithNoSubjectANewBookmarkIsStillNeeded()
    {
        Put(StoryActivities.BookmarkAdded, "Tionisla");

        var world = await PickedAsync("do: activity\nactivity: add a bookmark");

        Assert.Equal(0, world.Chapter.Current);
        Assert.Empty(_askedFor);

        world.Book.Record(Commander, D47Event.Did(StoryActivities.BookmarkAdded, world.Now, "Sol"));
        await TicksAsync(world);
        Assert.Equal(1, world.Chapter.Current);
    }

    [Fact]
    public async Task AMapLayerNotOnTheMapFinishesARemoveAtOnce()
    {
        var world = await PickedAsync("do: activity\nactivity: remove a map layer\nname: Deaths");

        Assert.Equal(1, world.Chapter.Current);
        Assert.Equal(AdventureFold.AlreadyDoneSource, Assert.Single(world.Chapter.FiredBy));
    }

    [Fact]
    public async Task AMapLayerStillOnTheMapWaitsForItsRemoval()
    {
        Put(StoryActivities.MapLayerRemoved, "Deaths");

        var world = await PickedAsync("do: activity\nactivity: remove a map layer\nname: Deaths");

        Assert.Equal(0, world.Chapter.Current);
    }

    [Fact]
    public async Task ASubjectThatCannotBeToldIsNotTakenAsGone()
    {
        _unknown.Add("Lave Radio");

        var world = await PickedAsync("do: activity\nactivity: remove a podcast\nname: Lave Radio");

        Assert.Equal(0, world.Chapter.Current);
    }

    [Fact]
    public async Task AnActivityThatNeedsANewActIsNeverAlreadyDone()
    {
        Put(StoryActivities.PodcastListened, "Lave Radio");

        var world = await PickedAsync("do: activity\nactivity: listen to a podcast\nname: Lave Radio\ncount: 1");

        Assert.Equal(0, world.Chapter.Current);
        Assert.Empty(_askedFor);
    }

    [Fact]
    public async Task ASwitchedOffStoryDoesNotMoveOnUntilItIsOnAgain()
    {
        var world = await PickedAsync(BookmarkTionisla);

        Assert.Null(world.Director.SetOn(Commander, false, world.Now));
        Put(StoryActivities.BookmarkAdded, "Tionisla");
        await TicksAsync(world);
        Assert.Equal(0, world.Chapter.Current);

        Assert.Null(world.Director.SetOn(Commander, true, world.Now));
        await TicksAsync(world);
        Assert.Equal(1, world.Chapter.Current);
    }

    [Fact]
    public async Task AFinishedObjectiveStaysFinishedAfterARestart()
    {
        Put(StoryActivities.BookmarkAdded, "Tionisla");
        var world = await PickedAsync(BookmarkTionisla);
        _there.Clear();

        var reopened = new WrittenStoryWorld(reopening: world);

        Assert.Equal(1, reopened.Chapter.Current);
        Assert.Equal(AdventureFold.AlreadyDoneSource, Assert.Single(reopened.Chapter.FiredBy));
    }

    [Theory]
    [InlineData("do: activity\nactivity: add a bookmark\nsystem: Tionisla\ncount: 2", "add a bookmark")]
    [InlineData("do: activity\nactivity: remove a map layer\nname: Deaths\ncount: 3", "remove a map layer")]
    public void TheCheckReportsACountAboveOneForANamedSubject(string objective, string activity)
    {
        var document = Asking(objective);
        var fault = Assert.Single(StoryDocument.Parse(document).Faults);

        Assert.Contains($"\"{activity}\" for a named", fault.Text, StringComparison.Ordinal);
        Assert.Equal(WrittenStories.LineOf(document, "do: activity"), fault.Line);
    }

    [Fact]
    public void ACountAboveOneWithNoSubjectIsAllowed() =>
        Assert.Empty(StoryDocument.Parse(Asking("do: activity\nactivity: add a bookmark\ncount: 2")).Faults);

    [Fact]
    public void ANameNotKnownYetMayBeTheOne()
    {
        Assert.True(StoryActivities.AmongNames("lave radio", ["Other", "Lave Radio"]));
        Assert.Null(StoryActivities.AmongNames("Lave Radio", ["Other", null]));
        Assert.False(StoryActivities.AmongNames("Lave Radio", ["Other"]));
    }

    [Fact]
    public void ASystemIsMatchedByAddressWhenBothHaveOne()
    {
        Assert.True(StoryActivities.AmongSystems("Tionisla", 5, [("Renamed", 5)]));
        Assert.False(StoryActivities.AmongSystems("Tionisla", 5, [("Tionisla", 6)]));
        Assert.True(StoryActivities.AmongSystems("Tionisla", 5, [("TIONISLA", null)]));
    }
}
