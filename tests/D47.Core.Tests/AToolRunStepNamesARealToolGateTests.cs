using System.Reflection;
using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests;

public partial class DocumentationGateTests
{
    [Trait("Category", "Gate")]
    [Fact]
    public void EveryToolRunStepNamesAToolTheRegistryHas()
    {
        var registered = Registry().ToolNames.ToHashSet(StringComparer.Ordinal);
        var tools = StepFieldValues.Shipped("ToolRun", "Tool");

        Assert.NotEmpty(tools);

        var unknown = tools.Where(tool => !registered.Contains(tool)).ToList();

        Assert.True(
            unknown.Count == 0,
            $"StepFields.tsv has ToolRun values the capability registry does not have: {string.Join(", ", unknown)}. Run python tools/gen-step-events.py --d47.");
    }

    [Trait("Category", "Gate")]
    [Fact]
    public void EveryRegisteredToolHasAToolRunRow()
    {
        var tools = StepFieldValues.Shipped("ToolRun", "Tool").ToHashSet(StringComparer.Ordinal);

        var missing = Registry().ToolNames.Where(tool => !tools.Contains(tool)).Order(StringComparer.Ordinal).ToList();

        Assert.True(
            missing.Count == 0,
            $"StepFields.tsv has no ToolRun row for: {string.Join(", ", missing)}. Run python tools/gen-step-events.py --d47.");
    }
}
