using D47.Core.Audio;
using D47.Core.Configuration;

namespace D47.Core.Stories;

/// <summary>
/// A story line's own voice: the provider and voice that speak it whatever the slot settings say, and the sound the
/// story gives its speaker.
/// </summary>
public sealed record PinnedVoice(string ProviderId, string VoiceId)
{
    /// <summary>Whether <see cref="VoiceId"/> is empty: the provider's crew voice rather than a named one.</summary>
    public bool IsCrewVoice => VoiceId.Length == 0;

    /// <summary>Signal strength, 0 to 1, of the comms link the speaker is heard through; null for none.</summary>
    public double? Link { get; init; }

    /// <summary>The <see cref="Configuration.D47Settings.StoryVoices"/> key of the member, when the Commander chose this voice.</summary>
    public string? Key { get; init; }

    /// <summary>The voice the story pinned, spoken when the chosen one fails; null when this is the pinned voice.</summary>
    public PinnedVoice? Fallback { get; init; }
}

/// <summary>
/// A chosen cast voice that speaks a sentence in the story's pinned voice when the chosen provider throws a
/// <see cref="TtsException"/>, and reports why; a model that is not downloaded is not reported as a failure.
/// </summary>
public sealed class FallingBackTtsProvider(ITtsProvider chosen, ITtsProvider pinned, string pinnedVoice, Action<string> failed)
    : ITtsProvider
{
    /// <summary>Whether every sentence goes to the pinned voice without asking the chosen one.</summary>
    public bool AlwaysFallBack { get; init; }

    public string Id => chosen.Id;

    public string Name => chosen.Name;

    public Task<VoiceCatalogue> ListVoicesAsync(CancellationToken cancellationToken = default) =>
        chosen.ListVoicesAsync(cancellationToken);

    public string Billable(string text) => chosen.Billable(text);

    public string? Phonemes(string text, VoiceSelection voice) => chosen.Phonemes(text, voice);

    public bool ReadsAudioTags => chosen.ReadsAudioTags;

    public bool Performs(string tag) => chosen.Performs(tag);

    public int GroupsSentencesUpTo => chosen.GroupsSentencesUpTo;

    public async Task<AudioClip> SynthesizeAsync(string text, VoiceSelection voice, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(voice);

        if (AlwaysFallBack)
        {
            return await pinned.SynthesizeAsync(text, voice with { VoiceId = pinnedVoice, Name = null }, cancellationToken).ConfigureAwait(false);
        }

        try
        {
            return await chosen.SynthesizeAsync(text, voice, cancellationToken).ConfigureAwait(false);
        }
        catch (TtsException ex)
        {
            if (ex.Fault != TtsFault.NotDownloaded)
            {
                failed(ex.Message);
            }

            return await pinned.SynthesizeAsync(text, voice with { VoiceId = pinnedVoice, Name = null }, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<ArrivingClip> StreamAsync(string text, VoiceSelection voice, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(voice);

        if (AlwaysFallBack)
        {
            return await pinned.StreamAsync(text, voice with { VoiceId = pinnedVoice, Name = null }, cancellationToken).ConfigureAwait(false);
        }

        try
        {
            return await chosen.StreamAsync(text, voice, cancellationToken).ConfigureAwait(false);
        }
        catch (TtsException ex)
        {
            if (ex.Fault != TtsFault.NotDownloaded)
            {
                failed(ex.Message);
            }

            return await pinned.StreamAsync(text, voice with { VoiceId = pinnedVoice, Name = null }, cancellationToken).ConfigureAwait(false);
        }
    }
}

/// <summary>The comms link a cast member is heard through.</summary>
public static class CastVoice
{
    /// <summary>The treatment a pinned voice carries, or null when it has no link.</summary>
    public static Func<AudioClip, AudioClip>? Treatment(PinnedVoice pinned)
    {
        ArgumentNullException.ThrowIfNull(pinned);

        return pinned.Link is { } strength ? clip => RadioVoice.Apply(clip, strength) : null;
    }

    /// <summary><see cref="Treatment(PinnedVoice)"/> as a running filter factory, null in the same cases.</summary>
    public static Func<IPcmFilter>? Running(PinnedVoice pinned)
    {
        ArgumentNullException.ThrowIfNull(pinned);

        return pinned.Link is { } strength ? () => RadioVoice.Filter(strength, overheard: false) : null;
    }
}
