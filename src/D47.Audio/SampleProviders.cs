using D47.Core.Audio;
using NAudio.Wave;

namespace D47.Audio;

/// <summary>One <see cref="AudioClip"/> as a sample source, optionally looping.</summary>
internal sealed class ClipSampleProvider(AudioClip clip, bool loop) : ISampleProvider
{
    private int _position;

    public WaveFormat WaveFormat { get; } =
        WaveFormat.CreateIeeeFloatWaveFormat(clip.Format.SampleRate, clip.Format.Channels);

    public int Read(float[] buffer, int offset, int count)
    {
        var pcm = clip.Pcm.Span;
        var written = 0;

        while (written < count)
        {
            if (_position >= pcm.Length)
            {
                if (!loop)
                {
                    break;
                }

                _position = 0;

                // A zero-length clip would spin here forever rather than ending.
                if (pcm.Length == 0)
                {
                    break;
                }
            }

            var sample = (short)(pcm[_position] | (pcm[_position + 1] << 8));
            buffer[offset + written] = sample / 32768f;
            _position += 2;
            written++;
        }

        return written;
    }
}

/// <summary>
/// A pass-through that carries the arbiter's playback id, so <c>MixerInputEnded</c> can be attributed
/// back to the request that started it. While paused it renders silence and reads nothing.
/// </summary>
internal sealed class TrackedSampleProvider(long id, ISampleProvider source) : ISampleProvider
{
    private volatile bool _paused;

    public long Id { get; } = id;

    public WaveFormat WaveFormat => source.WaveFormat;

    public bool Paused
    {
        set => _paused = value;
    }

    public int Read(float[] buffer, int offset, int count)
    {
        if (!_paused)
        {
            return source.Read(buffer, offset, count);
        }

        Array.Clear(buffer, offset, count);
        return count;
    }
}

/// <summary>
/// A second multiplier on a playback, ramped per sample. Held, it renders silence without reading
/// <c>source</c>.
/// </summary>
internal sealed class FadeSampleProvider(ISampleProvider source) : ISampleProvider
{
    private readonly Lock _gate = new();

    private float _level = 1f;
    private float _from;
    private long _frames;
    private long _framesLeft;
    private float _target = 1f;
    private bool _holdAtEnd;
    private bool _held;

    public WaveFormat WaveFormat => source.WaveFormat;

    public float Level
    {
        get
        {
            lock (_gate)
            {
                return _level;
            }
        }
    }

    public void Fade(float to, TimeSpan over, bool holdAtEnd)
    {
        lock (_gate)
        {
            var frames = (long)(over.TotalSeconds * WaveFormat.SampleRate);
            _held = false;
            _target = to;
            _holdAtEnd = holdAtEnd;

            if (frames <= 0)
            {
                _level = to;
                _framesLeft = 0;
                _held = holdAtEnd;
                return;
            }

            _framesLeft = frames;
            _frames = frames;
            _from = _level;
        }
    }

    /// <summary>Lifts a hold; the fade stays at the level it was left at.</summary>
    public void Release()
    {
        lock (_gate)
        {
            _held = false;
            _holdAtEnd = false;
        }
    }

    public int Read(float[] buffer, int offset, int count)
    {
        lock (_gate)
        {
            if (_held)
            {
                Array.Clear(buffer, offset, count);
                return count;
            }

            var channels = WaveFormat.Channels;
            var toRead = count;

            if (_holdAtEnd && _framesLeft > 0 && _framesLeft * channels < count)
            {
                toRead = (int)(_framesLeft * channels);
            }

            var read = source.Read(buffer, offset, toRead);

            for (var i = 0; i + channels <= read; i += channels)
            {
                if (_framesLeft > 0)
                {
                    _framesLeft--;
                    _level = _target + ((_from - _target) * _framesLeft / _frames);
                }

                for (var c = 0; c < channels; c++)
                {
                    buffer[offset + i + c] *= _level;
                }
            }

            if (_holdAtEnd && _framesLeft == 0 && read == toRead)
            {
                _held = true;
                Array.Clear(buffer, offset + read, count - read);
                return count;
            }

            return read;
        }
    }
}

/// <summary>Calls <paramref name="after"/> each time a read of <paramref name="source"/> has returned.</summary>
internal sealed class AfterEachRead(ISampleProvider source, Action after) : ISampleProvider
{
    public WaveFormat WaveFormat => source.WaveFormat;

    public int Read(float[] buffer, int offset, int count)
    {
        var read = source.Read(buffer, offset, count);
        after();
        return read;
    }
}

/// <summary>
/// The render reference tap: every buffer that goes to the device, copied out with
/// the running sample position that locates it in the stream.
/// </summary>
internal sealed class RenderTap(ISampleProvider source) : ISampleProvider, IRenderReferenceTap
{
    private long _position;

    public WaveFormat WaveFormat => source.WaveFormat;

    public event Action<RenderReferenceFrame>? Rendered;

    public int Read(float[] buffer, int offset, int count)
    {
        var read = source.Read(buffer, offset, count);

        if (Rendered is { } subscribers && read > 0)
        {
            var frames = read / WaveFormat.Channels;
            var pcm = new byte[read * 2];

            for (var i = 0; i < read; i++)
            {
                var sample = (short)Math.Clamp(buffer[offset + i] * 32767f, short.MinValue, short.MaxValue);
                pcm[i * 2] = (byte)sample;
                pcm[(i * 2) + 1] = (byte)(sample >> 8);
            }

            subscribers(new RenderReferenceFrame(
                _position,
                pcm,
                new AudioFormat(WaveFormat.SampleRate, WaveFormat.Channels)));

            _position += frames;
        }
        else
        {
            _position += read / WaveFormat.Channels;
        }

        return read;
    }
}

/// <summary>
/// Spreads a source of one channel over two with constant power: left gain is √2·cos θ and right gain √2·sin θ, where
/// θ = (pan + 1)·π/4. At a pan of 0 both gains are 1. Samples are not clamped.
/// </summary>
internal sealed class PanSampleProvider : ISampleProvider
{
    private readonly ISampleProvider _source;
    private readonly float _left;
    private readonly float _right;
    private float[] _scratch = [];

    public PanSampleProvider(ISampleProvider source, float pan)
    {
        _source = source;
        var theta = (Math.Clamp(float.IsNaN(pan) ? 0f : pan, -1f, 1f) + 1d) * Math.PI / 4d;
        _left = (float)(Math.Sqrt(2d) * Math.Cos(theta));
        _right = (float)(Math.Sqrt(2d) * Math.Sin(theta));
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(source.WaveFormat.SampleRate, 2);
    }

    public WaveFormat WaveFormat { get; }

    public int Read(float[] buffer, int offset, int count)
    {
        var frames = count / 2;

        if (_scratch.Length < frames)
        {
            _scratch = new float[frames];
        }

        var read = _source.Read(_scratch, 0, frames);

        for (var i = 0; i < read; i++)
        {
            buffer[offset + (i * 2)] = _scratch[i] * _left;
            buffer[offset + (i * 2) + 1] = _scratch[i] * _right;
        }

        return read * 2;
    }
}
