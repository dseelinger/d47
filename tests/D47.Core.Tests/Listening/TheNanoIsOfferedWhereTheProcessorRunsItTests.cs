using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Configuration;
using D47.Core.Input;
using D47.Core.Journal;
using D47.Core.Listening;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Listening;

/// <summary>The Cohere Nano entry: what it costs, where it is offered, what it is given and that it runs on the CPU.</summary>
public class TheNanoIsOfferedWhereTheProcessorRunsItTests
{
    private static SpeechModel Nano => SpeechModels.Find(SpeechModels.CohereNanoId)!;

    private static D47Settings With(string model, bool gpu = false) =>
        new() { Listening = new ListeningSettings { Model = model, UseGpu = gpu } };

    [Fact]
    public void ItsFileIsTakenAtThePinnedRevision() =>
        Assert.Equal(
            "https://huggingface.co/cstr/cohere-transcribe-2.0-nano-GGUF/resolve/"
            + "e6ea048e799a67d0d41085ccb48d72f34a6aaecb/cohere-transcribe-2-nano-q8_0.gguf",
            Nano.DownloadUrl);

    [Fact]
    public void ItIsOfferedWithAvx2AndFma()
    {
        Assert.Equal(
            ["none", "tiny.en", "base.en", "small.en", "medium.en", "cohere-nano"], SpeechModels.IdsFor(runsCrispAsr: true));
        Assert.Equal("cohere-nano", SpeechModels.AdoptedId("cohere-nano", runsCrispAsr: true));
    }

    [Fact]
    public void WithoutThemItIsNotOfferedAndAStoredChoiceIsReadAsBase()
    {
        Assert.Equal(["none", "tiny.en", "base.en", "small.en", "medium.en"], SpeechModels.IdsFor(runsCrispAsr: false));
        Assert.Equal("base.en", SpeechModels.AdoptedId("cohere-nano", runsCrispAsr: false));
    }

    [Theory]
    [InlineData("small.en", "small.en")]
    [InlineData("medium", "medium.en")]
    [InlineData("none", "none")]
    [InlineData(null, null)]
    public void WithoutThemEveryOtherStoredChoiceIsReadAsBefore(string? stored, string? expected) =>
        Assert.Equal(expected, SpeechModels.AdoptedId(stored, runsCrispAsr: false));

    [Fact]
    public void TheRowSaysWhatItCosts()
    {
        var row = Row(ListeningCapability.ModelKey);

        Assert.Equal(
            "Cohere Nano (English only) — the usual choice, fast, no GPU needed — about 481 MB to download",
            row.ChoiceLabel!(SpeechModels.CohereNanoId));
        Assert.Equal("481 MB, English only, faster than Base", row.ConsequenceFor(SpeechModels.CohereNanoId));
        Assert.Equal("Download 481 MB and use it", row.ConfirmLabel!(SpeechModels.CohereNanoId));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ThePlanNeverAsksForTheGpu(bool onDisk)
    {
        Assert.SkipUnless(SpeechModels.ProcessorRunsCrispAsr, "this processor lacks AVX2 or FMA, so the plan is for base.en");

        var plan = ListeningWiring.PlanModel(
            With(SpeechModels.CohereNanoId, gpu: true).Listening,
            new FakeModelStore(onDisk ? [SpeechModels.CohereNanoId] : []));

        Assert.Equal(onDisk ? SpeechModelAction.Load : SpeechModelAction.Fetch, plan.Action);
        Assert.Equal(SpeechModels.CohereNanoId, plan.Model?.Id);
        Assert.False(plan.UseGpu);
    }

    [Fact]
    public void TheGpuRowIsAbsentWithItSelected() =>
        Assert.Equal(
            !SpeechModels.ProcessorRunsCrispAsr,
            Row(ListeningCapability.GpuKey).Applies(With(SpeechModels.CohereNanoId)));

    [Fact]
    public void TheDisclosureNamesTheModelThatRunsAndItsHost()
    {
        var entry = EgressDisclosure.Entry(
            EgressDisclosure.SpeechModels, With(SpeechModels.CohereNanoId), llmKeyPresent: false);

        Assert.True(entry.Active);
        Assert.Equal("huggingface.co", entry.Destination);
        Assert.Contains(
            SpeechModels.ProcessorRunsCrispAsr ? "The cohere-nano speech model" : "The base.en speech model",
            entry.What,
            StringComparison.Ordinal);
    }

    // ---- Captions, written by the selected model ------------------------------------------------

    [Fact]
    public void CaptionsAreWrittenWithTheSelectedModelWhenItIsOnDisk()
    {
        Assert.SkipUnless(SpeechModels.ProcessorRunsCrispAsr, "this processor lacks AVX2 or FMA, so base.en is selected");

        Assert.Equal(
            SpeechModels.CohereNanoId,
            SpeechModels.ForCaptions(SpeechModels.CohereNanoId, new FakeModelStore("small.en", "cohere-nano"))?.Id);
        Assert.Null(SpeechModels.ForCaptions(SpeechModels.CohereNanoId, new FakeModelStore("small.en")));
        Assert.Equal("base.en", SpeechModels.ForCaptions("base.en", new FakeModelStore("base.en", "medium.en"))?.Id);
        Assert.Null(SpeechModels.ForCaptions("base.en", new FakeModelStore("medium.en")));
        Assert.Null(SpeechModels.ForCaptions(SpeechModels.NoneId, new FakeModelStore("medium.en")));
    }

    // ---- The names ------------------------------------------------------------------------------

    [Fact]
    public void TheHotwordsAreTheNamesWithoutTheCommands()
    {
        var names = ProperNouns.From(Docked(), shipAi: ["Cora"], speakers: ["Ellis Marlow"], commands: false);

        Assert.False(Nano.TakesCommandNames);
        Assert.Equal(["Cora", "Ellis Marlow", "Shinrarta Dezhra", "Jameson Memorial"], names.Take(4));
        Assert.Contains("Lei Cheung", names);
        Assert.Empty(names.Intersect(GameActions.All.SelectMany(action => action.Names), StringComparer.OrdinalIgnoreCase));
        Assert.StartsWith(
            "Cora,Ellis Marlow,Shinrarta Dezhra,Jameson Memorial,", ProperNouns.Hotwords(names), StringComparison.Ordinal);
    }

    [Fact]
    public void OnlyTheWhisperModelsWaitForTheNoSpeechProbe()
    {
        Assert.False(Nano.NeedsNoSpeechProbe);
        Assert.All(SpeechModels.All.Where(model => model.Runtime == SpeechRuntime.Whisper), model => Assert.True(model.NeedsNoSpeechProbe));
    }

    /// <summary>The list has no 448-character cut, so every name is in it.</summary>
    [Fact]
    public void ALongListKeepsEveryName()
    {
        var names = Enumerable.Range(0, 200).Select(index => $"Synthetic System {index}").ToList();

        Assert.Equal(names, ProperNouns.Hotwords(names).Split(','));
    }

    [Theory]
    [InlineData("Cutter, the Second", "Cutter the Second")]
    [InlineData("Ace^4", "Ace 4")]
    [InlineData("Ace^nan", "Ace nan")]
    [InlineData("^Ace^", "Ace")]
    [InlineData("Ace\tof\nSpades", "Ace of Spades")]
    public void ANameWithASeparatorInItStaysOneHotwordWithNoWeight(string name, string expected) =>
        Assert.Equal($"Sol,{expected},Lei Cheung", ProperNouns.Hotwords(["Sol", name, "Lei Cheung"]));

    [Fact]
    public void ANameWithNothingLeftIsDropped()
    {
        Assert.Equal("Sol", ProperNouns.Hotwords([",", "^", "  ", "Sol"]));
        Assert.Empty(ProperNouns.Hotwords([]));
    }

    private static CommanderGameState Docked()
    {
        var store = new GameStateStore();

        foreach (var line in new[]
                 {
                     """{"timestamp":"3311-01-01T00:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}""",
                     """{"timestamp":"3311-01-01T00:01:00Z","event":"Docked","StarSystem":"Shinrarta Dezhra","StationName":"Jameson Memorial"}""",
                 })
        {
            Assert.True(JournalEvent.TryParse(line, NullLogger.Instance, out var parsed));
            store.Apply(parsed!);
        }

        return store.Active!;
    }

    private static SettingRow Row(string key) =>
        TestSurface.For(new MemoryInstall()).Settings.Sections
            .SelectMany(section => section.Rows)
            .Single(row => row.Key == key);
}
