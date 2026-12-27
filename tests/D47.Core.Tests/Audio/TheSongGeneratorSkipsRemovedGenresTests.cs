using System.Diagnostics;
using System.Text.Json;
using D47.Core.Audio;
using Xunit;

namespace D47.Core.Tests.Audio;

/// <summary><c>tools/music/with-lyrics.py</c> makes no song in a genre listed in <c>genres-removed.txt</c> (#3049).</summary>
[Trait("Category", "Integration")]
public sealed class TheSongGeneratorSkipsRemovedGenresTests : IDisposable
{
    private readonly string _source = Directory.CreateTempSubdirectory("d47-genres-removed").FullName;

    public void Dispose() => Directory.Delete(_source, recursive: true);

    [Fact]
    public void ARemovedGenreGivesItsPlaceToTheNextAndTheRestKeepTheirs()
    {
        var before = Dealt();
        File.WriteAllText(Path.Combine(_source, SungGenres.RemovedFile), $"{before[1].ToUpperInvariant()}\r\n\r\n{before[2]}");

        var after = Dealt();

        Assert.Equal([before[0], before[3], before[3], .. before[3..]], after);
    }

    [Fact]
    public void ASongWrittenBeforeItsGenreWasRemovedIsNotRendered()
    {
        File.WriteAllText(Path.Combine(_source, SungGenres.RemovedFile), "cowpunk\n");

        Assert.False(Run<bool>(
            """
            print(json.dumps(songs.place(None, {"theme": "journals", "folder": "docked", "style": "cowpunk"},
                                         {"title": "Mine", "lyrics": ""}, sys.argv[2], [])), file=answer)
            """));
        Assert.Contains("cowpunk was removed", File.ReadAllText(Path.Combine(_source, "with-lyrics.log")), StringComparison.Ordinal);
    }

    /// <summary>The genres of the docked folder's first eight journals songs.</summary>
    private string[] Dealt() => Run<string[]>(
        """
        print(json.dumps([songs.journals_genre("docked", attempt)[1][0] for attempt in range(8)]), file=answer)
        """);

    /// <summary>Runs a script with the module loaded as <c>songs</c>, against this test's own data folder.</summary>
    private T Run<T>(string script)
    {
        var root = AppContext.BaseDirectory;

        while (!File.Exists(Path.Combine(root, "d47.slnx")))
        {
            root = Path.GetDirectoryName(root) ?? throw new InvalidOperationException("d47.slnx not found");
        }

        const string Load = """
            import importlib.util, json, sys
            answer, sys.stdout = sys.stdout, sys.stderr
            spec = importlib.util.spec_from_file_location("with_lyrics", sys.argv[1])
            songs = importlib.util.module_from_spec(spec)
            spec.loader.exec_module(songs)

            """;

        var start = new ProcessStartInfo("python")
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        start.Environment["D47_MUSIC_SOURCE"] = _source;
        start.Environment["D47_ACE_STEP"] = _source;
        start.Environment["LOCALAPPDATA"] = _source;
        start.ArgumentList.Add("-I");
        start.ArgumentList.Add("-c");
        start.ArgumentList.Add(Load + script);
        start.ArgumentList.Add(Path.Combine(root, "tools", "music", "with-lyrics.py"));
        start.ArgumentList.Add(_source);

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();

        Assert.Equal(0, process.ExitCode);

        return JsonSerializer.Deserialize<T>(output)!;
    }
}
