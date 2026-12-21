using System.Text.RegularExpressions;
using D47.Core.Journal;

namespace D47.Core.Stories;

/// <summary>
/// The placeholders for the Commander's name in a story's spoken line. The panel shows the name there, and the recording says
/// <see cref="WrittenStory.CommanderName"/>.
/// </summary>
public static partial class CommanderPlaceholders
{
    /// <summary>The first word of the name.</summary>
    public const string First = "{commander-first}";

    /// <summary>The last word of the name.</summary>
    public const string Last = "{commander-last}";

    /// <summary>The full name.</summary>
    public const string Full = "{commander}";

    /// <summary>
    /// <paramref name="line"/> as it is said to every player. "Commander" and the placeholders after it, or placeholders side by
    /// side, are one "Commander".
    /// </summary>
    public static string Said(string line) => Together().Replace(line, WrittenStory.CommanderName);

    /// <summary><paramref name="line"/> with <paramref name="name"/> in it, or as <see cref="Said"/> when there is no name.</summary>
    public static string Shown(string line, string? name)
    {
        if (name?.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) is not { Length: > 0 } words)
        {
            return Said(line);
        }

        if (!name.Any(char.IsLower))
        {
            words = [.. words.Select(Capitalized)];
        }

        var full = string.Join(' ', words);

        return Placeholder().Replace(line, match => match.Value switch
        {
            First => words[0],
            Last => CommanderAddress.Surname(full) ?? full,
            _ => full,
        });
    }

    /// <summary>A word in capitals with only its first letter a capital.</summary>
    private static string Capitalized(string word)
    {
        var rest = Array.FindIndex(word.ToCharArray(), char.IsLetter) + 1;

        return word[..rest] + word[rest..].ToLowerInvariant();
    }

    private const string Any = @"\{commander(?:-first|-last)?\}";

    /// <summary>One placeholder.</summary>
    [GeneratedRegex(Any)]
    internal static partial Regex Placeholder();

    [GeneratedRegex(@"(?:\b(?i:commander)\s+)?" + Any + @"(?:\s+" + Any + ")*")]
    private static partial Regex Together();
}
