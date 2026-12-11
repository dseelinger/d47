using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Knowledge;

/// <summary>The Commander marks a decoded Guardian log and hears how many remain (#2826).</summary>
public sealed class ADecodedGuardianLogIsMarkedPerCommanderTests
{
    private const string FilePath = @"C:\d47-test\data\guardian-logs.json";

    private static readonly RamTahMissions Neither = default;

    private static readonly RamTahMissions RuinsLive = new(Ruins: true, Logs: false);

    private static readonly RamTahMissions LogsLive = new(Ruins: false, Logs: true);

    private static readonly RamTahMissions Both = new(Ruins: true, Logs: true);

    private static readonly GuardianLogName Culture12 = new(GuardianSiteKind.Ruin, "Culture", 12);

    private readonly MemoryFileSystem _files = new();

    [Theory]
    [InlineData("Ram Tah progress")]
    [InlineData("how many Ram Tah logs are left")]
    public void EachPhraseReachesTheProgressToolWithNoModel(string said)
    {
        var router = TestSurface.For(new MemoryInstall()).Router;

        Assert.Null(router.MatchSetting(said));
        Assert.Equal(GuardianLogsCapability.ProgressTool, router.MatchToolCommand(said)?.ToolName);
    }

    [Fact]
    public async Task MarkingALogNamesItAndCountsTheRestOfItsCategory()
    {
        var store = Store();

        var result = await Mark(store, Neither, "Culture", 12);

        Assert.False(result.IsError);
        Assert.Equal("The ruins log Culture 12 is marked decoded. 19 Culture logs remain.", result.Content);
        Assert.Equal([Culture12], store.Decoded("F1"));
    }

    [Fact]
    public async Task TheModelMayMarkALog()
    {
        var store = Store();

        var result = await Registry(store, Neither).InvokeAsync(
            GuardianLogsCapability.MarkTool,
            Arguments(("category", "culture"), ("number", "12")),
            TestContext.Current.CancellationToken,
            ToolCaller.Model);

        Assert.False(result.IsError);
        Assert.Equal([Culture12], store.Decoded("F1"));
    }

    [Fact]
    public async Task UnmarkingTakesTheMarkOff()
    {
        var store = Store();
        await Mark(store, Neither, "Culture", 12);

        var result = await Mark(store, Neither, "Culture", 12, decoded: "false");

        Assert.Equal("The ruins log Culture 12 is no longer marked decoded. 20 Culture logs remain.", result.Content);
        Assert.Empty(store.Decoded("F1"));
        Assert.Empty(Store().Decoded("F1"));
    }

    [Fact]
    public async Task ASecondMarkSaysTheLogWasAlreadyMarked()
    {
        var store = Store();
        await Mark(store, Neither, "Culture", 12);

        Assert.StartsWith("The ruins log Culture 12 is already marked decoded.", (await Mark(store, Neither, "Culture", 12)).Content, StringComparison.Ordinal);
        Assert.Single(store.Decoded("F1"));
    }

    [Fact]
    public async Task TheLastLogOfACategorySaysNoneRemain()
    {
        var result = await Mark(Store(), Neither, "Language", 24, "structures");

        Assert.Equal("The structure log Language 24 is marked decoded. No Language logs remain.", result.Content);
    }

    [Theory]
    [InlineData("Culture", 99, null, "There is no ruins log Culture 99, so nothing is marked.")]
    [InlineData("Culture", 0, null, "There is no ruins log Culture 0, so nothing is marked.")]
    [InlineData("Biology", 1, "structures", "There is no structure log Biology 1, so nothing is marked.")]
    [InlineData("Technology", 16, "structures", "There is no structure log Technology 16, so nothing is marked.")]
    public async Task ALogThatDoesNotExistIsRefused(string category, int number, string? kind, string refusal)
    {
        var store = Store();

        var result = await Mark(store, Neither, category, number, kind);

        Assert.True(result.IsError);
        Assert.Equal(refusal, result.Content);
        Assert.Empty(store.Decoded("F1"));
        Assert.Null(_files.ReadText(FilePath));
    }

    [Fact]
    public async Task ACategoryOnlyOneKindHasDecidesTheKind()
    {
        var store = Store();

        await Mark(store, RuinsLive, "Thargoid", 1);
        await Mark(store, LogsLive, "Biology", 1);

        Assert.Equal(
            [new(GuardianSiteKind.Ruin, "Biology", 1), new(GuardianSiteKind.Structure, "Thargoid", 1)],
            store.Decoded("F1").OrderBy(log => log.Kind));
    }

    [Fact]
    public async Task TheLiveMissionDecidesACategoryBothKindsHave()
    {
        var store = Store();

        await Mark(store, RuinsLive, "Technology", 12);
        Assert.Equal([new(GuardianSiteKind.Ruin, "Technology", 12)], store.Decoded("F1"));

        await Mark(store, LogsLive, "Technology", 12);
        Assert.Contains(new(GuardianSiteKind.Structure, "Technology", 12), store.Decoded("F1"));
    }

    [Theory]
    [InlineData("Language", 24, false)]
    [InlineData("Language", 5, true)]
    [InlineData("Technology", 12, false)]
    [InlineData("Technology", 12, true)]
    public async Task WithBothOrNeitherMissionLiveItAsksWhichAndMarksNothing(string category, int number, bool both)
    {
        var store = Store();

        var result = await Mark(store, both ? Both : Neither, category, number);

        Assert.Contains("Is it the ruins log or the structure log?", result.Content, StringComparison.Ordinal);
        Assert.Empty(store.Decoded("F1"));
        Assert.Null(_files.ReadText(FilePath));
    }

    [Fact]
    public async Task ANamedKindOverridesTheLiveMission()
    {
        var store = Store();

        await Mark(store, RuinsLive, "Technology", 12, "structures");

        Assert.Equal([new(GuardianSiteKind.Structure, "Technology", 12)], store.Decoded("F1"));
    }

    [Fact]
    public async Task AMarkIsReadBackAfterARestartForTheSameCommanderOnly()
    {
        await Mark(Store(), Neither, "Culture", 12);

        var reopened = Store();

        Assert.Equal([Culture12], reopened.Decoded("F1"));
        Assert.Empty(reopened.Decoded("F2"));

        await Mark(reopened, Neither, "Civil War", 6, frontierId: "F2");

        Assert.Equal([Culture12], Store().Decoded("F1"));
        Assert.Equal([new(GuardianSiteKind.Structure, "Civil War", 6)], Store().Decoded("F2"));
        Assert.Contains("Culture, 0 of 20 decoded, 20 left", (await Progress(reopened, RuinsLive, frontierId: "F2")).Spoken, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheRecordIsKeptWhenTheMissionEnds()
    {
        var store = Store();
        var live = RuinsLive;
        var registry = CapabilityRegistry.Build([GuardianLogsCapability.Create(store, () => "F1", () => live, () => null, () => null)]);

        await registry.InvokeAsync(
            GuardianLogsCapability.MarkTool, Arguments(("category", "Culture"), ("number", "12")), TestContext.Current.CancellationToken);
        live = Neither;

        var said = (await registry.InvokeAsync(
            GuardianLogsCapability.ProgressTool, ToolArguments.Empty, TestContext.Current.CancellationToken)).Spoken;

        Assert.StartsWith("Neither of Ram Tah's missions is live.", said, StringComparison.Ordinal);
        Assert.Contains("Culture, 1 of 20 decoded, 19 left", said, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ProgressCountsEachCategoryOfTheLiveMissionAndNamesThreeOfTheRest()
    {
        var store = Store();
        await Mark(store, RuinsLive, "Biology", 1);
        await Mark(store, RuinsLive, "Language", 21);

        var said = (await Progress(store, RuinsLive)).Spoken;

        Assert.Equal(
            "Ram Tah's ruins mission is live. Ruins: 2 of 101 decoded, 99 left. Biology, 1 of 19 decoded, 18 left; "
            + "Culture, 0 of 20 decoded, 20 left; History, 0 of 21 decoded, 21 left; Language, 1 of 21 decoded, 20 left; "
            + "Technology, 0 of 20 decoded, 20 left. Still to decode: Biology 2, Biology 3 and Biology 4, and 96 more.",
            said);
    }

    [Fact]
    public async Task ProgressWithNeitherOrBothLiveCountsBothKindsAndNamesNoLog()
    {
        var store = Store();
        await Mark(store, Neither, "Civil War", 6);

        foreach (var live in new[] { Neither, Both })
        {
            var said = (await Progress(store, live)).Spoken;

            Assert.Contains("Ruins: 0 of 101 decoded, 101 left.", said, StringComparison.Ordinal);
            Assert.Contains("Structures: 1 of 28 decoded, 27 left.", said, StringComparison.Ordinal);
            Assert.DoesNotContain("Still to decode", said, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task ProgressForANamedKindCountsOnlyThatKind()
    {
        var said = (await Progress(Store(), RuinsLive, "structures")).Spoken;

        Assert.StartsWith("Ram Tah's ruins mission is live. Structures: 0 of 28 decoded, 28 left.", said, StringComparison.Ordinal);
        Assert.DoesNotContain("Ruins:", said, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFileThatCannotBeReadIsNotOverwritten()
    {
        _files.WriteText(FilePath, "{ not json");

        var result = await Mark(Store(), Neither, "Culture", 12);

        Assert.True(result.IsError);
        Assert.Equal("{ not json", _files.ReadText(FilePath));
    }

    [Fact]
    public async Task WithNoCommanderNothingIsMarked()
    {
        var store = Store();

        Assert.True((await Mark(store, Neither, "Culture", 12, frontierId: string.Empty)).IsError);
        Assert.True((await Progress(store, Neither, frontierId: string.Empty)).IsError);
        Assert.Null(_files.ReadText(FilePath));
    }

    private GuardianLogStore Store()
    {
        var store = new GuardianLogStore(FilePath, _files, NullLogger<GuardianLogStore>.Instance);
        store.Load();
        return store;
    }

    private static CapabilityRegistry Registry(GuardianLogStore store, RamTahMissions live, string frontierId = "F1") =>
        CapabilityRegistry.Build([GuardianLogsCapability.Create(store, () => frontierId, () => live, () => null, () => null)]);

    private static Task<ToolResult> Mark(
        GuardianLogStore store,
        RamTahMissions live,
        string category,
        int number,
        string? kind = null,
        string? decoded = null,
        string frontierId = "F1")
    {
        var arguments = new List<(string, string)> { ("category", category), ("number", $"{number}") };

        if (kind is not null)
        {
            arguments.Add(("kind", kind));
        }

        if (decoded is not null)
        {
            arguments.Add(("decoded", decoded));
        }

        return Registry(store, live, frontierId).InvokeAsync(
            GuardianLogsCapability.MarkTool, Arguments([.. arguments]), TestContext.Current.CancellationToken);
    }

    private static Task<ToolResult> Progress(GuardianLogStore store, RamTahMissions live, string? kind = null, string frontierId = "F1") =>
        Registry(store, live, frontierId).InvokeAsync(
            GuardianLogsCapability.ProgressTool,
            kind is null ? ToolArguments.Empty : Arguments(("kind", kind)),
            TestContext.Current.CancellationToken);

    private static ToolArguments Arguments(params (string Name, string Value)[] values) =>
        new(values.ToDictionary(value => value.Name, value => value.Value, StringComparer.Ordinal));
}
