using D47.Core.Storage;
using D47.Core.Adventures;
using D47.Core.Audio;
using D47.Core.Messages;
using D47.Core.Stories;
using D47.Core.Tests.Adventures;
using D47.Core.Tests.Conversation;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>A beat holds up to three lines, each with its own speaker (#867).</summary>
public sealed class ABeatCanCarryACastLineAndANarratorLineTests
{
    private readonly string _folder = Path.Combine(MemoryInstall.FakeRoot, "d47-beat-lines", Guid.NewGuid().ToString("N"));

    private readonly MemoryFileSystem _files = new();

    [Fact]
    public void AFileWrittenWithOneLineAndSpeakerPerBeatStillLoads()
    {
        var path = Path.Combine(_folder, "adventures.json");
        _files.WriteText(path, """
            {"commanders": [{"frontierId": "F1", "adventures": [{"key": "old", "name": "Old", "beats": [
              {"title": "Yard Paint", "trigger": {"kind": "arrive", "reason": "Someone there knows about the burst.", "systemAddress": 10477373803}, "line": "Anyone. Please.", "speaker": "caller"}
            ]}]}]}
            """);

        var store = new AdventureStore(path, _files, NullLogger<AdventureStore>.Instance);
        store.Poll();

        var beat = Assert.Single(Assert.Single(store.For("F1")).Beats);
        Assert.Equal([new AdventureLine { Text = "Anyone. Please.", Speaker = "caller" }], beat.Lines);
    }

    [Fact]
    public void ABeatWithMoreThanThreeLinesIsRefused()
    {
        var line = new AdventureLine { Text = "A line." };
        var adventure = new Adventure
        {
            Key = "four",
            Name = "Four",
            Beats = [new AdventureBeat { Title = "Too many", Trigger = new AdventureTrigger { Kind = TriggerKind.Arrive, SystemAddress = 1 }, Lines = [line, line, line, line] }],
        };

        Assert.Contains(AdventureValidation.Problems(adventure), problem => problem.Contains("4 lines; at most 3", StringComparison.Ordinal));
    }
}
