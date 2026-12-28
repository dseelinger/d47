using D47.Core.Modules;
using D47.Core.Vr;
using Xunit;

namespace D47.Core.Tests.Modules;

/// <summary>Modules' captions in the band beside D47's lines and each other's (#3053).</summary>
public sealed class AModulesSpeechSharesTheCaptionBandTests
{
    private const string Best = "It was the best of times.";
    private const string Worst = "It was the worst of times.";

    private const string Long =
        "It was the age of wisdom, it was the age of foolishness, it was the epoch of belief, it was the epoch of "
        + "incredulity, it was the season of Light, it was the season of Darkness, it was the spring of hope.";

    private readonly CaptionLayer _layer = new();
    private readonly SortedDictionary<string, ModuleCaption> _latest = new(StringComparer.Ordinal);
    private readonly HashSet<string> _muted = [];
    private readonly ModuleCaptions _captions;
    private DateTimeOffset _now = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);
    private bool _speaking;
    private long _sequence;

    public AModulesSpeechSharesTheCaptionBandTests() =>
        _captions = new ModuleCaptions(_layer, () => [.. _latest.Values], _muted.Contains, () => _speaking);

    private void Send(string id, string text)
    {
        _latest[id] = new ModuleCaption(id, ++_sequence, text);
        Tick();
    }

    private void End(string id)
    {
        _latest[id] = _latest[id] with { Ended = true };
        Tick();
    }

    private void Tick()
    {
        _captions.Serve(_now);
        _layer.Tick(_now);
    }

    private void Wait(double seconds)
    {
        for (var tick = 0; tick < Math.Round(seconds * 10); tick++)
        {
            _now += TimeSpan.FromSeconds(0.1);
            Tick();
        }
    }

    [Fact]
    public void ASentenceStaysUpUntilItEndsAndThenClearsOnceRead()
    {
        Send("reader", Best);
        Wait(60);
        Assert.Equal([Best], _layer.Lines);

        End("reader");
        Assert.Equal([Best], _layer.Lines);

        Wait(Caption.DwellFor(Best, Caption.AdultReadingSpeed).TotalSeconds + 0.2);
        Assert.Empty(_layer.Lines);
    }

    [Fact]
    public void SentencesRollAsD47sOwnDo()
    {
        var own = new CaptionLayer();

        foreach (var sentence in new[] { Best, Worst, Best, Long })
        {
            Send("reader", sentence);
            own.Say(sentence, _now, _sequence);
            own.Tick(_now);

            // Read aloud at fourteen characters a second.
            for (var tick = 0; tick < sentence.Length * 10 / 14; tick++)
            {
                Assert.Equal(own.Lines, _layer.Lines);
                _now += TimeSpan.FromSeconds(0.1);
                Tick();
                own.Tick(_now);
            }
        }
    }

    [Fact]
    public void TheSameSentenceSentAgainIsShownAgain()
    {
        Send("reader", Best);
        End("reader");
        Wait(10);
        Assert.Empty(_layer.Lines);

        Send("reader", Best);
        Assert.Equal([Best], _layer.Lines);
    }

    [Fact]
    public void OtherAudioStoppingOrASilenceCommandLeavesItUp()
    {
        Send("reader", Best);

        _layer.Quiet(_now);
        _layer.Silence();
        Wait(20);

        Assert.Equal([Best], _layer.Lines);
    }

    [Fact]
    public void D47sLineTakesTheBandAndTheModulesCaptionIsIgnoredMeanwhile()
    {
        Send("reader", Best);

        _speaking = true;
        _layer.Say("Fuel is low.", _now, utterance: 7);
        Assert.Equal(["Fuel is low."], _layer.Lines);

        Send("reader", Worst);
        End("reader");
        Wait(20);
        Assert.Equal(["Fuel is low."], _layer.Lines);

        _speaking = false;
        _layer.Quiet(_now);
        Wait(0.2);
        Assert.Equal(["Fuel is low."], _layer.Lines);

        Wait(10);
        Assert.Empty(_layer.Lines);
    }

    [Fact]
    public void ACaptionAfterD47sLineRollsUnderIt()
    {
        _layer.Say("Fuel is low.", _now, utterance: 7);
        _layer.Quiet(_now);

        Send("reader", Best);
        Assert.Equal(["Fuel is low.", Best], _layer.Lines);

        // The arbiter reports the same finished line again.
        _layer.Say("Fuel is low.", _now, utterance: 7);
        Assert.Equal(["Fuel is low.", Best], _layer.Lines);

        _muted.Add("reader");
        Tick();
        Assert.Equal(["Fuel is low."], _layer.Lines);

        Wait(10);
        Assert.Empty(_layer.Lines);
    }

    [Fact]
    public void MutingTakesItDownAtOnceAndUnmutingWaitsForTheNext()
    {
        Send("reader", Long);
        _muted.Add("reader");
        Tick();
        Assert.Empty(_layer.Lines);

        Send("reader", Best);
        Wait(20);
        Assert.Empty(_layer.Lines);

        _muted.Clear();
        Wait(1);
        Assert.Empty(_layer.Lines);

        Send("reader", Worst);
        Assert.Equal([Worst], _layer.Lines);
    }

    [Fact]
    public void OneModuleEndingMutedOrGoneLeavesAnothersCaptionUp()
    {
        Send("reader", Best);
        Send("radio", Worst);
        Assert.Equal([Worst], _layer.Lines);

        End("reader");
        _muted.Add("reader");
        Wait(5);
        _latest.Remove("reader");
        Wait(20);
        Assert.Equal([Worst], _layer.Lines);

        _latest.Remove("radio");
        Wait(10);
        Assert.Empty(_layer.Lines);
    }

    [Fact]
    public void ASentenceThatEndedBeforeItWasReadIsStillShown()
    {
        _latest["reader"] = new ModuleCaption("reader", ++_sequence, "No.") { Ended = true };
        Tick();
        Assert.Equal(["No."], _layer.Lines);

        Wait(2);
        Assert.Empty(_layer.Lines);
    }

    [Fact]
    public void NothingIsShownWithCaptionsTurnedOff()
    {
        _layer.Settings = new CaptionSettings { Enabled = false };

        Send("reader", Best);

        Assert.False(_layer.Visible);
        Assert.Empty(_layer.Lines);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(120)]
    public void ASentenceSkippedOrPausedDoesNotChangeTheMeasuredSpeed(double seconds)
    {
        Send("reader", Long);
        Wait(seconds);
        Send("reader", Best);

        Assert.Equal(CaptionLayer.InitialSpeakingSpeed, _layer.SpeakingSpeed);
    }

    [Fact]
    public void ALongSentenceStillRollingIsShownToItsEndAfterTheVoiceStops()
    {
        Send("reader", Long);
        End("reader");
        Assert.DoesNotContain("hope.", _layer.Lines[^1], StringComparison.Ordinal);

        var last = string.Empty;

        for (var tick = 0; tick < 600 && _layer.Lines.Count > 0; tick++)
        {
            last = _layer.Lines[^1];
            Wait(0.1);
        }

        Assert.EndsWith("hope.", last, StringComparison.Ordinal);
        Assert.Empty(_layer.Lines);
    }
}
