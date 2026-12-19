using System.Text.RegularExpressions;

namespace D47.Core.Stories;

/// <summary>The blank <c>story.md</c> an author starts from.</summary>
public static partial class StoryTemplate
{
    private const string TitleBlank = "# <Story title>";

    private const string IdBlank = "id: <lower-case-words-joined-by-hyphens>";

    private const string GenreBlank = "genre: <genre>";

    /// <summary>Tells the author to delete the prompts this takes out.</summary>
    private const string DeleteTheOthers = " Keep that one and delete the other nine.";

    [GeneratedRegex(@"^## Genre\n.*?(?=^## )", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex GenreSection();

    [GeneratedRegex(@"^### (?<genre>.+)\n(?:(?!^#{1,3} ).*\n)*", RegexOptions.Multiline)]
    private static partial Regex Prompts();

    /// <summary>
    /// The template with the title, id and genre filled in and only that genre's prompts. Throws
    /// <see cref="ArgumentException"/>, its message for the author, for a value a story cannot have.
    /// </summary>
    public static string Fill(string template, string title, string id, string genre)
    {
        ArgumentNullException.ThrowIfNull(template);

        var (text, known) = Blanks(template, title, id, genre);

        text = Once(text, DeleteTheOthers, string.Empty);

        return GenreSection().Replace(
            text,
            section => Prompts().Replace(section.Value, prompts => prompts.Groups["genre"].Value == known ? prompts.Value : string.Empty));
    }

    /// <summary>The minimal story with the title, id and genre filled in. Throws as <see cref="Fill"/> does.</summary>
    public static string FillMinimal(string minimal, string title, string id, string genre)
    {
        ArgumentNullException.ThrowIfNull(minimal);

        return Blanks(minimal, title, id, genre).Text;
    }

    private static (string Text, string Genre) Blanks(string template, string title, string id, string genre)
    {
        title = StoryOutline.Spaces().Replace(title.Trim(), " ");

        if (title.Length == 0 || title.AsSpan().ContainsAny('<', '>'))
        {
            throw new ArgumentException("The title needs at least one word, and cannot have < or > in it.");
        }

        if (!StoryDocument.IsId(id))
        {
            throw new ArgumentException($"The id \"{id}\" is not lower-case letters and numbers joined by hyphens.");
        }

        var known = StoryCard.Genres.FirstOrDefault(name => string.Equals(name, genre, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"\"{genre}\" is not a genre; the genres are {string.Join(", ", StoryCard.Genres)}.");

        var text = template.ReplaceLineEndings("\n");

        text = Once(text, TitleBlank, $"# {title}");
        text = Once(text, IdBlank, $"id: {id}");
        text = Once(text, GenreBlank, $"genre: {known}");

        return (text, known);
    }

    private static string Once(string text, string old, string replacement)
    {
        var at = text.IndexOf(old, StringComparison.Ordinal);

        if (at < 0 || text.IndexOf(old, at + 1, StringComparison.Ordinal) >= 0)
        {
            throw new InvalidOperationException($"The template does not have \"{old}\" in it once.");
        }

        return string.Concat(text.AsSpan(0, at), replacement, text.AsSpan(at + old.Length));
    }
}
