using D47.Core.Adventures;
using D47.Core.Stories;
using Xunit;

namespace D47.Core.Tests.Stories;

/// <summary>A written story's objective that is done when the Commander does a named thing in d47 (#2979).</summary>
public sealed class AStoryCanAskForAnActivityTests
{
    private const string Commander = WrittenStoryWorld.Commander;

    private const string SearchStation = "do: activity\nactivity: search for a station";

    private static string Asking(string objective) => WrittenStories.With("do: bounty\ncount: 3", objective);

    private static string Second(string objective) => WrittenStories.With("do: footfall\ncount: 1", objective);

    private static AdventureTrigger TriggerOf(string document) =>
        StoryDocument.Parse(document).Story.Chapters[0].Objectives[0].Steps[0].Trigger;

    private static void Searched(WrittenStoryWorld world) =>
        world.Book.Record(Commander, D47Event.Did(StoryActivities.Find("search for a station")!, world.Now));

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

    [Fact]
    public void TheActivityIsSpelledAsD47SpellsItAndCountsToOneWithNoCount()
    {
        var document = Asking("do: activity\nactivity: Search For A Station ");
        var trigger = TriggerOf(document);

        Assert.Empty(StoryDocument.Parse(document).Faults);
        Assert.Equal(TriggerKind.Activity, trigger.Kind);
        Assert.Equal("search for a station", trigger.Activity);
        Assert.Equal(1, trigger.Count);
    }

    [Fact]
    public void ACountAndATaskAreKept()
    {
        var trigger = TriggerOf(Asking("do: activity\nactivity: plan a trade run\ncount: 2\ntask: plan two trade runs"));

        Assert.Equal(2, trigger.Count);
        Assert.Equal("plan two trade runs", trigger.Describe());
    }

    [Fact]
    public void TheCheckReportsAnUnknownActivityAndListsTheNames()
    {
        var document = Asking("do: activity\nactivity: search for a megaship");
        var fault = Assert.Single(StoryDocument.Parse(document).Faults);

        Assert.StartsWith("The objective names the activity \"search for a megaship\"; the activities are ", fault.Text, StringComparison.Ordinal);

        foreach (var activity in StoryActivities.All)
        {
            Assert.Contains(activity.Name, fault.Text, StringComparison.Ordinal);
        }

        Assert.Equal(WrittenStories.LineOf(document, "do: activity"), fault.Line);
    }

    [Theory]
    [InlineData("name: Pat Sample", "gives a \"name\", which \"search for a station\" does not take.")]
    [InlineData("system: Sol", "gives a \"system\", which \"search for a station\" does not take.")]
    public void TheCheckReportsASubjectTheActivityDoesNotTake(string subject, string words)
    {
        var faults = StoryDocument.Parse(Asking($"{SearchStation}\n{subject}")).Faults;

        Assert.Contains(faults, fault => fault.Text.Contains(words, StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheActivityDoesTheObjective()
    {
        var world = await PickedAsync(Asking(SearchStation));

        Assert.Equal("Search for a station: 0 of 1", world.Chapter.NextTrigger());

        Searched(world);
        await world.TickAsync();

        Assert.Equal(1, world.Chapter.Current);
        Assert.Contains("O1 ends", world.Said);
    }

    [Fact]
    public async Task ASearchBeforeTheObjectiveAppearedDoesNotCount()
    {
        var world = await PickedAsync(Second(SearchStation));

        Searched(world);
        await world.TickAsync();
        await world.TickAsync(events: world.Bounties(3));
        await world.TickAsync();

        Assert.Equal(1, world.Chapter.Current);
        Assert.Equal(0, world.Chapter.Counted);

        Searched(world);
        await world.TickAsync();
        await world.TickAsync();

        Assert.Contains("O2 ends", world.Said);
    }

    [Fact]
    public async Task MarkDoneWorksOnIt()
    {
        var world = await PickedAsync(Asking(SearchStation));

        await world.MarkDoneAsync();

        Assert.Equal(1, world.Chapter.Current);
        Assert.Equal(AdventureFold.CommanderSource, Assert.Single(world.Chapter.FiredBy));
    }
}
