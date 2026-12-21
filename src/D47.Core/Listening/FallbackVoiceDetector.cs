using Microsoft.Extensions.Logging;

namespace D47.Core.Listening;

/// <summary>
/// The model detector once one is loaded, and the energy detector until then or after the model fails.
/// <see cref="Write"/> runs on the audio thread; <see cref="Use"/> may be called from any thread.
/// </summary>
public sealed class FallbackVoiceDetector(VoiceActivityDetector energy, ILogger<FallbackVoiceDetector> logger)
    : IVoiceActivityDetector
{
    private sealed record Loaded(IVoiceActivityDetector Detector, string Name);

    private volatile Loaded? _model;

    /// <summary>The detector the last <see cref="Write"/> fed. Audio thread only.</summary>
    private IVoiceActivityDetector? _writing;

    /// <summary>Whether the verdicts passed on so far leave an utterance open. Audio thread only.</summary>
    private bool _speaking;

    /// <summary>The fallback, whose sensitivity is the Commander's setting.</summary>
    public VoiceActivityDetector Energy { get; } = energy;

    /// <summary>Whether a model detector is in use.</summary>
    public bool HasModel => _model is not null;

    /// <summary>The detector in use, for the log.</summary>
    public string Running => _model?.Name ?? "the energy detector";

    public TimeSpan Hangover
    {
        get => (_model?.Detector ?? Energy).Hangover;

        set
        {
            Energy.Hangover = value;
            _model?.Detector.Hangover = value;
        }
    }

    /// <summary>Switches to a model detector.</summary>
    public void Use(IVoiceActivityDetector model, string name)
    {
        model.Hangover = Hangover;
        _model = new Loaded(model, name);

        logger.LogInformation("Hands-free listening uses {Detector}", name);
    }

    /// <summary>Switches back to the energy detector.</summary>
    public void UseEnergy()
    {
        _model = null;

        logger.LogInformation("Hands-free listening uses {Detector}", Running);
    }

    public VoiceActivity Write(ReadOnlySpan<float> samples)
    {
        var model = _model;
        var active = model?.Detector ?? Energy;

        if (!ReferenceEquals(active, _writing))
        {
            // The new detector has heard none of the utterance the old one opened, so it would never close it.
            var open = _speaking;

            _writing = active;
            _speaking = false;
            active.Settle();

            if (open)
            {
                return VoiceActivity.Ended;
            }
        }

        VoiceActivity verdict;

        try
        {
            verdict = active.Write(samples);
        }
        catch (Exception ex) when (model is not null)
        {
            // Cleared only if nothing has replaced it in the meantime.
            if (Interlocked.CompareExchange(ref _model, null, model) == model)
            {
                logger.LogError(ex, "{Detector} failed; hands-free listening uses the energy detector", model.Name);
            }

            return VoiceActivity.Unchanged;
        }

        if (verdict == VoiceActivity.Started)
        {
            _speaking = true;
        }
        else if (verdict == VoiceActivity.Ended)
        {
            _speaking = false;
        }

        return verdict;
    }

    public void Reset()
    {
        _speaking = false;
        Energy.Reset();
        _model?.Detector.Reset();
    }

    public void Settle()
    {
        _speaking = false;
        Energy.Settle();
        _model?.Detector.Settle();
    }
}
