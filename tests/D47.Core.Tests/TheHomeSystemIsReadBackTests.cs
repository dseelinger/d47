using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Configuration;
using D47.Core.Conversation;
using Xunit;

namespace D47.Core.Tests;

public class TheHomeSystemIsReadBackTests
{
    private static async Task<ToolResult> Ask(TestSurface surface, string asked)
    {
        var match = new KeywordRouter(surface.Registry).MatchToolCommand(asked)
            ?? throw new Xunit.Sdk.XunitException("no command");

        Assert.Equal(CalloutCapability.HomeSystemTool, match.ToolName);
        return await surface.Registry.InvokeAsync(match.ToolName, match.Arguments, TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData("What's my home system?")]
    [InlineData("what is my home system")]
    [InlineData("where is home")]
    public async Task TheQuestionIsAnsweredFromTheSettingWithoutTheModel(string asked)
    {
        var surface = TestSurface.For(new MemoryInstall());

        Assert.Equal(HomeCourse.NotSet, (await Ask(surface, asked)).Content);

        surface.Settings.Apply(CalloutCapability.HomeSystemKey, "Sol", SettingsCaller.Panel);

        Assert.Equal("Your home system is Sol.", (await Ask(surface, asked)).Content);
    }

    [Fact]
    public void TheModelCanFindTheToolByHomeSystem()
    {
        var tool = TestSurface.For(new MemoryInstall()).Registry.All
            .SelectMany(capability => capability.Descriptor.Tools)
            .Single(tool => tool.Name == CalloutCapability.HomeSystemTool);

        Assert.False(tool.Protected);
        Assert.Contains("current home system", tool.Description, StringComparison.Ordinal);
    }
}
