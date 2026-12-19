using D47.Core.Characters;
using D47.Core.Configuration;
using D47.Core.Stories;

namespace D47.App.Panel;

/// <summary>The running story and the cast it has introduced, in the order they were introduced.</summary>
public sealed record RunningCast(string StoryId, string Title, IReadOnlyList<StoryCastMember> Members)
{
    /// <summary>Whether the story is a written one, whose narrator cannot be talked to.</summary>
    public bool Written { get; init; }
}

/// <summary>What Commander › Assets › Characters reads from the app, shared by the window and the headset.</summary>
/// <param name="Story">The running story's introduced cast for a Commander, or null when none is running.</param>
/// <param name="Distance">Light years between two systems, or null when unknown.</param>
/// <param name="CastVoices">Changes a story cast member's voice, or null when the host offers none.</param>
public sealed record CharactersHost(
    Func<CharacterStore> Store,
    SettingsService Settings,
    Func<string?, RunningCast?> Story,
    Func<string, string, CancellationToken, Task<double?>> Distance,
    CastVoiceSurface? CastVoices = null);
