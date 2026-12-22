using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Configuration;
using D47.Core.Listening;
using Xunit;

namespace D47.Core.Tests.Listening;

/// <summary>The model catalogue and the egress disclosure.</summary>
public class ModelChoiceTests
{
    [Fact]
    public void AFreshInstallSelectsTheDefaultForThisProcessor()
    {
        Assert.Equal(SpeechModels.DefaultFor(SpeechModels.ProcessorRunsCrispAsr), new D47Settings().Listening.Model);
        Assert.Equal(new D47Settings().Listening.Model, Row(ListeningCapability.ModelKey).DefaultDisplay);
    }

    /// <summary>A new install downloads this without being asked, so its size is stated here.</summary>
    [Theory]
    [InlineData(true, "cohere-nano", 481)]
    [InlineData(false, "base.en", 142)]
    public void TheDefaultIsTheNanoOrBaseWithoutAvx2AndFma(bool runsCrispAsr, string id, int megabytes)
    {
        var model = SpeechModels.Find(SpeechModels.DefaultFor(runsCrispAsr));

        Assert.NotNull(model);
        Assert.Equal(id, model.Id);
        Assert.Equal(megabytes, model.ApproximateMegabytes);
        Assert.True(model.EnglishOnly);
    }

 /// <summary>Every model d47 offers is English-only.</summary>
    [Fact]
    public void NoMultilingualModelIsOffered()
    {
        Assert.All(SpeechModels.All, model => Assert.True(model.EnglishOnly, $"{model.Id} is not English-only"));
    }

    /// <summary>
    /// A settings file naming a retired multilingual model runs its English twin rather than falling
    /// through to no transcription at all, which is what an unknown id means everywhere else (see
    /// <c>NothingSelectedReleasesWhateverIsLoaded</c>).
    /// </summary>
    [Theory]
    [InlineData("tiny", "tiny.en")]
    [InlineData("base", "base.en")]
    [InlineData("small", "small.en")]
    [InlineData("medium", "medium.en")]
    public void ARetiredMultilingualModelAdoptsItsEnglishTwin(string retired, string expected)
    {
        Assert.Equal(expected, SpeechModels.AdoptedId(retired));
        Assert.NotNull(SpeechModels.Find(SpeechModels.AdoptedId(retired)));

        // And the row shows what is running rather than a choice this build does not offer.
        var settings = new D47Settings { Listening = new ListeningSettings { Model = retired } };

        Assert.Equal(expected, Row(ListeningCapability.ModelKey).Binding!.Read!(settings));
    }

    /// <summary>Anything still offered, and anything unknown, is left exactly as it is.</summary>
    [Theory]
    [InlineData("small.en")]
    [InlineData(SpeechModels.NoneId)]
    [InlineData("not-a-model")]
    public void AdoptionTouchesNothingElse(string id) => Assert.Equal(id, SpeechModels.AdoptedId(id));

    [Fact]
    public void TheGpuIsOffByDefault()
    {
        // In VR the GPU is the scarce resource, and a large model there surfaces as dropped frames rather
        // than as anything resembling a speech problem.
        Assert.False(new D47Settings().Listening.UseGpu);
    }

    [Fact]
    public void NoneIsAFirstClassChoiceInTheCatalogue()
    {
        Assert.Contains(SpeechModels.NoneId, SpeechModels.Ids);
        Assert.Null(SpeechModels.Find(SpeechModels.NoneId));
        Assert.Contains("None", SpeechModels.LabelOf(SpeechModels.NoneId));
    }

    [Fact]
    public void EveryModelHasADownloadUrlOnTheDeclaredHostAndAWhisperOneAGgmlFileName()
    {
        foreach (var model in SpeechModels.All)
        {
            if (model.Runtime == SpeechRuntime.Whisper)
            {
                Assert.StartsWith("ggml-", model.FileName);
                Assert.EndsWith(".bin", model.FileName);
            }

            var url = model.DownloadUrl;

            // The host is named in exactly one place, because the egress disclosure quotes it and a second
            // literal is a way for the disclosure to be wrong.
            Assert.StartsWith($"https://{SpeechModels.Host}/", url);
            Assert.EndsWith(model.FileName, url);
        }
    }

    /// <summary>whisper.cpp names its English-only weights with a .en suffix, and a multilingual file run in English is not one.</summary>
    [Fact]
    public void AWhisperModelIsEnglishOnlyExactlyWhenItsFileIs() =>
        Assert.All(
            SpeechModels.All.Where(model => model.Runtime == SpeechRuntime.Whisper),
            model => Assert.Equal(model.FileName.EndsWith(".en.bin", StringComparison.Ordinal), model.EnglishOnly));

    /// <summary>The head of the main branch, for a model with no revision of its own.</summary>
    [Fact]
    public void AModelWithNoRevisionIsFetchedFromTheMainBranch()
    {
        var model = SpeechModels.Find("base.en")!;

        Assert.Null(model.Revision);
        Assert.Equal(
            "https://huggingface.co/api/models/ggerganov/whisper.cpp?blobs=true", model.MetadataUrl);
        Assert.Equal(
            "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-base.en.bin", model.DownloadUrl);
    }

    [Fact]
    public void AModelWithARevisionIsDescribedAndFetchedAtThatRevision()
    {
        var model = SpeechModels.Find("base.en")! with
        {
            Repository = "someone/some-model",
            Revision = "0123abcd",
            FileName = "some-model.gguf",
        };

        Assert.Equal(
            "https://huggingface.co/api/models/someone/some-model/revision/0123abcd?blobs=true", model.MetadataUrl);
        Assert.Equal(
            "https://huggingface.co/someone/some-model/resolve/0123abcd/some-model.gguf", model.DownloadUrl);
    }

    /// <summary>What the Speech model row shows for each choice, with nothing installed.</summary>
    [Theory]
    [InlineData("none", "None — do not transcribe", null)]
    [InlineData("tiny.en", "Tiny (English only) — fastest, least accurate — about 75 MB to download", "75 MB, English only, fastest")]
    [InlineData("base.en", "Base (English only) — more accurate than Tiny, slower — about 142 MB to download", "142 MB, English only, slower than Tiny")]
    [InlineData("small.en", "Small (English only) — more accurate, slower — about 466 MB to download", "466 MB, English only, slower than Base")]
    [InlineData(
        "medium.en",
        "Medium (English only) — the most accurate, and wants a GPU — about 1463 MB to download",
        "1.5 GB, English only, slower than Small")]
    public void TheSpeechModelRowSaysWhatEachChoiceCosts(string id, string label, string? consequence)
    {
        var row = Row(ListeningCapability.ModelKey);

        Assert.Contains(id, row.Choices!);
        Assert.Equal(label, row.ChoiceLabel!(id));
        Assert.Equal(consequence, row.ConsequenceFor(id));
    }

    // ---- Egress ---------------------------------------------------------------------------

    [Fact]
    public void NoModelSelectedMeansTheDownloadRowIsInactive()
    {
        // Explicitly none, which is a Commander's choice rather than the shipped default — a fresh install
        // selects the smallest model, so the row is live until that is answered.
        var chosenNone = new D47Settings
        {
            Listening = new ListeningSettings { Model = SpeechModels.NoneId },
        };

        var entry = EgressDisclosure.Entry(
            EgressDisclosure.SpeechModels, chosenNone, llmKeyPresent: false);

        Assert.False(entry.Active);
        Assert.Contains("nothing", entry.Line, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SelectingAModelLightsTheDownloadRowBeforeAnythingIsFetched()
    {
        var settings = new D47Settings
        {
            Listening = new ListeningSettings { Model = "base.en" },
        };

        var entry = EgressDisclosure.Entry(
            EgressDisclosure.SpeechModels, settings, llmKeyPresent: false);

        // Active because the setting can cause a transfer, not because one is happening.
        Assert.True(entry.Active);
        Assert.Equal(SpeechModels.Host, entry.Destination);
        Assert.Contains("downloads it from this host", entry.What);
        Assert.Contains("entirely on this machine", entry.What);

        // The row states what actually happens.
        Assert.DoesNotContain("until you agree", entry.What);
    }

    [Fact]
    public void EverySwitchableDestinationCanStillBeTurnedOffWithListeningConfigured()
    {
        // Every provider off, with listening set up: turning everything switchable off has to stay reachable
        // the moment the Commander wants to talk to d47.
        var settings = new D47Settings
        {
            Llm = new LlmSettings { Provider = Core.Conversation.LlmProviderCatalog.NoneId },
            Updates = new UpdateSettings { CheckOnStartup = false },
            Models = new ModelSettings { RefreshCatalog = false },
            Listening = new ListeningSettings { Model = SpeechModels.NoneId },

            // Every provider off means the voice one too: Edge Neural is free, not local.
            Speech = new SpeechSettings { Provider = Core.Audio.TtsProviderCatalog.NoneId },
            Books = new BookSettings { Provider = Core.Audio.TtsProviderCatalog.KokoroId },

            // And the hull art, which fetches a picture and a turntable on a press, the stock codex pictures and the
            // stock story downloads.
            Ui = new UiSettings
            {
                HullArt = false, AvatarClips = false, CodexPictures = false, StoryDownloads = false, StoryRatings = false,
            },
            Usage = new UsageSettings { Counts = false },
            WebApp = new WebAppSettings { Enabled = false },

        };

        var entries = EgressDisclosure.For(settings, llmKeyPresent: false);

        // The outside reads have no switch (#2109), so they stay active with the donation road.
        var active = entries.Where(entry => entry.Active).Select(entry => entry.Id).Order().ToList();
        string[] always =
        [
            EgressDisclosure.Donation, EgressDisclosure.RareIndex, EgressDisclosure.Books, EgressDisclosure.GalaxySearch, EgressDisclosure.ShipyardStock,
            EgressDisclosure.ColonisationPlanner, EgressDisclosure.NotablePlaces, EgressDisclosure.CommunityBiology,
            EgressDisclosure.BgsTick, EgressDisclosure.GalNet, EgressDisclosure.ServerStatus,
            EgressDisclosure.SignalIndex,

            // Sent only when the Commander asks, so the request is its only switch, as the donation's press is.
            EgressDisclosure.RegionFirstReport, EgressDisclosure.PodcastSearch,

            // With no source ticked the catalogue searches all three, so the sources have no off position.
            EgressDisclosure.ArchiveVideos, EgressDisclosure.NasaVideos, EgressDisclosure.BlenderFilms,
        ];
        Assert.Equal(always.Order(), active);
        Assert.Contains(
            $"{always.Length} of {entries.Count} destinations are active",
            EgressDisclosure.Describe(settings, false));
    }

    [Fact]
    public void EveryDisclosureIdRendersIncludingTheNewOne()
    {
        // The set is exhaustive by construction, and Entry throws on an id it does not know — so this is what
        // catches an id added to the list and nowhere else.
        foreach (var id in EgressDisclosure.Ids)
        {
            var entry = EgressDisclosure.Entry(id, new D47Settings(), llmKeyPresent: false);
            Assert.False(string.IsNullOrWhiteSpace(entry.What));
        }
    }

    // ---- The settings row -------------------------------------------------------------------

    [Fact]
    public void AnUnknownModelNameFallsBackToNoneRatherThanBeingStored()
    {
        var row = Row(ListeningCapability.ModelKey);
        var written = row.Binding!.Write!(new D47Settings(), "not-a-real-model");

        // A hand-edited settings file can contain anything, and a model id d47 cannot resolve would otherwise
        // sit there looking selected while nothing loads.
        Assert.Equal(SpeechModels.NoneId, written.Listening.Model);
    }

    [Fact]
    public void TheGpuRowDisappearsWhenNoModelIsSelected()
    {
        var row = Row(ListeningCapability.GpuKey);

        // A row that does not apply is absent rather than disabled — a greyed-out control still asserts the
        // setting exists.
        Assert.False(row.Applies(new D47Settings
        {
            Listening = new ListeningSettings { Model = SpeechModels.NoneId },
        }));
        Assert.True(row.Applies(new D47Settings
        {
            Listening = new ListeningSettings { Model = "base.en" },
        }));
    }

 /// <summary>Both costs on the row, and the fallback said out loud.</summary>
    [Fact]
    public void TheGpuRowStatesBothItsCostsAndItsFallback()
    {
        var help = Row(ListeningCapability.GpuKey).Help;

        Assert.Contains("VR", help);
        Assert.Contains("dropped frames", help);
        Assert.Contains("video memory", help);
        Assert.Contains("says so", help);
    }

    private static SettingRow Row(string key)
    {
        var install = new MemoryInstall();
        var surface = TestSurface.For(install);

        return surface.Settings.Sections
            .SelectMany(section => section.Rows)
            .Single(row => row.Key == key);
    }
}
