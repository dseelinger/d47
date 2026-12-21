using D47.Core.Adventures;
using D47.TestSupport;
using Xunit;

namespace D47.Core.Tests;

public partial class DocumentationGateTests
{
    [Trait("Category", "Gate")]
    [Fact]
    public void EveryStoryActivityToolIsOneTheRegistryHas()
    {
        var surface = TestSurface.For(new MemoryInstall(), everyOptionalSurface: true);
        var tools = surface.Registry.ToolNames.ToHashSet(StringComparer.Ordinal);
        var missing = StoryActivities.All.Where(activity => activity.Tool is { } tool && !tools.Contains(tool)).Select(activity => $"{activity.Name}: {activity.Tool}").ToList();

        Assert.True(missing.Count == 0, $"Story activities raised by a tool the registry does not have: {string.Join(", ", missing)}");
    }

    [Trait("Category", "Gate")]
    [Fact]
    public void TheStoryTemplateNamesEveryActivity()
    {
        var template = File.ReadAllText(Path.Combine(RepositoryFolder.Root(), "tools", "D47.StoryBuild", "story-template.md"));
        var objectives = template[template.IndexOf("WHAT AN OBJECTIVE CAN BE", StringComparison.Ordinal)..];

        Assert.Contains("  activity ", objectives, StringComparison.Ordinal);
        Assert.All(StoryActivities.All, activity => Assert.Contains(activity.Name, objectives, StringComparison.Ordinal));
    }
}
