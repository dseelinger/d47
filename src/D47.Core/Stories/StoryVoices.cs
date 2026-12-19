using D47.Core.Audio;
using D47.Core.Configuration;
using D47.Core.Messages;
using D47.Core.Speech;

namespace D47.Core.Stories;

/// <summary>
/// Who speaks one story line: the role it is spoken as, who it is posted from, the cast member when it is one, and the
/// voice pinned to that member.
/// </summary>
public sealed record StoryLineVoice(VoiceRole Role, string From, StorySpeakerShown? Cast = null, PinnedVoice? Pinned = null)
{
    /// <summary>The cast member's line for the writer: who they are and how they speak.</summary>
    public string? Who { get; init; }

    /// <summary>The language the member speaks; null for English.</summary>
    public string? Language { get; init; }

    /// <summary>The written story's core, when it speaks; null otherwise.</summary>
    public Persona.Persona? Core { get; init; }

    /// <summary>The recording a written story's line plays; null for a line of any other story.</summary>
    public StoryRecording? Recording { get; init; }

    /// <summary>The picture name of the line's own picture; null when it is shown with its speaker's.</summary>
    public string? Picture { get; init; }

    /// <summary>The name the line is said and shown under; null for the narrator, and for the ship in a story that is not a written one.</summary>
    public string? Name => Cast?.Name ?? Core?.Name;

    /// <summary>Whether the narrator speaks it, for the ship's lines while a stock core is aboard as well.</summary>
    public bool Narrated => Role == VoiceRole.Narrator;
}

/// <summary>
/// A cast member as the Commander meets it: its story, the version shown, the voice the story pinned, and the voice it
/// speaks in now.
/// </summary>
public sealed record StoryCastMember(string StoryId, string Title, StorySpeakerShown Shown, PinnedVoice Pinned, PinnedVoice Speaks)
{
    /// <summary>What the provider calls the voice the member speaks in, where the Commander's choice or the pairing recorded it.</summary>
    public string? SpeaksName { get; init; }

    /// <summary>The language the member speaks, from <see cref="StorySpeaker.Language"/>; null for English.</summary>
    public string? Language { get; init; }

    /// <summary>Who the member is to the Commander, from <see cref="StorySpeaker.Role"/>; null when the story has none.</summary>
    public string? Role { get; init; }

    /// <summary>Whether the member is heard only in recordings or messages, from <see cref="StorySpeaker.Recorded"/>.</summary>
    public bool Recorded { get; init; }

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

/// <summary>What is on this PC for a story's cast to speak with.</summary>
public sealed record CastVoicesHere(bool Kokoro, bool Chatterbox, bool OwnRecording)
{
    /// <summary>Whether a key is stored for a provider id; null when every key is.</summary>
    public Func<string, bool>? HasKey { get; init; }

    /// <summary>Whether Chatterbox Multilingual and the dictionary it reads Japanese with are both here.</summary>
    public bool ChatterboxJapanese { get; init; } = true;

    /// <summary>Everything installed and recorded.</summary>
    public static CastVoicesHere All { get; } = new(true, true, true);
}

/// <summary>Who speaks each story line, and what a story's cast needs on this PC before it can speak.</summary>
public static class StoryVoices
{
    /// <summary>
    /// The voice of a line by <paramref name="speaker"/>. The ship is the core aboard, or the narrator while that core is
    /// stock; a cast member speaks in the voice <paramref name="choices"/> holds for the version a Commander of
    /// <paramref name="gender"/> meets, or else its pinned voice. A speaker the story does not cast is the ship's. A
    /// member's link is the one <see cref="CastLink.Of"/> gives for <paramref name="aboard"/>, those in the cockpit,
    /// <paramref name="onCarrier"/> and <paramref name="carrier"/>; their effects are always applied.
    /// </summary>
    public static StoryLineVoice Of(
        string? speaker, StorySecret secret, string? gender, Persona.Persona? core, IReadOnlyDictionary<string, StoryVoiceChoice>? choices = null,
        ShipSpeech? ship = null, IReadOnlyCollection<string>? aboard = null, IReadOnlyCollection<string>? onCarrier = null, CarrierFix? carrier = null)
    {
        ArgumentNullException.ThrowIfNull(secret);

        if (speaker == StorySpeaker.Narrator || (core?.Stock == true && IsShip(speaker, secret)))
        {
            return new StoryLineVoice(VoiceRole.Narrator, MessageStore.Narrator);
        }

        if (Member(secret, speaker) is not { } member)
        {
            return new StoryLineVoice(VoiceRole.ShipAi, (core ?? Persona.PersonaCatalog.Covas).Id);
        }

        var shown = member.Shown(secret.Id, gender);
        var voice = Voice(member, shown, choices, ship);

        return new StoryLineVoice(
            VoiceRole.Crew,
            shown.Name,
            shown,
            Linked(voice, CastLink.Of(member, aboard?.Contains(member.Id) == true, onCarrier?.Contains(member.Id) == true, carrier)))
        {
            Who = member.Who,
            Language = member.Language,
        };
    }

    /// <summary>
    /// The voice a member speaks in: the Commander's choice for the version shown, falling back to the member's own
    /// voice (see <see cref="Own"/>), or the member's own voice alone.
    /// </summary>
    public static PinnedVoice Voice(
        StorySpeaker member, StorySpeakerShown shown, IReadOnlyDictionary<string, StoryVoiceChoice>? choices, ShipSpeech? ship = null)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(shown);

        var pinned = Own(member, shown, ship);

        return choices?.GetValueOrDefault(shown.Picture) is { } choice
               && TtsProviderCatalog.Selected(choice.Provider).SpeaksIn(member.Language, choice.Voice)
            ? new PinnedVoice(choice.Provider, choice.Voice) { Link = member.Link, Effects = member.Effects, Key = shown.Picture, Fallback = pinned }
            : pinned;
    }

    /// <summary>
    /// The voice a member speaks in without a choice: the story's voice for a pinned member, else the voice paired with
    /// it on the ship's provider, or that provider's crew voice. Without a <paramref name="ship"/> every member keeps the
    /// story's voice.
    /// </summary>
    public static PinnedVoice Own(StorySpeaker member, StorySpeakerShown shown, ShipSpeech? ship)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(shown);

        return (shown.Pinned || ship is null
                ? new PinnedVoice(shown.Provider, shown.Voice)
                : new PinnedVoice(ship.Provider, ship.VoiceFor(shown.Picture)))
            with { Link = member.Link, Effects = member.Effects };
    }

    private static PinnedVoice Linked(PinnedVoice voice, double? link) =>
        voice with { Link = link, Fallback = voice.Fallback is { } fallback ? Linked(fallback, link) : null };

    /// <summary>Whether a line by <paramref name="speaker"/> is the ship's: named so, or naming nobody the story casts.</summary>
    public static bool IsShip(string? speaker, StorySecret secret)
    {
        ArgumentNullException.ThrowIfNull(secret);

        return speaker != StorySpeaker.Narrator && Member(secret, speaker) is null;
    }

    /// <summary>
    /// What the cast of <paramref name="secret"/>, as a Commander of <paramref name="gender"/> meets it, needs and does
    /// not have here, one sentence each; empty when every voice is ready.
    /// </summary>
    public static IReadOnlyList<string> Missing(
        StorySecret secret, string? gender, CastVoicesHere here, IReadOnlyDictionary<string, StoryVoiceChoice>? choices = null, ShipSpeech? ship = null)
    {
        ArgumentNullException.ThrowIfNull(secret);
        ArgumentNullException.ThrowIfNull(here);

        var voices = Voices(secret, gender, choices, ship);
        var missing = new List<string>();

        foreach (var provider in voices
            .Select(voice => TtsProviderCatalog.Selected(voice.Provider))
            .Where(provider => provider.NeedsKey && here.HasKey?.Invoke(provider.Id) == false)
            .DistinctBy(provider => provider.Id))
        {
            missing.Add($"Add your {provider.Name} API key under Settings, Providers, Speech synthesis.");
        }

        if (!here.Chatterbox && voices.Any(voice => voice.Provider == StorySpeaker.Chatterbox))
        {
            missing.Add($"Download Chatterbox, about {ChatterboxAssets.TotalMegabytes:0} MB, under Settings, Providers, Speech synthesis.");
        }

        if (!here.ChatterboxJapanese && SpeaksJapaneseOnChatterbox(secret, gender, choices, ship))
        {
            missing.Add(
                $"Download Chatterbox Japanese, about {ChatterboxMultilingualAssets.TotalMegabytesText} MB, under Settings, Providers, Speech synthesis.");
        }

        if (!here.Kokoro && voices.Any(voice => voice.Provider == StorySpeaker.Kokoro))
        {
            missing.Add($"Download the Kokoro local voice, about {KokoroAssets.TotalMegabytes:0} MB, under Settings, Providers, Speech synthesis.");
        }

        if (!here.OwnRecording && voices.Any(voice => voice.Provider == StorySpeaker.Chatterbox && voice.Voice == StorySpeaker.Own))
        {
            missing.Add("Record your voice under Settings, Your voice.");
        }

        return missing;
    }

    /// <summary>The ship's message when a story cannot be picked until its voices are ready.</summary>
    public static string CannotStart(string title, IReadOnlyList<string> missing) =>
        $"{title} cannot start until its voices are ready. {string.Join(" ", missing)}";

    /// <summary>The ship's message when a running story is paused because a voice it needs is gone.</summary>
    public static string Paused(string title, IReadOnlyList<string> missing) =>
        $"{title} is paused because a voice it needs is not ready. {string.Join(" ", missing)} Then resume it on the Stories page.";

    /// <summary>Whether a story line by any member of the cast would be spoken by the given provider.</summary>
    public static bool Uses(StorySecret secret, string? gender, string providerId, IReadOnlyDictionary<string, StoryVoiceChoice>? choices = null, ShipSpeech? ship = null)
    {
        ArgumentNullException.ThrowIfNull(secret);

        return Voices(secret, gender, choices, ship).Any(voice => string.Equals(voice.Provider, providerId, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Whether a member who speaks Japanese speaks in a Chatterbox voice, as a Commander of <paramref name="gender"/> meets the cast.</summary>
    public static bool SpeaksJapaneseOnChatterbox(
        StorySecret secret, string? gender, IReadOnlyDictionary<string, StoryVoiceChoice>? choices = null, ShipSpeech? ship = null)
    {
        ArgumentNullException.ThrowIfNull(secret);

        return secret.Cast.Any(member =>
            member.Language is { } language
            && string.Equals(SpokenLanguage.Primary(language), SpokenLanguage.Japanese, StringComparison.OrdinalIgnoreCase)
            && string.Equals(
                Voice(member, member.Shown(secret.Id, gender), choices, ship).ProviderId,
                StorySpeaker.Chatterbox,
                StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The provider and voice each member speaks in, as a Commander of <paramref name="gender"/> meets it.</summary>
    private static List<(string Provider, string Voice)> Voices(
        StorySecret secret, string? gender, IReadOnlyDictionary<string, StoryVoiceChoice>? choices, ShipSpeech? ship) =>
        [.. secret.Cast.Select(member => member.Shown(secret.Id, gender))
            .Select(shown => choices?.GetValueOrDefault(shown.Picture) is { } choice
                ? (choice.Provider, choice.Voice)
                : shown.Pinned || ship is null ? (shown.Provider, shown.Voice) : (ship.Provider, ship.VoiceFor(shown.Picture)))];

    private static StorySpeaker? Member(StorySecret secret, string? speaker) =>
        speaker is null ? null : secret.Cast.FirstOrDefault(member => string.Equals(member.Id, speaker, StringComparison.Ordinal));
}
