using System.Diagnostics;
using System.Text.Json;
using D47.Core.Stories;
using Xunit;

namespace D47.App.Tests;

/// <summary><c>tools/seal-stories.py</c> refuses a card whose <c>format</c> is not <see cref="Story.CurrentFormat"/>.</summary>
[Trait("Category", "Integration")]
public sealed class TheSealCheckRequiresTheCurrentFormatTests
{
    private const string Check = """
        import importlib.util, json, sys
        spec = importlib.util.spec_from_file_location("seal", sys.argv[1])
        seal = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(seal)
        found = seal.faults({}, set(), json.loads(sys.argv[2]))
        print(json.dumps([fault for fault in found if "format" in fault]))
        """;

    private static IReadOnlyList<string> Faults(string card)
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
        start.ArgumentList.Add(card);

        using var python = Process.Start(start)!;
        var output = python.StandardOutput.ReadToEnd();
        var error = python.StandardError.ReadToEnd();
        python.WaitForExit();

        Assert.True(python.ExitCode == 0, error);
        return JsonSerializer.Deserialize<List<string>>(output)!;
    }

    [Fact]
    public void ACardInTheCurrentFormatHasNoFault() =>
        Assert.Empty(Faults($$"""{"format": {{Story.CurrentFormat}}}"""));

    [Theory]
    [InlineData("{}", "the card's format is None, not 3")]
    [InlineData("""{"format": 2}""", "the card's format is 2, not 3")]
    [InlineData("""{"format": "3"}""", "the card's format is '3', not 3")]
    public void AnyOtherCardIsRefused(string card, string fault) =>
        Assert.Equal([fault], Faults(card));
}
