namespace D47.Core.Audio;

/// <summary>What one voice provider offers and what talking to it costs in privacy.</summary>
public sealed record TtsProviderInfo
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    /// <summary>How the provider row labels it.</summary>
    public required string Label { get; init; }

    /// <summary>One line on what choosing it means, for the setup wizard.</summary>
    public required string Summary { get; init; }

    /// <summary>The secret store name for this provider's key, or null if it needs none.</summary>
    public string? KeySecretName { get; init; }

    /// <summary>Exactly what leaves the machine when this provider speaks.</summary>
    public required string Egress { get; init; }

    /// <summary>Where it goes, for the disclosure's one-line form.</summary>
    public required string Destination { get; init; }

    /// <summary>
    /// The narrowest and widest speaking rate this provider will accept, in d47's normalised units
    /// where 1.0 is the voice's natural pace.
    /// </summary>
    public double MinimumRate { get; init; } = 0.5;

    public double MaximumRate { get; init; } = 2.0;

    /// <summary>Whether speaking through this provider costs the Commander money at all.</summary>
    public bool Billed { get; init; }

    /// <summary>Whether a voice can be heard from the provider's own free sample instead of a billed synthesis (#106).</summary>
    public bool OffersFreePreviews { get; init; }

    /// <summary>
    /// The published list price in US dollars per thousand characters, or null where the provider does
    /// not publish one.
    /// </summary>
    public decimal? ListDollarsPerThousandCharacters { get; init; }

    /// <summary>
    /// The same thing per minute of audio, for a provider whose bill is not a function of the
    /// characters handed over.
    /// </summary>
    public decimal? ListDollarsPerMinute { get; init; }

    /// <summary>Which measure this provider's bill is a function of.</summary>
    public bool BilledByMinute => ListDollarsPerMinute is not null;

    /// <summary>
    /// Whether this provider's voice ids mean nothing to a person, so one must never be shown in place
    /// of a voice's name.
    /// </summary>
    public bool VoiceIdsAreOpaque { get; init; }

    /// <summary>Whether this provider can be told which language to speak (Phase 58).</summary>
    public bool LanguageCanBePinned { get; init; } = true;

    /// <summary>
    /// Whether the voice list is known without asking, so listing it proves nothing about a key (Phase
    /// 58).
    /// </summary>
    public bool VoicesAreStatic { get; init; }

    /// <summary>
    /// Whether telling this provider to speak faster or slower actually changes the audio (Phase 60).
    /// </summary>
    public bool RateCanBeSet { get; init; } = true;

    /// <summary>Why d47 quotes no rate for a provider that charges, or null where it quotes one.</summary>
    public string? NoRateBecause { get; init; }

    /// <summary>The primary language subtags this provider speaks; not read where <see cref="LanguageFollowsVoice"/>.</summary>
    public IReadOnlyList<string> Languages { get; init; } = [SpokenLanguage.English];

    /// <summary>The language one voice speaks, from its id, null meaning English; null where every voice speaks <see cref="Languages"/>.</summary>
    public Func<string?, string?>? LanguageOfVoice { get; init; }

    /// <summary>The primary language subtags this provider's voices speak between them, where <see cref="LanguageFollowsVoice"/>; null for any.</summary>
    public IReadOnlyList<string>? VoiceLanguages { get; init; }

    /// <summary>Whether each voice speaks one language, read from its id, and no other.</summary>
    public bool LanguageFollowsVoice => LanguageOfVoice is not null;

    /// <summary>Whether a line in <paramref name="language"/>, null for English, can be spoken in <paramref name="voiceId"/>.</summary>
    public bool SpeaksIn(string? language, string? voiceId)
    {
        var wanted = SpokenLanguage.Primary(language ?? SpokenLanguage.English);

        return LanguageOfVoice is { } languageOf
            ? string.Equals(
                SpokenLanguage.Primary(languageOf(voiceId) ?? SpokenLanguage.English),
                wanted,
                StringComparison.OrdinalIgnoreCase)
            : Languages.Contains(wanted, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Whether any voice of this provider can speak <paramref name="language"/>, null for English.</summary>
    public bool CanSpeak(string? language) =>
        LanguageFollowsVoice
            ? VoiceLanguages is not { } spoken
              || spoken.Contains(SpokenLanguage.Primary(language ?? SpokenLanguage.English), StringComparer.OrdinalIgnoreCase)
            : SpeaksIn(language, null);

    public bool NeedsKey => KeySecretName is not null;

    /// <summary>Whether this provider can say anything right now.</summary>
    public bool Speaks => Id != TtsProviderCatalog.NoneId;
}

/// <summary>The voice providers d47 ships.</summary>
public static class TtsProviderCatalog
{
    public const string NoneId = "none";

    public const string EdgeId = "edge";

    public const string ElevenLabsId = "elevenlabs";

    /// <summary>The ElevenLabs key, read by the voice and by Scribe hearing.</summary>
    public const string ElevenLabsKeySecretName = "elevenlabs.apiKey";

    public const string OpenAiId = "openai";

    public const string CartesiaId = "cartesia";

    /// <summary>The voice ids OpenAI offers; its voice list is fixed.</summary>
    public static IReadOnlyList<string> OpenAiVoiceIds { get; } =
        ["alloy", "ash", "ballad", "coral", "echo", "sage", "shimmer", "verse", "marin", "cedar"];

    /// <summary>The voice ids OpenAI has withdrawn, which an older settings file may name.</summary>
    public static IReadOnlyList<string> WithdrawnOpenAiVoiceIds { get; } = ["fable", "nova", "onyx"];

    public const string KokoroId = "kokoro";

    public const string ChatterboxId = "chatterbox";

    public static TtsProviderInfo None { get; } = new()
    {
        Id = NoneId,
        Name = "None",
        Label = "None",
        Summary = "Replies stay on screen as text.",
        Destination = "nothing sent",
        Egress = "No voice provider is selected, so no text is sent anywhere to be spoken. "
                 + "Audio cues and the thinking bed still play; they are files on this machine.",
    };

    public static TtsProviderInfo Edge { get; } = new()
    {
        Id = EdgeId,
        Name = "Edge Neural",
        Label = "Edge Neural",
        Summary = "Microsoft's online voices. No account needed.",
        Destination = "speech.platform.bing.com",
        LanguageOfVoice = SpokenLanguage.LocaleOfVoiceId,
        Egress = "The text of every line D47 speaks is sent to Microsoft's Edge Read Aloud service to "
                 + "be turned into audio. That includes re-voiced in-game messages when you have "
                 + "turned those on, which are written by other players. No game state, no journal "
                 + "content and no keys are sent, and no account is involved.",
    };

    public static TtsProviderInfo ElevenLabs { get; } = new()
    {
        Id = ElevenLabsId,
        Name = "ElevenLabs",
        Label = "ElevenLabs",
        Summary = "The widest choice of voices. One key also covers ElevenLabs listening.",
        KeySecretName = ElevenLabsKeySecretName,
        Destination = "api.elevenlabs.io, storage.googleapis.com",
        Languages = [SpokenLanguage.English, SpokenLanguage.Japanese],

        // "JBFqnCBsd6RMkjVDRZzb" is a real one, and it is what the Voice row showed.
        VoiceIdsAreOpaque = true,
        Egress = "The text of every line D47 speaks is sent to ElevenLabs to be turned into audio, "
                 + "along with your API key. That includes re-voiced in-game messages when you have "
                 + "turned those on, which are written by other players. No journal content, game "
                 + "state or other keys are sent. Playing a voice's free sample in the voice list "
                 + "fetches it from ElevenLabs or storage.googleapis.com, with no key and no text. "
                 + "Each time D47 fetches the voice list, it also asks ElevenLabs for its list of "
                 + "models, with the same key and nothing else.",
        OffersFreePreviews = true,

        // ElevenLabs rejects a speed outside this outright rather than clamping, so the range is declared
        // here and the settings row narrows to it while this provider is selected.
        MinimumRate = 0.7,
        MaximumRate = 1.2,

        Billed = true,

        // The API list price per 1,000 characters, read from elevenlabs.io/pricing/api on 2026-09-28,
        // for a model the catalog gives no price.
        ListDollarsPerThousandCharacters = 0.04m,
    };

    public static TtsProviderInfo OpenAi { get; } = new()
    {
        Id = OpenAiId,
        Name = "OpenAI",
        Label = "OpenAI",
        Summary = "OpenAI's voices. Uses the same key as OpenAI conversation and listening.",

        // The same secret the language-model provider uses.
        KeySecretName = "openai.apiKey",
        Destination = "api.openai.com",

        // Spoken in the language of the text, since no language is sent.
        Languages = [SpokenLanguage.English, SpokenLanguage.Japanese],
        Egress = "The text of every line D47 speaks through this slot is sent to OpenAI to be turned "
                 + "into audio, along with your API key — the same key the language model uses if you "
                 + "have set one. No journal content, game state or other keys are sent.",

        // It cannot be told a language, so it is never offered for a slot carrying somebody else's words.
        LanguageCanBePinned = false,

        // Ten built-ins and no voices endpoint, so the list needs no key and proves nothing about one.
        VoicesAreStatic = true,

        // OpenAI refuses a speed outside this rather than clamping it.
        MinimumRate = 0.25,
        MaximumRate = 1.5,

        Billed = true,

        // Not priced by the character, and that is still the finding rather than an omission (Phase 58).
        ListDollarsPerThousandCharacters = null,

        // Measured 2026-12-15 from the token counts OpenAI returns and its published token prices.
        ListDollarsPerMinute = 0.026m,
    };

    public static TtsProviderInfo Cartesia { get; } = new()
    {
        Id = CartesiaId,
        Name = "Cartesia",
        Label = "Cartesia",
        Summary = "Cartesia's hosted voices, with a key of its own.",
        KeySecretName = "cartesia.apiKey",
        Destination = "api.cartesia.ai",
        Languages = [SpokenLanguage.English, SpokenLanguage.Japanese],
        Egress = "The text of every line D47 speaks through this slot is sent to Cartesia to be "
                 + "turned into audio, along with your API key. That includes re-voiced in-game "
                 + "messages when you have turned those on, which are written by other players. "
                 + "No journal content, game state or other keys are sent.",

        // Opaque, the way ElevenLabs' are: measured 2026-08-26 across all 924.
        VoiceIdsAreOpaque = true,

        // It takes a `language` field and holds it, so unlike OpenAI it is eligible for the four slots
        // carrying other people's words — the second provider after ElevenLabs that can be.
        LanguageCanBePinned = true,

        // Measured, not read: `speed` validates to [-1.0, 1.0] inside `voice.__experimental_controls` and
        // moves nothing beyond the instrument's own noise.
        RateCanBeSet = false,

        Billed = true,

        // Not published, and not for the reason OpenAI's is not.
        ListDollarsPerThousandCharacters = null,
        NoRateBecause =
            "Cartesia's API publishes neither a rate nor a balance — /balance, /usage, "
            + "/subscriptions/current and /account are all 404 — and the price page has not been "
            + "read. Set the rate in Settings once it has.",
    };

    /// <summary>The local voice (Phase 59), and the only entry here that sends nothing anywhere.</summary>
    public static TtsProviderInfo Kokoro { get; } = new()
    {
        Id = KokoroId,
        Name = "Kokoro",
        Label = "Kokoro",
        Summary = "Runs on this computer. Downloads once, then works offline.",
        Destination = "nothing sent",
        Egress =
            "Nothing is sent anywhere. The voice runs on this computer, so the text D47 speaks — "
            + "including re-voiced in-game messages written by other players — never leaves it. The "
            + "model is downloaded once, from huggingface.co, and after that this slot needs no "
            + "network at all.",

        // Free, and free in the way None is rather than the way Edge is: there is no service.
        Billed = false,

        // The voices are files on disk, so listing them proves nothing about a credential — there is no
        // credential.
        VoicesAreStatic = true,

        // The ids say who they are — af_heart, bm_george — so they are not the opaque kind that must never be
        // shown in place of a name.
        VoiceIdsAreOpaque = false,

        // Eligible for the slots carrying other people's words, and the flag needs its reasoning stated
        // rather than copied. The rule exists because a provider that cannot be told a language FOLLOWS
        // the text's language, so a French message would be read as French in a voice chosen for English.
        LanguageCanBePinned = true,

        // English in every voice but the five Japanese ones, which a story character may be given.
        LanguageOfVoice = Speech.KokoroAssets.LanguageOf,
        VoiceLanguages = [SpokenLanguage.English, SpokenLanguage.Japanese],

        // The model takes a speed input and the spike measured it moving the audio, unlike Cartesia's.
        RateCanBeSet = true,
    };

    /// <summary>Chatterbox Turbo, run on this machine's CPU from reference clips, 12 shipped and the rest fetched on demand.</summary>
    public static TtsProviderInfo Chatterbox { get; } = new()
    {
        Id = ChatterboxId,
        Name = "Chatterbox",
        Label = "Chatterbox",
        Summary = "Runs on this computer's processor. A larger download than Kokoro.",
        Destination = "nothing sent",
        Egress =
            "Nothing is sent anywhere. The voice runs on this computer's processor, so the text D47 "
            + "speaks — including re-voiced in-game messages written by other players — never leaves "
            + "it. The model is downloaded once, from huggingface.co. A voice beyond the twelve that "
            + "come with D47 is fetched once from github.com, by the voice's id and nothing else.",
        Billed = false,
        VoicesAreStatic = true,
        VoiceIdsAreOpaque = false,
        LanguageCanBePinned = true,

        // Every voice speaks both: Turbo English, and a second model Japanese story lines.
        Languages = [SpokenLanguage.English, SpokenLanguage.Japanese],

        // The model has no speed input.
        RateCanBeSet = false,
    };

    /// <summary>Every provider, in the order the row offers them. "None" last, like the LLM row.</summary>
    public static IReadOnlyList<TtsProviderInfo> All { get; } =
        [Edge, Kokoro, Chatterbox, ElevenLabs, OpenAi, Cartesia, None];

    /// <summary>Whether this provider runs on this machine rather than as a service.</summary>
    public static bool IsLocal(string? id) =>
        string.Equals(id, KokoroId, StringComparison.OrdinalIgnoreCase)
        || string.Equals(id, ChatterboxId, StringComparison.OrdinalIgnoreCase);

    /// <summary>The providers that may speak for one slot.</summary>
    public static IReadOnlyList<TtsProviderInfo> For(VoiceGroupInfo slot) =>
        slot.OtherPeoplesWords ? [.. All.Where(provider => provider.LanguageCanBePinned)] : All;

    /// <summary>The provider this id names, or <see cref="Edge"/> if it names none.</summary>
    public static TtsProviderInfo Selected(string? id) =>
        All.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase)) ?? Edge;
}
