using System.Globalization;
using D47.Core.Stories;
using D47.Core.Tests.Conversation;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>
/// A run of a written story, <c>format</c> 2 in <c>story.json</c>, has no text d47 can play. At startup it ends, its chapters
/// stay in the log, and the story it was of can be picked.
/// </summary>
public sealed class AWrittenStorysRunEndsAtStartupTests
{
    private const string PickedAt = "2026-09-20T12:00:00+00:00";

    private static string Run(string id, string state, string chapters, string rest = "") =>
        $$"""{ "id": "{{id}}", "title": "The Test Story", "publicLayer": "A blurb.", "format": 2, "chapterCount": 3, "unfinished": true, "chapters": [{{chapters}}], "state": "{{state}}", "pickedAt": "{{PickedAt}}"{{rest}} }""";

    private static string Commander(string frontierId, string runs) => $$"""{ "frontierId": "{{frontierId}}", "stories": [{{runs}}] }""";

    /// <summary>A chapter as v1.93.2 saved it: more lines than any other chapter may have, and steps of kinds only a written story had.</summary>
    private static string Chapter(string key)
    {
        var lines = string.Join(",", Enumerable.Range(1, 20).Select(at => $$"""{ "text": "Line {{at.ToString(CultureInfo.InvariantCulture)}}.", "speaker": "narrator" }"""));

        return $$"""
            {
              "key": "{{key}}", "name": "{{key}}", "source": "generated", "written": "{{PickedAt}}", "acceptedAt": "{{PickedAt}}",
              "storyId": "{{Id}}", "scripted": true, "said": { "beat": 0, "line": 0 },
              "opening": "Line 1.", "openingLines": [{{lines}}],
              "beats": [
                { "title": "Name your home", "trigger": { "kind": "setting", "setting": "callouts.homeSystem", "task": "set a home system" }, "lines": [{ "text": "Home.", "speaker": "cmdr" }] },
                { "title": "Look around", "steps": [{ "trigger": { "kind": "activity", "activity": "search for a station", "count": 1 } }, { "trigger": { "kind": "course", "system": "Tionisla", "systemAddress": 1 }, "failsOn": [{ "kind": "activity" }] }] },
                { "title": "Rise", "trigger": { "kind": "rank", "career": "Combat", "rankUp": true }, "lines": [{ "text": "Up.", "speaker": "narrator" }] },
                { "title": "The end", "steps": [], "lines": [{ "text": "Done.", "speaker": "narrator" }] }
              ],
              "stepped": [{ "beat": 0, "at": "2026-09-21T12:00:00+00:00", "by": "Setting" }]
            }
            """;
    }

    /// <summary>A fixture started on these files, before the startup step.</summary>
    private static StoryFixtures Started(string stories, string adventures = "", params string[] answers)
    {
        var before = ScriptedWith();
        before.Files.WriteText(before.StoryPath, $$"""{ "commanders": [{{stories}}] }""");
        before.Files.WriteText(before.AdventuresPath, $$"""{ "commanders": [{ "frontierId": "F1", "adventures": [{{adventures}}] }] }""");

        return Restarted(before, answers);
    }

    private static StoryFixtures Restarted(StoryFixtures before, params string[] answers)
    {
        var after = new StoryFixtures(new RoundScriptedLlmProvider([.. answers.Select(answer => RoundScriptedLlmProvider.Saying(answer))]), reopening: before);
        after.Book.Store.Poll();

        return after;
    }

    [Theory]
    [InlineData("running")]
    [InlineData("paused")]
    [InlineData("shelved")]
    public void ARunThatCouldStillBePlayedIsEnded(string state)
    {
        using var fixtures = Started(Commander("F1", Run(Id, state, "\"One\"")) + "," + Commander("F2", Run(Id, state, "\"One\"")));

        Assert.Equal(2, fixtures.Director.EndWritten(Now));

        using var after = Restarted(fixtures);

        foreach (var frontierId in new[] { "F1", "F2" })
        {
            var run = Assert.Single(after.Stories.For(frontierId));

            Assert.Equal(StoryState.Ended, run.State);
            Assert.Equal(Now, run.StoppedAt);
            Assert.Equal(["One"], run.Chapters);
            Assert.Null(after.Stories.Current(frontierId));
        }

        Assert.Equal(0, after.Director.EndWritten(Now.AddDays(1)));
    }

    [Fact]
    public void ItsChaptersStayInTheLog()
    {
        using var fixtures = Started(Commander("F1", Run(Id, "running", "\"One\", \"Two\"")), Chapter("One") + "," + Chapter("Two"));

        fixtures.Director.EndWritten(Now);

        using var after = Restarted(fixtures);
        var run = Assert.Single(after.Stories.For("F1"));

        Assert.Empty(after.Book.Store.For("F1"));
        Assert.Equal(["One", "Two"], after.Director.Archive.For("F1").Where(chapter => chapter.Of(run)).Select(chapter => chapter.Adventure.Key));

        var kept = after.Director.Archive.Find("F1", run, "Two")!.Adventure;

        Assert.Equal(20, kept.OpeningLines.Count);
        Assert.Equal(["Name your home", "Look around", "Rise", "The end"], kept.Beats.Select(beat => beat.Title));
        Assert.Equal("set a home system", kept.Beats[0].Trigger.Describe());
        Assert.All(kept.Beats, beat => Assert.NotEmpty(beat.Steps));

        var section = Assert.Single(StoryRunLog.Of(
            run,
            [new StoryRunLine { Key = "m1", AdventureKey = "Two", Subject = "Rise", Body = "Up.", Sent = Now.AddDays(-5) }],
            key => after.Director.Archive.Find("F1", run, key)?.Adventure));

        Assert.Equal("Two", section.Name);
        Assert.Equal(2, Assert.Single(section.Entries).Beat);
    }

    [Fact]
    public void TheBackstoryIsLeftAsItIs()
    {
        using var fixtures = Started(Commander("F1", Run(Id, "running", "\"One\"")));
        fixtures.Backstory = "I haul tea.";

        fixtures.Director.EndWritten(Now);

        Assert.Equal("I haul tea.", fixtures.Backstory);
    }

    [Fact]
    public void ARunOfAnyOtherStoryIsLeftAlone()
    {
        using var fixtures = Started(Commander("F1", Run(Other.Id, "finished", "\"One\"")));
        fixtures.SaveRunning(["chapter-one"]);

        Assert.Equal(0, fixtures.Director.EndWritten(Now));
        Assert.Equal(Id, fixtures.Stories.Current("F1")!.Id);
        Assert.Equal(StoryState.Finished, fixtures.Stories.Find("F1", Other.Id)!.State);
    }

    [Theory]
    [InlineData("running", "")]
    [InlineData("ended", """, "withdrawn": true, "stoppedAt": "2026-09-25T12:00:00+00:00" """)]
    public async Task ItsStoryCanBePickedAgain(string state, string rest)
    {
        using var fixtures = Started(Commander("F1", Run(Id, state, "\"One\"", rest)), "", Lines(), NothingObjected);

        fixtures.Director.EndWritten(Now);

        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));

        var picked = fixtures.Stories.Current("F1")!;

        Assert.Equal(StoryState.Running, picked.State);
        Assert.Equal(Now, picked.PickedAt);
        Assert.Equal(0, picked.Format);
        Assert.Equal("The First Light", fixtures.Book.Store.Find("F1", Assert.Single(picked.Chapters))!.Name);
        Assert.Equal(2, fixtures.Stories.For("F1").Count);
    }
}
