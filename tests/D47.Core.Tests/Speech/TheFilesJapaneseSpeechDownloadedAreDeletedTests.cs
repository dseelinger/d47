using D47.Core.Speech;
using D47.Core.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Speech;

public sealed class TheFilesJapaneseSpeechDownloadedAreDeletedTests
{
    private static readonly string Models = Path.Combine(MemoryInstall.FakeRoot, "models");

    private static readonly string[] Retired =
    [
        Path.Combine(Models, "chatterbox-multilingual", "language_model.onnx"),
        Path.Combine(Models, "ipadic", "sys.dic"),
        .. new[] { "jf_alpha", "jf_gongitsune", "jf_nezumi", "jf_tebukuro", "jm_kumo" }
            .Select(voice => Path.Combine(Models, "kokoro", "voices", voice + ".bin")),
    ];

    private static readonly string[] Used =
    [
        Path.Combine(Models, "chatterbox", "language_model.onnx"),
        Path.Combine(Models, "kokoro", "voices", "af_heart.bin"),
    ];

    private static MemoryFileSystem Files()
    {
        var files = new MemoryFileSystem();

        foreach (var path in Retired.Concat(Used))
        {
            files.WriteText(path, "x");
        }

        return files;
    }

    [Fact]
    public void TheyAreDeletedAndTheFilesInUseStay()
    {
        var files = Files();

        RetiredJapaneseSpeech.Delete(files, Models, NullLogger.Instance);

        Assert.All(Retired, path => Assert.Null(files.Stat(path)));
        Assert.All(Used, path => Assert.NotNull(files.Stat(path)));
    }

    [Fact]
    public void WithNothingThereNothingHappens()
    {
        var files = new MemoryFileSystem();

        RetiredJapaneseSpeech.Delete(files, Models, NullLogger.Instance);

        Assert.Null(files.FolderWritten(Models));
    }

    [Fact]
    public void OneThatCannotBeDeletedIsLoggedAndTheRestStillGo()
    {
        var files = Files();
        var log = new Warnings();

        RetiredJapaneseSpeech.Delete(new LockedDictionary(files), Models, log);

        Assert.Contains("ipadic", Assert.Single(log.Logged), StringComparison.Ordinal);
        Assert.Equal([Retired[1]], Retired.Where(path => files.Stat(path) is not null));
    }

    private sealed class Warnings : ILogger
    {
        public List<string> Logged { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                Logged.Add(formatter(state, exception));
            }
        }
    }

    /// <summary>Refuses to delete the dictionary's folder.</summary>
    private sealed class LockedDictionary(MemoryFileSystem inner) : IFileSystem
    {
        public FileState? Stat(string path) => inner.Stat(path);

        public DateTime? FolderWritten(string folder) => inner.FolderWritten(folder);

        public string? ReadText(string path) => inner.ReadText(path);

        public byte[]? ReadBytes(string path) => inner.ReadBytes(path);

        public Stream? OpenRead(string path) => inner.OpenRead(path);

        public void WriteText(string path, string contents) => inner.WriteText(path, contents);

        public void WriteBytes(string path, byte[] contents) => inner.WriteBytes(path, contents);

        public void AppendText(string path, string contents) => inner.AppendText(path, contents);

        public void CreateFolder(string folder) => inner.CreateFolder(folder);

        public void Delete(string path) => inner.Delete(path);

        public void DeleteFolder(string folder)
        {
            if (folder.EndsWith("ipadic", StringComparison.Ordinal))
            {
                throw new IOException("in use");
            }

            inner.DeleteFolder(folder);
        }

        public void Copy(string from, string to) => inner.Copy(from, to);

        public IReadOnlyList<string> Enumerate(string folder, string pattern, bool recursive = false) =>
            inner.Enumerate(folder, pattern, recursive);
    }
}
