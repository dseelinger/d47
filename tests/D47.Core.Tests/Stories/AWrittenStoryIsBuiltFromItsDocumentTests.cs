using System.Text.Json;
using D47.Core.Adventures;
using D47.Core.Stories;
using Xunit;

namespace D47.Core.Tests.Stories;

public class AWrittenStoryIsBuiltFromItsDocumentTests
{
    private static WrittenStory Built(string? document = null)
    {
        var read = StoryDocument.Parse(document ?? WrittenStories.Document);

        Assert.Empty(read.Faults);

        return read.Story;
    }

    private static IEnumerable<string> Texts(IEnumerable<WrittenLine> lines) => lines.Select(line => line.Text);

    [Fact]
    public void TheLinesOfTheEightMomentsArePlacedInPlayingOrder()
    {
        var chapters = Built().Chapters;

        Assert.Equal(["C1", "C2", "C3", "C4"], chapters.Select(chapter => chapter.Title));
        Assert.Equal(["B1", "B1", "B2", "B2"], chapters.Select(chapter => chapter.Beat));

        Assert.Equal(["story starts", "B1 starts", "C1 starts", "O1 starts"], Texts(chapters[0].OpeningLines));
        Assert.Equal(["O1 ends", "O2 starts"], Texts(chapters[0].Objectives[0].Lines));
        Assert.Equal(["O2 ends", "C1 ends"], Texts(chapters[0].Objectives[1].Lines));

        Assert.Equal(["C2 starts"], Texts(chapters[1].OpeningLines));
        Assert.Empty(chapters[1].Objectives[0].Lines);
        Assert.Equal(["C2 ends", "B1 ends"], Texts(chapters[1].Objectives[1].Lines));

        Assert.Equal(["B2 starts"], Texts(chapters[2].OpeningLines));
        Assert.Empty(chapters[2].Objectives[0].Lines);

        Assert.Empty(chapters[3].OpeningLines);
        Assert.Equal(["O6 ends", "B2 ends", "story ends"], Texts(chapters[3].Objectives[0].Lines));
    }

    [Fact]
    public void TheCardsWordsAndTheCastAreRead()
    {
        var story = Built();

        Assert.Equal("sample-title", story.Id);
        Assert.Equal("Sample Title", story.Title);
        Assert.Equal("One sample sentence.", story.Tagline);
        Assert.Equal("Whydunit", story.Genre);
        Assert.Equal("The sample blurb runs on.\n\nIts second paragraph.", story.Blurb);
        Assert.Equal("kex", story.Core);
        Assert.Equal(new WrittenMember { Id = "pat", Name = "Pat Sample", Role = "sample mechanic", Who = "A sample person.", Link = 0.6 }, Assert.Single(story.Cast));
    }

    [Fact]
    public void AnObjectiveTakesItsKindsFieldsAndAsManyStepsAsItIsGiven()
    {
        var chapters = Built().Chapters;
        var bounty = Assert.Single(chapters[0].Objectives[0].Steps);

        Assert.Equal((TriggerKind.Bounty, 3, "O1 why"), (bounty.Trigger.Kind, bounty.Trigger.Count, bounty.Reason));

        var steps = chapters[1].Objectives[1].Steps;

        Assert.Equal([TriggerKind.Mine, TriggerKind.Dock], steps.Select(step => step.Trigger.Kind));
        Assert.Equal((1000, "gold"), (steps[0].Trigger.Count, steps[0].Trigger.Commodity));
        Assert.Equal([null, WrittenStep.FindStation], steps.Select(step => step.Find));
    }

    [Fact]
    public void BoardsAndLeavesAreKeptOnTheChapterAndTheObjective()
    {
        var chapters = Built().Chapters;

        Assert.Equal(["pat"], chapters[0].Boards);
        Assert.Equal(["pat"], chapters[1].Objectives[1].Leaves);
    }

    [Fact]
    public void PrivateTextIsInNoneOfTheFiles()
    {
        var story = Built();

        foreach (var json in new[] { StoryDocument.CardJson(story), StoryDocument.StoryJson(story), StoryDocument.LinesJson(story), StoryDocument.AssetsJson(story) })
        {
            Assert.DoesNotContain("PRIVATE", json, StringComparison.Ordinal);
            Assert.DoesNotContain("over two lines", json, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ALineKeepsItsIdWhenItIsOnlyWrappedAgain()
    {
        var before = Built().Chapters[0].OpeningLines[0].Id;

        Assert.Equal(before, Built(WrittenStories.With("narrator: story starts", "narrator: story\nstarts")).Chapters[0].OpeningLines[0].Id);
        Assert.NotEqual(before, Built(WrittenStories.With("narrator: story starts", "core: story starts")).Chapters[0].OpeningLines[0].Id);
        Assert.NotEqual(before, Built(WrittenStories.With("narrator: story starts", "narrator: story begins")).Chapters[0].OpeningLines[0].Id);
    }

    [Fact]
    public void SayChangesTheSpokenWordsAndNotWhatIsShown()
    {
        var line = Built().Chapters[3].Objectives[0].Lines[0];

        Assert.Equal(("O6 ends", "oh six ends", "a sample door"), (line.Text, line.Words, line.Image));
        Assert.Contains("oh six ends", StoryDocument.LinesJson(Built()), StringComparison.Ordinal);
        Assert.DoesNotContain("\"O6 ends\"", StoryDocument.LinesJson(Built()), StringComparison.Ordinal);
        Assert.DoesNotContain("oh six ends", StoryDocument.StoryJson(Built()), StringComparison.Ordinal);
    }

    [Fact]
    public void TheStoryFileIsReadBackAsItWasWritten()
    {
        var json = StoryDocument.StoryJson(Built());
        var read = WrittenStory.Read(json);

        Assert.NotNull(read);
        Assert.Equal(json, StoryDocument.StoryJson(read));
        Assert.Equal(TriggerKind.Mine, read.Chapters[1].Objectives[1].Steps[0].Trigger.Kind);
    }

    [Fact]
    public void TheCardFileIsAStoryCard()
    {
        var card = JsonSerializer.Deserialize<StoryCard>(StoryDocument.CardJson(Built()), new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.NotNull(card);
        Assert.Equal((StoryCard.WrittenFormat, "sample-title", "Whydunit", "kex"), (card.Format, card.Id, card.Genre, card.Core));
        Assert.Equal("One sample sentence.", card.Tagline);
        Assert.Equal([new StoryCardMember("pat", "Pat Sample", "sample mechanic")], card.Cast);
    }

    [Fact]
    public void AStoryWithNoCoreHasACardWithNoCore()
    {
        var document = WrittenStories.With("### core\n\nwhich: kex\n\n", string.Empty).Replace("core: ", "narrator: ", StringComparison.Ordinal);

        using var card = JsonDocument.Parse(StoryDocument.CardJson(Built(document)));

        Assert.False(card.RootElement.TryGetProperty("core", out _));
    }

    [Fact]
    public void TheAssetsAreTheFilesTheAuthorSupplies()
    {
        var story = Built();
        using var assets = JsonDocument.Parse(StoryDocument.AssetsJson(story));
        var root = assets.RootElement;

        Assert.True(root.GetProperty("cover").GetBoolean());
        Assert.Equal(["pat"], root.GetProperty("portraits").EnumerateArray().Select(portrait => portrait.GetProperty("id").GetString()));
        Assert.Equal(["narrator", "core", "pat"], root.GetProperty("voices").EnumerateArray().Select(voice => voice.GetProperty("speaker").GetString()));
        Assert.Equal(StoryDocument.LinesOf(story).Select(line => line.Id), root.GetProperty("recordings").EnumerateArray().Select(line => line.GetString()));

        var picture = Assert.Single(root.GetProperty("pictures").EnumerateArray());

        Assert.Equal("a sample door", picture.GetProperty("image").GetString());
        Assert.Equal(story.Chapters[3].Objectives[0].Lines[0].Picture, picture.GetProperty("id").GetString());
    }

    [Fact]
    public void TheCommanderNeedsAVoiceAndIsNotInTheCast()
    {
        var story = Built(WrittenStories.WithCommander());
        using var assets = JsonDocument.Parse(StoryDocument.AssetsJson(story));
        var root = assets.RootElement;

        Assert.Equal("cmdr", story.Chapters[0].OpeningLines[1].Speaker);
        Assert.Equal(["pat"], story.Cast.Select(member => member.Id));
        Assert.Equal(["pat"], root.GetProperty("portraits").EnumerateArray().Select(portrait => portrait.GetProperty("id").GetString()));
        Assert.Equal(
            ["narrator", "core", "cmdr", "pat"], root.GetProperty("voices").EnumerateArray().Select(voice => voice.GetProperty("speaker").GetString()));
    }

    [Fact]
    public void ACommanderWithNoLineChangesNoFile()
    {
        var (with, without) = (Built(WrittenStories.With("### pat", "### cmdr\n\n### pat")), Built());

        foreach (var json in new Func<WrittenStory, string>[] { StoryDocument.CardJson, StoryDocument.StoryJson, StoryDocument.LinesJson, StoryDocument.AssetsJson })
        {
            Assert.Equal(json(without), json(with));
        }
    }

    [Fact]
    public void WhatTheCastAndTheCoverLookLikeChangesNoFile()
    {
        var document = WrittenStories.With("genre: Whydunit", "genre: Whydunit\ncover: two sample ships")
            .Replace("link: 0.6", "looks: a sample coat\nlink: 0.6", StringComparison.Ordinal);
        var (with, without) = (Built(document), Built());

        Assert.Equal(("two sample ships", "a sample coat"), (with.Cover, with.Cast[0].Looks));

        foreach (var json in new Func<WrittenStory, string>[] { StoryDocument.CardJson, StoryDocument.StoryJson, StoryDocument.LinesJson, StoryDocument.AssetsJson })
        {
            Assert.Equal(json(without), json(with));
        }
    }

    [Fact]
    public void LinesWithTheSameImageWordsShareAPicture()
    {
        var story = Built(WrittenStories.With("pat: B2 starts", "pat: B2 starts\nimage: a sample\n  door"));
        using var assets = JsonDocument.Parse(StoryDocument.AssetsJson(story));

        Assert.Equal(2, Assert.Single(assets.RootElement.GetProperty("pictures").EnumerateArray()).GetProperty("lines").GetArrayLength());
    }

    [Fact]
    public void ALineSaidTwiceIsRecordedOnce()
    {
        var story = Built(WrittenStories.With("narrator: O2 starts", "narrator: O1 starts"));
        using var lines = JsonDocument.Parse(StoryDocument.LinesJson(story));

        Assert.Equal(StoryDocument.LinesOf(story).Count() - 1, lines.RootElement.GetArrayLength());
    }

    [Fact]
    public void EveryKindButChoiceHasItsFields() =>
        Assert.Equal(AdventureValidation.Kinds.Where(kind => kind != "choice").Order(), StoryObjectiveFields.Kinds.Order());
}
