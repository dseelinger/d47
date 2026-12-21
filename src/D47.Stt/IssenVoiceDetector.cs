using D47.Core.Listening;

namespace D47.Stt;

/// <summary>
/// The hands-free detector on ISSEN VAD: 40 ms frames at 16 kHz, opened and closed by
/// <see cref="SpeechProbabilityRule"/>. Owns the model and disposes it.
/// </summary>
public sealed class IssenVoiceDetector : IVoiceActivityDetector, IDisposable
{
    public const string Name = "ISSEN VAD";

    private readonly Lock _lock = new();
    private readonly IssenVadModel _model;
    private readonly SpeechProbabilityRule _rule = new(TimeSpan.FromSeconds((double)IssenVadModel.FrameSamples / IssenVadModel.SampleRate));
    private readonly float[] _pending = new float[IssenVadModel.FrameSamples];

    private int _held;
    private bool _disposed;

    /// <summary>Loads the model; throws when the file cannot be loaded or is not ISSEN VAD.</summary>
    public IssenVoiceDetector(string path, int sampleRate)
    {
        if (sampleRate != IssenVadModel.SampleRate)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), sampleRate, $"{Name} takes {IssenVadModel.SampleRate} Hz.");
        }

        _model = new IssenVadModel(path);
    }

    public TimeSpan Hangover
    {
        get => _rule.Hangover;
        set => _rule.Hangover = value;
    }

    public VoiceActivity Write(ReadOnlySpan<float> samples)
    {
        var verdict = VoiceActivity.Unchanged;

        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            var at = 0;

            while (at < samples.Length)
            {
                var take = Math.Min(_pending.Length - _held, samples.Length - at);
                samples.Slice(at, take).CopyTo(_pending.AsSpan(_held));
                _held += take;
                at += take;

                if (_held < _pending.Length)
                {
                    break;
                }

                _held = 0;

                var frame = _rule.Consider(_model.Next(_pending));

                if (frame != VoiceActivity.Unchanged && verdict == VoiceActivity.Unchanged)
                {
                    verdict = frame;
                }
            }
        }

        return verdict;
    }

    public void Reset()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _held = 0;
            _rule.Settle();
            _model.Reset();
        }
    }

    public void Settle()
    {
        lock (_lock)
        {
            _rule.Settle();
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _model.Dispose();
        }
    }
}
