using D47.Core.Audio;
using D47.Core.Listening;
using D47.Stt;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>The Cohere Nano's engine, against the library beside the build.</summary>
[Trait("Category", "Integration")]
public class CrispAsrEngineTests
{
    private static SpeechModel Nano => SpeechModels.Find(SpeechModels.CohereNanoId)!;

    /// <summary>The installed app's models, which a Debug build reads too.</summary>
    private static string Models =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "d47", "data", "models");

    [Fact]
    public async Task TheNanoTranscribesAClip()
    {
        NeedsTheProcessor();

        var path = Path.Combine(Models, Nano.FileName);

        Assert.SkipUnless(File.Exists(path), $"{Nano.FileName} is not in {Models}");

        using var transcriber = new LocalTranscriber(NullLoggerFactory.Instance);

        Assert.True(await transcriber.LoadAsync(Nano, path, useGpu: false), transcriber.Unavailable);

        var heard = await transcriber.TranscribeAsync(Spoken(), ["Lei Cheung"], TestContext.Current.CancellationToken);

        Assert.Equal(Nano.Id, heard.Model);
        Assert.Equal(1, heard.Confidence);
        Assert.Contains("voice", heard.Text, StringComparison.OrdinalIgnoreCase);

        transcriber.Unload();

        Assert.False(transcriber.IsReady);
        Assert.Null(transcriber.Model);
    }

    /// <summary>The boost measured on recorded commands (#2888, #2898).</summary>
    [Fact]
    public void TheHotwordsAreBoostedByFour() => Assert.Equal(4, CrispAsrEngine.HotwordBoost);

    /// <summary>The same library calls with a model of another backend, which is on disk for the no-speech check.</summary>
    [Fact]
    public void ASessionTakesHotwordsAndReturnsTheWords()
    {
        NeedsTheProcessor();

        var path = Path.Combine(Models, "ggml-tiny.en.bin");

        Assert.SkipUnless(File.Exists(path), $"ggml-tiny.en.bin is not in {Models}");

        var functions = new CrispAsrFunctions(CrispAsrLibrary.Load(CrispAsrLibrary.LibraryPath(AppContext.BaseDirectory)));

        using var session = CrispAsrSession.Open(functions, path, "whisper", threads: 4);

        Assert.NotNull(session);

        session.SetHotwords("Lei Cheung,Jameson Memorial", CrispAsrEngine.HotwordBoost);
        Assert.Contains("voice", session.Transcribe(Spoken().Samples), StringComparison.OrdinalIgnoreCase);

        session.SetHotwords(string.Empty, CrispAsrEngine.HotwordBoost);
        Assert.Contains("voice", session.Transcribe(Spoken().Samples), StringComparison.OrdinalIgnoreCase);
        Assert.Empty(session.Transcribe([]));
    }

    /// <summary>Word text and times for captions, read through the Whisper backend, which times every word from its token times.</summary>
    [Fact]
    public void ASessionReturnsItsSpokenWordsWithTheirTimesInTheClip()
    {
        NeedsTheProcessor();

        var path = Path.Combine(Models, "ggml-tiny.en.bin");

        Assert.SkipUnless(File.Exists(path), $"ggml-tiny.en.bin is not in {Models}");

        var functions = new CrispAsrFunctions(CrispAsrLibrary.Load(CrispAsrLibrary.LibraryPath(AppContext.BaseDirectory)));

        using var session = CrispAsrSession.Open(functions, path, "whisper", threads: 4);

        Assert.NotNull(session);

        session.EnableWordTimestamps();

        var clip = Spoken();
        var words = session.TranscribeWords(clip.Samples);
        var length = TimeSpan.FromSeconds((double)clip.Samples.Length / 16000);

        Assert.NotEmpty(words);
        Assert.Contains("voice", string.Join(' ', words.Select(word => word.Text)), StringComparison.OrdinalIgnoreCase);
        Assert.All(words, word => Assert.True(word.Start >= TimeSpan.Zero && word.End > word.Start && word.End <= length + TimeSpan.FromSeconds(1)));
        Assert.DoesNotContain(words, word => word.Text.Length == 0);
        Assert.Equal(words.OrderBy(word => word.Start), words);
        Assert.Empty(session.TranscribeWords([]));
    }

    /// <summary>ggml ends the process when its library is freed and loaded again, so neither of these frees it.</summary>
    [Fact]
    public void TheLibraryLoadsAfterTheSelfTestHasProbedIt()
    {
        NeedsTheProcessor();

        Assert.Equal(CrispAsrLibrary.Outcome.Found, CrispAsrLibrary.Probe(AppContext.BaseDirectory).Outcome);
        Assert.NotEqual(0, CrispAsrLibrary.Load(CrispAsrLibrary.LibraryPath(AppContext.BaseDirectory)));
        Assert.Equal(CrispAsrLibrary.Outcome.Found, CrispAsrLibrary.Probe(AppContext.BaseDirectory).Outcome);
    }

    [Fact]
    public async Task AFileThatIsNotAModelFailsAsAState()
    {
        NeedsTheProcessor();

        // A folder name outside every code page, as a Windows user name can be.
        var garbage = Path.Combine(TempFolders.Create("d47-stt-Ωмир"), Nano.FileName);
        await File.WriteAllTextAsync(garbage, "not a gguf model", TestContext.Current.CancellationToken);

        using var transcriber = new LocalTranscriber(NullLoggerFactory.Instance);

        Assert.False(await transcriber.LoadAsync(Nano, garbage, useGpu: false));
        Assert.False(transcriber.IsReady);
        Assert.Contains("could not be opened", transcriber.Unavailable, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AMissingModelFileSaysSo()
    {
        using var transcriber = new LocalTranscriber(NullLoggerFactory.Instance);

        Assert.False(await transcriber.LoadAsync(Nano, @"C:\nowhere\nano.gguf", useGpu: false));
        Assert.Contains("not on disk", transcriber.Unavailable, StringComparison.Ordinal);
    }

    /// <summary>The library imports Media Foundation, which a Windows N edition lacks.</summary>
    [Theory]
    [InlineData(false, true, "is missing from this install")]
    [InlineData(true, false, "Media Feature Pack")]
    [InlineData(true, true, "could not be loaded: a reason.")]
    public void ALibraryThatDoesNotLoadSaysWhy(bool onDisk, bool hasMediaFoundation, string expected) =>
        Assert.Contains(
            expected, CrispAsrLibrary.WhyNotLoaded(onDisk, hasMediaFoundation, "a reason."), StringComparison.Ordinal);

    [Fact]
    public void AnInstallWithoutTheLibrarySaysItIsMissing()
    {
        NeedsTheProcessor();

        var folder = TempFolders.Create("d47-stt-tests");
        var file = Path.Combine(folder, Nano.FileName);
        File.WriteAllText(file, "never opened");

        using var engine = new CrispAsrEngine(folder, NullLogger<CrispAsrEngine>.Instance);

        Assert.Contains("is missing from this install", engine.Load(file, Nano.Id, useGpu: false), StringComparison.Ordinal);
    }

    private static void NeedsTheProcessor() =>
        Assert.SkipUnless(SpeechModels.ProcessorRunsCrispAsr, "this processor lacks AVX2 or FMA");

    /// <summary>The Guardian voice's stand-in clip, brought from 48 kHz to the 16 kHz a recogniser takes.</summary>
    private static Utterance Spoken()
    {
        var clip = StandInVoice.Clip;
        var samples = PcmConverter.Pcm16ToFloats(clip.Pcm.Span);
        var step = clip.Format.SampleRate / 16000;

        return new Utterance([.. samples.Chunk(step).Select(chunk => chunk.Average())], 16000);
    }
}
