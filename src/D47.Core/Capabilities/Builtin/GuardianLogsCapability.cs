using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Capabilities.Builtin;

/// <summary>
/// Ram Tah's missions, the Guardian logs the Commander has marked decoded, the site last approached and the nearest
/// sites for the logs left.
/// </summary>
public static class GuardianLogsCapability
{
    public const string Id = "guardian-logs";

    public const string MarkTool = "mark_guardian_log";

    public const string ProgressTool = "guardian_log_progress";

    public const string SiteTool = "guardian_site";

    public const string NearbyTool = "guardian_logs_nearby";

    private const string Ruins = "ruins";

    private const string Structures = "structures";

    private const string NoCommander =
        "No Elite Dangerous journal has been detected yet, so there is no Commander to keep Guardian logs for.";

    private static readonly IReadOnlyList<string> Kinds = [Ruins, Structures];

    public static CapabilityDescriptor Create(
        GuardianLogStore? store,
        Func<string> frontierId,
        Func<RamTahMissions> live,
        Func<GuardianApproach?> approached,
        Func<StarPosition?> here) => new()
    {
        Id = Id,
        Group = "Knowledge",
        Name = "Guardian logs",
        Summary = "Hear what a Guardian site holds, mark the logs you have decoded, and find the logs Ram Tah still needs.",
        Examples = ["Ram Tah progress", "where are the logs I still need", "mark Guardian log Culture 12 as decoded"],
        Display = new CapabilityDisplay { PanelTitle = "Guardian logs", Order = 72, ShowOnPanel = false },
        Tools =
        [
            new ToolDefinition
            {
                Name = MarkTool,
                Exercise =
                    "Say \"mark Guardian ruins log Culture 12 as decoded\". The reply names the log and how many "
                    + "Culture logs remain. Say \"unmark Guardian ruins log Culture 12\" to take the mark off.",
                Description =
                    "Mark one Guardian log as decoded, or take the mark off, when the Commander says so. "
                    + "Leave kind out unless the Commander says ruins or structures; the answer asks when it is needed.",
                Parameters =
                [
                    ToolParameter.OneOf("category", "The category of the log.", Categories(), required: true),
                    ToolParameter.Integer("number", "The number of the log in its category.", required: true),
                    ToolParameter.OneOf("kind", "Whether the log is from Guardian ruins or Guardian structures.", Kinds),
                    ToolParameter.Flag("decoded", "False takes the mark off. Leave out to mark the log decoded."),
                ],
                Handler = (arguments, _) => Task.FromResult(Mark(store, frontierId(), live(), arguments)),
            },
            new ToolDefinition
            {
                Name = ProgressTool,
                Exercise =
                    "Say \"Ram Tah progress\". The reply says which Ram Tah mission is live, then how many logs of "
                    + "each category are decoded and how many are left.",
                Description =
                    "Say which of Ram Tah's missions is live and, for each category of Guardian log, how many the "
                    + "Commander has marked decoded and how many are left. Without a kind, answers for the live "
                    + "mission's logs, or for both kinds when both missions or neither are live.",
                Parameters =
                [
                    ToolParameter.OneOf("kind", "Only the logs from Guardian ruins or Guardian structures.", Kinds),
                ],
                Commands =
                [
                    new ToolCommandPhrase("Ram Tah progress"),
                    new ToolCommandPhrase("how many Ram Tah logs are left"),
                ],
                Handler = (arguments, _) => Task.FromResult(Progress(store, frontierId(), live(), arguments)),
            },
            new ToolDefinition
            {
                Name = SiteTool,
                Exercise =
                    "Approach Guardian ruins or a Guardian structure, then say \"what is at this site\". The reply "
                    + "gives the site's type, then its logs or what it gives.",
                Description =
                    "Say what the Guardian ruin or structure last approached holds: its type, its logs or what the "
                    + "structure gives and, with Ram Tah's mission for it live, the logs still to decode there and "
                    + "the items to bring.",
                Commands =
                [
                    new ToolCommandPhrase("what is at this site"),
                    new ToolCommandPhrase("which logs are here"),
                ],
                Handler = (_, _) => Task.FromResult(Site(store, frontierId(), live(), approached())),
            },
            new ToolDefinition
            {
                Name = NearbyTool,
                Exercise =
                    "Say \"where are the logs I still need\". The reply names the nearest sites that give a log you "
                    + "have not marked decoded, each with its distance and how many such logs it gives.",
                Description =
                    "Say where the three nearest Guardian sites are that give a log the Commander has not marked "
                    + "decoded: system, body, distance, how many such logs and, for a structure, its latitude and "
                    + "longitude. Leave kind out unless the Commander says ruins or structures.",
                Parameters =
                [
                    ToolParameter.OneOf("category", "Only logs of this category.", Categories()),
                    ToolParameter.OneOf("kind", "Only the logs from Guardian ruins or Guardian structures.", Kinds),
                ],
                Commands =
                [
                    new ToolCommandPhrase("where are the logs I still need"),
                    .. Categories().Select(category => new ToolCommandPhrase(
                        $"nearest site for {category} logs",
                        new Dictionary<string, string> { ["category"] = category })),
                ],
                Handler = (arguments, _) => Task.FromResult(Nearby(store, frontierId(), live(), here(), arguments)),
            },
        ],
    };

    private static ToolResult Site(GuardianLogStore? store, string frontierId, RamTahMissions live, GuardianApproach? approach) =>
        ToolResult.Ok(approach is null
            ? "You have not approached a Guardian site yet."
            : GuardianSiteReport.Say(approach, live, store?.Decoded(frontierId) ?? new HashSet<GuardianLogName>()));

    private static ToolResult Mark(GuardianLogStore? store, string frontierId, RamTahMissions live, ToolArguments arguments)
    {
        if (store is null || frontierId.Length == 0)
        {
            return ToolResult.Error(NoCommander);
        }

        if (arguments.Text("category")?.Trim() is not { } category || arguments.Int32("number") is not { } number)
        {
            return ToolResult.Error("Say the log's category and its number, such as Culture 12.");
        }

        var named = GuardianLogs.All.Where(log => log.Category.Equals(category, StringComparison.OrdinalIgnoreCase)).ToList();

        if (named.Count == 0)
        {
            return ToolResult.Error($"There is no Guardian log {category} {number}, so nothing is marked.");
        }

        category = named[0].Category;

        if (Decided(arguments, named, live) is not { } kind)
        {
            return ToolResult.Error(
                $"Ruins and structures both have {category} logs. Is it the ruins log or the structure log? Nothing is marked yet.");
        }

        var ofKind = named.Where(log => log.Kind == kind).Select(GuardianLogName.Of).ToList();
        var name = new GuardianLogName(kind, category, number);

        if (!ofKind.Contains(name))
        {
            return ToolResult.Error($"There is no {SiteOf(kind)} log {category} {number}, so nothing is marked.");
        }

        var decoded = arguments.Boolean("decoded") ?? true;
        var changes = store.Decoded(frontierId).Contains(name) != decoded;

        if (!store.Mark(frontierId, name, decoded))
        {
            return ToolResult.Error("I could not save the Guardian log record, so nothing has changed.");
        }

        var said = (decoded, changes) switch
        {
            (true, true) => "marked decoded",
            (true, false) => "already marked decoded",
            (false, true) => "no longer marked decoded",
            (false, false) => "not marked decoded",
        };

        var marks = store.Decoded(frontierId);
        var remaining = ofKind.Count(log => !marks.Contains(log)) switch
        {
            0 => $"No {category} logs remain.",
            1 => $"1 {category} log remains.",
            var count => $"{count} {category} logs remain.",
        };

        return ToolResult.Ok($"The {SiteOf(kind)} log {category} {number} is {said}. {remaining}");
    }

    private static ToolResult Nearby(
        GuardianLogStore? store,
        string frontierId,
        RamTahMissions live,
        StarPosition? here,
        ToolArguments arguments)
    {
        if (store is null || frontierId.Length == 0)
        {
            return ToolResult.Error(NoCommander);
        }

        var category = arguments.Text("category")?.Trim();
        var kind = KindIn(arguments) ?? live.Only;

        if (!string.IsNullOrEmpty(category))
        {
            var named = GuardianLogs.All.Where(log => log.Category.Equals(category, StringComparison.OrdinalIgnoreCase)).ToList();

            if (named.Count == 0)
            {
                return ToolResult.Error($"There is no Guardian log category {category}.");
            }

            category = named[0].Category;

            if (Decided(arguments, named, live) is not { } decided)
            {
                return ToolResult.Error(
                    $"Ruins and structures both have {category} logs. Is it the ruins logs or the structure logs?");
            }

            if (named.All(log => log.Kind != decided))
            {
                return ToolResult.Error($"There are no {SiteOf(decided)} {category} logs.");
            }

            kind = decided;
        }
        else
        {
            category = null;
        }

        return ToolResult.Ok(GuardianLogsNearby.Say(here, kind, category, store.Decoded(frontierId)));
    }

    /// <summary>
    /// The kind said, else the only kind <paramref name="named"/> has, else the live mission's; null when none of
    /// these settles it.
    /// </summary>
    private static GuardianSiteKind? Decided(ToolArguments arguments, IReadOnlyList<GuardianLog> named, RamTahMissions live)
    {
        var kinds = named.Select(log => log.Kind).Distinct().ToList();

        return KindIn(arguments) ?? (kinds.Count == 1 ? kinds[0] : live.Only);
    }

    private static ToolResult Progress(GuardianLogStore? store, string frontierId, RamTahMissions live, ToolArguments arguments)
    {
        if (store is null || frontierId.Length == 0)
        {
            return ToolResult.Error(NoCommander);
        }

        var marks = store.Decoded(frontierId);
        var only = KindIn(arguments) ?? live.Only;
        var said = new List<string>
        {
            (live.Ruins, live.Logs) switch
            {
                (true, true) => "Ram Tah's ruins mission and logs mission are both live.",
                (true, false) => "Ram Tah's ruins mission is live.",
                (false, true) => "Ram Tah's logs mission is live.",
                _ => "Neither of Ram Tah's missions is live.",
            },
        };

        if (only is { } kind)
        {
            said.Add(Counts(kind, marks));

            var logs = OfKind(kind);
            var left = logs.Where(log => !marks.Contains(log)).Select(log => $"{log.Category} {log.Number}").ToList();

            // Not said before the first mark, when every log is left.
            if (left.Count > 0 && left.Count < logs.Count)
            {
                said.Add($"Still to decode: {SpokenList.Names(left)}.");
            }
        }
        else
        {
            said.Add(Counts(GuardianSiteKind.Ruin, marks));
            said.Add(Counts(GuardianSiteKind.Structure, marks));
        }

        return ToolResult.Ok(string.Join(" ", said));
    }

    private static string Counts(GuardianSiteKind kind, IReadOnlySet<GuardianLogName> marks)
    {
        var logs = OfKind(kind);
        var categories = logs.GroupBy(log => log.Category).Select(group => $"{group.Key}, {Split([.. group])}");

        return $"{(kind == GuardianSiteKind.Ruin ? "Ruins" : "Structures")}: {Split(logs)}. {string.Join("; ", categories)}.";

        string Split(IReadOnlyList<GuardianLogName> of)
        {
            var decoded = of.Count(marks.Contains);

            return $"{decoded} of {of.Count} decoded, {of.Count - decoded} left";
        }
    }

    private static IReadOnlyList<GuardianLogName> OfKind(GuardianSiteKind kind) =>
        [.. GuardianLogs.All.Where(log => log.Kind == kind).Select(GuardianLogName.Of)];

    private static GuardianSiteKind? KindIn(ToolArguments arguments) => arguments.Text("kind")?.Trim().ToLowerInvariant() switch
    {
        Ruins => GuardianSiteKind.Ruin,
        Structures => GuardianSiteKind.Structure,
        _ => null,
    };

    private static IReadOnlyList<string> Categories() =>
        [.. GuardianLogs.All.Select(log => log.Category).Distinct(StringComparer.Ordinal)];

    private static string SiteOf(GuardianSiteKind kind) => kind == GuardianSiteKind.Ruin ? "ruins" : "structure";
}
