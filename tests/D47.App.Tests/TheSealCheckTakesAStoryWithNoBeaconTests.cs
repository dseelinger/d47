using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Xunit;

namespace D47.App.Tests;

/// <summary>
/// <c>tools/seal-stories.py</c> takes a card with no <c>beacon</c> at every number of clues, and refuses a scan line, a
/// <c>beaconTrip</c> and an ending that adds a core on one, as <c>StoryCatalog.Faults</c> does.
/// </summary>
[Trait("Category", "Integration")]
public sealed class TheSealCheckTakesAStoryWithNoBeaconTests
{
    private const string Check = """
        import importlib.util, json, sys
        spec = importlib.util.spec_from_file_location("seal", sys.argv[1])
        seal = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(seal)
        line = {"speaker": "ship", "text": "A line."}
        clues = int(sys.argv[2])
        _, finale, sheet = seal.PACINGS[clues]
        entry = {
            "id": "a", "secret": "A secret.", "end": "An end.", "beats": {beat: "A beat." for beat in sheet},
            "clues": [line] * clues, "finale": [line] * finale,
            "options": [{"id": "keep", "label": "Keep", "after": "Kept.", "add": []}],
        }
        card = {"format": seal.FORMAT, "blurb": "A blurb.", "inYourWords": "Words."}
        entry.update(json.loads(sys.argv[3]))
        card.update(json.loads(sys.argv[4]))
        print(json.dumps(seal.faults(entry, seal.persona_ids(), card)))
        """;

    private const string Scan = """{"scan": {"speaker": "ship", "text": "The data link completes."}}""";

    private static IReadOnlyList<string> Faults(int clues, string entry = "{}", string card = "{}")
    {
        var start = new ProcessStartInfo("python")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add("-I");
        start.ArgumentList.Add("-c");
        start.ArgumentList.Add(Check);
        start.ArgumentList.Add(Path.Combine(AppSource.RepositoryRoot(), "tools", "seal-stories.py"));
        start.ArgumentList.Add(clues.ToString(CultureInfo.InvariantCulture));
        start.ArgumentList.Add(entry);
        start.ArgumentList.Add(card);

        using var python = Process.Start(start)!;
        var output = python.StandardOutput.ReadToEnd();
        var error = python.StandardError.ReadToEnd();
        python.WaitForExit();

        Assert.True(python.ExitCode == 0, error);
        return JsonSerializer.Deserialize<List<string>>(output)!;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(14)]
    public void ACardWithNoBeaconHasNoFault(int clues) => Assert.Empty(Faults(clues));

    [Fact]
    public void ASpanMayTravelBeforeBreakIntoTwo() =>
        Assert.Empty(Faults(14, """{"black": [{"from": "setUp", "to": "midpoint", "toward": "Sol"}]}"""));

    [Fact]
    public void AScanLineIsRefused() =>
        Assert.Equal(["a scan line, and the card has no beacon"], Faults(1, Scan));

    [Fact]
    public void ABeaconTripIsRefused() =>
        Assert.Equal(["the card's beaconTrip is set, and the card has no beacon"], Faults(14, card: """{"beaconTrip": true}"""));

    [Fact]
    public void AnEndingThatAddsACoreIsRefused() =>
        Assert.Equal(
            ["option 1 has an add that is not empty, and the card has no beacon"],
            Faults(14, """{"options": [{"id": "keep", "label": "Keep", "after": "Kept.", "add": ["warden"]}]}"""));

    [Fact]
    public void ACardWithABeaconKeepsItsRules()
    {
        const string beacon = """{"beacon": "It calls.", "core": "warden"}""";

        Assert.Empty(Faults(1, Scan, beacon));
        Assert.Empty(Faults(14, card: beacon));
        Assert.Equal(["no scan line; a 3-chapter story opens after a narrated beacon scan"], Faults(1, card: beacon));
        Assert.Equal(["a scan line; a 19-chapter story flies to a real beacon"], Faults(14, Scan, beacon));
        Assert.Equal(["the card's core is missing, is not a Guardian core, or is the Heretic"], Faults(14, card: """{"beacon": "It calls."}"""));
    }
}
