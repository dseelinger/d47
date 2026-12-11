using D47.Core.Journal;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Journal;

public sealed class MeritsAreRecordedBySystemTests
{
    private static readonly DateTimeOffset CycleStart = DateTimeOffset.Parse("2026-10-01T07:00:00Z");

    private const string Login = """{"timestamp":"2026-09-28T10:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}""";

    private const string Pledge = """{"timestamp":"2026-09-28T10:00:00Z","event":"Powerplay","Power":"Li Yong-Rui","Rank":8,"Merits":44000}""";

    private static string Jump(string at, string system, long address) =>
        $$"""{"timestamp":"{{at}}","event":"FSDJump","StarSystem":"{{system}}","SystemAddress":{{address}}}""";

    private static string Merits(string at, int gained) =>
        $$"""{"timestamp":"{{at}}","event":"PowerplayMerits","Power":"Li Yong-Rui","MeritsGained":{{gained}},"TotalMerits":45000}""";

    private static JournalEvent Event(string json)
    {
        Assert.True(JournalEvent.TryParse(json, NullLogger.Instance, out var parsed));
        return parsed!;
    }

    private static PowerplayCycleMerits Live(params string[] lines)
    {
        var store = new GameStateStore();

        foreach (var line in new[] { Login, Pledge }.Concat(lines))
        {
            store.Apply(Event(line));
        }

        return store.Active!.CycleMerits;
    }

    [Fact]
    public void AGainRecordsTheSystemTheCommanderWasIn()
    {
        var merits = Live(Jump("2026-10-02T10:00:00Z", "Sol", 10477373803), Merits("2026-10-02T10:05:00Z", 40));

        var gain = Assert.Single(merits.Gains);
        Assert.Equal("Sol", gain.System);
        Assert.Equal(10477373803, gain.SystemAddress);
    }

    [Fact]
    public void AGainWithNoLocationKnownRecordsNoneAndStillCounts()
    {
        var merits = Live(Merits("2026-10-02T10:05:00Z", 40));

        var gain = Assert.Single(merits.Gains);
        Assert.Null(gain.System);
        Assert.Null(gain.SystemAddress);
        Assert.Equal(40, merits.Since(CycleStart));
        Assert.Equal(0, merits.EarnedInSince(10477373803, CycleStart));
    }

    [Fact]
    public void MeritsEarnedInOneSystemAreMatchedByAddressAndCycleStart()
    {
        var merits = Live(
            Jump("2026-09-30T10:00:00Z", "Sol", 1),
            Merits("2026-09-30T10:05:00Z", 500),
            Merits("2026-10-02T10:05:00Z", 40),
            Jump("2026-10-02T11:00:00Z", "Alioth", 2),
            Merits("2026-10-02T11:05:00Z", 70),
            Jump("2026-10-03T11:00:00Z", "Sol", 1),
            Merits("2026-10-03T11:05:00Z", 9));

        Assert.Equal(49, merits.EarnedInSince(1, CycleStart));
        Assert.Equal(70, merits.EarnedInSince(2, CycleStart));
        Assert.Equal(119, merits.Since(CycleStart));
    }

    [Fact]
    public void TheBackfillRecordsTheSystemOfEachGainItRecovers()
    {
        var files = new MemoryFileSystem();
        var journal = Path.Combine("C:/d47-test/journals", "Journal.2026-10-02T100000.01.log");
        files.WriteLines(journal, [
            Login,
            Pledge,
            Jump("2026-10-02T10:00:00Z", "Sol", 1),
            Merits("2026-10-02T10:05:00Z", 40),
            Jump("2026-10-02T11:00:00Z", "Alioth", 2),
            Merits("2026-10-02T11:05:00Z", 70)]);

        var walked = PowerplayCycleBackfill.FromHistory(files, [journal], NullLogger.Instance, TestContext.Current.CancellationToken)["F1"];

        Assert.Equal(40, walked.EarnedInSince(1, CycleStart));
        Assert.Equal(70, walked.EarnedInSince(2, CycleStart));
        Assert.Equal("Alioth", walked.Gains[1].System);
    }

    [Fact]
    public void AGainInBothTheRecoveredAndTheLiveRecordCountsOnce()
    {
        var recovered = PowerplayCycleMerits.None with
        {
            Power = "Li Yong-Rui",
            Gains = [new MeritGain(DateTimeOffset.Parse("2026-10-02T10:05:00Z"), 40, "Sol", 1)],
        };

        var live = Live(Jump("2026-10-02T10:00:00Z", "Sol", 1), Merits("2026-10-02T10:05:00Z", 40), Merits("2026-10-02T12:00:00Z", 5));
        var combined = recovered.With(live);

        Assert.Equal(45, combined.Since(CycleStart));
        Assert.Equal(45, combined.EarnedInSince(1, CycleStart));
    }
}
