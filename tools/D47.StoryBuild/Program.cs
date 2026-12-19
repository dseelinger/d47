using System.Text;
using D47.Core.Stories;
using D47.Knowledge;
using Microsoft.Extensions.Logging.Abstractions;

namespace D47.StoryBuild;

/// <summary>
/// Starts a story folder from the template or the minimal story, checks its <c>story.md</c>, and writes the built story into its <c>build</c>
/// folder. With <c>--json</c>, <c>check</c> and <c>build</c> print <see cref="StoryDocument.ToReportJson"/> alone.
/// </summary>
internal static class Program
{
    private const int Good = 0;

    private const int Bad = 1;

    private static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        try
        {
            return args switch
            {
                ["new", var folder, "--title", var title, "--id", var id, "--genre", var genre] => New(folder, title, id, genre, minimal: false),
                ["new", var folder, "--title", var title, "--id", var id, "--genre", var genre, "--minimal"] => New(folder, title, id, genre, minimal: true),
                ["check", var folder] => await ReadAsync(folder, build: false, json: false),
                ["check", var folder, "--json"] => await ReadAsync(folder, build: false, json: true),
                ["build", var folder] => await ReadAsync(folder, build: true, json: false),
                ["build", var folder, "--json"] => await ReadAsync(folder, build: true, json: true),
                _ => Usage(),
            };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Console.Error.WriteLine(ex.Message);
            return Bad;
        }
    }

    private static int Usage()
    {
        Console.Error.WriteLine("Usage: D47.StoryBuild new <story folder> --title <title> --id <id> --genre <genre> [--minimal]");
        Console.Error.WriteLine("       D47.StoryBuild check <story folder> [--json]");
        Console.Error.WriteLine("       D47.StoryBuild build <story folder> [--json]");
        return Bad;
    }

    private static int New(string folder, string title, string id, string genre, bool minimal)
    {
        using var resource = typeof(Program).Assembly.GetManifestResourceStream(minimal ? "story-minimal.md" : "story-template.md")!;
        using var template = new StreamReader(resource, Encoding.UTF8);
        var source = template.ReadToEnd();
        var text = minimal ? StoryTemplate.FillMinimal(source, title, id, genre) : StoryTemplate.Fill(source, title, id, genre);

        if (Path.Exists(folder))
        {
            Console.Error.WriteLine($"There is already a folder called \"{Path.GetFileName(Path.GetFullPath(folder))}\".");
            return Bad;
        }

        Directory.CreateDirectory(folder);

        var path = Path.GetFullPath(Path.Combine(folder, "story.md"));
        using var file = new StreamWriter(new FileStream(path, FileMode.CreateNew));
        file.Write(text);
        Console.WriteLine(path);

        return Good;
    }

    private static async Task<int> ReadAsync(string folder, bool build, bool json)
    {
        var text = await File.ReadAllTextAsync(Path.Combine(folder, "story.md"));
        var output = Path.GetFullPath(Path.Combine(folder, "build"));
        var document = await FindPlacesAsync(StoryDocument.Parse(text), Path.Combine(output, "places.json"));
        var good = document.Faults.Count == 0;

        if (build && good)
        {
            Write(document.Story, output, quiet: json);
        }

        if (json)
        {
            Console.Write(document.ToReportJson());
            return good ? Good : Bad;
        }

        foreach (var fault in document.Faults)
        {
            Console.WriteLine(fault);
        }

        foreach (var warning in document.Warnings)
        {
            Console.WriteLine($"warning, {warning}");
        }

        if (good)
        {
            Console.WriteLine("No faults");
        }

        return good ? Good : Bad;
    }

    /// <summary>Looks the places up, keeping each one found in <paramref name="kept"/>.</summary>
    private static async Task<StoryDocument> FindPlacesAsync(StoryDocument document, string kept)
    {
        using var systems = new SpanshStarSystemService(NullLogger<SpanshStarSystemService>.Instance);
        using var galaxy = new SpanshGalaxyService(NullLogger<SpanshGalaxyService>.Instance);

        var known = FoundPlaces.Read(File.Exists(kept) ? await File.ReadAllTextAsync(kept) : "{}");
        var before = known.ToJson();
        var found = await new StoryPlaces(systems, galaxy, known).FindAsync(document, CancellationToken.None);
        var after = known.ToJson();

        if (after != before)
        {
            Replace(kept, after);
        }

        return found;
    }

    private static void Write(WrittenStory story, string build, bool quiet)
    {
        foreach (var (name, json) in new[]
                 {
                     ("card.json", StoryDocument.CardJson(story)),
                     ("story.json", StoryDocument.StoryJson(story)),
                     ("lines.json", StoryDocument.LinesJson(story)),
                     ("assets.json", StoryDocument.AssetsJson(story)),
                 })
        {
            var path = Path.Combine(build, name);
            Replace(path, json);

            if (!quiet)
            {
                Console.WriteLine(path);
            }
        }
    }

    /// <summary>Writes the file whole or not at all.</summary>
    private static void Replace(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        var partial = path + ".tmp";
        File.WriteAllText(partial, text);
        File.Move(partial, path, overwrite: true);
    }
}
