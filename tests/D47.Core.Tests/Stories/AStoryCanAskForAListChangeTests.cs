using D47.Core.Adventures;
using D47.Core.Knowledge;
using D47.Core.Stories;
using Xunit;

namespace D47.Core.Tests.Stories;

/// <summary>A written story's activity objective for a change to a bookmark, expedition, watch, map layer, character or checklist line (#2980).</summary>
public sealed class AStoryCanAskForAListChangeTests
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

    private static async Task DidAsync(WrittenStoryWorld world, StoryActivity activity, string? subject = null, long? address = null)
    {
        world.Book.Record(Commander, D47Event.Did(activity, world.Now, subject, address));
        await world.TickAsync();
    }

    [Fact]
    public void EveryListChangeIsAnActivityAStoryCanName()
    {
        foreach (var name in new[]
        {
            "add a bookmark", "remove a bookmark", "create an expedition", "add an expedition stop", "set a watch",
            "add a map layer", "remove a map layer", "create a character", "finish a checklist line",
        })
        {
            var document = Asking($"do: activity\nactivity: {name}");

            Assert.Empty(StoryDocument.Parse(document).Faults);
            Assert.Equal(name, TriggerOf(document).Activity);
        }
    }

    [Fact]
    public async Task ABookmarkInTheNamedSystemDoesItUnderAnyName()
    {
        var world = await PickedAsync(Asking("do: activity\nactivity: add a bookmark\nsystem: Tionisla"));

        await DidAsync(world, StoryActivities.BookmarkAdded, "Sol");
        Assert.Equal(0, world.Chapter.Current);

        await DidAsync(world, StoryActivities.BookmarkAdded, "tionisla");
        await world.TickAsync();

        Assert.Equal(1, world.Chapter.Current);
    }

    [Fact]
    public async Task WithNoSubjectAnyBookmarkDoesIt()
    {
        var world = await PickedAsync(Asking("do: activity\nactivity: add a bookmark"));

        await DidAsync(world, StoryActivities.BookmarkAdded, "Sol");
        await world.TickAsync();

        Assert.Equal(1, world.Chapter.Current);
    }

    [Fact]
    public void ASystemMatchesByAddressWhenBothSidesHaveOne()
    {
        var trigger = new AdventureTrigger { Kind = TriggerKind.Activity, Activity = "add a bookmark", System = "Tionisla", SystemAddress = 7, Count = 1 };

        Assert.True(AdventureFold.Matches(trigger, D47Event.Did(StoryActivities.BookmarkAdded, DateTimeOffset.UnixEpoch, "Renamed", 7).AsJournalEvent()));
        Assert.False(AdventureFold.Matches(trigger, D47Event.Did(StoryActivities.BookmarkAdded, DateTimeOffset.UnixEpoch, "Tionisla", 8).AsJournalEvent()));
        Assert.True(AdventureFold.Matches(trigger, D47Event.Did(StoryActivities.BookmarkAdded, DateTimeOffset.UnixEpoch, "Tionisla").AsJournalEvent()));
    }

    [Fact]
    public async Task AMapLayerIsNamedByItsChartTitle()
    {
        var world = await PickedAsync(Asking("do: activity\nactivity: add a map layer\nname: guardian beacons"));

        await DidAsync(world, StoryActivities.MapLayerAdded, StarCharts.Info(StarChartKind.Engineers).Title);
        await DidAsync(world, StoryActivities.MapLayerRemoved, StarCharts.Info(StarChartKind.GuardianBeacons).Title);
        Assert.Equal(0, world.Chapter.Current);

        await DidAsync(world, StoryActivities.MapLayerAdded, StarCharts.Info(StarChartKind.GuardianBeacons).Title);
        await world.TickAsync();

        Assert.Equal(1, world.Chapter.Current);
    }

    [Fact]
    public void TheCheckReportsALayerNameThatIsNotAChartTitleAndListsTheTitles()
    {
        var document = Asking("do: activity\nactivity: add a map layer\nname: Thargoids");
        var fault = Assert.Single(StoryDocument.Parse(document).Faults);

        Assert.Contains("names \"Thargoids\" for \"add a map layer\"; the names are ", fault.Text, StringComparison.Ordinal);

        foreach (var kind in StarCharts.All)
        {
            Assert.Contains(StarCharts.Info(kind).Title, fault.Text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TheCheckReportsASystemForAnActivityThatTakesNone() =>
        Assert.Contains(
            StoryDocument.Parse(Asking("do: activity\nactivity: create an expedition\nsystem: Sol")).Faults,
            fault => fault.Text.Contains("gives a \"system\", which \"create an expedition\" does not take.", StringComparison.Ordinal));
}
