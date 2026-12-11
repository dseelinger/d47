using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Tests.Journal;
using Xunit;

namespace D47.Core.Tests.Knowledge;

public class APowerplayActivityIsAnsweredFromTheTableTests
{
    private const string Pledged =
        """{"timestamp":"3311-01-01T00:00:00Z","event":"Powerplay","Power":"Li Yong-Rui","Rank":8,"Merits":45292}""";

    private static string Jump(string? power, string state) =>
        "{\"timestamp\":\"3311-01-01T00:01:00Z\",\"event\":\"FSDJump\",\"StarSystem\":\"Wolf 359\","
        + (power is null ? "" : $"\"ControllingPower\":\"{power}\",")
        + $"\"PowerplayState\":\"{state}\"}}";

    private static CommanderGameState Commander(params string[] lines) =>
        JournalScript.Commander("F123", "Jameson", lines);

    private static async Task<ToolResult> Ask(CommanderGameState? state, params (string Key, string Value)[] arguments)
    {
        var registry = CapabilityRegistry.Build([PowerplayCapability.Create(() => state)]);

        return await registry.InvokeAsync(
            PowerplayCapability.ActivitiesTool,
            new ToolArguments(arguments.ToDictionary(a => a.Key, a => a.Value)),
            TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task InAnOwnSystemTheAnswerIsReinforcementWithTheFavouredActivitiesFirst()
    {
        var result = await Ask(Commander(Pledged, Jump("Li Yong-Rui", "Fortified")));

        Assert.False(result.IsError);
        Assert.StartsWith("You are in Li Yong-Rui's system, so reinforcement counts.", result.Content, StringComparison.Ordinal);
        Assert.Contains("Reinforcement activities for Li Yong-Rui", result.Content, StringComparison.Ordinal);
        Assert.Matches(@"^.*: [^,]+, [^,]+, [^,]+ and \d+ more\.", result.ShortForm!.Split('\n')[^1].Replace("You are in Li Yong-Rui's system, so reinforcement counts. ", ""));
    }

    [Fact]
    public async Task InARivalsSystemTheAnswerIsUnderminingAndAddsWhatTheRivalIsWeakTo()
    {
        var result = await Ask(Commander(Pledged, Jump("Archon Delaine", "Fortified")));

        Assert.Contains("Bounty hunting", result.Content, StringComparison.Ordinal);
        Assert.Contains("open against Archon Delaine only", result.Content, StringComparison.Ordinal);

        var elsewhere = await Ask(Commander(Pledged, Jump("Edmund Mahon", "Fortified")));

        Assert.DoesNotContain("Bounty hunting", elsewhere.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InAnUnoccupiedSystemTheAnswerSaysAcquisitionNeedsRangeThatIsNotChecked()
    {
        var result = await Ask(Commander(Pledged, Jump(null, "Unoccupied")));

        Assert.Contains("acquisition counts", result.Content, StringComparison.Ordinal);
        Assert.Contains("only in range of one of Li Yong-Rui's Fortified or Stronghold systems", result.Content, StringComparison.Ordinal);
        Assert.Contains("D47 has not checked the range", result.ShortForm, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InARivalsStrongholdTheAnswerStatesTheCarrierRule()
    {
        var result = await Ask(Commander(Pledged, Jump("Edmund Mahon", "Stronghold")));

        Assert.Contains("Against a Stronghold carrier only the carrier jobs", result.Content, StringComparison.Ordinal);
        Assert.Contains("other undermining does not", result.Content, StringComparison.Ordinal);
        Assert.Contains("Power kills", result.Content, StringComparison.Ordinal);
        Assert.DoesNotContain("Bounty hunting", result.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARowTheTableMarksUnconfirmedIsSaidAsReported()
    {
        var result = await Ask(null, ("power", "Nakato Kaine"), ("target", "AcquisitionConflict"));

        Assert.Contains("Aid missions: ", result.Content, StringComparison.Ordinal);
        Assert.Contains("Reported, not confirmed.", result.Content, StringComparison.Ordinal);
        Assert.Contains("conflict", result.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnActivityIsSaidInEachTargetItCountsIn()
    {
        var result = await Ask(Commander(Pledged), ("activity", "power-kills"));

        Assert.Contains("Acquisition: ", result.Content, StringComparison.Ordinal);
        Assert.Contains("Reinforcement: ", result.Content, StringComparison.Ordinal);
        Assert.Contains("Undermining: ", result.Content, StringComparison.Ordinal);
        Assert.Contains("Li Yong-Rui does not favour it here.", result.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithNoPledgeAndNoPowerTheAnswerAsksForAPower()
    {
        var result = await Ask(Commander(), ("target", "Reinforcement"));

        Assert.False(result.IsError);
        Assert.Contains("Name a Power", result.Content, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithNoPowerplayStateAndNoTargetTheAnswerOffersTheThreeTargets()
    {
        var result = await Ask(Commander(Pledged));

        Assert.Contains("No Power is present here", result.Content, StringComparison.Ordinal);
        Assert.Contains("acquisition, reinforcement or undermining", result.Content, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("what counts here for my power")]
    [InlineData("what can I do for my power here")]
    public void TheQuestionReachesTheToolWithoutTheModel(string said)
    {
        var lookup = Assert.IsType<NamedLookup>(NamedLookupPhrase.Read(said));

        Assert.Equal(PowerplayCapability.Id, lookup.CapabilityId);
        Assert.Equal(PowerplayCapability.ActivitiesTool, lookup.Tool);
        Assert.Empty(lookup.Arguments);
    }
}
