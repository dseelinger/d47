using D47.Core.Interface;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Interface;

/// <summary>The EDHM theme is re-read when its file moves, a failed read keeps the last theme and is tried again, and the file is never written.</summary>
public sealed class TheEdhmThemeIsReReadWhenEdhmRewritesItTests
{
    private const string _path = "C:/d47-test/EDHM_UI/ODYSS/EDHM/EDHM-Ini/ThemeSettings.json";

    private static readonly DateTimeOffset Start = new(2026, 12, 17, 20, 0, 0, TimeSpan.Zero);

    private readonly MemoryFileSystem _files = new();

    private int _changed;

    private EdhmThemeWatch Watch(IFileSystem? files = null) =>
        new(files ?? _files, _path, NullLogger.Instance) { Dispatch = work => work() };

    private void Write(uint stars) => _files.WriteText(_path, new EdhmThemeFile().Colour(EdhmElement.Stars, stars).Json());

    private static (byte R, byte G, byte B) Stars(EdhmThemeWatch watch) => watch.Current!.Colour(EdhmElement.Stars, (0, 0, 0));

    private void Poll(EdhmThemeWatch watch, DateTimeOffset now) => watch.Poll(now, () => _changed++);

    [Fact]
    public void AMissingFileGivesNoTheme()
    {
        var watch = Watch();

        Assert.False(watch.Read());
        Poll(watch, Start);

        Assert.Null(watch.Current);
        Assert.Equal(0, _changed);
    }

    [Fact]
    public void AThemeAppliedInEdhmIsReadOnTheNextPoll()
    {
        Write(0xFFCB00);
        var watch = Watch();
        Assert.True(watch.Read());

        Poll(watch, Start);
        Assert.Equal(0, _changed);

        Write(0x00FF00);
        Poll(watch, Start.AddMilliseconds(100));

        Assert.Equal(1, _changed);
        Assert.Equal((0x00, 0xFF, 0x00), Stars(watch));
    }

    [Fact]
    public void AFileThatAppearsLaterIsRead()
    {
        var watch = Watch();
        watch.Read();

        Write(0xFFCB00);
        Poll(watch, Start);

        Assert.Equal(1, _changed);
        Assert.Equal((0xFF, 0xCB, 0x00), Stars(watch));
    }

    [Fact]
    public void AnUnreadableFileKeepsTheThemeAndIsTriedAgain()
    {
        Write(0xFFCB00);
        var stamps = new StalledStamp(_files);
        var watch = Watch(stamps);
        watch.Read();

        _files.WriteText(_path, "{ \"ui_groups\": [");
        Poll(watch, Start);

        Assert.Equal(0, _changed);
        Assert.Equal((0xFF, 0xCB, 0x00), Stars(watch));

        // EDHM finishes the write without the stamp moving, as a file held open can.
        stamps.Freeze();
        Write(0x00FF00);

        Poll(watch, Start + EdhmThemeWatch.RetryEvery - TimeSpan.FromMilliseconds(100));
        Assert.Equal((0xFF, 0xCB, 0x00), Stars(watch));

        Poll(watch, Start + EdhmThemeWatch.RetryEvery);
        Assert.Equal(1, _changed);
        Assert.Equal((0x00, 0xFF, 0x00), Stars(watch));
    }

    [Fact]
    public void AFileThatGoesMissingKeepsTheTheme()
    {
        Write(0xFFCB00);
        var watch = Watch();
        watch.Read();

        _files.Delete(_path);
        Poll(watch, Start);

        Assert.Equal(0, _changed);
        Assert.Equal((0xFF, 0xCB, 0x00), Stars(watch));
    }

    [Fact]
    public void ThePollReturnsBeforeTheReadIsDone()
    {
        Write(0xFFCB00);
        var held = new List<Action>();
        var watch = new EdhmThemeWatch(_files, _path, NullLogger.Instance) { Dispatch = held.Add };

        Poll(watch, Start);
        Poll(watch, Start.AddMilliseconds(100));

        var read = Assert.Single(held);
        Assert.Null(watch.Current);

        read();

        Assert.Equal(1, _changed);
        Assert.NotNull(watch.Current);
    }

    [Fact]
    public void NothingIsEverWritten()
    {
        Write(0xFFCB00);
        var watch = Watch(new ReadOnly(_files));

        watch.Read();
        Write(0x00FF00);
        Poll(watch, Start);

        Assert.Equal((0x00, 0xFF, 0x00), Stars(watch));
    }

    /// <summary>Stats a file at the stamp it had when frozen.</summary>
    private sealed class StalledStamp(MemoryFileSystem inner) : ReadOnly(inner)
    {
        private FileState? _frozen;

        public void Freeze() => _frozen = Inner.Stat(_path);

        public override FileState? Stat(string path) => _frozen ?? Inner.Stat(path);
    }

    /// <summary>Reads through to <paramref name="inner"/> and fails the test on any write.</summary>
    private class ReadOnly(MemoryFileSystem inner) : IFileSystem
    {
        protected MemoryFileSystem Inner => inner;

        public virtual FileState? Stat(string path) => inner.Stat(path);

        public DateTime? FolderWritten(string folder) => inner.FolderWritten(folder);

        public string? ReadText(string path) => inner.ReadText(path);

        public byte[]? ReadBytes(string path) => inner.ReadBytes(path);

        public Stream? OpenRead(string path) => inner.OpenRead(path);

        public IReadOnlyList<string> Enumerate(string folder, string pattern, bool recursive = false) => inner.Enumerate(folder, pattern, recursive);

        public void WriteText(string path, string contents) => throw Written(path);

        public void WriteBytes(string path, byte[] contents) => throw Written(path);

        public void AppendText(string path, string contents) => throw Written(path);

        public void CreateFolder(string folder) => throw Written(folder);

        public void Delete(string path) => throw Written(path);

        public void DeleteFolder(string folder) => throw Written(folder);

        public void Copy(string from, string to) => throw Written(to);

        private static InvalidOperationException Written(string path) => new($"wrote to {path}");
    }
}
