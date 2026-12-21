using D47.Core.Audio;
using D47.Core.Configuration;
using D47.Core.Interface;

namespace D47.Core.Stories;

/// <summary>
/// Who speaks one story line: the role it is spoken as, who it is posted from, the cast member when it is one, and the
/// voice that member answers in.
/// </summary>
public sealed record StoryLineVoice(VoiceRole Role, string From, StorySpeakerShown? Cast = null, PinnedVoice? Pinned = null)
{
    /// <summary>The cast member's line for the writer: who they are and how they speak.</summary>
    public string? Who { get; init; }

    /// <summary>The story's core, when it speaks; null otherwise.</summary>
    public Persona.Persona? Core { get; init; }

    /// <summary>Whether the story's Commander speaks, who is not a cast member.</summary>
    public bool IsCommander { get; init; }

    /// <summary>The recording the line plays; null for a reply to the Commander.</summary>
    public StoryRecording? Recording { get; init; }

    /// <summary>The line with the Commander's name in it, to show in place of its text; null when it is shown as its text.</summary>
    public string? Shown { get; init; }

    /// <summary>The picture name of the line's own picture; null when it is shown with its speaker's.</summary>
    public string? Picture { get; init; }

    /// <summary>The name the line is said and shown under; null for the narrator.</summary>
    public string? Name => Cast?.Name ?? Core?.Name ?? (IsCommander ? WrittenStory.CommanderName : null);

    /// <summary>The picture name of the core's or the Commander's portrait; null for the narrator and a cast member.</summary>
    public string? Portrait => Core is { } core ? SpeakerPictures.Core(core.Id) : IsCommander ? SpeakerPictures.StoryCommander : null;
}

/// <summary>
/// A cast member as the Commander meets it: its story, how it is shown, the voice it has without a choice of the
/// Commander's, and the voice it speaks in now.
/// </summary>
public sealed record StoryCastMember(string StoryId, string Title, StorySpeakerShown Shown, PinnedVoice Pinned, PinnedVoice Speaks)
{
    /// <summary>What the provider calls the voice the member speaks in, where the Commander's choice or the pairing recorded it.</summary>
    public string? SpeaksName { get; init; }

    /// <summary>Who the member is to the Commander.</summary>
    public string? Role { get; init; }

    /// <summary>The <see cref="D47Settings.StoryVoices"/> key.</summary>
    public string Key => Shown.Picture;
}

/// <summary>
/// The provider the ship speaks through, and the voices paired with the cast on it, keyed as
/// <see cref="D47Settings.StoryVoices"/>; a pairing for another provider is ignored.
/// </summary>
public sealed record ShipSpeech(string Provider, IReadOnlyDictionary<string, StoryVoiceChoice>? Pairings = null)
{
    /// <summary>The voice paired with <paramref name="picture"/> on <see cref="Provider"/>; empty for the crew voice.</summary>
    public string VoiceFor(string picture) =>
        Pairings?.GetValueOrDefault(picture) is { } pairing && string.Equals(pairing.Provider, Provider, StringComparison.OrdinalIgnoreCase)
            ? pairing.Voice
            : string.Empty;
}

/// <summary>The voice a story's cast member answers the Commander in.</summary>
public static class StoryVoices
{
    /// <summary>
    /// The voice a member speaks in: the Commander's choice, falling back to the member's own voice (see <see cref="Own"/>), or the
    /// member's own voice alone.
    /// </summary>
    public static PinnedVoice Voice(
        StorySpeakerShown shown, double? link, IReadOnlyDictionary<string, StoryVoiceChoice>? choices, ShipSpeech? ship)
    {
        ArgumentNullException.ThrowIfNull(shown);

        var own = Own(shown, link, ship);

        return choices?.GetValueOrDefault(shown.Picture) is { } choice
            ? new PinnedVoice(choice.Provider, choice.Voice) { Link = link, Key = shown.Picture, Fallback = own }
            : own;
    }

    /// <summary>
    /// The voice a member speaks in without a choice: the one paired with it on the ship's provider, or that provider's crew voice.
    /// </summary>
    public static PinnedVoice Own(StorySpeakerShown shown, double? link, ShipSpeech? ship)
    {
        ArgumentNullException.ThrowIfNull(shown);

        return new PinnedVoice(ship?.Provider ?? string.Empty, ship?.VoiceFor(shown.Picture) ?? string.Empty) { Link = link };
    }
}
