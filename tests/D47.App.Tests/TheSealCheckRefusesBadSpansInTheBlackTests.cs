using System.Diagnostics;
using System.Text.Json;
using Xunit;

namespace D47.App.Tests;

/// <summary>
/// <c>tools/seal-stories.py</c> refuses a span in the black that names a beat off the pacing's sheet, ends at or before it
/// starts, overlaps another, or has a <c>toward</c> the app cannot place, as <c>StoryCatalog.Faults</c> does (#1737).
/// </summary>
[Trait("Category", "Integration")]
public sealed class TheSealCheckRefusesBadSpansInTheBlackTests
{
    private const string Check = """
        import importlib.util, json, sys
        spec = importlib.util.spec_from_file_location("seal", sys.argv[1])
        seal = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(seal)
        black = json.loads(sys.argv[2])
        print(json.dumps(seal.black_fault({"black": black}, seal.PACINGS[14][2], 14)))
        """;

    private static IReadOnlyList<string> Faults(string black)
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
        start.ArgumentList.Add(black);

        using var python = Process.Start(start)!;
        var output = python.StandardOutput.ReadToEnd();
        var error = python.StandardError.ReadToEnd();
        python.WaitForExit();

        Assert.True(python.ExitCode == 0, error);
        return JsonSerializer.Deserialize<List<string>>(output)!;
    }

    [Theory]
    [InlineData("""[{"from": null, "to": null}]""")]
    [InlineData("""[{"from": "catalyst", "to": "midpoint"}, {"from": "midpoint", "to": null}]""")]
    [InlineData("[]")]
    public void SpansOnTheSheetInOrderHaveNoFault(string black) =>
        Assert.Empty(Faults(black));

    [Theory]
    [InlineData("""[{"from": "climax", "to": "midpoint"}]""", "black span 1 has from 'climax', not a beat of a 19-chapter story")]
    [InlineData("""[{"from": "midpoint", "to": "catalyst"}]""", "black span 1 ends at or before the beat it starts at")]
    [InlineData("""[{"from": "midpoint", "to": "midpoint"}]""", "black span 1 ends at or before the beat it starts at")]
    [InlineData("""[{"from": "catalyst", "to": "midpoint"}, {"from": "bStory", "to": "allIsLost"}]""", "black span 2 overlaps black span 1")]
    [InlineData("""[{"from": null, "to": null}, {"from": "midpoint", "to": "allIsLost"}]""", "black span 2 overlaps black span 1")]
    public void ABadSpanIsRefused(string black, string fault) =>
        Assert.Contains(fault, Faults(black));

    [Theory]
    [InlineData("\"Colonia\"")]
    [InlineData("\"sagittarius a*\"")]
    [InlineData("""{"system": "Beagle Point"}""")]
    [InlineData("""{"system": "Maia", "position": [-81.78125, -149.4375, -343.375]}""")]
    [InlineData("""["Colonia", {"system": "Maia", "address": 1234, "position": [-81.78125, -149.4375, -343.375]}, {"system": "Sol", "address": null, "position": null}]""")]
    public void ATowardMayBeANameAnObjectOrAListOfBoth(string toward) =>
        Assert.Empty(Faults(Toward("breakIntoTwo", "allIsLost", toward)));

    [Theory]
    [InlineData("\"Maia\"", "black span 1 has toward 'Maia', which is not one of Sol, Colonia, Sagittarius A*, Beagle Point")]
    [InlineData("""[]""", "black span 1 has toward with an empty list")]
    [InlineData("""["Sol", ""]""", "black span 1 stop 2 has toward with no system name")]
    [InlineData("""["Sol", {"position": [1, 2, 3]}]""", "black span 1 stop 2 has toward with no system name")]
    [InlineData("""{"system": " ", "position": [1, 2, 3]}""", "black span 1 has toward with no system name")]
    [InlineData("""["Sol", {"system": "Maia", "position": [1, 2]}]""", "black span 1 stop 2 has toward with the position [1, 2], not three numbers")]
    [InlineData("""{"system": "Maia", "position": [1, 2, "3"]}""", "black span 1 has toward with the position [1, 2, '3'], not three numbers")]
    [InlineData("""["Sol", "Maia"]""", "black span 1 stop 2 has toward 'Maia', which is not one of Sol, Colonia, Sagittarius A*, Beagle Point")]
    [InlineData("""[{"system": "Maia", "address": 1234}]""", "black span 1 stop 1 has toward 'Maia', which is not one of Sol, Colonia, Sagittarius A*, Beagle Point")]
    [InlineData("""["Sol", 7]""", "black span 1 stop 2 has toward 7, which is neither a system name nor an object")]
    [InlineData("""["Sol", ["Colonia"]]""", "black span 1 stop 2 has toward ['Colonia'], which is neither a system name nor an object")]
    [InlineData("""["Sol", {"system": "Colonia", "name": "x"}]""", "black span 1 stop 2 has toward with the unknown field 'name'")]
    [InlineData("""["Sol", {"system": "Colonia", "address": 1.5}]""", "black span 1 stop 2 has toward with the address 1.5, not a whole number")]
    [InlineData("""{"system": "Colonia", "address": "1234"}""", "black span 1 has toward with the address '1234', not a whole number")]
    public void ABadTowardIsRefusedByItsSpanAndStop(string toward, string fault) =>
        Assert.Equal([fault], Faults(Toward("breakIntoTwo", "allIsLost", toward)));

    [Theory]
    [InlineData("allIsLost", null, "black span 1 has toward on a span that reaches the finale, which has its own destination")]
    [InlineData("catalyst", "allIsLost", "black span 1 has toward on a span that starts before breakIntoTwo, in a 19-chapter story that flies to a real beacon")]
    public void AListOfStopsIsHeldToTheSpanRulesOnce(string from, string? to, string fault) =>
        Assert.Equal([fault], Faults(Toward(from, to, """["Colonia", "Sol"]""")));

    private static string Toward(string from, string? to, string toward) =>
        $$"""[{"from": "{{from}}", "to": {{JsonSerializer.Serialize(to)}}, "toward": {{toward}}}]""";
}
