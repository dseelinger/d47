using System.Text;
using D47.Core.Stories;
using D47.Knowledge;
using Microsoft.Extensions.Logging.Abstractions;

namespace D47.StoryBuild;

/// <summary>Checks a story folder's <c>story.md</c>, and writes the built story into its <c>build</c> folder.</summary>
internal static class Program
{
    private const int Good = 0;

    private const int Bad = 1;

    private static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        if (args is not ["check" or "build", var folder])
        {
            Console.Error.WriteLine("Usage: D47.StoryBuild check <story folder>");
            Console.Error.WriteLine("       D47.StoryBuild build <story folder>");
            return Bad;
        }

        string text;

        try
        {
            text = await File.ReadAllTextAsync(Path.Combine(folder, "story.md"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(ex.Message);
            return Bad;
        }

        using var systems = new SpanshStarSystemService(NullLogger<SpanshStarSystemService>.Instance);
        using var galaxy = new SpanshGalaxyService(NullLogger<SpanshGalaxyService>.Instance);

        var document = await new StoryPlaces(systems, galaxy).FindAsync(StoryDocument.Parse(text), CancellationToken.None);

        foreach (var fault in document.Faults)
        {
            Console.WriteLine(fault);
        }

        foreach (var warning in document.Warnings)
        {
            Console.WriteLine($"warning, {warning}");
        }

        if (document.Faults.Count > 0)
        {
            return Bad;
        }

        Console.WriteLine("No faults");

        if (args[0] == "build")
        {
            Write(document.Story, Path.GetFullPath(Path.Combine(folder, "build")));
        }

        return Good;
    }

    private static void Write(WrittenStory story, string build)
    {
        Directory.CreateDirectory(build);

        foreach (var (name, json) in new[]
                 {
                     ("card.json", story.ToCardJson()),
                     ("story.json", story.ToStoryJson()),
                     ("lines.json", story.ToLinesJson()),
                     ("assets.json", story.ToAssetsJson()),
                 })
        {
            var path = Path.Combine(build, name);
            File.WriteAllText(path, json);
            Console.WriteLine(path);
        }
    }
}
