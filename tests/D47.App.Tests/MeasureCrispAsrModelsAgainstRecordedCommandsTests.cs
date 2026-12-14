using System.Globalization;
using D47.Stt;
using Xunit;

namespace D47.App.Tests;

/// <summary>Offline figures for GGUF speech models run by a CrispASR executable, over the #1451 corpus (#2888).</summary>
public class MeasureCrispAsrModelsAgainstRecordedCommandsTests
{
    private static string? Variable(string name) => Environment.GetEnvironmentVariable(name);

    [Trait("Category", "Integration")]
    [Fact]
    public async Task TheModelsAreMeasuredOverTheCorpus()
    {
        var executable = Variable("D47_STT_CRISPASR");

        Assert.SkipUnless(
            Variable("D47_STT_COMPARE") == "1" && !string.IsNullOrWhiteSpace(executable),
            "set D47_STT_COMPARE=1 and D47_STT_CRISPASR to a crispasr.exe to measure the models");

        var corpus = Variable("D47_STT_CORPUS");
        var models = Variable("D47_STT_MODELS");
        var output = Variable("D47_STT_OUT");
        var gguf = Variable("D47_STT_GGUF");

        Assert.False(string.IsNullOrWhiteSpace(corpus), "D47_STT_CORPUS names the corpus folder");
        Assert.False(string.IsNullOrWhiteSpace(models), "D47_STT_MODELS names the folder of GGUF files");
        Assert.False(string.IsNullOrWhiteSpace(output), "D47_STT_OUT names the results folder");
        Assert.False(string.IsNullOrWhiteSpace(gguf), "D47_STT_GGUF lists the GGUF files, without the extension");

        const StringSplitOptions Split = StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries;

        var results = await CrispAsrComparison.RunAsync(
            corpus,
            executable!,
            Variable("D47_STT_BACKEND") ?? "cohere_v2",
            models,
            gguf.Split(',', Split),
            int.TryParse(Variable("D47_STT_CPU_SAMPLE"), out var sample) ? sample : 50,
            int.TryParse(Variable("D47_STT_THREADS"), out var threads)
                ? threads
                : WhisperTranscriber.ThreadsFor(Environment.ProcessorCount),
            output,
            TestContext.Current.CancellationToken,
            Variable("D47_STT_DEVICES")?.Split(',', Split),
            double.TryParse(Variable("D47_STT_HOTWORDS_BOOST"), CultureInfo.InvariantCulture, out var boost) ? boost : null);

        Assert.NotEmpty(results);
    }

    [Fact]
    public void EachClipsTimeIsReadFromTheLogInOrder() =>
        Assert.Equal(
            [0.19, 0.73],
            CrispAsrComparison.Elapsed(
                """
                crispasr: audio: 140160 samples (8.8 s) @ 16000 Hz, 4 threads
                crispasr: transcribed 8.8s audio in 0.19s (45.9x realtime)
                crispasr: audio: 69120 samples (4.3 s) @ 16000 Hz, 4 threads
                crispasr: transcribed 4.3s audio in 0.73s (5.9x realtime)
                """));

    [Fact]
    public void ATranscriptIsItsSegmentsJoined() =>
        Assert.Equal(
            "Plot a course to Sol. Then dock.",
            CrispAsrComparison.Transcript(
                """
                { "crispasr": { "backend": "cohere_v2" },
                  "transcription": [ { "text": " Plot a course to Sol." }, { "text": "Then dock. " } ] }
                """));
}
