using D47.Core.Journal;
using Xunit;

namespace D47.Core.Tests.Journal;

public class EveryPowerplayFieldIsReadOnArrivalTests
{
    private static JournalLocation Arrive(string kind, string fields)
    {
        var line = "{\"timestamp\":\"3311-01-01T00:00:00Z\",\"event\":\"" + kind + "\",\"StarSystem\":\"Deciat\"" + fields + "}";
        Assert.True(JournalEvent.TryParse(line, Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, out var e));
        return JournalLocation.Unknown.Apply(e!);
    }

    [Theory]
    [InlineData("FSDJump")]
    [InlineData("Location")]
    public void ControlledSystemFieldsAreStoredAsWritten(string kind)
    {
        var at = Arrive(kind, ",\"ControllingPower\":\"Edmund Mahon\",\"Powers\":[\"Aisling Duval\",\"Edmund Mahon\"],\"PowerplayStateControlProgress\":1.35");

        Assert.Equal(["Aisling Duval", "Edmund Mahon"], at.Powers);
        Assert.Equal(1.35, at.PowerplayStateControlProgress);
        Assert.Empty(at.PowerplayConflictProgress);
    }

    [Theory]
    [InlineData("FSDJump")]
    [InlineData("Location")]
    public void UnoccupiedSystemKeepsOneConflictProgressPerPower(string kind)
    {
        var at = Arrive(kind, ",\"Powers\":[\"A\",\"B\"],\"PowerplayConflictProgress\":[{\"Power\":\"A\",\"ConflictProgress\":0.4},{\"Power\":\"B\",\"ConflictProgress\":-0.2}]");

        Assert.Equal([new PowerConflictProgress("A", 0.4), new PowerConflictProgress("B", -0.2)], at.PowerplayConflictProgress);
        Assert.Null(at.PowerplayStateControlProgress);
    }

    [Theory]
    [InlineData("FSDJump")]
    [InlineData("Location")]
    public void AnEventWithoutThemLeavesTheListsEmptyAndTheNumberNull(string kind)
    {
        var at = Arrive(kind, "");

        Assert.Empty(at.Powers);
        Assert.Empty(at.PowerplayConflictProgress);
        Assert.Null(at.PowerplayStateControlProgress);
    }
}
