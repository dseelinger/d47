using System.Diagnostics;
using System.Text.Json;
using Xunit;

namespace D47.App.Tests;

/// <summary>
/// <c>tools/seal-stories.py</c> reads a story's pacing from its number of clues, as <c>StorySecret.Pacing</c> does, and refuses
/// a number that matches none, whatever length the card has.
/// </summary>
[Trait("Category", "Integration")]
public sealed class TheSealCheckPacesAStoryByItsCluesTests
{
    private const string Check = """
        import importlib.util, json, sys
        spec = importlib.util.spec_from_file_location("seal", sys.argv[1])
        seal = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(seal)
        clues = [{"speaker": "ship", "text": "A clue."}] * int(sys.argv[2])
        found = seal.faults({"clues": clues}, set(), {"format": seal.FORMAT, "length": "1-year"})
        print(json.dumps([fault for fault in found if "clues" in fault or "length" in fault]))
        """;

    private static IReadOnlyList<string> Faults(int clues)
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
        start.ArgumentList.Add(clues.ToString(System.Globalization.CultureInfo.InvariantCulture));

        using var python = Process.Start(start)!;
        var output = python.StandardOutput.ReadToEnd();
        var error = python.StandardError.ReadToEnd();
        python.WaitForExit();

        Assert.True(python.ExitCode == 0, error);
        return JsonSerializer.Deserialize<List<string>>(output)!;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(13)]
    public void ANumberOfCluesThatMatchesNoPacingIsRefused(int clues) =>
        Assert.Equal([$"{clues} clues, not one of 1, 2, 4, 5, 7, 8, 14"], Faults(clues));

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(4, 2)]
    [InlineData(5, 3)]
    [InlineData(7, 3)]
    [InlineData(8, 4)]
    [InlineData(14, 4)]
    public void TheNumberOfCluesGivesTheFinaleLines(int clues, int finale) =>
        Assert.Equal([$"0 finale lines, not {finale} for {clues} clues"], Faults(clues));
}
