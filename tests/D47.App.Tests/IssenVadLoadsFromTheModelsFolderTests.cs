using D47.Core.Audio;
using D47.Core.Listening;
using D47.Stt;
using Xunit;

namespace D47.App.Tests;

/// <summary>ISSEN VAD, loaded from the installed app's models folder when it is there.</summary>
[Trait("Category", "Integration")]
public class IssenVadLoadsFromTheModelsFolderTests
{
    /// <summary>The installed app's models, which a Debug build reads too.</summary>
    private static string Models =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "d47", "data", "models");

    private static string ModelPath()
    {
        var path = Path.Combine(Models, SpeechModels.VoiceDetector.FileName);

        Assert.SkipUnless(File.Exists(path), $"{SpeechModels.VoiceDetector.FileName} is not in {Models}");

        return path;
    }

    [Fact]
    public void TwoSecondsOfSilenceIsNotSpeech()
    {
        using var model = new IssenVadModel(ModelPath());

        var frame = new float[IssenVadModel.FrameSamples];
        var frames = 2 * IssenVadModel.SampleRate / IssenVadModel.FrameSamples;
        var highest = 0f;

        for (var i = 0; i < frames; i++)
        {
            highest = MathF.Max(highest, model.Next(frame));
        }

        Assert.True(highest < 0.05f, $"Silence read {highest:0.###}");
    }

    [Fact]
    public void ItCarriesTheFourteenStateInputs()
    {
        using var model = new IssenVadModel(ModelPath());

        Assert.Equal(
            [
                "frontend", "mixer_tail",
                "m0_conv", "m0_ssm", "m1_conv", "m1_ssm", "m2_conv", "m2_ssm",
                "a3_k", "a3_v", "a3_off",
                "vad_k", "vad_v", "vad_off",
            ],
            model.StateInputs);
    }

    [Fact]
    public void TheDetectorStaysClosedOnSilence()
    {
        using var detector = new IssenVoiceDetector(ModelPath(), IssenVadModel.SampleRate);

        var verdicts = Enumerable.Range(0, 100).Select(_ => detector.Write(new float[320])).ToList();

        Assert.All(verdicts, verdict => Assert.Equal(VoiceActivity.Unchanged, verdict));
    }

    [Fact]
    public void TheDetectorOpensOnASpokenClipAndClosesAfterIt()
    {
        using var detector = new IssenVoiceDetector(ModelPath(), IssenVadModel.SampleRate);

        var clip = StandInVoice.Clip;
        var step = clip.Format.SampleRate / IssenVadModel.SampleRate;
        float[] spoken = [.. PcmConverter.Pcm16ToFloats(clip.Pcm.Span).Chunk(step).Select(chunk => chunk.Average())];

        var verdicts = new List<VoiceActivity>();

        foreach (var buffer in spoken.Concat(new float[IssenVadModel.SampleRate * 2]).Chunk(320))
        {
            verdicts.Add(detector.Write(buffer));
        }

        Assert.Equal(
            [VoiceActivity.Started, VoiceActivity.Ended],
            verdicts.Where(verdict => verdict != VoiceActivity.Unchanged));
    }
}
