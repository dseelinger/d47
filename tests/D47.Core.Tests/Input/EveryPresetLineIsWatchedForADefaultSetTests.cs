using D47.Core.Input;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Input;

/// <summary>The general, ship, SRV and on-foot presets are each compared with the one before (#3097).</summary>
public class EveryPresetLineIsWatchedForADefaultSetTests
{
    private static readonly string Bindings = Path.GetFullPath("bindings");

    private static readonly string Game = Path.GetFullPath("game");

    private static readonly ActivePreset Custom = new("Custom", Path.Combine(Bindings, "Custom.4.2.binds"));

    private static readonly ActivePreset Travel = new("Travel", Path.Combine(Bindings, "Travel.4.2.binds"));

    private static readonly ActivePreset Shipped = new("KeyboardMouseOnly", Path.Combine(Game, "KeyboardMouseOnly.binds"));

    private static readonly ActivePreset OtherShipped = new("Empty", Path.Combine(Game, "Empty.binds"));

    private static readonly ActivePreset NotFound = new("Gone", null);

    private static PresetFallbackTracker From(params ActivePreset[] lines) => new(Bindings, lines, NullLogger.Instance);

    private static PresetFallback? After(PresetFallbackTracker tracker, params ActivePreset[] lines)
    {
        tracker.Follow(lines, loadedByD47: false, ["sim pit"]);

        return tracker.Current;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void AChangeOnOneLineAloneNamesThatLinesPresetAndTheProfiles(int line)
    {
        ActivePreset[] before = [Custom, Custom, Custom, Custom];
        before[line] = Travel;
        ActivePreset[] after = [.. before];
        after[line] = Shipped;

        var fallback = After(From(before), after);

        Assert.Equal("Travel", fallback?.From);
        Assert.Equal(["sim pit"], fallback?.Profiles);
    }

    [Fact]
    public void TheCopiesCountedAreThoseAtTheFirstChange()
    {
        var tracker = From(Custom, Custom, Custom, Custom);

        tracker.Follow([Custom, Shipped, Custom, Custom], loadedByD47: false, [], copies: 1);
        tracker.Follow([Custom, Shipped, Shipped, Custom], loadedByD47: false, [], copies: 2);

        Assert.Equal(1, tracker.Current?.Copies);
    }

    [Fact]
    public void LinesThatChangeTogetherNameTheFirstOfThem() =>
        Assert.Equal("Travel", After(From(Custom, Travel, Custom, Custom), Custom, Shipped, Shipped, Shipped)?.From);

    [Fact]
    public void LinesThatChangeOneAfterAnotherAreOneFallbackUntilAllAreBack()
    {
        var tracker = From(Custom, Custom, Custom, Custom);
        var first = After(tracker, Custom, Shipped, Custom, Custom);

        Assert.NotNull(first);
        Assert.Same(first, After(tracker, Custom, Shipped, Shipped, Custom));
        Assert.Same(first, After(tracker, Custom, Custom, Shipped, Custom));
        Assert.Same(first, After(tracker, Custom, Shipped, Shipped, Custom));
        Assert.Null(After(tracker, Custom, Travel, Custom, Custom));

        var second = After(tracker, Shipped, Travel, Custom, Custom);
        Assert.NotNull(second);
        Assert.NotSame(first, second);
    }

    [Fact]
    public void ALineAlwaysOnAShippedPresetSaysNothingAndDoesNotSilenceTheOthers()
    {
        var tracker = From(Custom, Custom, Custom, Shipped);

        Assert.Null(After(tracker, Custom, Custom, Custom, OtherShipped));
        Assert.NotNull(After(tracker, Custom, Shipped, Custom, OtherShipped));
        Assert.Null(After(tracker, Custom, Custom, Custom, OtherShipped));
        Assert.NotNull(After(tracker, Custom, Shipped, Custom, OtherShipped));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void AChangeBetweenTwoCustomPresetsSaysNothing(int line)
    {
        ActivePreset[] after = [Custom, Custom, Custom, Custom];
        after[line] = Travel;

        Assert.Null(After(From(Custom, Custom, Custom, Custom), after));
    }

    [Fact]
    public void AProfileD47LoadsIsNotAFallbackAndEndsOne()
    {
        var tracker = From(Custom, Custom, Custom, Custom);
        Assert.NotNull(After(tracker, Custom, Shipped, Custom, Custom));

        tracker.Follow([Custom, Shipped, Shipped, Custom], loadedByD47: true, []);
        Assert.Null(tracker.Current);

        Assert.Null(After(tracker, Custom, Shipped, Shipped, Custom));
        Assert.NotNull(After(tracker, Custom, Shipped, Shipped, Shipped));
    }

    [Fact]
    public void AFileThatWasNotFoundIsComparedWithTheOneBeforeIt()
    {
        var tracker = From(Custom, Custom, Custom, Custom);

        Assert.Null(After(tracker, Custom, NotFound, Custom, Custom));
        Assert.Null(After(tracker));
        Assert.Equal("Custom", After(tracker, Custom, Shipped, Custom, Custom)?.From);
    }

    [Theory]
    [InlineData("Custom", "Custom,Custom,Custom,Custom")]
    [InlineData("Custom\nTravel", "Custom,Travel,Custom,Custom")]
    [InlineData("\nCustom\n\nTravel\n", "Custom,Custom,Travel,Custom")]
    [InlineData("A\r\nB\r\nC\r\nD\r\nE", "A,B,C,D")]
    public void AMissingLineTakesTheFirstOne(string contents, string expected)
    {
        var files = new MemoryFileSystem();
        files.WriteText(Path.Combine(Bindings, "StartPreset.4.start"), contents);

        Assert.Equal(
            expected,
            string.Join(",", BindsResolver.ActivePresetNames(files, Bindings, NullLogger.Instance, out _)));
    }

    [Fact]
    public void EachPresetIsLookedUpAndParsedOnce()
    {
        var memory = new MemoryFileSystem();
        memory.WriteText(
            Path.Combine(Bindings, "StartPreset.4.start"), "Custom\nKeyboardMouseOnly\nCustom\nkeyboardmouseonly");
        memory.WriteText(Custom.SourceFile!, "<Root><A><Primary Device=\"Keyboard\" Key=\"Key_Q\" /></A></Root>");
        memory.WriteText(Shipped.SourceFile!, "<Root><A><Primary Device=\"Keyboard\" Key=\"Key_Z\" /></A></Root>");
        var files = new CountingFiles(memory);

        var resolved = BindsResolver.Resolve(files, Bindings, [Game], NullLogger.Instance);

        Assert.Equal([Custom.SourceFile, Shipped.SourceFile, Custom.SourceFile, Shipped.SourceFile], resolved.Presets.Select(preset => preset.SourceFile));
        Assert.Equal(["Key_Q", "Key_Z"], resolved.Binds.Bindings.Select(binding => binding.Key));
        Assert.Equal(2, files.GameSearches);
        Assert.Equal([Custom.SourceFile, Shipped.SourceFile], files.Opened.Where(path => path.EndsWith(".binds", StringComparison.Ordinal)));
    }

    private sealed class CountingFiles(MemoryFileSystem inner) : IFileSystem
    {
        public int GameSearches { get; private set; }

        public List<string> Opened { get; } = [];

        public IReadOnlyList<string> Enumerate(string folder, string pattern, bool recursive = false)
        {
            if (folder == Game)
            {
                GameSearches++;
            }

            return inner.Enumerate(folder, pattern, recursive);
        }

        public Stream? OpenRead(string path)
        {
            Opened.Add(path);

            return inner.OpenRead(path);
        }

        public FileState? Stat(string path) => throw new NotSupportedException();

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
    }
}
