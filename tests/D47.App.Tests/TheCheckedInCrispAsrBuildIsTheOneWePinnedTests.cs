using System.Security.Cryptography;
using Xunit;

namespace D47.App.Tests;

[Trait("Category", "Gate")]
public class TheCheckedInCrispAsrBuildIsTheOneWePinnedTests
{
    // CrispASR v0.8.60, libcrispasr-windows-x86_64.tar.gz. Replaced together with NOTICE only by an issue that
    // names the version change.
    private static readonly Dictionary<string, string> Pinned = new(StringComparer.OrdinalIgnoreCase)
    {
        ["crispasr.dll"] = "5f1f964ede8e47db159b7c3a585c96374dc06350ba6fd5506b5b6366aabf1d39",
        ["ggml.dll"] = "ace3e1eabbeb3c9db407e0b03b263fe1fffe3c2982b9d28c1e98a6e5a7cbb424",
        ["ggml-base.dll"] = "c6aebd4c8998e9b380e4ef2b3f0a95334ff101b3a67d834f5b44a07394bd20e6",
        ["ggml-cpu.dll"] = "6d258d78fff3cda3bf18cc497aa76a542d3e6b879f2d7d0612f8367f6e58bd8f",
    };

    private static string Folder =>
        Path.Combine(AppSource.RepositoryRoot(), "src", "D47.Stt", "vendor", "crispasr", "win-x64");

    [Fact]
    public void EveryCheckedInDllHasTheHashWePinned()
    {
        foreach (var (name, hash) in Pinned)
        {
            var path = Path.Combine(Folder, name);

            Assert.True(File.Exists(path), $"{name} is missing from {Folder}");
            Assert.Equal(hash, Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path))));
        }
    }

    [Fact]
    public void TheFolderHoldsNoDllThatIsNotPinned()
    {
        var unpinned = Directory.EnumerateFiles(Folder, "*.dll")
            .Select(Path.GetFileName)
            .Where(name => !Pinned.ContainsKey(name!))
            .ToList();

        Assert.Empty(unpinned);
    }

    [Fact]
    public void TheLicenceFilesTravelWithTheDlls()
    {
        Assert.True(File.Exists(Path.Combine(Folder, "LICENSE")));
        Assert.True(File.Exists(Path.Combine(Folder, "THIRD_PARTY_NOTICES.txt")));
    }

    [Fact]
    public void NoticeNamesCrispAsrItsVersionAndItsThirdPartyFile()
    {
        var notice = File.ReadAllText(Path.Combine(AppSource.RepositoryRoot(), "NOTICE"));

        Assert.Contains("CrispASR", notice, StringComparison.Ordinal);
        Assert.Contains("v0.8.60", notice, StringComparison.Ordinal);
        Assert.Contains("THIRD_PARTY_NOTICES.txt", notice, StringComparison.Ordinal);
    }

    [Fact]
    public void ThePackStepStopsWhenTheCrispAsrLibraryIsMissing()
    {
        var workflow = File.ReadAllText(Path.Combine(AppSource.RepositoryRoot(), ".github", "workflows", "release.yml"));

        Assert.Contains("runtimes/crispasr/win-x64/crispasr.dll", workflow, StringComparison.Ordinal);
    }

    [Fact]
    public void TheInstallGuideListsTheFolder()
    {
        var guide = File.ReadAllText(Path.Combine(AppSource.RepositoryRoot(), "docs", "install.md"));

        Assert.Contains(@"crispasr\win-x64\", guide, StringComparison.Ordinal);
    }
}

[Trait("Category", "Integration")]
public class TheCrispAsrLibraryLoadsBesideTheBuildTests
{
    [Fact]
    public void TheShippedLibraryLoadsAndOffersTheCohereBackendOrIsSkippedForTheProcessor()
    {
        var result = D47.Stt.CrispAsrLibrary.Probe(AppContext.BaseDirectory);

        Assert.True(
            result.Outcome is D47.Stt.CrispAsrLibrary.Outcome.Found or D47.Stt.CrispAsrLibrary.Outcome.SkippedNoAvx2OrFma,
            result.Detail);
    }

    [Fact]
    public void AMissingFileHasItsOwnOutcome()
    {
        var result = D47.Stt.CrispAsrLibrary.Probe(Path.Combine(AppContext.BaseDirectory, "no-such-install"));

        Assert.Equal(D47.Stt.CrispAsrLibrary.Outcome.FileMissing, result.Outcome);
    }
}
