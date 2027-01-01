using D47.Core.Input;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Input;

/// <summary>Elite's binding error log counts only when it names a missing device and the running Elite wrote it (#3077).</summary>
public class OnlyThisRunsMissingControllerIsReportedTests
{
    private const string WithMissing =
        """
        There where errors when loading preset file: Custom.4.2.binds
        There are multiple entries of binding "MouseGUI" Only the first will be used
        Missing devices: 4098BD65
        """;

    private const string WithoutMissing =
        """
        There where errors when loading preset file: Custom.4.2.binds
        There are multiple entries of binding "MouseGUI" Only the first will be used
        """;

    private static readonly string Bindings = Path.GetFullPath("bindings");

    private static readonly string Log = Path.Combine(Bindings, BindingErrorsWatch.FileName);

    private static readonly DateTimeOffset Now = new(3311, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly MemoryFileSystem _files = new();

    private DateTimeOffset Written => new(_files.Stat(Log)!.Value.Written, TimeSpan.Zero);

    private static BindingErrorsWatch Watch(IFileSystem files, Func<DateTimeOffset?> started) =>
        new(files, Bindings, started, NullLogger.Instance) { Dispatch = work => work() };

    [Fact]
    public void TheMissingDeviceIsReadFromTheLog() =>
        Assert.Equal(["4098BD65"], MissingControllers.Parse(new StringReader(WithMissing)));

    [Fact]
    public void EveryMissingDeviceIsRead() =>
        Assert.Equal(
            ["4098BD65", "231D0200", "044F0402"],
            MissingControllers.Parse(new StringReader("Missing devices: 4098BD65, 231D0200\nMissing devices: 044F0402")));

    [Fact]
    public void ALogWithOtherErrorsNamesNoDevice() =>
        Assert.Null(MissingControllers.Parse(new StringReader(WithoutMissing)));

    [Theory]
    [InlineData(-7)]
    [InlineData(5)]
    public void ALogWrittenAroundOrAfterTheStartOfThisRunIsReported(int startAfterWriteSeconds)
    {
        _files.WriteText(Log, WithMissing);
        var started = Written.AddSeconds(startAfterWriteSeconds);
        var watch = Watch(_files, () => started);

        watch.Poll(Now);

        Assert.Equal(started, watch.Current?.EliteStarted);
        Assert.Equal(["4098BD65"], watch.Current?.Devices);
    }

    [Fact]
    public void ALogFromAnEarlierRunIsIgnored()
    {
        _files.WriteText(Log, WithMissing);
        var started = Written.AddMinutes(1);
        var watch = Watch(_files, () => started);

        watch.Poll(Now);

        Assert.Null(watch.Current);
    }

    [Fact]
    public void ALogWrittenAfterTheFirstLookIsFound()
    {
        var started = new DateTimeOffset(1999, 12, 31, 0, 0, 0, TimeSpan.Zero);
        var watch = Watch(_files, () => started);

        watch.Poll(Now);
        Assert.Null(watch.Current);

        _files.WriteText(Log, WithMissing);
        watch.Poll(Now.AddSeconds(6));

        Assert.NotNull(watch.Current);
    }

    [Fact]
    public void NothingIsReportedWhileEliteIsClosed()
    {
        _files.WriteText(Log, WithMissing);
        DateTimeOffset? started = Written;
        var watch = Watch(_files, () => started);

        watch.Poll(Now);
        Assert.NotNull(watch.Current);

        started = null;
        watch.Poll(Now.AddSeconds(6));
        Assert.Null(watch.Current);
    }

    [Fact]
    public void ThePollReadsNothingItself()
    {
        _files.WriteText(Log, WithMissing);
        var started = Written;
        var work = new List<Action>();
        var watch = new BindingErrorsWatch(_files, Bindings, () => started, NullLogger.Instance) { Dispatch = work.Add };

        watch.Poll(Now);
        watch.Poll(Now.AddSeconds(6));

        Assert.Null(watch.Current);
        Assert.Single(work)();
        Assert.NotNull(watch.Current);
    }

    [Fact]
    public void ALockedLogIsSilentAndReadOnALaterLook()
    {
        _files.WriteText(Log, WithMissing);
        var started = Written;
        var locked = new LockableFiles(_files) { Locked = true };
        var watch = Watch(locked, () => started);

        watch.Poll(Now);
        Assert.Null(watch.Current);

        locked.Locked = false;
        watch.Poll(Now.AddSeconds(6));
        Assert.NotNull(watch.Current);
    }

    /// <summary>Only what the watch calls; anything else is a fault.</summary>
    private sealed class LockableFiles(MemoryFileSystem inner) : IFileSystem
    {
        public bool Locked { get; set; }

        public FileState? Stat(string path) => inner.Stat(path);

        public Stream? OpenRead(string path) => Locked ? throw new IOException("in use") : inner.OpenRead(path);

        public DateTime? FolderWritten(string folder) => throw new NotSupportedException();

        public string? ReadText(string path) => throw new NotSupportedException();

        public byte[]? ReadBytes(string path) => throw new NotSupportedException();

        public void WriteText(string path, string contents) => throw new NotSupportedException();

        public void WriteBytes(string path, byte[] contents) => throw new NotSupportedException();

        public void AppendText(string path, string contents) => throw new NotSupportedException();

        public void CreateFolder(string folder) => throw new NotSupportedException();

        public void Delete(string path) => throw new NotSupportedException();

        public void DeleteFolder(string folder) => throw new NotSupportedException();

        public void Copy(string from, string to) => throw new NotSupportedException();

        public IReadOnlyList<string> Enumerate(string folder, string pattern, bool recursive = false) =>
            throw new NotSupportedException();
    }
}
