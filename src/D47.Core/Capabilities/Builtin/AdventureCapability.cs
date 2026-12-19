using System.Globalization;
using System.Text.RegularExpressions;
using D47.Core.Configuration;
using D47.Core.Conversation;
using D47.Core.Stories;

namespace D47.Core.Capabilities.Builtin;

/// <summary>Adventures — stories the Commander flies, told by the ship's AI (Phase 47).</summary>
public static class AdventureCapability
{
    public const string Id = "adventures";

    public const string PauseTool = "pause_story";

    public const string ResumeTool = "resume_story";

    public const string SwitchStoryTool = "switch_story";

    public const string PlayStoryTool = "play_story";
    public const string StoryPlaybackTool = "story_playback";

    public const string SwitchStoryPhrase = "switch to the story ";

    public const string PlayStoryPhrase = "play back ";

    public const string MarkDoneTool = "mark_objective_done";

    public const string SetCourseTool = "set_course_for_objective";

    public const string CopyObjectiveTool = "copy_objective_system";

    public const string MarkDonePhrase = "mark this objective done";

    public const string ChangeDraftTool = "change_adventure";

    public const string AcceptDraftTool = "accept_adventure";

    public const string RejectDraftTool = "reject_adventure";

    public const string AskTool = "ask_for_adventure";

    public const string RecapTool = "recap_story";

    public const string ChooseTool = "choose_story_option";

    public const string StoryRatingsKey = "adventures.storyRatings";

    public const string RatingKeyPrefix = "adventures.rating.";

    private const string RatingsGroup = "What you like doing";

    private const string NoStory = "No story is running.";

    /// <summary>What is said when the story so far is asked for and no story is under way.</summary>
    public const string NothingUnderWay = "No story is under way.";

    private const string NoDraft = "There is no draft short story.";

    /// <summary>Switches the Commander's story on or off, returning a refusal or null. The app sets it once the story exists.</summary>
    public sealed class StorySwitch
    {
        public Func<bool, string?> Set { get; set; } = _ => NoStory;
    }

    /// <summary>One story title the Commander has runs under, and what can be done with the newest run of it.</summary>
    public sealed record StoryRunTitle(string Title, bool Shelved, bool Recorded);

    /// <summary>"Switch to the story X" and "play back X", one per title the Commander has a run of that can be switched to or played.</summary>
    public static IEnumerable<DynamicCommand> RunPhrases(AdventureDesk desk)
    {
        ArgumentNullException.ThrowIfNull(desk);

        foreach (var run in desk.Titles())
        {
            var arguments = new Dictionary<string, string>(StringComparer.Ordinal) { ["title"] = run.Title };

            if (run.Shelved)
            {
                yield return new DynamicCommand(SwitchStoryPhrase + run.Title, Id, SwitchStoryTool, arguments);
            }

            if (run.Recorded)
            {
                yield return new DynamicCommand(PlayStoryPhrase + run.Title, Id, PlayStoryTool, arguments);
            }
        }
    }

    /// <summary>Fires the objective the Commander's story is waiting on as if the journal had shown it, returning a refusal or null. The app sets it once the story exists.</summary>
    public sealed class ObjectiveMark
    {
        public Func<string?> Mark { get; set; } = () => NoStory;
    }

    /// <summary>Names the system of the objective the Commander's story is waiting on, or a refusal. The app sets it once the story exists.</summary>
    public sealed class ObjectiveCourse
    {
        public Func<(string? System, string? Refusal)> Resolve { get; set; } = () => (null, NoStory);
    }

    /// <summary>Asks for an adventure, acts on the draft in front of the Commander, each returning a refusal or null. The app sets it once the Adventures page exists.</summary>
    public sealed class AdventureDesk
    {
        public Func<bool> HasDraft { get; set; } = () => false;

        public Func<string?> Change { get; set; } = () => NoDraft;

        public Func<string?> Accept { get; set; } = () => NoDraft;

        public Func<string?> Reject { get; set; } = () => NoDraft;

        /// <summary>Opens the Short Story page and the brief entry whose commit presses Go.</summary>
        public Func<string?> Ask { get; set; } = () => "The Short Story page is not available.";

        public Func<IReadOnlyList<StoryRunTitle>> Titles { get; set; } = () => [];

        /// <summary>Switches to the newest shelved run with this title, returning a refusal or null.</summary>
        public Func<string, CancellationToken, Task<string?>> Switch { get; set; } = (_, _) => Task.FromResult<string?>(NoStory);

        /// <summary>Opens the newest recorded run with this title and plays it from the first line, returning a refusal or null.</summary>
        public Func<string, string?> PlayRun { get; set; } = _ => "The Stories page is not available.";

        /// <summary>Whether a story playback is open, playing or paused.</summary>
        public Func<bool> PlaybackOpen { get; set; } = () => false;

        /// <summary>Plays, pauses or skips the open playback (<c>play</c>, <c>pause</c>, <c>next</c>), returning a refusal or null.</summary>
        public Func<string, string?> Playback { get; set; } = _ => "No story is playing.";
    }

    /// <summary>Says whether a story is waiting on a choice and chooses an option of it, from zero. The app sets it once the story exists.</summary>
    public sealed class StoryChoice
    {
        public Func<bool> IsOpen { get; set; } = () => false;

        public Func<int, Adventures.AdventureChoiceOutcome> Choose { get; set; } =
            _ => Adventures.AdventureChoiceOutcome.Refused(Adventures.AdventureChoiceOutcome.NoChoice);
    }

    /// <summary>The story so far. The app sets it once the story exists.</summary>
    public sealed class StoryRecapper
    {
        /// <summary>Starts the last lines heard of the story under way playing again and returns what is said of it, or null when no story is under way.</summary>
        public Func<string?> Replay { get; set; } = () => null;
    }

    private sealed record Rating(
        string Key,
        string Label,
        string Spoken,
        string Anchor,
        Func<CareerRatingSettings, int> Read,
        Func<CareerRatingSettings, int, CareerRatingSettings> Write,
        string? Note = null);

    private static readonly Rating[] Ratings =
    [
        new("combat", "Combat", "combat", "rating-combat", r => r.Combat, (r, v) => r with { Combat = v }),
        new("trading", "Trading", "trading", "rating-trading", r => r.Trading, (r, v) => r with { Trading = v }),
        new("mining", "Mining", "mining", "rating-mining", r => r.Mining, (r, v) => r with { Mining = v }),
        new("exploration", "Exploration", "exploration", "rating-exploration", r => r.Exploration, (r, v) => r with { Exploration = v }),
        new("exobiology", "Exobiology", "exobiology", "rating-exobiology", r => r.Exobiology, (r, v) => r with { Exobiology = v }),
        new("passengers", "Passengers", "passengers", "rating-passengers", r => r.Passengers, (r, v) => r with { Passengers = v }),
        new("searchAndRescue", "Search and rescue", "search and rescue", "rating-search-and-rescue", r => r.SearchAndRescue, (r, v) => r with { SearchAndRescue = v }),
        new(
            "crime",
            "Crime",
            "crime",
            "rating-crime",
            r => r.Crime,
            (r, v) => r with { Crime = v }),
    ];

    private static SettingRow CareerRatingRow(Rating rating) => new()
    {
        Key = RatingKeyPrefix + rating.Key,
        Exercise =
            $"Open the Stories tab, settings strip, group {RatingsGroup}, and find {rating.Label} (50 by default, 0 to 100). "
            + $"Set it to 80: the row reads 80. Say \"set my {rating.Spoken} rating to 80\": the row reads 80. "
            + $"Say \"rate {rating.Spoken} 30\": the row reads 30. A value outside 0 to 100 is refused with "
            + $"\"A {rating.Spoken} rating is from 0 to 100.\" A higher rating makes story chapters ask for "
            + $"{rating.Spoken} more often."
            + (rating.Note is null ? string.Empty : " " + rating.Note),
        Group = RatingsGroup,
        GroupHelp = "How much you like each kind of play, from 0 to 100. Story chapters ask for the activities you rate higher more often. 0 means never asked for.",
        Label = rating.Label,
        Help = $"How much you like {rating.Spoken}, from 0 to 100. 50 is neutral; 0 means never. Say \"set my {rating.Spoken} rating to 80\" or \"rate {rating.Spoken} 30\". "
               + (rating.Note ?? "A higher rating makes story chapters ask for it more often."),
        Kind = SettingKind.Number,
        DefaultDisplay = "50",
        Note = _ => $"How much you like {rating.Spoken}, 0 to 100. Story chapters ask for what you rate higher more often. 0 means never asked for."
                    + (rating.Note is null ? string.Empty : " " + rating.Note),
        Minimum = 0,
        Maximum = 100,
        DocsAnchor = rating.Anchor,
        Scope = SettingScope.Commander,

        // A rating steers what the story asks of the Commander; a model may not set it.
        Protected = true,
        ValuesBySound = said => RatingHeard(said, rating.Spoken),
        Refuses = (_, value) => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) && number is >= 0 and <= 100
            ? null
            : $"A {rating.Spoken} rating is from 0 to 100.",
        Binding = new SettingBinding
        {
            Read = s => rating.Read(s.CareerRatings).ToString(CultureInfo.InvariantCulture),
            Write = (s, v) => s with
            {
                CareerRatings = int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) && number is >= 0 and <= 100
                    ? rating.Write(s.CareerRatings, number)
                    : rating.Write(s.CareerRatings, CareerRatingSettings.Default),
            },
        },
    };

    /// <summary>The rating named in "set my mining rating to 80" or "rate mining 80", or none.</summary>
    internal static ValuesHeard RatingHeard(string said, string spoken)
    {
        var name = Regex.Escape(spoken);

        var match = Regex.Match(
            said.Trim(),
            $@"^(?:set (?:my |the )?{name} rating (?:to |at )?|rate {name} (?:to |at )?)(?<n>.+)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        return match.Success && NumberIn(match.Groups["n"].Value) is { } number
            ? new ValuesHeard([number.ToString(CultureInfo.InvariantCulture)], Certain: true)
            : ValuesHeard.None;
    }

    private static readonly string[] Units =
        ["zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve",
            "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen"];

    private static readonly string[] Tens =
        ["", "", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety"];

    /// <summary>A whole number from 0 to 999 in digits or words, or null.</summary>
    private static int? NumberIn(string text)
    {
        var words = text.Trim().ToLowerInvariant().Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries);

        if (words.Length == 1 && int.TryParse(words[0], NumberStyles.None, CultureInfo.InvariantCulture, out var digits))
        {
            return digits;
        }

        var total = 0;
        var seen = false;

        foreach (var word in words)
        {
            if (Array.IndexOf(Units, word) is var unit and >= 0)
            {
                total += unit;
            }
            else if (Array.IndexOf(Tens, word) is var ten and >= 2)
            {
                total += ten * 10;
            }
            else if (word is "hundred")
            {
                total = (seen ? total : 1) * 100;
            }
            else if (!(word is "a" && !seen))
            {
                return null;
            }

            seen = true;
        }

        return seen ? total : null;
    }

    public static CapabilityDescriptor Create(
        StorySwitch? storySwitch = null,
        AdventureDesk? desk = null,
        StoryRecapper? recapper = null,
        ObjectiveMark? objectiveMark = null,
        StoryChoice? storyChoice = null,
        ObjectiveCourse? objectiveCourse = null,
        NavigationSurface? navigation = null) => new()
    {
        Id = Id,
        Group = "Knowledge",
        Name = "Stories",
        Summary =
            "Stories the Commander flies, advanced by "
            + "their own journal. Driven from the Stories tab; nothing here is callable by the "
            + "model. The Commander can pause and resume a running story by voice, mark the objective it is waiting on done, "
            + "choose an option when a chapter offers a choice, and hear the story's last lines again.",

        // The phrases that genuinely work.
        Examples =
        [
            "show me the stories",
            "open the stories tab",
            "pause the story",
            "resume the story",
            "where am I up to",
            "recap the story",
            "what's happened in the story so far",
            "switch to the story <title>",
            "play back <title>",
            MarkDonePhrase,
            "set course for my next objective",
            "copy my next objective to my clipboard",
            "choose option one",
            "ask for a short story",
            "change the short story",
            "accept the short story",
            "reject the short story",
        ],

        // None.
        Keywords = [],
        Display = new CapabilityDisplay { PanelTitle = "Stories", Order = 59, ShowOnPanel = false },

        Settings =
        [
            new SettingRow
            {
                Key = StoryRatingsKey,
                Exercise =
                    "Open the Stories tab, settings strip, and find Story ratings (on by default). With it on, open "
                    + "the Stories page: each stock story shows its average rating, and rating a story you have picked "
                    + "sends your stars. Needs a network connection. Turn it off: the Stories page shows no ratings and"
                    + " nothing is fetched or sent.",
                Label = "Story ratings",
                Help =
                    "D47 fetches every stock story's average rating when the Stories page first opens in a session, "
                    + "and sends your stars when you rate a story you have picked. A vote carries the story, your stars "
                    + "and a random number made on this PC for your Commander. Off, nothing is fetched or sent and the "
                    + "Stories page shows no ratings.",
                Kind = SettingKind.Toggle,
                DocsAnchor = "story-ratings",
                EgressId = EgressDisclosure.StoryRatings,
                Binding = SettingBinding.Toggle(
                    s => s.Ui.StoryRatings,
                    (s, on) => s with { Ui = s.Ui with { StoryRatings = on } }),
            },
            .. Ratings.Select(CareerRatingRow),
        ],

        Tools =
        [
            Switch(PauseTool, "Pause the Commander's running story: no objectives, nudges or story lines until it is resumed.", false, ["pause the story", "pause my story"], storySwitch)
                with
                {
                    Exercise =
                        "With a story running, say \"pause the story\". The reply is \"The story is "
                        + "paused. Say 'resume the story' when you want it back.\" and no objectives "
                        + "or nudges come until it is resumed. With no story running it is "
                        + "refused with \"No story is running.\" The model cannot do this: it is "
                        + "refused if it asks.",
                },
            Switch(ResumeTool, "Resume the Commander's running story after a pause.", true, ["resume the story", "resume my story"], storySwitch)
                with
                {
                    Exercise =
                        "With a story paused, say \"resume the story\". The reply is \"The story is "
                        + "back on.\" The model cannot do this: it is refused if it asks.",
                },
            Recap(recapper)
                with
                {
                    Exercise =
                        "With a story running, say \"where am I up to\". The last lines you heard "
                        + "play again. With no story under way it is "
                        + "refused with \"No story is under way.\" The model cannot do this: it is "
                        + "refused if it asks.",
                },
            Mark(objectiveMark)
                with
                {
                    Exercise =
                        "With a story objective waiting, say \"mark this objective done\". The reply "
                        + "is \"That objective is marked done.\" and the story moves on as if the "
                        + "journal had shown it. With no story running it is refused with \"No story "
                        + "is running.\" The model cannot do this: it is refused if it asks.",
                },
            SetCourse(objectiveCourse, navigation)
                with
                {
                    Exercise =
                        "With key presses switched on, Elite in front and a story objective that "
                        + "names a system, say \"set course for my next objective\". The system is "
                        + "plotted in the galaxy map. The model cannot do this: it is refused if it "
                        + "asks.",
                },
            CopyObjective(objectiveCourse, navigation)
                with
                {
                    Exercise =
                        "With a story objective that names a system, say \"copy my next objective to "
                        + "the clipboard\". The reply is the system's name followed by \"is on your "
                        + "clipboard.\", and pasting gives that name. The model cannot do this: it is "
                        + "refused if it asks.",
                },
            Choose(storyChoice)
                with
                {
                    Exercise =
                        "When a story chapter offers options, say \"choose option one\", or two for "
                        + "the second. The reply carries the story on with that option. The phrase is "
                        + "live only while an offer is open. The model cannot do this: it is refused "
                        + "if it asks.",
                },
            RunTool(
                SwitchStoryTool,
                "Switch the Commander's story to a shelved one by title, as Switch to does on the Story bench: the running story is shelved and the named one comes back paused. The Commander's choice alone.",
                (title, token) => (desk ?? new AdventureDesk()).Switch(title, token))
                with
                {
                    Exercise =
                        "With a shelved story on the Story bench, say \"switch to the story\" followed by its title. "
                        + "The running story is shelved and the named one is your story again, paused. The model cannot do "
                        + "this: it is refused if it asks.",
                },
            RunTool(
                PlayStoryTool,
                "Open a story run's page and play its kept lines from the first, as Play all does. The Commander's choice alone.",
                (title, _) => Task.FromResult((desk ?? new AdventureDesk()).PlayRun(title)))
                with
                {
                    Exercise =
                        "Say \"play back\" followed by the title of a story that has kept lines. The run's page opens "
                        + "on the Stories tab and Play all starts from the first line. The model cannot do this: it is "
                        + "refused if it asks.",
                },
            Playback(desk)
                with
                {
                    Exercise =
                        "While a story playback is open, say \"pause\", \"play\" or \"resume\", and \"next\", \"next line\" or \"skip\". "
                        + "The replies are \"Paused.\", \"Playing.\" and \"Next line.\" Next on the last line ends the playback. "
                        + "The words are live only while a playback is open; outside it \"pause\" and \"play\" act on the music. "
                        + "The model cannot do this: it is refused if it asks.",
                },
            Draft(ChangeDraftTool, "Open the entry for a remark that changes the Commander's draft short story.", ["change the short story", "change the adventure"], "What should change?", desk, d => d.Change)
                with
                {
                    Exercise =
                        "With a draft short story waiting, say \"change the short story\". An entry "
                        + "opens asking \"What should change?\" Say the change and the draft is "
                        + "rewritten. The phrase is live only while a draft exists. The model cannot "
                        + "do this: it is refused if it asks.",
                },
            Draft(AcceptDraftTool, "Accept the Commander's draft short story, as the Accept button does.", ["accept the short story", "accept the adventure"], "The short story is accepted.", desk, d => d.Accept)
                with
                {
                    Exercise =
                        "With a draft short story waiting, say \"accept the short story\". The reply "
                        + "is \"The short story is accepted.\" and it is kept as the Accept button "
                        + "does. The model cannot do this: it is refused if it asks.",
                },
            Draft(RejectDraftTool, "Reject the Commander's draft short story and remove it, as the Decline button does.", ["reject the short story", "reject the adventure"], "The draft is removed.", desk, d => d.Reject)
                with
                {
                    Exercise =
                        "With a draft short story waiting, say \"reject the short story\". The reply "
                        + "is \"The draft is removed.\" and the draft is gone as the Decline button "
                        + "does. The model cannot do this: it is refused if it asks.",
                },
            Desk(AskTool, "Open the Short Story page and the entry for a brief; committing the brief asks for the short story, as Go does.", ["ask for a short story", "ask for an adventure"], "What should it be about?", desk, d => d.Ask, _ => null)
                with
                {
                    Exercise =
                        "Say \"ask for a short story\". The Short Story page opens with an entry "
                        + "asking \"What should it be about?\"; committing the brief asks for the "
                        + "story, as Go does. The model cannot do this: it is refused if it asks.",
                },
        ],
    };

    private static ToolDefinition Mark(ObjectiveMark? objectiveMark) => new()
    {
        Name = MarkDoneTool,
        Description =
            "Mark the objective the Commander's story is waiting on as done, as if the journal had shown it: the running story's chapter, "
            + "or with no story running the one short story under way. The Commander's choice alone.",
        Commands =
        [
            new ToolCommandPhrase(MarkDonePhrase, new Dictionary<string, string>(StringComparer.Ordinal)),
            new ToolCommandPhrase("mark the objective done", new Dictionary<string, string>(StringComparer.Ordinal)),
            new ToolCommandPhrase("this objective is done", new Dictionary<string, string>(StringComparer.Ordinal)),
        ],

        // Only the Commander can attest that an objective is done; the model is refused.
        Protected = true,
        Handler = (_, _) => Task.FromResult(
            (objectiveMark is null ? NoStory : objectiveMark.Mark()) is { } refusal
                ? ToolResult.Error(refusal)
                : ToolResult.Ok("That objective is marked done.")),
    };

    private static readonly string[] ObjectiveNouns =
        ["objective", "my objective", "current objective", "my current objective", "next objective", "my next objective"];
    private static ToolDefinition SetCourse(ObjectiveCourse? objectiveCourse, NavigationSurface? navigation) => new()
    {
        Name = SetCourseTool,
        Description =
            "Set course for the system of the objective the Commander's story is waiting on, by plotting it in the galaxy map: the running story's "
            + "chapter, or with no story running the one short story under way. The Commander's choice alone.",
        Commands =
        [
            .. from verb in new[] { "set course for", "set course to" }
               from noun in ObjectiveNouns
               select new ToolCommandPhrase($"{verb} {noun}", new Dictionary<string, string>(StringComparer.Ordinal)),
        ],
        SendsInput = true,
        Protected = true,
        Handler = async (_, cancellationToken) =>
        {
            var (system, refusal) = (objectiveCourse ?? new ObjectiveCourse()).Resolve();

            return system is null
                ? ToolResult.Error(refusal ?? NoStory)
                : await NavigationCapability.Plot(
                    new ToolArguments(new Dictionary<string, string>(StringComparer.Ordinal) { ["system"] = system }),
                    navigation ?? NavigationSurface.Inert,
                    cancellationToken).ConfigureAwait(false);
        },
    };

    private static ToolDefinition CopyObjective(ObjectiveCourse? objectiveCourse, NavigationSurface? navigation) => new()
    {
        Name = CopyObjectiveTool,
        Description =
            "Put the system of the objective the Commander's story is waiting on on the clipboard: the running story's chapter, or with "
            + "no story running the one short story under way. The Commander's choice alone.",
        Commands =
        [
            .. from noun in ObjectiveNouns
               from clipboard in new[] { "the clipboard", "my clipboard", "clipboard" }
               select new ToolCommandPhrase($"copy {noun} to {clipboard}", new Dictionary<string, string>(StringComparer.Ordinal)),
        ],
        Protected = true,
        Handler = async (_, cancellationToken) =>
        {
            var (system, refusal) = (objectiveCourse ?? new ObjectiveCourse()).Resolve();

            if (system is null)
            {
                return ToolResult.Error(refusal ?? NoStory);
            }

            return await (navigation ?? NavigationSurface.Inert).Clipboard.SetTextAsync(system, cancellationToken).ConfigureAwait(false)
                ? ToolResult.Ok($"{system} is on your clipboard.")
                : ToolResult.Error("The clipboard could not be written to.");
        },
    };

    private static ToolDefinition Choose(StoryChoice? storyChoice)
    {
        var choice = storyChoice ?? new StoryChoice();

        return new ToolDefinition
        {
            Name = ChooseTool,
            Description =
                "Choose one of the options a story chapter offers, by the number the offer gave it, from one. The Commander must then do what "
                + "the option asks. The Commander's choice alone.",
            Parameters =
            [
                ToolParameter.Integer("option", "The option's number in the offer, from one.", required: true),
            ],
            Commands =
            [
                .. Adventures.BeatOption.Numbers.Select((_, index) => new ToolCommandPhrase(
                    Adventures.BeatOption.Phrase(index),
                    new Dictionary<string, string>(StringComparer.Ordinal) { ["option"] = (index + 1).ToString(CultureInfo.InvariantCulture) })
                {
                    When = () => choice.IsOpen(),
                }),
            ],

            // The choice is the Commander's and decides how the story goes; the model is refused.
            Protected = true,
            Handler = (arguments, _) =>
            {
                if (!arguments.TryGetInt32("option", out var number))
                {
                    return Task.FromResult(ToolResult.Error("Say which option you choose, by its number."));
                }

                var outcome = choice.Choose(number - 1);

                return Task.FromResult(outcome.Refusal is { } refusal ? ToolResult.Error(refusal) : ToolResult.Ok(outcome.Reply));
            },
        };
    }

    private static ToolDefinition Recap(StoryRecapper? recapper) => new()
    {
        Name = RecapTool,
        Description =
            "Play the last lines the Commander heard of the story under way again. The Commander's choice alone.",
        Commands =
        [
            new ToolCommandPhrase("where am I up to", new Dictionary<string, string>(StringComparer.Ordinal)),
            new ToolCommandPhrase("recap the story", new Dictionary<string, string>(StringComparer.Ordinal)),
            new ToolCommandPhrase("what's happened in the story so far", new Dictionary<string, string>(StringComparer.Ordinal)),
        ],

        // The request is the Commander's alone; the model is refused, so the core cannot start the story playing.
        Protected = true,
        Handler = (_, _) => Task.FromResult(
            recapper?.Replay() is { } replaying ? ToolResult.Ok(replaying) : ToolResult.Error(NothingUnderWay)),
    };

    private static ToolDefinition RunTool(string name, string description, Func<string, CancellationToken, Task<string?>> act) => new()
    {
        Name = name,
        Description = description,
        Parameters = [ToolParameter.Text("title", "The story's title.", required: true)],

        // The Commander's act; the model is refused.
        Protected = true,
        RefusalExample = name == SwitchStoryTool ? "switch to the story <title>" : "play back <title>",
        Handler = async (arguments, token) =>
            !arguments.TryGetString("title", out var title) || string.IsNullOrWhiteSpace(title)
                ? ToolResult.Error("Which story?")
                : await act(title, token).ConfigureAwait(false) is { } refusal
                    ? ToolResult.Error(refusal)
                    : ToolResult.Ok(name == SwitchStoryTool ? $"{title} is your story again. Resume it to write its chapter." : $"Playing back {title}."),
    };

    private static ToolDefinition Playback(AdventureDesk? desk)
    {
        desk ??= new AdventureDesk();

        static ToolCommandPhrase Say(string phrase, string action, AdventureDesk desk) =>
            new(phrase, new Dictionary<string, string>(StringComparer.Ordinal) { ["action"] = action }) { When = () => desk.PlaybackOpen() };

        return new ToolDefinition
        {
            Name = StoryPlaybackTool,
            Description =
                "Play, pause or skip to the next line of the story playback that is open, as the playback box's tiles do. The Commander's choice alone.",
            Parameters =
            [
                ToolParameter.OneOf("action", "What to do to the playback.", ["play", "pause", "next"], required: true),
            ],
            Commands =
            [
                Say("play", "play", desk),
                Say("resume", "play", desk),
                Say("pause", "pause", desk),
                Say("next", "next", desk),
                Say("next line", "next", desk),
                Say("skip", "next", desk),
            ],

            // The playback is the Commander's; the model is refused.
            Protected = true,
            RefusalExample = "pause",
            Handler = (arguments, _) =>
            {
                var said = arguments.TryGetString("action", out var action) ? action.ToLowerInvariant() : "";

                if (said is not ("play" or "pause" or "next"))
                {
                    return Task.FromResult(ToolResult.Error("The action is play, pause or next."));
                }

                return Task.FromResult(desk.Playback(said) is { } refusal
                    ? ToolResult.Error(refusal)
                    : ToolResult.Ok(said switch { "play" => "Playing.", "pause" => "Paused.", _ => "Next line." }));
            },
        };
    }

    private static ToolDefinition Draft(
        string name, string description, string[] phrases, string done, AdventureDesk? desk, Func<AdventureDesk, Func<string?>> act) =>
        Desk(name, description, phrases, done, desk, act, d => d.HasDraft);

    private static ToolDefinition Desk(
        string name, string description, string[] phrases, string done, AdventureDesk? desk, Func<AdventureDesk, Func<string?>> act,
        Func<AdventureDesk, Func<bool>?> when)
    {
        desk ??= new AdventureDesk();

        return new ToolDefinition
        {
            Name = name,
            Description = description + " The Commander's choice alone.",
            Commands = [.. phrases.Select(phrase => new ToolCommandPhrase(phrase, new Dictionary<string, string>(StringComparer.Ordinal)) { When = when(desk) })],

            // Short stories are the Commander's to ask for and decide; the model is refused.
            Protected = true,
            Handler = (_, _) => Task.FromResult(
                act(desk)() is { } refusal ? ToolResult.Error(refusal) : ToolResult.Ok(done)),
        };
    }

    private static ToolDefinition Switch(string name, string description, bool on, string[] phrases, StorySwitch? storySwitch) => new()
    {
        Name = name,
        Description = description,
        Commands = [.. phrases.Select(phrase => new ToolCommandPhrase(phrase, new Dictionary<string, string>(StringComparer.Ordinal)))],

        // The Commander's act; the model is refused.
        Protected = true,
        Handler = (_, _) => Task.FromResult(
            (storySwitch?.Set(on) ?? NoStory) is { } refusal
                ? ToolResult.Error(refusal)
                : ToolResult.Ok(on ? "The story is back on." : "The story is paused. Say 'resume the story' when you want it back.")),
    };
}
