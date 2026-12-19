using D47.Core.Adventures;
using D47.Core.Callouts;
using D47.Core.Journal;
using D47.Core.Tests.Adventures;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

internal static class PauseSupport
{
    public static StoryFixtures Picked(out string chapter)
    {
        var fixtures = new StoryFixtures();

        Assert.Null(fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None).GetAwaiter().GetResult());
        chapter = Assert.Single(fixtures.Stories.Current("F1")!.Chapters);
        return fixtures;
    }

    public static CalloutContext At(DateTimeOffset now, params JournalEvent[] events) =>
        new(now, false, new CommanderGameState(new CommanderIdentity("F1", "Tester")), GameStatus.Unknown, NavRoute.None, events);

    /// <summary>The bounties that meet the first chapter's first objective, the last of them at <paramref name="at"/>.</summary>
    public static JournalEvent[] FirstBeat(DateTimeOffset at) =>
    [
        .. Enumerable.Range(0, 3).Select(ago => AdventureFixtures.Event(
            $$"""{ "timestamp":"{{AdventureFixtures.Stamp(at.AddSeconds(ago - 2))}}", "event":"Bounty", "Target":"sidewinder", "TotalReward":1000, "VictimFaction":"A Faction", "Rewards":[{ "Faction":"A Faction", "Reward":1000 }] }""")),
    ];

    /// <summary>What the callout says for these events, and thirty seconds on when the settle has passed.</summary>
    public static List<Announcement> Said(AdventureCallout callout, DateTimeOffset at, params JournalEvent[] events) =>
        [.. callout.Examine(At(at, events)), .. callout.Examine(At(at.AddSeconds(30)))];
}
