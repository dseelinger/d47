using System.Runtime.InteropServices;
using D47.Core.Viewing;

namespace D47.Stt;

/// <summary>
/// One model loaded by CrispASR's library, on the CPU. Its caller makes one call at a time. The processor must
/// have AVX2 and FMA before any member is called.
/// </summary>
internal sealed class CrispAsrSession : IDisposable
{
    private const string Language = "en";

    private readonly CrispAsrFunctions _functions;

    private nint _session;

    private CrispAsrSession(CrispAsrFunctions functions, nint session)
    {
        _functions = functions;
        _session = session;
    }

    /// <summary>Opens a model file with the named backend, or returns null when the library refuses it.</summary>
    public static CrispAsrSession? Open(CrispAsrFunctions functions, string modelPath, string backend, int threads)
    {
        functions.SetGpuBackend("cpu");

        var session = functions.OpenExplicit(modelPath, backend, threads);

        if (session == 0)
        {
            return null;
        }

        var opened = new CrispAsrSession(functions, session);

        functions.SetWordTimestamps(session, 0);

        return opened;
    }

    /// <summary>Makes <see cref="TranscribeWords"/> return the time of each word.</summary>
    public void EnableWordTimestamps()
    {
        ObjectDisposedException.ThrowIf(_session == 0, this);
        _functions.SetWordTimestamps(_session, 1);
    }

    /// <summary>Replaces the hotwords with a comma-separated list; an empty one clears them.</summary>
    public void SetHotwords(string hotwords, float boost)
    {
        ObjectDisposedException.ThrowIf(_session == 0, this);

        if (_functions.SetHotwords(_session, hotwords, boost) is not 0 and var code)
        {
            throw new InvalidOperationException($"CrispASR refused the hotwords with code {code}.");
        }
    }

    /// <summary>The words in mono 16 kHz samples. It cannot be interrupted.</summary>
    public string Transcribe(float[] samples)
    {
        ObjectDisposedException.ThrowIf(_session == 0, this);

        if (samples.Length == 0)
        {
            return string.Empty;
        }

        var result = _functions.TranscribeLang(_session, samples, samples.Length, Language);

        if (result == 0)
        {
            throw new InvalidOperationException("CrispASR returned no result for the utterance.");
        }

        try
        {
            var segments = Enumerable
                .Range(0, _functions.ResultSegmentCount(result))
                .Select(index => Marshal.PtrToStringUTF8(_functions.ResultSegmentText(result, index))?.Trim())
                .Where(text => !string.IsNullOrEmpty(text));

            return string.Join(' ', segments);
        }
        finally
        {
            _functions.ResultFree(result);
        }
    }

    /// <summary>
    /// The words with their times, after <see cref="EnableWordTimestamps"/>. It cannot be interrupted. Words with no
    /// time, which are only punctuation, are left out.
    /// </summary>
    public IReadOnlyList<TimedWord> TranscribeWords(float[] samples)
    {
        ObjectDisposedException.ThrowIf(_session == 0, this);

        if (samples.Length == 0)
        {
            return [];
        }

        var result = _functions.TranscribeLang(_session, samples, samples.Length, Language);

        if (result == 0)
        {
            throw new InvalidOperationException("CrispASR returned no result for the stretch.");
        }

        try
        {
            var words = new List<TimedWord>();

            for (var segment = 0; segment < _functions.ResultSegmentCount(result); segment++)
            {
                for (var index = 0; index < _functions.ResultWordCount(result, segment); index++)
                {
                    var text = Marshal.PtrToStringUTF8(_functions.ResultWordText(result, segment, index))?.Trim();
                    var start = _functions.ResultWordStart(result, segment, index);
                    var end = _functions.ResultWordEnd(result, segment, index);

                    if (!string.IsNullOrEmpty(text) && start >= 0 && end > start)
                    {
                        words.Add(new TimedWord(text, TimeSpan.FromMilliseconds(start * 10), TimeSpan.FromMilliseconds(end * 10)));
                    }
                }
            }

            return words;
        }
        finally
        {
            _functions.ResultFree(result);
        }
    }

    public void Dispose()
    {
        if (_session == 0)
        {
            return;
        }

        _functions.Close(_session);
        _session = 0;
    }
}

/// <summary>The functions of <c>crispasr.dll</c> a session calls.</summary>
internal sealed class CrispAsrFunctions
{
    /// <summary>
    /// Finds them in the library <see cref="CrispAsrLibrary.Load"/> returned. Throws
    /// <see cref="EntryPointNotFoundException"/> when it lacks one.
    /// </summary>
    public CrispAsrFunctions(nint library)
    {
        SetGpuBackend = Function<SetGpuBackendFunction>(library, "crispasr_set_gpu_backend");
        OpenExplicit = Function<OpenExplicitFunction>(library, "crispasr_session_open_explicit");
        SetWordTimestamps = Function<SetWordTimestampsFunction>(library, "crispasr_session_set_word_timestamps");
        SetHotwords = Function<SetHotwordsFunction>(library, "crispasr_session_set_hotwords");
        TranscribeLang = Function<TranscribeLangFunction>(library, "crispasr_session_transcribe_lang");
        ResultSegmentCount = Function<ResultSegmentCountFunction>(library, "crispasr_session_result_n_segments");
        ResultSegmentText = Function<ResultSegmentTextFunction>(library, "crispasr_session_result_segment_text");
        ResultWordCount = Function<ResultItemCountFunction>(library, "crispasr_session_result_n_words");
        ResultWordText = Function<ResultWordTextFunction>(library, "crispasr_session_result_word_text");
        ResultWordStart = Function<ResultTimeFunction>(library, "crispasr_session_result_word_t0");
        ResultWordEnd = Function<ResultTimeFunction>(library, "crispasr_session_result_word_t1");
        ResultFree = Function<HandleFunction>(library, "crispasr_session_result_free");
        Close = Function<HandleFunction>(library, "crispasr_session_close");
    }

    public SetGpuBackendFunction SetGpuBackend { get; }

    public OpenExplicitFunction OpenExplicit { get; }

    public SetWordTimestampsFunction SetWordTimestamps { get; }

    public SetHotwordsFunction SetHotwords { get; }

    public TranscribeLangFunction TranscribeLang { get; }

    public ResultSegmentCountFunction ResultSegmentCount { get; }

    public ResultSegmentTextFunction ResultSegmentText { get; }

    public ResultItemCountFunction ResultWordCount { get; }

    public ResultWordTextFunction ResultWordText { get; }

    public ResultTimeFunction ResultWordStart { get; }

    public ResultTimeFunction ResultWordEnd { get; }

    public HandleFunction ResultFree { get; }

    public HandleFunction Close { get; }

    private static T Function<T>(nint library, string name)
        where T : Delegate =>
        Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(library, name));

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void SetGpuBackendFunction([MarshalAs(UnmanagedType.LPUTF8Str)] string name);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate nint OpenExplicitFunction(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string modelPath,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string backend,
        int threads);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate int SetWordTimestampsFunction(nint session, int enabled);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate int SetHotwordsFunction(
        nint session,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string hotwords,
        float boost);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate nint TranscribeLangFunction(
        nint session,
        [In] float[] samples,
        int count,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string language);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate int ResultSegmentCountFunction(nint result);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate nint ResultSegmentTextFunction(nint result, int index);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate int ResultItemCountFunction(nint result, int segment);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate nint ResultWordTextFunction(nint result, int segment, int word);

    /// <summary>A time in hundredths of a second from the first sample; negative or zero when the word has none.</summary>
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate long ResultTimeFunction(nint result, int segment, int word);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void HandleFunction(nint handle);
}
