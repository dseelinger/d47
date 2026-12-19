using D47.Core.Adventures;

namespace D47.Core.Stories;

/// <summary>Which of a story's cast the Commander has been introduced to.</summary>
public static class StoryIntroductions
{
    /// <summary>Whether cast member <paramref name="castId"/> may be answered: introduced, or with no role to introduce.</summary>
    public static bool Met(Story story, StorySecret secret, string castId)
    {
        ArgumentNullException.ThrowIfNull(story);
        ArgumentNullException.ThrowIfNull(secret);

        return story.Introduced.Contains(castId, StringComparer.Ordinal)
               || secret.Cast.FirstOrDefault(member => string.Equals(member.Id, castId, StringComparison.Ordinal)) is not { Role.Length: > 0 };
    }
}
