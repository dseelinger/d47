using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace D47.Stt;

/// <summary>
/// ISSEN VAD in one ONNX Runtime session: 640 samples at 16 kHz in, a speech probability out, with its state
/// carried from one frame to the next. Not thread-safe.
/// </summary>
public sealed class IssenVadModel : IDisposable
{
    public const int SampleRate = 16000;

    /// <summary>Samples in one frame, 40 ms.</summary>
    public const int FrameSamples = 640;

    private const string AudioInput = "pcm";
    private const string ProbabilityOutput = "speech_ontime";
    private const string NextStateSuffix = "_out";

    private readonly InferenceSession _session;
    private readonly RunOptions _run = new();
    private readonly float[] _frame = new float[FrameSamples];
    private readonly float[] _probability = new float[1];

    /// <summary>Two copies of every state tensor's memory: one read by a frame and the other written.</summary>
    private readonly Array[] _states;

    private readonly OrtValue[] _values;

    private readonly string[] _inputNames;
    private readonly string[] _outputNames;

    /// <summary>The inputs and outputs of a frame that reads the first copy and writes the second, then the reverse.</summary>
    private readonly OrtValue[][] _inputs;

    private readonly OrtValue[][] _outputs;

    private int _turn;

    public IssenVadModel(string path)
    {
        using var options = new SessionOptions { IntraOpNumThreads = 1, InterOpNumThreads = 1 };
        _session = new InferenceSession(path, options);

        StateInputs = [.. _session.InputMetadata.Keys.Where(name => name != AudioInput)];

        if (!Fits(_session, StateInputs))
        {
            _session.Dispose();
            throw new InvalidDataException($"{Path.GetFileName(path)} does not have ISSEN VAD's inputs and outputs.");
        }

        var frame = OrtValue.CreateTensorValueFromMemory(_frame, [1, FrameSamples]);
        var probability = OrtValue.CreateTensorValueFromMemory(_probability, [1, 1]);

        _states = new Array[StateInputs.Count * 2];
        _values = new OrtValue[StateInputs.Count * 2 + 2];
        _values[^2] = frame;
        _values[^1] = probability;

        for (var i = 0; i < StateInputs.Count; i++)
        {
            var metadata = _session.InputMetadata[StateInputs[i]];
            long[] shape = [.. metadata.Dimensions.Select(dimension => (long)dimension)];
            var length = (int)shape.Aggregate(1L, (product, dimension) => product * dimension);

            for (var copy = 0; copy < 2; copy++)
            {
                var (memory, value) = metadata.ElementDataType == TensorElementType.Int64
                    ? Make(new long[length], shape)
                    : Make(new float[length], shape);

                _states[i * 2 + copy] = memory;
                _values[i * 2 + copy] = value;
            }
        }

        _inputNames = [AudioInput, .. StateInputs];
        _outputNames = [ProbabilityOutput, .. StateInputs.Select(name => name + NextStateSuffix)];

        _inputs = [Frame(read: 0), Frame(read: 1)];
        _outputs = [Next(written: 1), Next(written: 0)];

        OrtValue[] Frame(int read) => [frame, .. Enumerable.Range(0, StateInputs.Count).Select(i => _values[i * 2 + read])];

        OrtValue[] Next(int written) =>
            [probability, .. Enumerable.Range(0, StateInputs.Count).Select(i => _values[i * 2 + written])];
    }

    /// <summary>The names of the inputs that carry state, in the model's order.</summary>
    public IReadOnlyList<string> StateInputs { get; }

    /// <summary>Runs one frame and answers the probability that it is speech.</summary>
    public float Next(ReadOnlySpan<float> frame)
    {
        if (frame.Length != FrameSamples)
        {
            throw new ArgumentException($"A frame is {FrameSamples} samples.", nameof(frame));
        }

        frame.CopyTo(_frame);

        _session.Run(_run, _inputNames, _inputs[_turn], _outputNames, _outputs[_turn]);
        _turn = 1 - _turn;

        return _probability[0];
    }

    /// <summary>Puts every state tensor back to zero.</summary>
    public void Reset()
    {
        foreach (var state in _states)
        {
            Array.Clear(state);
        }

        _turn = 0;
    }

    public void Dispose()
    {
        foreach (var value in _values)
        {
            value.Dispose();
        }

        _run.Dispose();
        _session.Dispose();
    }

    /// <summary>Whether the session has the audio input, the probability output, and a next-state output for every state.</summary>
    private static bool Fits(InferenceSession session, IReadOnlyList<string> states) =>
        session.InputMetadata.ContainsKey(AudioInput) &&
        session.OutputMetadata.ContainsKey(ProbabilityOutput) &&
        states.All(name =>
            session.OutputMetadata.ContainsKey(name + NextStateSuffix) &&
            session.InputMetadata[name].ElementDataType is TensorElementType.Float or TensorElementType.Int64 &&
            session.InputMetadata[name].Dimensions.All(dimension => dimension > 0));

    private static (Array Memory, OrtValue Value) Make<T>(T[] memory, long[] shape)
        where T : unmanaged =>
        (memory, OrtValue.CreateTensorValueFromMemory(memory, shape));
}
