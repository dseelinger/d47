using D47.Core.Configuration;
using D47.Core.Listening;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Listening;

/// <summary>A default for new installs changes no install that already has a speech model.</summary>
public class AnInstallKeepsTheSpeechModelItHasTests
{
    private readonly MemoryInstall _install = new();

    private ListeningSettings Load() =>
        new SettingsStore(_install.Paths, _install.Files, NullLogger<SettingsStore>.Instance).Load().Listening;

    private void PutBaseOnDisk() =>
        _install.Files.WriteText(Path.Combine(_install.Paths.Data, "models", "ggml-base.en.bin"), "a model");

    [Fact]
    public void ASettingsFileNamingBaseStillReadsAsBaseAndDownloadsNothing()
    {
        _install.Files.WriteText(
            _install.Paths.SettingsFile, """{ "schemaVersion": 1, "listening": { "model": "base.en" } }""");

        var listening = Load();
        var plan = ListeningWiring.PlanModel(listening, new FakeModelStore("base.en"));

        Assert.Equal("base.en", listening.Model);
        Assert.Equal(SpeechModelAction.Load, plan.Action);
        Assert.Equal("base.en", plan.Model?.Id);
    }

    [Fact]
    public void AnInstallThatNeverSavedASettingKeepsTheBaseItDownloaded()
    {
        PutBaseOnDisk();

        var listening = Load();

        Assert.Equal("base.en", listening.Model);
        Assert.Equal(SpeechModelAction.Load, ListeningWiring.PlanModel(listening, new FakeModelStore("base.en")).Action);
    }

    /// <summary>The host runs on these when the settings file cannot be read.</summary>
    [Fact]
    public void AnUnreadableSettingsFileKeepsTheBaseOnDisk()
    {
        PutBaseOnDisk();
        _install.Files.WriteText(_install.Paths.SettingsFile, "{ not json");

        var store = new SettingsStore(_install.Paths, _install.Files, NullLogger<SettingsStore>.Instance);

        Assert.Throws<SettingsLoadException>(() => store.Load());
        Assert.Equal("base.en", store.Defaults().Listening.Model);
    }

    [Fact]
    public void AnEmptyInstallTakesTheDefault() => Assert.Equal(SpeechModels.DefaultId, Load().Model);
}
