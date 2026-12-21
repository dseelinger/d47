using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using D47.Core.Adventures;
using D47.Core.Persona;

namespace D47.Core.Stories;

/// <summary>
/// A story as its author wrote it in <c>story.md</c>, and what is wrong with it. <see cref="Story"/> holds everything that
/// could be read even when there are faults; only a document with none is built.
/// </summary>
public sealed partial record StoryDocument(WrittenStory Story, IReadOnlyList<StoryFault> Faults, IReadOnlyList<StoryFault> Warnings)
{
    /// <summary>Reads the document. Places are still names: <see cref="StoryPlaces"/> looks them up.</summary>
    public static StoryDocument Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var outline = StoryOutline.Of(text);
        var check = new Check(outline);
        var story = check.Story();

        return new StoryDocument(story, [.. check.Faults.OrderBy(fault => fault.Line)], []);
    }

    /// <summary>Whether the text is lower-case letters and numbers joined by hyphens, as a story id and a cast id are.</summary>
    internal static bool IsId(string text) => IdShape().IsMatch(text);

    /// <summary>
    /// What <c>check --json</c> prints: the faults and warnings, the files the story needs, and every line in the order it is
    /// said. A character whose id is not filled in yet is left out.
    /// </summary>
    public string ToReportJson()
    {
        var story = Story with { Cast = [.. Story.Cast.Where(member => IsId(member.Id))] };

        return JsonText(new
        {
            Faults,
            Warnings,
            story.Id,
            story.Title,
            story.Cover,
            Cast = story.Cast.Select(member => new { member.Id, member.Name, member.Looks }),
            Assets = Assets(story),
            Chapters = story.Chapters.Select(chapter => new
            {
                chapter.Beat,
                chapter.Title,
                Lines = LinesOf(chapter).Select(line => new { line.Id, line.Speaker, line.Text, line.WithName, line.Picture, line.Image }),
            }),
        });
    }

    /// <summary><c>story.json</c>: the whole story as the app plays it, read by <see cref="WrittenStory.Read"/>.</summary>
    public static string StoryJson(WrittenStory story) => JsonText(story);

    /// <summary><c>card.json</c>: the part of the story a Commander picks it by, read as a <see cref="StoryCard"/>.</summary>
    public static string CardJson(WrittenStory story)
    {
        ArgumentNullException.ThrowIfNull(story);

        return JsonText(new
        {
            story.Format,
            story.Id,
            story.Title,
            story.Tagline,
            story.Genre,
            story.Blurb,
            story.Core,
            Unfinished = story.Unfinished ? true : (bool?)null,
            Cast = story.Cast.Select(member => new StoryCardMember(member.Id, member.Name, member.Role)),
        });
    }

    /// <summary><c>lines.json</c>: each different line to record, in the order it is first said.</summary>
    public static string LinesJson(WrittenStory story) =>
        JsonText(LinesOf(story).DistinctBy(line => line.Id).Select(line => new { line.Id, line.Speaker, line.Words }));

    /// <summary><c>assets.json</c>: every file the author supplies. The narrator's, the core's and the Commander's portraits are d47's own.</summary>
    public static string AssetsJson(WrittenStory story) => JsonText(Assets(story));

    /// <summary>Every line in the order it is said.</summary>
    public static IEnumerable<WrittenLine> LinesOf(WrittenStory story)
    {
        ArgumentNullException.ThrowIfNull(story);

        return story.Chapters.SelectMany(LinesOf);
    }

    private static IEnumerable<WrittenLine> LinesOf(WrittenChapter chapter) =>
        chapter.OpeningLines.Concat(chapter.Objectives.SelectMany(objective => objective.Lines));

    private static object Assets(WrittenStory story)
    {
        var lines = LinesOf(story).DistinctBy(line => line.Id).ToList();
        var speakers = lines.Select(line => line.Speaker).ToHashSet(StringComparer.Ordinal);
        IEnumerable<string> order = [WrittenStory.Narrator, WrittenStory.CoreSpeaker, WrittenStory.CommanderSpeaker, .. story.Cast.Select(member => member.Id)];

        return new
        {
            Cover = true,
            Portraits = story.Cast.Select(member => new { member.Id, member.Name }),
            Pictures = LinesOf(story)
                .Where(line => line.Picture is not null)
                .GroupBy(line => line.Picture)
                .Select(shown => new { Id = shown.Key, shown.First().Image, Lines = shown.Select(line => line.Id).Distinct() }),
            Voices = order.Where(speakers.Contains).Select(speaker => new { Speaker = speaker, Core = speaker == WrittenStory.CoreSpeaker ? story.Core : null }),
            Recordings = lines.Select(line => line.Id),
        };
    }

    internal static string JsonText<T>(T value) => JsonSerializer.Serialize(value, WrittenStory.Json).ReplaceLineEndings("\n") + "\n";

    /// <summary>A line whose voice reads <paramref name="say"/>, or the text when that is null, with "Commander" for a placeholder.</summary>
    private static WrittenLine Line(string speaker, string text, string? say, string? image)
    {
        var said = CommanderPlaceholders.Said(text);

        return new WrittenLine
        {
            Id = Hash($"{speaker}\n{say ?? said}"),
            Speaker = speaker,
            Text = said,
            WithName = CommanderPlaceholders.Placeholder().IsMatch(text) ? text : null,
            Picture = image is null ? null : Hash(image),
            Words = say ?? said,
            Image = image,
        };
    }

    private static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..32];

    [GeneratedRegex(@"^[a-z0-9]+(?:-[a-z0-9]+)*\z")]
    private static partial Regex IdShape();

    [GeneratedRegex(@"^Objective (\d+)")]
    private static partial Regex ObjectiveNumber();

    /// <summary>Turns the outline into the story, adding to <see cref="Faults"/> as it goes.</summary>
    private sealed class Check(StoryOutline outline)
    {
        /// <summary>The title a step is checked under, so the place it is given in a problem can be replaced.</summary>
        private const string Probe = "Objective 1 (step)";

        private readonly List<WrittenMember> _cast = [];

        /// <summary>Every speaker a line may have, by any case, as the story spells it.</summary>
        private readonly Dictionary<string, string> _speakers = new(StringComparer.OrdinalIgnoreCase) { [WrittenStory.Narrator] = WrittenStory.Narrator };

        private bool _hasCore;

        private string? _core;

        public List<StoryFault> Faults { get; } = [.. outline.Faults];

        public WrittenStory Story()
        {
            var root = outline.Story;

            if (root.Name.Length == 0)
            {
                Fault(root.Line, "The story has no title: it starts with \"# \" and the title.");
            }

            var id = Needed(root, "id", "The story");

            if (id is { IsUnfilled: false } && !IsId(id.Value))
            {
                Fault(id.Line, $"The id \"{id.Value}\" is not lower-case letters and numbers joined by hyphens.");
            }

            var genre = Needed(root, "genre", "The story");
            var known = genre is null ? null : StoryCard.Genres.FirstOrDefault(name => Same(name, genre.Value));

            if (genre is { IsUnfilled: false } && known is null)
            {
                Fault(genre.Line, $"\"{genre.Value}\" is not a genre; the genres are {string.Join(", ", StoryCard.Genres)}.");
            }

            var tagline = Needed(root, "tagline", "The story");

            if (!outline.HasBlurb)
            {
                Fault(root.Line, "The story has no blurb, under \"## Blurb\".");
            }

            foreach (var member in outline.Cast)
            {
                Member(member);
            }

            foreach (var (node, token, line) in outline.Strays)
            {
                Stray(node, token, line);
            }

            if (root.Children.Count == 0)
            {
                Fault(root.Line, "The story has no beat.");
            }

            return new WrittenStory
            {
                Id = id?.Value ?? string.Empty,
                Title = root.Name,
                Tagline = tagline?.Value ?? string.Empty,
                Genre = known ?? string.Empty,
                Blurb = outline.Blurb,
                Cover = Optional(root, "cover"),
                Core = _core,
                Unfinished = root.Unfinished is not null,
                Cast = _cast,
                Chapters = Chapters(root),
            };
        }

        private void Member(OutlineNode node)
        {
            var id = node.Name.ToLowerInvariant();
            var placeholder = StoryOutline.Placeholder().IsMatch(node.Name);
            IReadOnlyList<string> keys = id switch
            {
                WrittenStory.Narrator or WrittenStory.CommanderSpeaker => [],
                WrittenStory.CoreSpeaker => ["which"],
                _ => ["name", "role", "who", "looks", "link"],
            };

            foreach (var (key, value) in node.Keys.Where(entry => !keys.Contains(entry.Key, StringComparer.OrdinalIgnoreCase)))
            {
                Fault(value.Line, keys.Count == 0
                    ? $"\"{key}\" is not a key here; {(id == WrittenStory.Narrator ? "the narrator's" : "the Commander's")} block takes none."
                    : $"\"{key}\" is not a key here; {(id == WrittenStory.CoreSpeaker ? "the core's block" : "a character")} takes {string.Join(", ", keys)}.");
            }

            if (id == WrittenStory.CoreSpeaker && !_hasCore)
            {
                _hasCore = true;
                Which(node);
                _speakers[id] = id;
                return;
            }

            if (id == WrittenStory.Narrator && !outline.Cast.Exists(other => other.Line < node.Line && Same(other.Name, node.Name)))
            {
                return;
            }

            if (id == WrittenStory.CommanderSpeaker && _speakers.TryAdd(id, id))
            {
                return;
            }

            if (!placeholder)
            {
                if (!IsId(node.Name))
                {
                    Fault(node.Line, $"The cast id \"{node.Name}\" is not lower-case letters and numbers joined by hyphens.");
                }
                else if (StoryOutline.Reserved.Contains(id))
                {
                    Fault(node.Line, $"\"{node.Name}\" cannot be a cast id: the format uses the word itself.");
                }
                else if (!_speakers.TryAdd(id, id))
                {
                    Fault(node.Line, $"The cast id \"{node.Name}\" is used twice.");
                    return;
                }
            }

            var where = placeholder ? "This character" : $"\"{node.Name}\"";
            var name = Needed(node, "name", where);
            var role = Needed(node, "role", where);
            var who = Needed(node, "who", where);

            _cast.Add(new WrittenMember
            {
                Id = id,
                Name = name?.Value ?? string.Empty,
                Role = role?.Value ?? string.Empty,
                Who = who?.Value ?? string.Empty,
                Looks = Optional(node, "looks"),
                Link = Link(node["link"]),
            });
        }

        private void Which(OutlineNode node)
        {
            if (Needed(node, "which", "The core's block") is not { IsUnfilled: false } which)
            {
                return;
            }

            var cores = PersonaCatalog.Shipped.Where(core => core.Id != PersonaCatalog.Heretic.Id).Select(core => core.Id).ToList();
            _core = cores.Find(core => Same(core, which.Value));

            if (_core is null)
            {
                Fault(which.Line, $"\"{which.Value}\" is not a core a story may have; the cores are {string.Join(", ", cores)}.");
            }
        }

        private double? Link(OutlineText? link)
        {
            if (link is null or { IsUnfilled: true })
            {
                return null;
            }

            if (double.TryParse(link.Value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var strength) && strength <= 1)
            {
                return strength;
            }

            Fault(link.Line, $"The link \"{link.Value}\" is not a number from 0 to 1.");
            return null;
        }

        private void Stray(OutlineNode node, string token, int line)
        {
            if (_speakers.ContainsKey(token) || Same(token, WrittenStory.CoreSpeaker) || Same(token, WrittenStory.CommanderSpeaker))
            {
                Fault(line, "This line is under neither \"starts:\" nor \"ends:\".");
                return;
            }

            Fault(line, $"\"{token}\" is not a key {Name(node.Level)} takes.");
        }

        private static string Name(OutlineLevel level) => level switch
        {
            OutlineLevel.Story => "the story",
            OutlineLevel.Cast => "the cast",
            OutlineLevel.Member => "a character",
            OutlineLevel.Beat => "a beat",
            OutlineLevel.Chapter => "a chapter",
            OutlineLevel.Objective => "an objective",
            _ => "a step",
        };

        private List<WrittenChapter> Chapters(OutlineNode root)
        {
            foreach (var beat in root.Children.Where(beat => beat.Children.Count == 0))
            {
                Fault(beat.Line, $"The beat \"{beat.Name}\" has no chapter.");
            }

            var opening = Spoken(root.Starts);
            var ending = Spoken(root.Ends);
            var closing = root.Unfinished is { } unfinished ? Spoken(unfinished) : ending;
            var chapters = new List<WrittenChapter>();

            foreach (var beat in root.Children)
            {
                var starts = Spoken(beat.Starts);
                var ends = Spoken(beat.Ends);

                foreach (var chapter in beat.Children)
                {
                    chapters.Add(Chapter(
                        beat,
                        chapter,
                        [.. chapters.Count == 0 ? opening : [], .. chapter == beat.Children[0] ? starts : []],
                        [.. chapter == beat.Children[^1] ? ends : [], .. chapter == beat.Children[^1] && beat == root.Children[^1] ? closing : []]));
                }
            }

            return chapters;
        }

        /// <summary>A chapter with its lines placed: <paramref name="before"/> its own opening, and <paramref name="after"/> its own end.</summary>
        private WrittenChapter Chapter(OutlineNode beat, OutlineNode node, IReadOnlyList<WrittenLine> before, IReadOnlyList<WrittenLine> after)
        {
            if (!node.Implied)
            {
                Titled(node, "chapter", AdventureLimits.MaxNameLength);

                if (node.Children.Count == 0)
                {
                    Fault(node.Line, $"The chapter \"{node.Name}\" has no objective.");
                }
            }

            if (node.Children.Count > AdventureLimits.MaxBeats)
            {
                Fault(node.Line, $"The chapter \"{node.Name}\" has {node.Children.Count} objectives; at most {AdventureLimits.MaxBeats}.");
            }

            var starts = Spoken(node.Starts);
            var ends = Spoken(node.Ends);
            var moments = node.Children.ConvertAll(objective => (Starts: Spoken(objective.Starts), Ends: Spoken(objective.Ends)));
            var objectives = new List<WrittenObjective>();

            foreach (var (objective, at) in node.Children.Select((objective, at) => (objective, at)))
            {
                if (!objective.Implied)
                {
                    Titled(objective, "objective", AdventureLimits.MaxTitleLength);
                }

                objectives.Add(new WrittenObjective
                {
                    Title = objective.Name,
                    Boards = Ids(objective[StoryOutline.Boards]),
                    Leaves = Ids(objective[StoryOutline.Leaves]),
                    Lines = [.. moments[at].Ends, .. at + 1 < moments.Count ? moments[at + 1].Starts : [.. ends, .. after]],
                    Steps = Steps(objective),
                });
            }

            InOrder(node, objectives);

            return new WrittenChapter
            {
                Beat = beat.Name,
                Title = node.Name,
                Boards = Ids(node[StoryOutline.Boards]),
                Leaves = Ids(node[StoryOutline.Leaves]),
                OpeningLines = [.. before, .. starts, .. moments.Count > 0 ? moments[0].Starts : []],
                LinesBeforeBoarding = before.Count,
                Objectives = objectives,
            };
        }

        private void Titled(OutlineNode node, string what, int most)
        {
            if (node.Name.Length == 0)
            {
                Fault(node.Line, $"This {what} has no title.");
            }
            else if (node.Name.Length > most)
            {
                Fault(node.Line, $"The {what}'s title is {node.Name.Length} characters; at most {most}.");
            }
        }

        /// <summary>The problems between one step and another: a scan after a landing, and a mission used before it is taken.</summary>
        private void InOrder(OutlineNode chapter, IReadOnlyList<WrittenObjective> objectives)
        {
            var beats = objectives.Select(objective => new AdventureBeat
            {
                Title = objective.Title,
                Steps = [.. objective.Steps.Select(step => new BeatStep { Trigger = step.Trigger })],
            }).ToList();

            foreach (var problem in AdventureValidation.ScansOutOfOrder(beats).Concat(AdventureValidation.MissionHandleProblems(beats)))
            {
                var at = int.Parse(ObjectiveNumber().Match(problem).Groups[1].Value, CultureInfo.InvariantCulture) - 1;
                Fault(chapter.Children[at].Line, problem);
            }
        }

        private List<WrittenStep> Steps(OutlineNode objective)
        {
            var own = objective.Keys.Where(entry => !Same(entry.Key, StoryOutline.Boards) && !Same(entry.Key, StoryOutline.Leaves)).ToList();

            if (objective.Children.Count == 0)
            {
                return objective.Implied ? [] : [.. One(Step(objective, own, "The objective"))];
            }

            foreach (var (key, value) in own)
            {
                Fault(value.Line, $"An objective with steps has no \"{key}\" of its own; it goes under a step.");
            }

            return [.. objective.Children.SelectMany(step => One(Step(step, step.Keys, "The step")))];
        }

        private static IEnumerable<WrittenStep> One(WrittenStep? step) => step is null ? [] : [step];

        private WrittenStep? Step(OutlineNode node, IReadOnlyList<(string Key, OutlineText Value)> keys, string where)
        {
            OutlineText? Of(string key) => keys.FirstOrDefault(entry => Same(entry.Key, key)).Value;

            if (Of("why") is not { Value.Length: > 0 } why)
            {
                Fault(node.Line, $"{where} has no \"why\".");
                why = null;
            }

            if (Of("do") is not { Value.Length: > 0 } kindText)
            {
                Fault(node.Line, $"{where} has no \"do\".");
                return null;
            }

            if (kindText.IsUnfilled)
            {
                return null;
            }

            if (!AdventureValidation.TryKind(kindText.Value, out var kind) || StoryObjectiveFields.Of(kind) is not { } fields)
            {
                Fault(kindText.Line, $"\"{kindText.Value}\" is not an objective; the objectives are {string.Join(", ", StoryObjectiveFields.Kinds)}.");
                return null;
            }

            var record = new AdventureStore.TriggerRecord();
            var whole = true;
            string? find = null;

            foreach (var (key, value) in keys.Where(entry => !Same(entry.Key, "do") && !Same(entry.Key, "why")))
            {
                var problem = !fields.Contains(key, StringComparer.OrdinalIgnoreCase)
                    ? $"\"{key}\" is not a key \"{kindText.Value}\" takes; it takes {(fields.Count == 0 ? "none" : string.Join(", ", fields))}."
                    : value.Value.Length == 0
                        ? $"\"{key}\" has nothing after it."
                        : value.IsUnfilled
                            ? null
                            : Same(key, StoryObjectiveFields.Find)
                                ? Same(value.Value, WrittenStep.FindStation) ? null : $"\"{value.Value}\" is not something d47 finds; \"find\" takes \"{WrittenStep.FindStation}\"."
                                : StoryObjectiveFields.Set(record, key, value.Value);

                if (problem is not null)
                {
                    Fault(value.Line, problem);
                }

                whole &= problem is null && !value.IsUnfilled;

                if (Same(key, StoryObjectiveFields.Find))
                {
                    find = WrittenStep.FindStation;
                }
            }

            var trigger = WithActivity(WithSetting(WithBeacon(AdventureStore.FromTrigger(record, kind))));

            if (whole)
            {
                foreach (var problem in Problems(trigger, find))
                {
                    Fault(kindText.Line, $"{where} {problem}");
                }
            }

            return new WrittenStep { Trigger = trigger, Find = find, Reason = why?.Value, DocumentLine = kindText.Line };
        }

        /// <summary>A beacon trigger with its address from the beacon table, which no search is needed for.</summary>
        private static AdventureTrigger WithBeacon(AdventureTrigger trigger) =>
            trigger.Kind == TriggerKind.Beacon && GuardianCores.Beacons.FirstOrDefault(beacon => Same(beacon.Value, trigger.System)) is { Value: not null } found
                ? trigger with { SystemAddress = found.Key, System = found.Value }
                : trigger;

        /// <summary>A setting trigger with its key spelled as d47 spells it.</summary>
        private static AdventureTrigger WithSetting(AdventureTrigger trigger) =>
            trigger.Kind == TriggerKind.Setting && StorySettings.Default.Find(trigger.Setting) is { } setting
                ? trigger with { Setting = setting.Key }
                : trigger;

        /// <summary>An activity trigger with its name spelled as d47 spells it, counting to one when it gives no count.</summary>
        private static AdventureTrigger WithActivity(AdventureTrigger trigger) =>
            trigger.Kind != TriggerKind.Activity
                ? trigger
                : trigger with
                {
                    Activity = StoryActivities.Find(trigger.Activity)?.Name ?? trigger.Activity,
                    Count = trigger.Count ?? 1,
                };

        /// <summary>What is wrong with one step on its own, each worded to follow "The objective".</summary>
        private static IEnumerable<string> Problems(AdventureTrigger trigger, string? find)
        {
            var system = !string.IsNullOrWhiteSpace(trigger.System);

            if (find is not null)
            {
                return system || trigger.Station is not null ? ["has \"find\" and a place; it takes one or the other."] : [];
            }

            var problems = new List<string>();

            if (!system && trigger.Kind is TriggerKind.Dock or TriggerKind.Land or TriggerKind.Scan or TriggerKind.Site or TriggerKind.Reach)
            {
                problems.Add("names no system.");
            }
            else if (!system && trigger.Body is not null)
            {
                problems.Add("names a body and no system.");
            }
            else if (system && trigger is { Kind: TriggerKind.Sell or TriggerKind.MissionTaken, Station: null })
            {
                problems.Add("names a system and no station.");
            }

            if (trigger.Kind == TriggerKind.Site)
            {
                problems.AddRange(SiteProblems(trigger));
            }

            if (trigger.Kind == TriggerKind.Setting && StorySettings.Default.Problem(trigger.Setting, trigger.Value) is { } setting)
            {
                problems.Add(setting);
            }

            // The handles are checked across the chapter, where the step that takes the mission is.
            problems.AddRange(AdventureTrigger.IsMissionHandleKind(trigger.Kind)
                ? AdventureValidation.MissionFamilyProblems(Probe, trigger).Select(Cut)
                : AdventureValidation.Problems(Alone(trigger)).Select(Cut));

            return problems;
        }

        private static IEnumerable<string> SiteProblems(AdventureTrigger trigger)
        {
            switch (trigger.Filter)
            {
                case AdventureTrigger.GuardianSite when trigger.Body is null:
                    yield return "names no body, which a Guardian site is on.";
                    break;
                case AdventureTrigger.GenerationSite when trigger.SiteName is null:
                    yield return "names no siteName, which is the generation ship's name.";
                    break;
                case AdventureTrigger.GuardianSite or AdventureTrigger.TouristSite or AdventureTrigger.GenerationSite:
                    break;
                default:
                    yield return $"has no filter of {AdventureTrigger.GuardianSite}, {AdventureTrigger.TouristSite} or {AdventureTrigger.GenerationSite}.";
                    break;
            }
        }

        /// <summary>An adventure with nothing in it but the step, so every problem found is the step's.</summary>
        private static Adventure Alone(AdventureTrigger trigger) => new()
        {
            Key = "story",
            Name = "Story",
            Beats = [new AdventureBeat { Title = "step", Lines = [new AdventureLine { Text = "." }], Steps = [new BeatStep { Trigger = trigger }] }],
        };

        private static string Cut(string problem) =>
            problem.StartsWith(Probe, StringComparison.Ordinal) ? problem[Probe.Length..].Replace("'s task", "has a task that", StringComparison.Ordinal).Trim() : problem;

        private List<string> Ids(OutlineText? listed)
        {
            var ids = new List<string>();

            if (listed is null or { IsUnfilled: true })
            {
                return ids;
            }

            foreach (var wanted in listed.Value.Split(',', StringSplitOptions.TrimEntries))
            {
                if (_cast.Find(member => Same(member.Id, wanted)) is { } member)
                {
                    ids.Add(member.Id);
                }
                else
                {
                    Fault(listed.Line, $"\"{wanted}\" is not the id of one of the story's characters.");
                }
            }

            return ids;
        }

        private List<WrittenLine> Spoken(IEnumerable<OutlineLine> lines)
        {
            var spoken = new List<WrittenLine>();

            foreach (var line in lines)
            {
                var speaker = _speakers.GetValueOrDefault(line.Speaker);

                if (speaker is null && !StoryOutline.Placeholder().IsMatch(line.Speaker))
                {
                    Fault(line.Text.Line, Same(line.Speaker, WrittenStory.CoreSpeaker)
                        ? "This is the core's line, and the cast has no \"### core\" block."
                        : Same(line.Speaker, WrittenStory.CommanderSpeaker)
                            ? "This is the Commander's line, and the cast has no \"### cmdr\" block."
                            : $"\"{line.Speaker}\" is not a speaker; a line starts with narrator, core, cmdr or a cast id.");
                }

                if (line.Text.Value.Length == 0)
                {
                    Fault(line.Text.Line, "This line has no words.");
                }

                if (HasBrace(CommanderPlaceholders.Placeholder().Replace(line.Text.Value, string.Empty)))
                {
                    Fault(line.Text.Line,
                        $"A spoken line cannot have {{ or }} in it, except in {CommanderPlaceholders.Full}, {CommanderPlaceholders.First} and "
                        + $"{CommanderPlaceholders.Last}: it is recorded, so nothing else can be put in as it plays.");
                }

                if (line.Say is { } say && HasBrace(say.Value))
                {
                    Fault(say.Line,
                        $"\"say:\" cannot have {{ or }} in it, so none of {CommanderPlaceholders.Full}, {CommanderPlaceholders.First} and "
                        + $"{CommanderPlaceholders.Last} either: it is the words the voice reads, which are the same for every player.");
                }

                foreach (var words in new[] { line.Text, line.Say }.OfType<OutlineText>())
                {
                    if (words.Value.Length > AdventureLimits.MaxLineLength)
                    {
                        Fault(words.Line, $"This line is {words.Value.Length} characters; at most {AdventureLimits.MaxLineLength}.");
                    }
                }

                if (speaker is not null)
                {
                    spoken.Add(Line(speaker, line.Text.Value, line.Say?.Value, line.Image?.Value));
                }
            }

            return spoken;
        }

        private static bool HasBrace(string text) => text.AsSpan().ContainsAny('{', '}');

        private OutlineText? Needed(OutlineNode node, string key, string where)
        {
            if (node[key] is { Value.Length: > 0 } value)
            {
                return value;
            }

            Fault(node.Line, $"{where} has no \"{key}\".");
            return null;
        }

        /// <summary>The words of a key that may be left out; null without it and while it is not filled in.</summary>
        private string? Optional(OutlineNode node, string key)
        {
            var value = node[key];

            if (value is { Value.Length: 0 })
            {
                Fault(value.Line, $"\"{key}\" has no words after it.");
            }

            return value is { Value.Length: > 0, IsUnfilled: false } ? value.Value : null;
        }

        private void Fault(int line, string text) => Faults.Add(new StoryFault(line, text));

        private static bool Same(string? first, string? second) => string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
    }
}
