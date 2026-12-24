using D47.Core.Configuration;
using D47.Core.Storage;
using D47.Core.Updates;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Configuration;

[Trait("Category", "Integration")]
public class VariationsMovesFromFiftyToSeventyFiveOnUpgradeTests
{
    private static readonly ReleaseVersion Shipped = new(1, 93, 6);

    private static readonly ReleaseVersion Later = new(1, 94, 0);

    private static (SettingsStore Store, MemoryInstall Install) Stored(string? lastVersion, int percent)
    {
        var install = new MemoryInstall();
        var version = lastVersion is null ? string.Empty : $"\"lastVersion\": \"{lastVersion}\",";
        install.Files.WriteText(
            install.Paths.SettingsFile,
            $$"""{ "schemaVersion": 1, {{version}} "llm": { "rewordPercent": {{percent}} } }""");

        return (new SettingsStore(install.Paths, install.Files, NullLogger<SettingsStore>.Instance), install);
    }

    [Theory]
    [InlineData("1.93.5")]
    [InlineData("1.35.3")]
    [InlineData(null)]
    public void AStoredFiftyBecomesSeventyFiveAndIsWrittenBack(string? lastVersion)
    {
        var (store, install) = Stored(lastVersion, 50);

        Assert.Equal(75, store.Load(Shipped).Llm.RewordPercent);
        Assert.Contains("\"rewordPercent\": 75", install.Files.ReadText(install.Paths.SettingsFile), StringComparison.Ordinal);
    }

    [Fact]
    public void AnUpgradeThatSkipsTheReleaseStillMovesIt()
    {
        var (store, _) = Stored("1.93.5", 50);

        Assert.Equal(75, store.Load(Later).Llm.RewordPercent);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(49)]
    [InlineData(100)]
    public void AnyOtherStoredValueIsKept(int percent)
    {
        var (store, _) = Stored("1.93.5", percent);

        Assert.Equal(percent, store.Load(Shipped).Llm.RewordPercent);
    }

    [Fact]
    public void AFiftyChosenAfterTheUpgradeIsKept()
    {
        var (store, _) = Stored("1.93.5", 50);
        var upgraded = store.Load(Shipped);
        store.Save(upgraded with { Llm = upgraded.Llm with { RewordPercent = 50 } });

        Assert.Equal(50, store.Load(Shipped).Llm.RewordPercent);
        Assert.Equal(50, store.Load(Later).Llm.RewordPercent);
    }
}
