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

    private static string Template()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "d47.slnx")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);

        return File.ReadAllText(Path.Combine(directory.FullName, "tools", "D47.StoryBuild", "story-template.md"));
    }
}
