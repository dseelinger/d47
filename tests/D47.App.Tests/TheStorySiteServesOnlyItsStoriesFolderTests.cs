using System.Diagnostics;
using Xunit;

namespace D47.App.Tests;

/// <summary>Runs the Python tests of <c>tools/story-site</c>, the site a stock story is put together on.</summary>
[Trait("Category", "Integration")]
public sealed class TheStorySiteServesOnlyItsStoriesFolderTests
{
    [Fact]
    public async Task EveryTestOfTheSitePasses()
    {
        var site = Path.Combine(AppSource.RepositoryRoot(), "tools", "story-site");
        var start = new ProcessStartInfo("python")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        foreach (var argument in new[] { "-I", "-B", "-m", "unittest", "discover", "-s", Path.Combine(site, "tests"), "-t", site })
        {
            start.ArgumentList.Add(argument);
        }

        using var python = Process.Start(start)!;
        var output = python.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var error = await python.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);

        await output;
        await python.WaitForExitAsync(TestContext.Current.CancellationToken);

        Assert.True(python.ExitCode == 0, error);
        Assert.DoesNotContain("Ran 0 tests", error, StringComparison.Ordinal);
    }
}
