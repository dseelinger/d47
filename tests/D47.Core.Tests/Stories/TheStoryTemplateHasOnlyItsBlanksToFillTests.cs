using System.Text.RegularExpressions;
using D47.Core.Stories;
using Xunit;

namespace D47.Core.Tests.Stories;

[Trait("Category", "Integration")]
public class TheStoryTemplateHasOnlyItsBlanksToFillTests
{
    [Fact]
    public void EveryFaultInTheTemplateIsABlank()
    {
        var faults = StoryDocument.Parse(Template()).Faults;

        Assert.NotEmpty(faults);
        Assert.All(faults, fault => Assert.EndsWith("not filled in.", fault.Text, StringComparison.Ordinal));
    }

    [Fact]
    public void ATemplateWithItsBlanksFilledHasNoFault()
    {
        var text = Regex.Replace(Template(), "<!--.*?-->", string.Empty, RegexOptions.Singleline);
        var people = 0;

        text = Regex.Replace(text, "^### <cast-id>", _ => $"### person-{++people}", RegexOptions.Multiline);

        foreach (var (key, value) in new[] { ("id", "sample"), ("genre", "Whydunit"), ("which", "kex"), ("link", "0.5"), ("do", "claim") })
        {
            text = Regex.Replace(text, $"^{key}: <.*>", $"{key}: {value}", RegexOptions.Multiline);
        }

        text = text.Replace("<speaker>", "narrator", StringComparison.Ordinal);

        Assert.Empty(StoryDocument.Parse(Regex.Replace(text, "<[^<>]+>", "Sample")).Faults);
    }

    [Fact]
    public void ANewStoryHasItsTitleIdAndGenreAndOnlyThatGenresPrompts()
    {
        foreach (var genre in StoryCard.Genres)
        {
            var text = StoryTemplate.Fill(Template(), " Sample  Title ", "sample-title", genre.ToLowerInvariant());
            var document = StoryDocument.Parse(text);

            Assert.Equal(("Sample Title", "sample-title", genre), (document.Story.Title, document.Story.Id, document.Story.Genre));
            Assert.All(document.Faults, fault => Assert.EndsWith("not filled in.", fault.Text, StringComparison.Ordinal));

            var section = text[text.IndexOf("\n## Genre\n", StringComparison.Ordinal)..text.IndexOf("\n## Blurb\n", StringComparison.Ordinal)];

            Assert.Equal([genre], Regex.Matches(section, "^### (.+)$", RegexOptions.Multiline).Select(heading => heading.Groups[1].Value));
            Assert.Equal(3, Regex.Count(section, "^note: ", RegexOptions.Multiline));
            Assert.DoesNotContain("delete the other nine", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ANewStoryKeepsTheRestOfTheTemplate()
    {
        var template = Template().ReplaceLineEndings("\n");
        var text = StoryTemplate.Fill(template, "Sample Title", "sample-title", "Superhero");

        Assert.Equal(template[template.IndexOf("\n## Blurb\n", StringComparison.Ordinal)..], text[text.IndexOf("\n## Blurb\n", StringComparison.Ordinal)..]);
    }

    [Fact]
    public void AMinimalStoryHasNoBlankNoCommentNoFaultAndNoWarningInAnyGenre()
    {
        foreach (var genre in StoryCard.Genres)
        {
            var text = StoryTemplate.FillMinimal(Minimal(), " Sample  Title ", "sample-title", genre.ToLowerInvariant());
            var document = StoryDocument.Parse(text);

            Assert.DoesNotContain('<', text);
            Assert.DoesNotContain('>', text);
            Assert.Empty(document.Faults);
            Assert.Empty(document.Warnings);
            Assert.Equal(("Sample Title", "sample-title", genre), (document.Story.Title, document.Story.Id, document.Story.Genre));
            Assert.Single(Regex.Matches(text, "^## Beat: ", RegexOptions.Multiline));
            Assert.Single(document.Story.Chapters);
        }
    }

    [Theory]
    [InlineData(" ", "sample", "Whydunit", "The title")]
    [InlineData("Sample", "Sample", "Whydunit", "The id")]
    [InlineData("Sample", "sample", "Western", "\"Western\" is not a genre")]
    public void AMinimalStoryCannotBeStartedWithAValueItCannotHave(string title, string id, string genre, string problem) =>
        Assert.StartsWith(problem, Assert.Throws<ArgumentException>(() => StoryTemplate.FillMinimal(Minimal(), title, id, genre)).Message, StringComparison.Ordinal);

    [Theory]
    [InlineData(" ", "sample", "Whydunit", "The title")]
    [InlineData("A <b> title", "sample", "Whydunit", "The title")]
    [InlineData("Sample", "Sample", "Whydunit", "The id")]
    [InlineData("Sample", "../sample", "Whydunit", "The id")]
    [InlineData("Sample", "sample\n", "Whydunit", "The id")]
    [InlineData("Sample", "sample", "Western", "\"Western\" is not a genre")]
    public void AStoryCannotBeStartedWithAValueItCannotHave(string title, string id, string genre, string problem) =>
        Assert.StartsWith(problem, Assert.Throws<ArgumentException>(() => StoryTemplate.Fill(Template(), title, id, genre)).Message, StringComparison.Ordinal);

    private static string Template() => Read("story-template.md");

    private static string Minimal() => Read("story-minimal.md");

    private static string Read(string name)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "d47.slnx")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);

        return File.ReadAllText(Path.Combine(directory.FullName, "tools", "D47.StoryBuild", name));
    }
}
