using D47.Core.Audio;
using D47.Core.Catalog;
using D47.Core.Configuration;
using D47.Core.Conversation;
using D47.Core.Persona;
using Microsoft.Extensions.Logging;
using VoiceGender = D47.Core.Persona.VoiceGender;

namespace D47.Core.Stories;

/// <summary>The members of a story that may be given a voice, with the story's id and title.</summary>
public sealed record CastToPair(string StoryId, string Title, IReadOnlyList<WrittenMember> Members);

/// <summary>A voice on the ship's provider for each cast member of a story, chosen as the cores' are.</summary>
public static class StoryCastPairing
{
    /// <summary>The pairings on <paramref name="provider"/>, keyed as <see cref="D47Settings.StoryVoices"/>; null for none.</summary>
    public static IReadOnlyDictionary<string, StoryVoiceChoice>? On(D47Settings settings, string provider)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return settings.StoryVoicePairings
            .FirstOrDefault(pair => string.Equals(pair.Key, provider, StringComparison.OrdinalIgnoreCase))
            .Value;
    }

    /// <summary>The settings with <paramref name="added"/> merged into the pairings on <paramref name="provider"/>.</summary>
    public static D47Settings WithPairings(D47Settings settings, string provider, IReadOnlyDictionary<string, StoryVoiceChoice> added)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(added);

        if (added.Count == 0)
        {
            return settings;
        }

        var merged = new Dictionary<string, StoryVoiceChoice>(On(settings, provider) ?? new Dictionary<string, StoryVoiceChoice>(), StringComparer.Ordinal);

        foreach (var (picture, choice) in added)
        {
            merged[picture] = choice;
        }

        var all = settings.StoryVoicePairings
            .Where(pair => !string.Equals(pair.Key, provider, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);

        all[provider] = merged;

        return settings with { StoryVoicePairings = all };
    }

    /// <summary>
    /// A voice from <paramref name="voices"/> for each member of <paramref name="cast"/> with no pairing on
    /// <paramref name="provider"/>, keyed as <see cref="D47Settings.StoryVoices"/>. Avoids <paramref name="taken"/> and the
    /// voices this story's members already have on that provider, paired or chosen, until no free voice fits.
    /// </summary>
    public static async Task<IReadOnlyDictionary<string, StoryVoiceChoice>> ChooseAsync(
        CastToPair cast,
        string provider,
        D47Settings settings,
        IEnumerable<string> taken,
        IReadOnlyList<VoiceInfo> voices,
        ILlmProvider? llm,
        string? model,
        SpendTracker? spend,
        PriceTable? prices,
        ILogger? logger,
        Random? random = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(cast);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(voices);

        var paired = On(settings, provider) ?? new Dictionary<string, StoryVoiceChoice>();
        var members = cast.Members.Select(member => (Member: member, Shown: StorySpeakerShown.Of(cast.StoryId, member))).ToList();
        var unpaired = members.Where(pair => !paired.ContainsKey(pair.Shown.Picture)).ToList();

        if (unpaired.Count == 0 || voices.Count == 0)
        {
            return new Dictionary<string, StoryVoiceChoice>();
        }

        var pictures = members.Select(pair => pair.Shown.Picture).ToHashSet(StringComparer.Ordinal);

        var used = paired.Concat(settings.StoryVoices)
            .Where(pair => pictures.Contains(pair.Key) && string.Equals(pair.Value.Provider, provider, StringComparison.OrdinalIgnoreCase))
            .Select(pair => pair.Value.Voice);

        // Slot ids of their own: a picture could be read as another slot's id, or lose characters the parser trims.
        var slots = unpaired
            .Select((pair, index) => new VoicePairing.Slot(
                $"cast{index + 1}",
                new VoiceHint($"{pair.Shown.Name}: {pair.Member.Who}", VoiceGender.Unspecified)))
            .ToList();

        var chosen = await VoicePairing.ChooseForAsync(
            voices, slots, taken.Concat(used), llm, model, spend, prices, logger, random, cancellationToken)
            .ConfigureAwait(false);

        var names = voices
            .GroupBy(voice => voice.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First().Name, StringComparer.OrdinalIgnoreCase);

        var pairings = new Dictionary<string, StoryVoiceChoice>(StringComparer.Ordinal);

        for (var index = 0; index < slots.Count; index++)
        {
            if (chosen.GetValueOrDefault(slots[index].Id) is { } voice)
            {
                var shown = unpaired[index].Shown;

                pairings[shown.Picture] = new StoryVoiceChoice(provider, voice)
                {
                    Story = cast.Title,
                    Character = shown.Name,
                    VoiceName = names.GetValueOrDefault(voice),
                };
            }
        }

        return pairings;
    }
}
