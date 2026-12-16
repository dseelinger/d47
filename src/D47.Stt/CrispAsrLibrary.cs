using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;

namespace D47.Stt;

/// <summary>The checked-in CrispASR build: where it sits beside the exe and whether it loads.</summary>
public static class CrispAsrLibrary
{
    public const string FolderName = @"runtimes\crispasr\win-x64";

    public const string LibraryFileName = "crispasr.dll";

    /// <summary>The backend the Cohere Nano runs on.</summary>
    public const string RequiredBackend = "cohere_v2";

    public enum Outcome
    {
        Found,
        SkippedNoAvx2OrFma,
        FileMissing,
        LoadFailed,
        BackendMissing,
    }

    public readonly record struct Result(Outcome Outcome, string Detail);

    /// <summary>The library's full path under an install root.</summary>
    public static string LibraryPath(string installRoot) =>
        Path.Combine(installRoot, FolderName, LibraryFileName);

    /// <summary>
    /// Loads <c>crispasr.dll</c> by full path and asks it for its backends. The build is compiled for AVX2 and
    /// FMA with no fallback, and an unsupported instruction ends the process, so a processor without both
    /// skips the load.
    /// </summary>
    public static Result Probe(string installRoot) =>
        Probe(installRoot, Avx2.IsSupported && Fma.IsSupported);

    internal static Result Probe(string installRoot, bool cpuSupportsIt)
    {
        var path = LibraryPath(installRoot);

        if (!File.Exists(path))
        {
            return new Result(Outcome.FileMissing, $"{path} is missing from this payload.");
        }

        if (!cpuSupportsIt)
        {
            return new Result(
                Outcome.SkippedNoAvx2OrFma,
                "this processor lacks AVX2 or FMA, which CrispASR's build requires, so it was not loaded.");
        }

        nint library;

        try
        {
            library = NativeLibrary.Load(path);
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException)
        {
            return new Result(Outcome.LoadFailed, $"{path} did not load: {ex.Message}");
        }

        try
        {
            if (!NativeLibrary.TryGetExport(library, "crispasr_session_available_backends", out var export))
            {
                return new Result(Outcome.BackendMissing, "crispasr_session_available_backends is not exported.");
            }

            var available = Marshal.GetDelegateForFunctionPointer<AvailableBackends>(export);
            var buffer = Marshal.AllocHGlobal(Capacity);

            try
            {
                var count = available(buffer, Capacity);
                var backends = Marshal.PtrToStringAnsi(buffer) ?? string.Empty;

                return backends.Split(',', StringSplitOptions.TrimEntries).Contains(RequiredBackend, StringComparer.Ordinal)
                    ? new Result(Outcome.Found, $"{count} backends, including {RequiredBackend}")
                    : new Result(Outcome.BackendMissing, $"{RequiredBackend} is not among its backends: {backends}");
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        finally
        {
            NativeLibrary.Free(library);
        }
    }

    private const int Capacity = 8192;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int AvailableBackends(nint csv, int capacity);
}
