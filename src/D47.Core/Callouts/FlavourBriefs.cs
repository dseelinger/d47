using System.Text.RegularExpressions;
using D47.Core.Audio;
using D47.Core.Capabilities.Builtin;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Persona;

namespace D47.Core.Callouts;

/// <summary>
/// What to ask a model for when a callout is being said in character, and what context that question is
/// allowed to carry.
/// </summary>
public sealed record FlavourBrief
{
    /// <summary>The instruction the model is given.</summary>
    public required string Instruction { get; init; }

    /// <summary>Whether the core aboard's persona block goes with it.</summary>
    public required bool NeedsPersona { get; init; }

    /// <summary>Whether the live game state goes with it.</summary>
    public required bool NeedsGameState { get; init; }

    /// <summary>Whether the Commander's own account of themselves goes with it (Phase 43).</summary>
    public required bool NeedsAboutMe { get; init; }

    /// <summary>Whether the Commander's scenario goes with it, to a speaker the scenario audience reaches.</summary>
    public required bool NeedsScenario { get; init; }

    /// <summary>Whether the story goes as well as the character sheet.</summary>
    public bool NeedsStory { get; init; }

    /// <summary>
    /// The character brief for a speaker who is not the ship's AI, or null when <see
    /// cref="NeedsPersona"/> supplies one instead.
    /// </summary>
    public string? Speaker { get; init; }
}

/// <summary>
/// Which callouts get said in character, and what the model is asked (Phase 11, "with varied LLM
/// arrival and departure responses").
/// </summary>
public static partial class FlavourBriefs
{
    /// <summary>
    /// What a core is asked when it introduces itself, or null when the authored line is to be said
    /// exactly as written.
    /// </summary>
    /// <param name="intro">The core's authored first line, which is also the fallback.</param>
    public static FlavourBrief? Introducing(string? intro, bool personalityEnabled)
    {
        // Personality off means said exactly as written, which is the same rule the announcements below
        // follow — and with nothing authored there is nothing to reword.
        if (!personalityEnabled || string.IsNullOrWhiteSpace(intro))
        {
            return null;
        }

        return new FlavourBrief
        {
            Instruction =
                "You have just been switched on and the Commander is meeting you for the first "
                + "time. This is how you would introduce yourself, as an example of your voice "
                + $"rather than a script: \"{intro}\" Say it again in your own words — the same "
                + "substance and the same things said, not the same sentences. Do not greet them "
                + "formally, do not offer a list of what you can do, and add nothing you were not "
                + "given.",
            NeedsPersona = true,

            // No game state.
            NeedsGameState = false,

            // The sheet, so the first words are addressed to somebody — a name, not "Commander" every time.
            NeedsAboutMe = true,
            NeedsScenario = true,
        };
    }

    /// <summary>The scenario a flavour line carries: only when the brief asks and the audience reaches the speaker.</summary>
    public static string? ScenarioFor(FlavourBrief brief, ScenarioAudience audience, VoiceRole speaker, string? scenario)
    {
        ArgumentNullException.ThrowIfNull(brief);

        return brief.NeedsScenario
            && ScenarioAudiences.Reaches(audience, speaker)
            && !string.IsNullOrWhiteSpace(scenario)
                ? scenario
                : null;
    }

    /// <summary>Whose humor settings a briefed line follows, or null for a warning, a station notice or a docking refusal, which never get any.</summary>
    public static HumorGroup? HumorGroupOf(Announcement announcement, FlavourBrief brief)
    {
        ArgumentNullException.ThrowIfNull(announcement);
        ArgumentNullException.ThrowIfNull(brief);

        if (announcement.Urgency == CalloutUrgency.Urgent
            || announcement.Voice == VoiceRole.Narrator
            || string.Equals(announcement.Key, AnnouncedAttackCallout.HuntedKey, StringComparison.Ordinal)
            || string.Equals(announcement.Key, AnnouncedAttackCallout.HunterAsideKey, StringComparison.Ordinal))
        {
            return null;
        }

        if (IsProceduralNotice(announcement.Key)
            || StationNotices.IsNotice(announcement.MessageKey)
            || announcement.Key.StartsWith(RivalTerritoryCallout.KeyPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        return brief.NeedsPersona ? HumorGroup.Cores : Humor.GroupOf(announcement.Voice);
    }

    internal static bool IsProceduralNotice(string key) =>
        key.StartsWith(IncomingMessages.CannedKeyPrefix, StringComparison.Ordinal)
        && key[IncomingMessages.CannedKeyPrefix.Length..] is { } family
        && (string.Equals(family, CannedSpeakers.StationFamily, StringComparison.OrdinalIgnoreCase)
            || string.Equals(family, CannedSpeakers.DockingFailedFamily, StringComparison.OrdinalIgnoreCase));

    /// <summary>The brief for one announcement, or null when it is to be said exactly as written.</summary>
    /// <param name="personalityEnabled">Personality off silences all of it.</param>
    /// <param name="commanderName">Used only to address the owner of a carrier.</param>
    /// <param name="fight">What the carrier knows of a fight in its system; added to the tower's and captain's briefs.</param>
    /// <param name="place">Where the Commander is; one idle ship remark in three may touch on the system.</param>
    public static FlavourBrief? For(Announcement announcement, bool personalityEnabled, string? commanderName = null, string? fight = null, JournalLocation? place = null)
    {
        var brief = ForCore(announcement, personalityEnabled, commanderName);

        if (brief is not null
            && announcement.Key.StartsWith(AmbientCallout.KeyPrefix, StringComparison.Ordinal)
            && SystemTopics.For(announcement.Variant ?? 0, SystemTopics.ShipRemarkOffset, SystemTopics.TopicOffset, place, population: false) is { } topic)
        {
            brief = brief with { Instruction = brief.Instruction + $" If it fits, the remark may touch on {topic}." };
        }

        return fight is not null
               && brief is not null
               && announcement.Voice is VoiceRole.CarrierCaptain or VoiceRole.TowerControl
            ? brief with { Instruction = brief.Instruction + CarrierFight.Instruction(fight) }
            : brief;
    }

    private static FlavourBrief? ForCore(Announcement announcement, bool personalityEnabled, string? commanderName)
    {
        ArgumentNullException.ThrowIfNull(announcement);

        // A module's text is spoken as the module sent it and never handed to a model.
        if (!personalityEnabled || Modules.ModuleSpeechCallout.Owns(announcement.Key))
        {
            return null;
        }

        if (StationNotices.Normalise(announcement.MessageKey) is { } notice)
        {
            return ZoneNotice(announcement, notice);
        }

        if (Occasions.FirstOrDefault(entry => announcement.Key.StartsWith(entry.KeyPrefix, StringComparison.Ordinal)) is (_, { } aim))
        {
            return Occasion(announcement.Text, aim);
        }

        // **Somebody else's words are never handed to a model.** The exemptions are the keys IncomingMessages
        // gives only to a line whose `$`-key proves Frontier wrote it.
        if ((announcement.CommsChannel is not null || announcement.Transcript is not null)
            && announcement.Key is not (IncomingMessages.CarrierCannedKey or IncomingMessages.AuthorityCannedKey)
            && !announcement.Key.StartsWith(IncomingMessages.CannedKeyPrefix, StringComparison.Ordinal)
            && !announcement.Key.StartsWith(IncomingMessages.QuipKeyPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        // A speaker remarking on repeating a canned line.
        if (announcement.Key.StartsWith(IncomingMessages.QuipKeyPrefix, StringComparison.Ordinal))
        {
            return new FlavourBrief
            {
                Speaker = CannedSpeakers.For(announcement.Key[IncomingMessages.QuipKeyPrefix.Length..]),
                Instruction =
                    "You have just said the same line to the pilot several times now: "
                    + $"\"{announcement.RepeatedLine}\" Say one short, lightly humorous sentence, in character, admitting that you "
                    + "keep repeating yourself and saying that you will stop. Do not say the line again. Mention no game, "
                    + "script, developer or AI. Do not ask a question and do not address anyone by name.",
                NeedsPersona = false,
                NeedsGameState = false,
                NeedsAboutMe = false,
                NeedsScenario = false,
            };
        }

        // Any other NPC's canned line, in the voice its key's family names (#135). The attitude stays.
        if (announcement.Key.StartsWith(IncomingMessages.CannedKeyPrefix, StringComparison.Ordinal))
        {
            return new FlavourBrief
            {
                Speaker = CannedSpeakers.For(announcement.Key[IncomingMessages.CannedKeyPrefix.Length..]),
                Instruction =
                    "Say this line in your own words, once, as the same speaker: keep every fact in it, "
                    + "add none, and use no name you were not given. Keep its attitude — a threat stays a "
                    + "threat, a plea stays a plea, a notice stays a notice. Address only the listener the "
                    + "line addresses; if it names no listener, name none. Leave abbreviations as they are. "
                    + "Add no threat, order or warning the line does not carry. "
                    + $"The line: \"{announcement.Text}\"",
                NeedsPersona = false,
                NeedsGameState = false,
                NeedsAboutMe = false,
                NeedsScenario = false,
            };
        }

        if (NarratorCallout.Nudged(announcement.Key) is not null)
        {
            return Nudge(announcement.Text);
        }

        if (announcement.Key.StartsWith(NarratorCallout.KeyPrefix, StringComparison.Ordinal))
        {
            return announcement.StoryAside is { } told ? NarratingMission(told) : Narration;
        }

        if (announcement.Liaison is { } liaison)
        {
            return Campaigns.CampaignLiaison.Brief(liaison);
        }

        if (announcement.Handler is { } handler)
        {
            return Powerplay.PowerplayHandler.Brief(handler);
        }

        if (announcement.Arc is { } arc)
        {
            return Campaigns.CampaignArcs.Brief(arc);
        }

        if (announcement.StoryAside is { } aside
            && announcement.Key.StartsWith(MissionCallout.AcceptedKey, StringComparison.Ordinal))
        {
            return new FlavourBrief
            {
                Instruction =
                    $"The Commander has just taken a mission: {aside.Mission}. "
                    + (announcement.Text.Length > 0
                        ? $"Say this about it in your own voice, keeping every fact and number in it: \"{announcement.Text}\" "
                        : "Remark on it in one short sentence in your own voice. ")
                    + "Then, in one short aside, tie the mission to the story the Commander is playing, from this excerpt of "
                    + $"it: {aside.Excerpt} {MissionUnchanged} Two or three sentences in all. Do not ask a question.",
                NeedsPersona = true,
                NeedsGameState = false,

                // The sheet, so it is addressed to somebody.
                NeedsAboutMe = true,
                NeedsScenario = true,
            };
        }

        if (announcement.Key.StartsWith(AmbientCallout.KeyPrefix, StringComparison.Ordinal))
        {
            // **Spoken to the Commander, never narrated** (#222).
            return new FlavourBrief
            {
                Instruction =
                    "Say one short idle thing to the Commander while you are "
                    + $"{AmbientLines.Describe(SituationOf(announcement.Key))}. Nothing has happened "
                    + "and the Commander has given no order, so do not acknowledge or confirm anything. "
                    + "You are speaking to the Commander, in character, not describing the view. "
                    + "No scene-setting, no telling them what hangs where, "
                    + "no atmosphere. One or two sentences. Do not ask a question, do not offer "
                    + "help, do not comment on the Commander's decisions, and do not mention how many "
                    + "people live in the system. This authored line "
                    + "has the register wanted — compose your own line in that voice rather than "
                    + $"rewording it: \"{announcement.Text}\"",
                NeedsPersona = true,
                NeedsGameState = true,

                // The only brief that ever carries the story, because it is the only one written often enough
                // for "occasionally" to mean anything — and the one where it pays: a remark about a docking
                // bay that means something to this Commander is the difference between company and ten ways
                // to say nothing.
                NeedsAboutMe = true,
                NeedsScenario = true,
                NeedsStory = CommanderStory.TellsStory(announcement.Variant),
            };
        }

        // A beat of the Commander's adventure, or its opening (Phase 47, "The ship's AI tells it, and the
        // authored beat is the floor").
        if (announcement.Key.StartsWith(Adventures.AdventureCallout.KeyPrefix, StringComparison.Ordinal)
            || announcement.Key.StartsWith(Adventures.AdventureCallout.LinePrefix, StringComparison.Ordinal))
        {
            var opening = announcement.Variant < 0;

            return new FlavourBrief
            {
                Instruction =
                    (opening
                        ? "The Commander has just agreed to hear a story you are telling, and this is how it "
                          + "opens. "
                        : "The Commander has just reached an objective of the story you are telling them. ")
                    + "Say this in your own voice, keeping every fact, name and number in it and adding none: "
                    + $"\"{announcement.Text}\" Show the place and what is in it; never tell the Commander "
                    + "what they feel. Two to four sentences, spoken in a cockpit. Say nothing about "
                    + "what is ahead; do not guess at what is there or why, never present the next objective as an order you "
                    + "were given (\"I'm told\", \"I've been told\", \"we've been asked\"), and never send the Commander to find or "
                    + "speak to anyone.",
                NeedsPersona = true,
                NeedsGameState = true,
                NeedsAboutMe = true,
                NeedsScenario = true,
            };
        }

        // Somebody has been paid to hunt the Commander, and d47 reacts to it in character (<a
        // href=".com/dseelinger/d47/issues/137">#137</a>).
        if (string.Equals(announcement.Key, AnnouncedAttackCallout.HuntedKey, StringComparison.Ordinal))
        {
            return new FlavourBrief
            {
                Instruction =
                    "Someone has been hunting the Commander and has just been heard on the radio "
                    + "looking for them. Say this once, in your own voice, keeping what it means: "
                    + $"\"{announcement.Text}\" One or two sentences. Do not say who they are, why "
                    + "they are there or who sent them — you do not know, and guessing would be "
                    + "inventing it. Do not tell the Commander what to do and do not ask a question.",
                NeedsPersona = true,

                // Where they are is the whole of what makes this worth remarking on: being hunted in a busy
                // system and being hunted alone are different situations.
                NeedsGameState = true,

                // The sheet, so it is addressed to somebody.
                NeedsAboutMe = true,
                NeedsScenario = true,
            };
        }

        // A hunter has just been warned about; the Ship's Core adds one remark.
        if (string.Equals(announcement.Key, AnnouncedAttackCallout.HunterAsideKey, StringComparison.Ordinal))
        {
            return new FlavourBrief
            {
                Instruction =
                    "Someone is hunting the Commander and has just been warned about. Say this once, in "
                    + $"your own voice, keeping what it means: \"{announcement.Text}\" One or two sentences. "
                    + "Do not give a number, an instruction or a question. Do not say who the hunter is or "
                    + "why they are there: you do not know, and guessing would be inventing it.",
                NeedsPersona = true,
                NeedsGameState = true,
                NeedsAboutMe = true,
                NeedsScenario = true,
            };
        }

        // The Commander has been promoted (#453).
        if (announcement.Key.StartsWith(PromotionCallout.KeyPrefix, StringComparison.Ordinal))
        {
            return new FlavourBrief
            {
                Instruction =
                    "The Commander has just been promoted. Make one short remark about it in your own "
                    + $"voice, from this: \"{announcement.Text}\" Keep the career or Power and the rank "
                    + "exactly as given. Add no facts: nothing about what the rank unlocks, what it took "
                    + "or what comes next. One or two sentences. Do not ask a question.",
                NeedsPersona = true,
                NeedsGameState = false,

                // The sheet, so it is addressed to somebody.
                NeedsAboutMe = true,
                NeedsScenario = true,
            };
        }

        // A codex entry the table does not list for the region (#2588).
        if (announcement.Key.StartsWith(RegionFirstCallout.KeyPrefix, StringComparison.Ordinal))
        {
            return new FlavourBrief
            {
                Instruction =
                    "The Commander has just logged a codex entry that may be a first. Say this in your own "
                    + $"voice, as a big moment: \"{announcement.Text}\" Keep the entry name, the region and "
                    + "the words \"may be\" exactly as given. Add no facts: nothing about what the entry is "
                    + "or what it is worth. End with this sentence, word for word: "
                    + $"\"{RegionFirstReporting.Offer}\" Two or three sentences in all. Do not ask a question.",
                NeedsPersona = true,
                NeedsGameState = false,
                NeedsAboutMe = true,
                NeedsScenario = true,
            };
        }

        // A notable ship has hailed nearby (#1444). The kind and the authored line are all it carries.
        if (announcement.Key.StartsWith(NotableShipCallout.KeyPrefix, StringComparison.Ordinal)
            && NotableShipCallout.KindOf(announcement.Text) is { } kind)
        {
            return new FlavourBrief
            {
                Instruction =
                    $"A {kind} has just passed close by. Make one short remark about it in your own voice, "
                    + $"from this: \"{announcement.Text}\" Add no facts: no names, no reason it is here, "
                    + "nothing about who is aboard. One or two sentences. Do not ask a question.",
                NeedsPersona = true,
                NeedsGameState = false,
                NeedsAboutMe = true,
                NeedsScenario = true,
            };
        }

        // A figure in the subject the core aboard pays attention to (#611).
        if (announcement.Key.StartsWith(DomainCallout.KeyPrefix, StringComparison.Ordinal))
        {
            return new FlavourBrief
            {
                Instruction =
                    "This is where the Commander's session stands in the subject you pay attention to. Remark "
                    + $"on it in your own voice, from this: \"{announcement.Text}\" Keep every figure exactly as "
                    + "given and add no facts. Praise or complain only in relation to the figures given. Give no "
                    + "advice. One or two sentences. Do not ask a question.",
                NeedsPersona = true,
                NeedsGameState = false,

                // The sheet, so it is addressed to somebody.
                NeedsAboutMe = true,
                NeedsScenario = true,
            };
        }

        // A journal reminder's lead-in. The Commander's sentence rides on Verbatim and never reaches the brief.
        if (announcement.Key.StartsWith(Reminders.JournalReminderCallout.KeyPrefix, StringComparison.Ordinal))
        {
            return new FlavourBrief
            {
                Instruction =
                    "The Commander asked you earlier for a reminder at this moment, and the moment has come. Say "
                    + $"one short sentence in your own voice that leads into it, from this: \"{announcement.Text}\" "
                    + "Keep any station, system or material name exactly as given. The reminder itself is said "
                    + "straight after you, in the Commander's own words, so do not say what it is, guess at it or "
                    + "ask about it.",
                NeedsPersona = true,
                NeedsGameState = false,

                // The sheet, so it is addressed to somebody.
                NeedsAboutMe = true,
                NeedsScenario = true,
            };
        }

        // A notable kill.
        if (announcement.Key.StartsWith(KillCallout.KeyPrefix, StringComparison.Ordinal))
        {
            return new FlavourBrief
            {
                Instruction = announcement.OnFoot
                    ? "The Commander has been fighting on foot and has reached a total of kills. Make one short "
                      + $"remark about the total in your own voice, from this: \"{announcement.Text}\" Keep the "
                      + "number exactly as given. Add no facts. One sentence. Do not ask a question."
                    : "The Commander has just destroyed a ship. Make one short remark about it in your own "
                      + $"voice, from this: \"{announcement.Text}\" Keep the ship, the pilot's name and the "
                      + "credits exactly as given. Add no facts. One or two sentences. Do not ask a question."
                      + (announcement.Callback is { } callback
                          ? " Shortly before, that pilot said this to the Commander: "
                            + $"\"{callback}\" You may refer back to it once."
                          : string.Empty),
                NeedsPersona = true,
                NeedsGameState = false,

                // The sheet, so it is addressed to somebody.
                NeedsAboutMe = true,
                NeedsScenario = true,
            };
        }

        // Phase 31's opening line.
        if (string.Equals(announcement.Key, ContinuityCallout.Key, StringComparison.Ordinal))
        {
            return new FlavourBrief
            {
                Instruction =
                    "The Commander has just sat down. Greet them once, in your own voice, from this: "
                    + $"\"{announcement.Text}\" Keep the first sentence's time of day, and keep the "
                    + "second sentence exactly as given, without reaching for a synonym dressed up in your usual "
                    + "words. Answer with the two sentences of the greeting "
                    + "alone: no facts, no questions, no remarks about the ship or the list, and nothing "
                    + "about what you chose to keep or change.",
                NeedsPersona = true,

                // No game state.
                NeedsGameState = false,

                // The sheet: a greeting is the one line where knowing whose ship this is matters most.
                NeedsAboutMe = true,
                NeedsScenario = true,
            };
        }

        // The recap of the last session, which carries no Backstory and no adventure.
        if (announcement.Key.StartsWith(RecapCallout.KeyPrefix, StringComparison.Ordinal))
        {
            return new FlavourBrief
            {
                Instruction =
                    "The Commander has just sat down. Recap their last session once, in your own voice, from "
                    + "this; where the line opens \"Earlier this session\", the game was already running: "
                    + $"\"{announcement.Text}\" Keep every name, place, ship and figure exactly as given. "
                    + "Do not state how long the session or any part of it lasted. "
                    + "Add no facts and no plans. One or two short sentences. Do not greet them and do not ask "
                    + "a question.",
                NeedsPersona = true,
                NeedsGameState = false,
                NeedsAboutMe = false,
                NeedsScenario = false,
            };
        }

        // A System Authority vessel's canned line, spoken while the Commander is at their own carrier.
        if (string.Equals(announcement.Key, IncomingMessages.AuthorityCannedKey, StringComparison.Ordinal))
        {
            return new FlavourBrief
            {
                Speaker =
                    "You are the officer on watch aboard a System Authority vessel. Professional law "
                    + "enforcement — brief, courteous, watchful. One short sentence. Never "
                    + "mention being an AI.",
                Instruction =
                    "Say this to the pilot in your own words, once: keep every fact and add none. "
                    + "Replace any taunt with courtesy, but you are not subordinate to the pilot, "
                    + "and the law is still the law: "
                    + $"\"{announcement.Text}\"",
                NeedsPersona = false,
                NeedsGameState = false,
                NeedsAboutMe = false,
                NeedsScenario = false,
            };
        }

        if (announcement.Voice is VoiceRole.CarrierCaptain or VoiceRole.TowerControl)
        {
            var speaker =
                $"You are {(announcement.Voice == VoiceRole.CarrierCaptain
                    ? "the captain of the Commander's fleet carrier"
                    : "the tower controller aboard the Commander's fleet carrier")}. You are a "
                + "professional, not a character — brief, competent and human. One short sentence. "
                + "Never mention being an AI.";

            // The docked exchange composes rather than rewords (#220). "Drinks are on me" and "I'll meet you
            // in the hangar" are not rewordings of each other — they are different things a captain says in
            // the same situation — so these two name a situation and a range instead of a sentence to
            // paraphrase.
            if (announcement.Key is CarrierCallout.SecuredKey or CarrierCallout.HomeKey)
            {
                return new FlavourBrief
                {
                    Speaker = speaker,
                    Instruction = announcement.Key == CarrierCallout.SecuredKey
                        ? "The owner of this carrier has just set their ship down on the deck. "
                          + "Acknowledge it in one short sentence: the moment is the ship being "
                          + "secured — do not say docking was granted, that happened minutes ago "
                          + "and was already announced. Invent no facts: no crew names, no deck "
                          + "reports, no events. Address the owner exactly as this authored line "
                          + "does, and treat it as a register sample rather than a script: "
                          + $"\"{announcement.Text}\""
                        : "The owner of this carrier has just docked aboard, and the tower has "
                          + "acknowledged their ship secured. Say one short welcoming thing a "
                          + "captain might say to the owner — hospitality in your own words, "
                          + "different each time: meeting them below, something waiting for them, "
                          + "plain gladness the ship is back. Invent no facts: no named crew, no "
                          + "events aboard, no reports and no promises about the ship. Address "
                          + "the owner exactly as this authored line does, and treat it as a "
                          + "register sample rather than a script: "
                          + $"\"{announcement.Text}\"",
                    NeedsPersona = false,
                    NeedsGameState = false,
                    NeedsAboutMe = false,
                    NeedsScenario = true,
                };
            }

            // The rest of the docked-and-arrival exchange (#291): each names its own situation and treats
            // the authored line as a register sample, the same as SecuredKey and HomeKey above.
            if (announcement.Key == CarrierCallout.DepartureKey)
            {
                return new FlavourBrief
                {
                    Speaker = speaker,
                    Instruction =
                        "The owner of this carrier has just cleared the deck aboard their ship. "
                        + "Acknowledge it in one short sentence: name the carrier and wish them "
                        + "safe flying. Invent no facts: no crew names, no deck reports, no "
                        + "events. Address the owner exactly as this authored line does, and "
                        + "treat it as a register sample rather than a script: "
                        + $"\"{announcement.Text}\"",
                    NeedsPersona = false,
                    NeedsGameState = false,
                    NeedsAboutMe = false,
                    NeedsScenario = true,
                };
            }

            // Worded clear of what the tower and the captain would say: ModelReasoning refuses a reply that
            // repeats three of the brief's own words.
            if (announcement.Key == CarrierCallout.InboundKey)
            {
                return new FlavourBrief
                {
                    Speaker = speaker,
                    Instruction =
                        "This is a fact: a supercruise exit near this carrier, made by its owner, "
                        + "the Commander. You report it to the captain, who has not yet spoken to "
                        + "them. Say one short thing that covers the event and nothing more. "
                        + "Invent no facts: no ETA, no pad number, no traffic, no docking. "
                        + "Address the captain exactly as this authored line does, and treat it as "
                        + "a register sample rather than a script. Do not reuse the sample's "
                        + "wording: keep only its names and its form of address, and pick "
                        + $"different words for the rest: \"{announcement.Text}\"",
                    NeedsPersona = false,
                    NeedsGameState = false,
                    NeedsAboutMe = false,
                    NeedsScenario = true,
                };
            }

            if (announcement.Key == CarrierCallout.WelcomeKey)
            {
                return new FlavourBrief
                {
                    Speaker = speaker,
                    Instruction =
                        "This is a fact: the tower has reported a supercruise exit near this "
                        + "carrier, made by its owner. Say one short thing that acknowledges the "
                        + "tower first and then greets the owner. Invent no facts: no crew names, "
                        + "no events, no reports. "
                        + "Address the owner exactly as this authored line does, and treat it as "
                        + "a register sample rather than a script. Do not reuse the sample's "
                        + "wording: keep only its names and its form of address, and pick "
                        + $"different words for the rest: \"{announcement.Text}\"",
                    NeedsPersona = false,
                    NeedsGameState = false,
                    NeedsAboutMe = false,
                    NeedsScenario = true,
                };
            }

            if (announcement.Key == CarrierPayrollCallout.Key)
            {
                return new FlavourBrief
                {
                    Speaker = speaker,
                    Instruction =
                        "The carrier's weekly payroll has gone out, and you tell its owner so. Say it in "
                        + "your own words, in one or two short sentences. Keep the name on the payroll "
                        + "exactly as given, and keep how it relates to you as the authored line has it: "
                        + "your own name, the name the Commander calls you as it should be, or your nom "
                        + "de plume played lightly. Keep any figure exactly and never present it as your "
                        + "own pay. Invent no other facts: no other crew names, no events. Treat the "
                        + $"authored line as a register sample rather than a script: \"{announcement.Text}\"",
                    NeedsPersona = false,
                    NeedsGameState = false,
                    NeedsAboutMe = false,
                    NeedsScenario = true,
                };
            }

            if (announcement.Key == CarrierCallout.JumpKey)
            {
                return new FlavourBrief
                {
                    Speaker = speaker,
                    Instruction =
                        "The owner of this carrier has just plotted a jump for it. Say one short "
                        + "thing acknowledging the jump is plotted and the crew stand ready on "
                        + "the owner's order. Keep the destination system name exactly as given, "
                        + "and do not invent a departure time. Invent no other facts: no crew "
                        + "names, no fuel figures, no events. Address the owner exactly as this "
                        + "authored line does, and treat it as a register sample rather than a "
                        + $"script: \"{announcement.Text}\"",
                    NeedsPersona = false,
                    NeedsGameState = false,
                    NeedsAboutMe = false,
                    NeedsScenario = true,
                };
            }

            // Worded clear of what a captain would say: ModelReasoning refuses a reply that repeats three of
            // the brief's own words.
            if (announcement.Key == CarrierCallout.ArrivalKey)
            {
                return new FlavourBrief
                {
                    Speaker = speaker,
                    Instruction =
                        "This is a fact: the jump this carrier made is complete, and it is in the "
                        + "system named in the authored line below. Say one short thing telling "
                        + "the owner so, as something you know. Keep the system name exactly as "
                        + "given. Invent no other facts: no crew names, no fuel figures, no "
                        + "events, no details of the system. Address the owner exactly as this "
                        + "authored line does, and treat it as a register sample rather than a "
                        + $"script: \"{announcement.Text}\"",
                    NeedsPersona = false,
                    NeedsGameState = false,
                    NeedsAboutMe = false,
                    NeedsScenario = true,
                };
            }

            // A canned line Elite sent from the Commander's own carrier (#248): Frontier's string, allowed
            // near a model precisely because no player wrote it — see IncomingMessages, where the $-key is
            // what proves that.
            if (string.Equals(announcement.Key, IncomingMessages.CarrierCannedKey, StringComparison.Ordinal))
            {
                return new FlavourBrief
                {
                    Speaker = speaker,
                    Instruction =
                        "Your station just addressed its own owner with this canned line. Say it "
                        + "in your own words, once, to the owner of this carrier — not a visiting "
                        + "pilot: keep every fact in it, add none, and give them the respect the "
                        + "deck they own is owed. "
                        + (CommanderAddress.Surname(commanderName) is null
                            ? "Address them as \"Commander\" alone: "
                            : $"Address them as \"{CommanderAddress.Said(commanderName)}\", never the full name: ")
                        + $"\"{announcement.Text}\"",
                    NeedsPersona = false,
                    NeedsGameState = false,
                    NeedsAboutMe = false,
                    NeedsScenario = false,
                };
            }

            return new FlavourBrief
            {
                Speaker = speaker,
                Instruction = $"Say this in your own words, once: \"{announcement.Text}\"",
                NeedsPersona = false,
                NeedsGameState = false,

                // A stranger on a comms channel.
                NeedsAboutMe = false,
                NeedsScenario = false,
            };
        }

        return null;
    }

    /// <summary>
    /// The ship's lines about a moment that a core says in its own words, and what each is for. An aim stays clear of the
    /// words of its line: <see cref="ModelReasoning"/> refuses a reply that repeats three of the brief's own.
    /// </summary>
    private static readonly (string KeyPrefix, string Aim)[] Occasions =
    [
        (LongJumpCallout.Key, "Small talk while the Commander waits."),
        (ArrivalCallout.KeyPrefix, "News for the Commander, who has just turned up."),
        (RivalTerritoryCallout.KeyPrefix, "A caution to the Commander. It must still warn, and it must name whoever the line names."),
        (ShipTransferCallout.Key, "A delivery notice for the Commander."),
        (OrganicsStarCallout.KeyPrefix, "A tip for an explorer. Keep the letter."),
        (Adventures.AdventureCallout.AckPrefix, "Brief praise, eight words or fewer unless the line is longer."),
        (FootfallCallout.KeyPrefix, "Congratulate the Commander warmly, and keep that nobody came before them."),
    ];

    private static FlavourBrief Occasion(string text, string aim) => new()
    {
        Instruction =
            $"{aim} Put this in your own voice and your own words: \"{text}\" Leave every name and number in it "
            + "unchanged and add no facts. One sentence, or two when the line has two. Do not ask a question.",
        NeedsPersona = true,
        NeedsGameState = false,
        NeedsAboutMe = true,
        NeedsScenario = true,
    };

    /// <summary>A no-fire zone notice, said by the station's controller or the Commander's own tower.</summary>
    private static FlavourBrief ZoneNotice(Announcement announcement, string notice) => new()
    {
        Speaker = announcement.Voice == VoiceRole.TowerControl
            ? "You are the tower controller aboard the Commander's fleet carrier. You are a professional, not a "
              + "character: brief, competent and human. Never mention being an AI."
            : CannedSpeakers.For(CannedSpeakers.StationFamily),
        Instruction =
            (notice == StationNotices.Entered
                ? "A pilot has crossed your boundary inward. Tell them so in your own words, building on this order: "
                  + $"\"keep weapons {StationNotices.WeaponsKept(announcement.OnFoot)}\". "
                : "A pilot has crossed your boundary outward. Tell them so in your own words, and leave weapons out of it. ")
            + $"The standard wording is \"{announcement.Text}\" Use the name \"no-fire zone\" for the area, and address "
            + "the pilot only as the standard wording does. Add no threat and no other fact. One or two short sentences.",
        NeedsPersona = false,
        NeedsGameState = false,
        NeedsAboutMe = false,
        NeedsScenario = false,
    };

    /// <summary>The Narrator's brief: the Commander's story told in the third person, from the texts they wrote.</summary>
    public static FlavourBrief Narration { get; } = new()
    {
        Speaker =
            "You are the narrator of this Commander's story, writing as a novel's narrator does. You are not "
            + "the core and you do not speak to the Commander. Never mention being an AI.",
        Instruction =
            "Narrate this moment in the Commander's story. Two or three sentences, in the third person and the "
            + "past tense, the way a novel's narrator writes. Refer to the Commander by the name the character "
            + "sheet gives, with the pronouns it gives; where it gives no pronouns, use the name and no pronouns. "
            + "Draw on the backstory and the scenario where they are given, and connect them to where the Commander is "
            + "now; with neither, narrate the moment itself. Say only "
            + "what the game state and these texts say: invent no events, write no dialogue, ask no question and "
            + "give no advice.",
        NeedsPersona = false,
        NeedsGameState = true,
        NeedsAboutMe = true,
        NeedsStory = true,
        NeedsScenario = true,
    };

    /// <summary>What every story aside on a mission keeps to.</summary>
    public const string MissionUnchanged =
        "Hint at the connection; do not explain the story. Keep the mission's name, giver, destination, cargo, reward "
        + "and deadline exactly as given, and add nothing about the mission.";

    /// <summary>The narration for a moment when the Commander holds a mission the running story has not yet touched.</summary>
    public static FlavourBrief NarratingMission(Stories.MissionAside aside)
    {
        ArgumentNullException.ThrowIfNull(aside);

        return Narration with
        {
            Instruction =
                Narration.Instruction
                + $" The Commander holds this mission: {aside.Mission}. Let one clause of the narration tie it to the story "
                + $"they are playing, from this excerpt of it: {aside.Excerpt} {MissionUnchanged}",
        };
    }

    /// <summary>The narration for an adventure that has waited too long at its next beat.</summary>
    public static FlavourBrief Nudge(string facts) => Narration with
    {
        Instruction =
            Narration.Instruction
            + " The Commander's story has waited a long time at its next objective. Let this narration lean "
            + "toward it: you may hint at where it waits, but do not order the Commander there and do not say "
            + "what happens there. Mention fuel, jump range, cargo, credits, danger or rank only as the game "
            + $"state gives them. {Stories.PlainWords.Rule} What you know of the story: {facts}",
    };

    /// <summary>
    /// Phrases that mean a model has answered a rewording brief by talking about itself (GitHub issue
    /// 46).
    /// </summary>
    private static readonly string[] TalkingAboutItself =
    [
        "i don't have that capabilit",
        "i do not have that capabilit",
        "i don't have the capabilit",
        "i do not have the capabilit",
        "i don't have a tool",
        "i do not have a tool",
        "i don't have any tool",
        "i have no tool",
        "i'm not able to do that",
        "i am not able to do that",
        "i'm unable to do that",
        "i am unable to do that",
        "i can't do that",
        "i cannot do that",
        "as an ai",
        "as a language model",
        "i don't have access to",
        "i do not have access to",

        // The 2026-08-25 pair, kept even though the input that produced them can no longer reach a brief.
        "system rules",
        "operating parameters",
        "system prompt",

        // **2026-08-26, and it is the shape this list's own summary said it would miss.** A Commander's
        // carrier captain was handed *"Commander inbound."* to reword and said: "I appreciate the test, but I
        // need to decline.
        "i need to decline",
        "i have to decline",
        "i must decline",
        "mine to explain",
        "mine to restate",
        "i appreciate the test",
        "those rules",

        // 2026-10-07: the tower reworded "Docking request granted." as "Commander, docking request granted.
        // Surname wasn't given to me, so I can't address you by it."
        "wasn't given",
        "was not given",
        "given to me",
        "told me your",
        "your surname",
        "address you by",
    ];

    /// <summary>Whether a model's answer to a rewording brief may be spoken (GitHub issue 46).</summary>
    /// <param name="prompt">What the model was told, when the caller has it; the reply may not quote or repeat it.</param>
    public static bool MayBeSpoken(string? line, string? prompt = null) =>
        Unquoted(line) is { } said && Passes(said, prompt);

    /// <summary>The reply without the quotation marks around the whole of it; a delivery tag ahead of them stays.</summary>
    [return: System.Diagnostics.CodeAnalysis.NotNullIfNotNull(nameof(line))]
    public static string? Unquoted(string? line) =>
        line is null ? null : WhollyQuoted().Replace(line, "${tags}${said}");

    [GeneratedRegex(@"^\s*(?<tags>(?:\[[^\]]+\]\s*)*)[""“](?<said>[^""“”]+)[""”]\.?\s*$")]
    private static partial Regex WhollyQuoted();

    private static bool Passes(string line, string? prompt) =>
        !string.IsNullOrWhiteSpace(line)
        && !TalkingAboutItself.Any(said => line.Contains(said, StringComparison.OrdinalIgnoreCase))
        && !GameState().IsMatch(line)
        && !ModelReasoning.Shows(line, prompt);

    /// <summary>"game state" as whole words, so "the game states it" does not match.</summary>
    [GeneratedRegex(@"\bgame\s+state\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex GameState();

    /// <summary>Which situation an ambient announcement was about, from its key.</summary>
    public static AmbientSituation SituationOf(string key) =>
        Enum.TryParse<AmbientSituation>(
            key[AmbientCallout.KeyPrefix.Length..], ignoreCase: true, out var situation)
            ? situation
            : AmbientSituation.None;
}
