using Xunit;

namespace D47.Core.Tests.Adventures;

/// <summary>Phrases about changing an objective, writing a chapter again or answering an ending match no setting, no tool and no answer, so they are said to the core.</summary>
public sealed class NoPhraseChangesAnObjectiveOrAnswersAnEndingTests
{
    [Theory]
    [InlineData("change this objective")]
    [InlineData("change the objective")]
    [InlineData("never ask this")]
    [InlineData("this objective is not for me")]
    [InlineData("not for me")]
    [InlineData("give me a different objective")]
    [InlineData("write this chapter again")]
    [InlineData("accept the ending")]
    [InlineData("choose ending two")]
    public void ThePhraseReachesNoTool(string phrase)
    {
        var router = TestSurface.For(new MemoryInstall()).Router;

        Assert.Null(router.MatchSetting(phrase));
        Assert.Null(router.MatchToolCommand(phrase));
        Assert.Null(router.Match(phrase));
    }
}
