using D47.Core.Stories;
using Xunit;

namespace D47.Core.Tests.Stories;

public class AFaultInAStoryDocumentNamesItsLineTests
{
    /// <summary>The text replaced, what replaces it, the line the one fault is on, and words from the fault.</summary>
    [Theory]
    [InlineData("pat: B1 starts", "sam: B1 starts", "sam: B1 starts", "\"sam\" is not a speaker")]
    [InlineData("genre: Whydunit", "genre: Sample", "genre: Sample", "\"Sample\" is not a genre")]
    [InlineData("tagline: One sample sentence.", "tagline: One sample sentence.\nlevel: new", "level: new", "\"level\" is not a key the story takes")]
    [InlineData("role: sample mechanic", "role: sample mechanic\nage: 40", "age: 40", "\"age\" is not a key a character takes")]
    [InlineData("count: 3", "count: 3\nfaction: Sample Group", "faction: Sample Group", "\"faction\" is not a key \"bounty\" takes")]
    [InlineData("do: claim", "do: choice", "do: choice", "\"choice\" is not an objective")]
    [InlineData("count: 3", "count: three", "count: three", "\"three\" is not a whole number")]
    [InlineData("do: bounty\ncount: 3", "do: bounty", "do: bounty", "The objective")]
    [InlineData("starts:\n\nnarrator: story starts", "narrator: story starts", "narrator: story starts", "neither \"starts:\" nor \"ends:\"")]
    [InlineData("starts:\n\nnarrator: story starts", "narrator: story\nstarts\nsay: story\nimage: a door", "narrator: story", "neither \"starts:\" nor \"ends:\"")]
    [InlineData("genre: Whydunit", "genre: Whydunit\n\nLoose text\nover two lines", "Loose text", "This text is not under a key")]
    [InlineData("pat: B1 starts", "Loose text\nover two lines", "Loose text", "A spoken line starts with who says it")]
    [InlineData("pat: B1 starts", "say: B1 starts", "say: B1 starts", "no spoken line above it")]
    [InlineData("pat: B1 starts", "image: a sample wall", "image: a sample wall", "no spoken line above it")]
    [InlineData("name: Pat Sample\n", "", "### pat", "\"pat\" has no \"name\"")]
    [InlineData("role: sample mechanic\n", "", "### pat", "\"pat\" has no \"role\"")]
    [InlineData("who: A sample person.\n", "", "### pat", "\"pat\" has no \"who\"")]
    [InlineData("link: 0.6", "link: 6", "link: 6", "not a number from 0 to 1")]
    [InlineData("link: 0.6", "link: 0.6\nlooks:", "looks:", "\"looks\" has no words after it")]
    [InlineData("genre: Whydunit", "genre: Whydunit\ncover:", "cover:", "\"cover\" has no words after it")]
    [InlineData("### pat", "### cmdr\n\nlooks: Sample\n\n### pat", "looks: Sample", "\"looks\" is not a key here; the Commander's block takes none")]
    [InlineData("## Beat: B1", "### looks\n\nname: N\nrole: r\nwho: w\n\n## Beat: B1", "### looks", "\"looks\" cannot be a cast id")]
    [InlineData("## Beat: B1", "### cover\n\nname: N\nrole: r\nwho: w\n\n## Beat: B1", "### cover", "\"cover\" cannot be a cast id")]
    [InlineData("which: kex", "which: sam", "which: sam", "\"sam\" is not a core")]
    [InlineData("why: O1 why\n", "", "#### Objective: O1", "The objective has no \"why\"")]
    [InlineData("why: O4 first why\n", "", "##### Step", "The step has no \"why\"")]
    [InlineData("pat: B1 starts", "pat: B1 {starts}", "pat: B1 {starts}", "cannot have { or }")]
    [InlineData("say: oh six ends", "say: oh six {ends}", "say: oh six {ends}", "cannot have { or }")]
    [InlineData("boards: pat", "boards: pat, sam", "boards: pat, sam", "\"sam\" is not the id")]
    [InlineData("pat: B1 starts", "cmdr: B1 starts", "cmdr: B1 starts", "the Commander's line, and the cast has no \"### cmdr\" block")]
    [InlineData("### pat", "### cmdr\n\nname: Sample\n\n### pat", "name: Sample", "\"name\" is not a key here; the Commander's block takes none")]
    [InlineData("boards: pat", "boards: pat, cmdr", "boards: pat, cmdr", "\"cmdr\" is not the id")]
    [InlineData("leaves: pat", "leaves: pat, cmdr", "leaves: pat, cmdr", "\"cmdr\" is not the id")]
    [InlineData("starts:\n\nnarrator: story starts", "cmdr: story starts", "cmdr: story starts", "neither \"starts:\" nor \"ends:\"")]
    [InlineData("## Beat: B2", "## Beat: Empty\n\n## Beat: B2", "## Beat: Empty", "\"Empty\" has no chapter")]
    [InlineData("### Chapter: C3", "### Chapter: Empty\n\n### Chapter: C3", "### Chapter: Empty", "\"Empty\" has no objective")]
    [InlineData("### Chapter: C3\n\n", "", "#### Objective: O5", "an objective goes under a chapter")]
    [InlineData("### Chapter: C3", "## Chapter: C3", "## Chapter: C3", "A chapter heading starts with \"###\"")]
    [InlineData("## Beat: B2", "## Appendix\n\nAnything.\n\n## Beat: B2", "## Appendix", "not a heading the story format has")]
    [InlineData("find: station", "find: station\nsystem: Sol", "do: dock", "\"find\" and a place")]
    [InlineData("id: sample-title\n", "", "# Sample Title", "The story has no \"id\"")]
    public void OneFaultIsReportedOnItsLine(string old, string replacement, string line, string words)
    {
        var document = WrittenStories.With(old, replacement);
        var faults = StoryDocument.Parse(document).Faults;

        var fault = Assert.Single(faults);

        Assert.Contains(words, fault.Text, StringComparison.Ordinal);
        Assert.Equal(WrittenStories.LineOf(document, line), fault.Line);
    }

    [Fact]
    public void ACoreLineNeedsACoreBlock()
    {
        var document = WrittenStories.With("### core\n\nwhich: kex\n\n", string.Empty);
        var faults = StoryDocument.Parse(document).Faults;

        Assert.Equal(4, faults.Count);
        Assert.All(faults, fault => Assert.Contains("no \"### core\" block", fault.Text, StringComparison.Ordinal));
        Assert.Equal(WrittenStories.LineOf(document, "core: C1 starts"), faults[0].Line);
    }

    [Fact]
    public void ACastIdIsUsedOnce()
    {
        var document = WrittenStories.With("link: 0.6", "link: 0.6\n\n### Pat\n\nname: P\nrole: r\nwho: w").Replace("### Pat", "### pat", StringComparison.Ordinal);
        var fault = Assert.Single(StoryDocument.Parse(document).Faults);

        Assert.Contains("\"pat\" is used twice", fault.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCommandersBlockIsThereOnce()
    {
        var fault = Assert.Single(StoryDocument.Parse(WrittenStories.With("### pat", "### cmdr\n\n### cmdr\n\n### pat")).Faults);

        Assert.Contains("\"cmdr\" is used twice", fault.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSectionsComeInOrder()
    {
        var fault = Assert.Single(StoryDocument.Parse(WrittenStories.With("## Beat: B2", "## Blurb\n\nMore.\n\n## Beat: B2")).Faults);

        Assert.Contains("Blurb comes before Beat", fault.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void AnObjectiveWithNoLinesIsNotAFault() =>
        Assert.Empty(StoryDocument.Parse(WrittenStories.With("ends:\n\npat: O6 ends\nsay: oh six ends\nimage: a sample door", string.Empty)).Faults);

    [Fact]
    public void AnObjectiveMayHaveMoreThanThreeLines() =>
        Assert.Empty(StoryDocument.Parse(WrittenStories.With("narrator: O1 ends", "narrator: one\n\npat: two\n\ncore: three\n\npat: four\n\nnarrator: five")).Faults);

    [Fact]
    public void ABlankLeftInIsTheOnlyFaultItsLineHas()
    {
        var document = WrittenStories.With("pat: B1 starts", "<speaker>: <line; optional>").Replace("do: bounty", "do: <objective>", StringComparison.Ordinal);

        Assert.Equal(
            [$"line {WrittenStories.LineOf(document, "<speaker>: <line; optional>")}: \"<speaker>\" and \"<line; optional>\" are not filled in.",
             $"line {WrittenStories.LineOf(document, "do: <objective>")}: \"<objective>\" is not filled in."],
            StoryDocument.Parse(document).Faults.Select(fault => fault.ToString()));
    }

    [Fact]
    public void ACommentKeepsTheLineNumbersBelowIt()
    {
        var document = WrittenStories.With("id: sample-title", "<!--\none\n\ntwo\n-->\nid: Sample Title");

        Assert.Equal(WrittenStories.LineOf(document, "id: Sample Title"), Assert.Single(StoryDocument.Parse(document).Faults).Line);
    }

    [Fact]
    public void AnEmptyDocumentHasFaultsAndDoesNotThrow() => Assert.NotEmpty(StoryDocument.Parse(string.Empty).Faults);
}
