using System.Globalization;
using D47.Core.Callouts;

namespace D47.Core.Stories;

/// <summary>What a line posted for a story outside its chapters was. Only <see cref="Line"/> is posted; the others are read from kept messages.</summary>
public enum StoryLineKind
{
    Line,
    Clue,
    Reaction,
    Ending,
}

/// <summary>The keys of the lines a story says outside its chapters.</summary>
public static class StoryLines
{
    public const string KeyPrefix = "story.line.";

    private const string CluePrefix = "story.clue.";

    private const string ReactionPrefix = "story.reaction.";

    private const string EndingPrefix = "story.end.";

    /// <summary>Between a reaction's session and the id of the member who spoke it, which may contain dots or digits.</summary>
    private const char SpokenBy = '/';

    public static string Key(string storyId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storyId);

        return KeyPrefix + storyId;
    }

    /// <summary>The story a key belongs to and what the line was; null for any other key, a chapter's included.</summary>
    public static (string StoryId, StoryLineKind Kind)? Parse(string key)
    {
        ArgumentNullException.ThrowIfNull(key);

        if (key.StartsWith(EndingPrefix, StringComparison.Ordinal))
        {
            return (key[EndingPrefix.Length..], StoryLineKind.Ending);
        }

        if (key.StartsWith(KeyPrefix, StringComparison.Ordinal))
        {
            return (key[KeyPrefix.Length..], StoryLineKind.Line);
        }

        if (CalloutKey.Split(key, CluePrefix, NumberStyles.None) is var (clue, _))
        {
            return (clue, StoryLineKind.Clue);
        }

        return Reaction(key) is { } reaction ? (reaction, StoryLineKind.Reaction) : null;
    }

    /// <summary>The story of a reaction's key, <c>story.reaction.{story}.{session}</c>, with <c>/{member}</c> after it for a spoken one; null for any other key.</summary>
    private static string? Reaction(string key)
    {
        var by = key.IndexOf(SpokenBy, StringComparison.Ordinal);

        return by != key.Length - 1 && CalloutKey.Split(by < 0 ? key : key[..by], ReactionPrefix, NumberStyles.None) is var (storyId, _) ? storyId : null;
    }
}
