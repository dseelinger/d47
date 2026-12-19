using D47.Core.Adventures;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Adventures;

/// <summary>A chapter file from when d47 wrote chapters, with choices, detours and rewrites in it, loads without a fault.</summary>
public sealed class AnOldChapterOnFileStillLoadsTests
{
    private const string Path = "/adventures/adventures.json";

    private const string Arrive = """{ "trigger": { "kind": "arrive", "systemAddress": 1, "system": "Ossen's Lantern" } }""";
    private const string Dock = """{ "trigger": { "kind": "dock", "systemAddress": 1, "marketId": 7, "system": "Ossen's Lantern", "station": "Maren Anchorage" } }""";
    private const string Bounties = """{ "trigger": { "kind": "bounty", "count": 3 } }""";
    private const string Freight = """{ "trigger": { "kind": "sell", "count": 40 } }""";

    private readonly MemoryFileSystem _files = new();

    private static string Choice(string options) => $$"""{ "trigger": { "kind": "choice" }, "options": [ {{options}} ] }""";

    private static string Beat(string title, params string[] steps) =>
        $$"""{ "title": "{{title}}", "line": "It is done.", "steps": [ {{string.Join(", ", steps)}} ] }""";

    private Adventure Load(string beats, string extra = "")
    {
        _files.WriteText(Path, $$"""
            { "commanders": [ { "frontierId": "F1", "adventures": [ {
                "key": "chapter-three", "name": "The Third Light", "source": "generated", "writtenBy": "a model",
                "storyId": "the-old-story", "acceptedAt": "2026-09-01T12:00:00+00:00",
                "spine": { "premise": "A debt.", "want": "To pay it.", "stake": "Whether it can be.", "turn": "It is owed to you.", "ending": "It is forgiven." },
                "opening": "The lamps are lit.",
                "beats": [ {{beats}} ]{{extra}} } ] } ] }
            """);

        return Reload();
    }

    private Adventure Reload()
    {
        var store = new AdventureStore(Path, _files, NullLogger<AdventureStore>.Instance);
        store.Poll();

        Assert.Empty(store.Problems);

        return Assert.Single(store.For("F1"));
    }

    private static string[] Kinds(AdventureBeat beat) => [.. beat.Steps.Select(step => step.Trigger.Kind.ToString())];

    [Fact]
    public void AChoiceTheCommanderMadeReadsAsTheStepsOfItsOption()
    {
        var chapter = Load(
            Beat("The Fork", Choice($$"""{ "label": "fight", "steps": [ {{Bounties}} ] }, { "label": "haul", "steps": [ {{Freight}} ] }"""), Dock),
            """, "choices": [ { "beat": 0, "option": 1, "at": "2026-09-02T12:00:00+00:00" } ]""");

        Assert.Equal(["Sell", "Dock"], Kinds(Assert.Single(chapter.Beats)));
    }

    [Fact]
    public void AChoiceNotYetMadeReadsAsItsFirstOption()
    {
        var chapter = Load(Beat("The Fork", Choice($$"""{ "label": "fight", "steps": [ {{Bounties}} ] }, { "label": "haul", "steps": [ {{Freight}} ] }"""), Dock));

        Assert.Equal(["Bounty", "Dock"], Kinds(Assert.Single(chapter.Beats)));
    }

    [Fact]
    public void AnOptionThatEndedTheChapterLeavesOutTheStepsAfterIt()
    {
        var chapter = Load(
            Beat("The Fork", Choice($$"""{ "label": "fight", "steps": [ {{Bounties}} ], "ending": "The quiet end" }, { "label": "haul", "steps": [] }"""), Dock));

        Assert.Equal(["Bounty"], Kinds(Assert.Single(chapter.Beats)));
    }

    [Fact]
    public void AnOptionWithNoStepsLoads()
    {
        var chapter = Load(
            Beat("The Fork", Choice("""{ "label": "wait", "steps": [] }, { "label": "leave", "ending": "The short end" }""")) + ", " + Beat("The Yard", Dock),
            """, "choices": [ { "beat": 0, "option": 1, "at": "2026-09-02T12:00:00+00:00" } ]""");

        Assert.Equal(2, chapter.Beats.Count);
        Assert.Equal(["Dock"], Kinds(chapter.Beats[1]));
    }

    [Fact]
    public void AStepMarkedDoneAfterAChoiceIsStillTheSameStep()
    {
        var chapter = Load(
            Beat("The Fork", Choice($$"""{ "label": "fight", "steps": [ {{Bounties}} ] }"""), Dock),
            """, "stepped": [ { "beat": 0, "step": 2, "at": "2026-09-03T12:00:00+00:00", "by": "Commander" } ]""");

        var stepped = Assert.Single(chapter.Stepped);
        Assert.Equal("Dock", chapter.Beats[0].Steps[stepped.Step].Trigger.Kind.ToString());
    }

    [Fact]
    public void ADetourAndARewrittenChapterLoadAndSaveUnchanged()
    {
        var chapter = Load(
            Beat("The Yard", Arrive) + ", " + Beat("The Bay", Dock),
            """, "detour": true, "rewrittenAt": "2026-09-04T12:00:00+00:00", "rewrittenFrom": 1, "rewrittenStep": 0""");

        Assert.Equal(1, chapter.RewrittenFrom);
        Assert.Equal("A debt.", chapter.Spine?.Premise);

        var store = new AdventureStore(Path, _files, NullLogger<AdventureStore>.Instance);
        store.Poll();
        Assert.Null(store.Save("F1", chapter));

        var again = Reload();
        Assert.Equal(chapter.RewrittenAt, again.RewrittenAt);
        Assert.True(again.Detour);
        Assert.Equal(chapter.Beats.Select(Kinds), again.Beats.Select(Kinds));
    }
}
