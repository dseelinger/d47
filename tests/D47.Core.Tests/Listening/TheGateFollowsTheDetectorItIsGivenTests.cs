using D47.Core.Listening;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Listening;

/// <summary>
/// <see cref="ListenGate"/> opens and closes on whatever detector its caller gives it, and
/// <see cref="FallbackVoiceDetector"/> runs the energy detector until a model detector replaces it.
/// </summary>
public class TheGateFollowsTheDetectorItIsGivenTests
{
    private const int Rate = 16000;

    private static readonly DateTimeOffset Start = DateTimeOffset.Parse("3311-01-01T00:00:00Z");

    /// <summary>Answers the verdicts it is told to, one per write, whatever the audio.</summary>
    private sealed class ScriptedDetector : IVoiceActivityDetector
    {
        public Queue<VoiceActivity> Verdicts { get; } = new();

        public bool Throws { get; set; }

        public int Writes { get; private set; }

        public int Settles { get; private set; }

        public TimeSpan Hangover { get; set; }

        public VoiceActivity Write(ReadOnlySpan<float> samples)
        {
            Writes++;

            if (Throws)
            {
                throw new InvalidOperationException("The model failed.");
            }

            return Verdicts.TryDequeue(out var verdict) ? verdict : VoiceActivity.Unchanged;
        }

        public void Reset()
        {
        }

        public void Settle() => Settles++;
    }

    private static ListenGate Gate(IVoiceActivityDetector detector) =>
        new(Rate, NullLogger<ListenGate>.Instance, detector)
        {
            Mode = ListenMode.VoiceActivity,
            Capturing = true,
            EchoCancelled = true,
        };

    /// <summary>A loud 20 ms buffer, which the energy detector would count towards speech.</summary>
    private static float[] Buffer() => [.. Enumerable.Repeat(0.3f, Rate / 50)];

    private static void Feed(ListenGate gate, ref DateTimeOffset now)
    {
        gate.Write(Buffer());
        now = now.AddMilliseconds(20);
        gate.Poll(now);
    }

    private static FallbackVoiceDetector Fallback() =>
        new(new VoiceActivityDetector(Rate), NullLogger<FallbackVoiceDetector>.Instance);

    [Fact]
    public void TheGateOpensAndClosesOnTheDetectorsVerdicts()
    {
        var detector = new ScriptedDetector();
        var gate = Gate(detector);
        var now = Start;
        Utterance? captured = null;
        gate.Captured += utterance => captured = utterance;

        detector.Verdicts.Enqueue(VoiceActivity.Unchanged);
        detector.Verdicts.Enqueue(VoiceActivity.Started);
        Feed(gate, ref now);
        Assert.False(gate.IsListening);
        Feed(gate, ref now);
        Assert.True(gate.IsListening);

        for (var i = 0; i < 20; i++)
        {
            Feed(gate, ref now);
        }

        Assert.True(gate.IsListening);
        Assert.Null(captured);

        detector.Verdicts.Enqueue(VoiceActivity.Ended);
        Feed(gate, ref now);

        Assert.False(gate.IsListening);
        Assert.NotNull(captured);
    }

    [Fact]
    public void PushToTalkDoesNotFeedTheDetector()
    {
        var detector = new ScriptedDetector();
        var gate = Gate(detector);
        gate.Mode = ListenMode.PushToTalk;
        var now = Start;

        detector.Verdicts.Enqueue(VoiceActivity.Started);
        Feed(gate, ref now);

        Assert.Equal(0, detector.Writes);
        Assert.False(gate.IsListening);
    }

    [Fact]
    public void TheFallbackUsesTheModelOnceItIsLoaded()
    {
        var fallback = Fallback();
        var model = new ScriptedDetector();
        var gate = Gate(fallback);
        var now = Start;

        fallback.Use(model, "the scripted model");
        model.Verdicts.Enqueue(VoiceActivity.Started);
        Feed(gate, ref now);

        Assert.True(fallback.HasModel);
        Assert.Equal("the scripted model", fallback.Running);
        Assert.True(gate.IsListening);
    }

    [Fact]
    public void TheModelIsGivenTheHangoverSetBeforeItLoaded()
    {
        var fallback = Fallback();
        var model = new ScriptedDetector();

        fallback.Hangover = TimeSpan.FromMilliseconds(1200);
        fallback.Use(model, "the scripted model");

        Assert.Equal(TimeSpan.FromMilliseconds(1200), model.Hangover);
        Assert.Equal(TimeSpan.FromMilliseconds(1200), fallback.Energy.Hangover);
    }

    [Fact]
    public void TheEnergyDetectorRunsUntilAModelIsLoaded()
    {
        var fallback = Fallback();
        var gate = Gate(fallback);
        var now = Start;

        // Half a second of the room, then a loud stretch the energy detector opens on.
        for (var i = 0; i < 25; i++)
        {
            gate.Write(new float[Rate / 50]);
            now = now.AddMilliseconds(20);
            gate.Poll(now);
        }

        for (var i = 0; i < 5; i++)
        {
            Feed(gate, ref now);
        }

        Assert.False(fallback.HasModel);
        Assert.Equal("the energy detector", fallback.Running);
        Assert.True(gate.IsListening);
    }

    [Fact]
    public void AnUtteranceOpenWhenTheModelArrivesIsClosed()
    {
        var fallback = Fallback();
        var first = new ScriptedDetector();
        var gate = Gate(fallback);
        var now = Start;

        fallback.Use(first, "the first model");
        first.Verdicts.Enqueue(VoiceActivity.Started);
        Feed(gate, ref now);
        Assert.True(gate.IsListening);

        // The second detector has heard none of it, so it would never report the end.
        fallback.Use(new ScriptedDetector(), "the second model");
        Feed(gate, ref now);

        Assert.False(gate.IsListening);
    }

    [Fact]
    public void AModelThatFailsIsDroppedForTheEnergyDetector()
    {
        var fallback = Fallback();
        var model = new ScriptedDetector { Throws = true };
        var gate = Gate(fallback);
        var now = Start;

        fallback.Use(model, "the scripted model");
        Feed(gate, ref now);

        Assert.False(fallback.HasModel);
        Assert.Equal("the energy detector", fallback.Running);

        Feed(gate, ref now);

        Assert.Equal(1, model.Writes);
    }
}
