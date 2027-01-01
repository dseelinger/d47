using System.Globalization;
using System.Text;
using D47.Core.Configuration;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Capabilities.Builtin;

/// <summary>The live mission board, read aloud in the order a Commander can act on it.</summary>
public static class MissionsCapability
{
    public const string Id = "missions";

    public const string Tool = "get_mission_board";

    public const string TypesTool = "get_mission_types";

    public const string TargetTool = "get_mission_target";

    private const int MaxNamed = 3;

    private static readonly IReadOnlyDictionary<string, string> Offered =
        new Dictionary<string, string>(StringComparer.Ordinal) { ["offered"] = "true" };

    private static readonly IReadOnlyDictionary<string, string> Sourcing =
        new Dictionary<string, string>(StringComparer.Ordinal) { ["where_to_buy"] = "true" };

    private static readonly IReadOnlyDictionary<string, string> PassengerRoute =
        new Dictionary<string, string>(StringComparer.Ordinal) { ["passenger_route"] = "true" };

    private static readonly IReadOnlyDictionary<string, string> WholeRoute =
        new Dictionary<string, string>(StringComparer.Ordinal) { ["route"] = "true" };

    public static CapabilityDescriptor Create(
        Func<CommanderGameState?> state,
        Func<DateTimeOffset> now,
        ITradePlanService? trade = null,
        SettingsService? settings = null,
        IStarSystemService? starSystems = null,
        PassengerStopOffer? passengerStop = null,
        MissionStopOffer? missionStop = null,
        MissionRouteBook? missionRoutes = null) => new()
    {
        Id = Id,
        Group = "Ship",
        Name = "Missions",
        Summary = "Read the accepted missions aloud: the most urgent three, the rest as a count, and the total reward.",
        Examples = ["mission board", "what missions do I have", "what am I hauling"],
        Display = new CapabilityDisplay { PanelTitle = "Missions", Order = 28, ShowOnPanel = false },
        Keywords =
        [
            new CapabilityKeyword("mission board", Tool),
            new CapabilityKeyword("what missions do i have", Tool),
            new CapabilityKeyword("read my missions", Tool),
            new CapabilityKeyword("what am i hauling", Tool),
            new CapabilityKeyword("what's on the slate", Tool),
            new CapabilityKeyword("where is my mission target", TargetTool),
            new CapabilityKeyword("i can't find the target", TargetTool),
        ],
        Tools =
        [
            new ToolDefinition
            {
                Name = Tool,
                Exercise =
                    "Say \"read the mission board\". The reply gives up to three accepted missions by urgency "
                    + "with destination and time left, then a count of the rest and the total reward. "
                    + "Say \"optimum route for missions\" to hear one flying order for every mission, with where to buy "
                    + "the cargo of the collect missions. "
                    + "Say \"route my passenger missions\" to hear the stops of the passenger missions in flying order.",
                Description =
                    "Read the Commander's accepted missions: up to three, ranked by what can be acted on "
                    + "(expiring within the hour, then handed in at the docked station, then soonest expiry), "
                    + "each with its destination and time left, then a count of the rest and the total reward. "
                    + "Set all to list every mission with its faction, cargo, destination, progress, time left and reward. "
                    + "Set where_to_buy to say where to buy the cargo of the collect missions, in flying order, ending at the hand-in stations. "
                    + "Set passenger_route to put the stops of the passenger missions in the shortest flying order that hands each in before it expires. "
                    + "Set route to put every accepted mission in one flying order: where to buy or load cargo, where to go and "
                    + "where to hand in, split into trips that fit the hold, with as few missions late as possible.",
                Parameters =
                [
                    ToolParameter.Flag(
                        "offered",
                        "Set when the Commander asks which missions to take; the answer then says that "
                            + "missions on offer at a station are not in the journal."),
                    ToolParameter.Flag(
                        "all",
                        "Set when the Commander asks about a particular mission, or about more than the three "
                            + "most urgent; lists every mission, one line each, in the same order."),
                    ToolParameter.Flag(
                        "where_to_buy",
                        "Set when the Commander asks where to source the cargo for their collect missions; "
                            + "the answer is the buy stops in order, then the hand-in stations."),
                    ToolParameter.Flag(
                        "passenger_route",
                        "Set when the Commander asks what order to fly their passenger or sightseeing missions in; "
                            + "the answer is the stops in flying order with the light years to each."),
                    ToolParameter.Flag(
                        "route",
                        "Set when the Commander asks for the best or optimum route for all their missions, or what order to do "
                            + "them in; the answer is every stop in flying order with what to buy, load, do and hand in there."),
                ],
                Commands =
                [
                    new ToolCommandPhrase("what missions should i take", Offered),
                    new ToolCommandPhrase("which missions should i take", Offered),
                    new ToolCommandPhrase("what missions are on offer", Offered),
                    new ToolCommandPhrase("read the mission board"),
                    new ToolCommandPhrase("where do i source my missions", Sourcing),
                    new ToolCommandPhrase("optimum route for missions", WholeRoute),
                    new ToolCommandPhrase("optimum route for my missions", WholeRoute),
                    new ToolCommandPhrase("best route for my missions", WholeRoute),
                    new ToolCommandPhrase("route my missions", WholeRoute),
                    new ToolCommandPhrase("route my passenger missions", PassengerRoute),
                    new ToolCommandPhrase("best route for my passenger missions", PassengerRoute),
                ],
                Handler = async (arguments, cancellationToken) =>
                    arguments.TryGetBoolean("where_to_buy", out var sourcing) && sourcing
                        ? ToolResult.Ok(await MissionSourcing.AnswerAsync(state(), trade, settings, cancellationToken).ConfigureAwait(false))
                        : arguments.TryGetBoolean("passenger_route", out var routing) && routing
                        ? ToolResult.Ok(await PassengerRouting.AnswerAsync(state(), Clock(now()), starSystems, passengerStop, cancellationToken).ConfigureAwait(false))
                        : arguments.TryGetBoolean("route", out var whole) && whole
                        ? ToolResult.Ok(await MissionRouting.AnswerAsync(state(), Clock(now()), trade, starSystems, missionStop, missionRoutes, cancellationToken).ConfigureAwait(false))
                        : ToolResult.Ok(Describe(
                            state(),
                            now(),
                            arguments.TryGetBoolean("offered", out var offered) && offered,
                            arguments.TryGetBoolean("all", out var all) && all)),
            },
            new ToolDefinition
            {
                Name = TargetTool,
                Exercise =
                    "Accept an assassination mission, then say \"where is my mission target\". The reply names the "
                    + "target and its system, then the next step: go there, scan the nav beacon, or look for the "
                    + "\"Target\" contact.",
                Description =
                    "Say where the named target of each assassination or pirate lord mission is, and the next step "
                    + "to find it: jump to the system, scan the nav beacon there, then look for the \"Target\" signal "
                    + "in the contacts list. Missions with no named target, such as massacres, are left out.",
                Parameters = [],
                Commands =
                [
                    new ToolCommandPhrase("where is my mission target"),
                    new ToolCommandPhrase("i can't find the target"),
                ],
                Handler = (_, _) => Task.FromResult(ToolResult.Ok(MissionTargetAnswer.Describe(state()))),
            },
            new ToolDefinition
            {
                Name = TypesTool,
                Exercise =
                    "Say \"what mission types are there\". The reply goes through the types group by group. Ask "
                    + "where disable missions turn up to hear one type.",
                Description =
                    "Say which mission types the board has, group by group, or where one type is likeliest to turn up: "
                    + "the faction states, governments and economies its names were recorded under, whether it needs a navy "
                    + "rank and whether the Commander holds one, and whether it comes from engineer bases. "
                    + "These are likely circumstances, never a statement that a board offers the mission.",
                Parameters =
                [
                    ToolParameter.Text(
                        "mission_type",
                        "One mission type as spoken, such as disable or planetary scan, or its internal name such as "
                            + "Mission_Disable. Leave out to list every group with its types."),
                ],
                Commands =
                [
                    new ToolCommandPhrase("what kinds of missions are there"),
                    new ToolCommandPhrase("what mission types are there"),
                ],
                Handler = (arguments, _) =>
                {
                    arguments.TryGetString("mission_type", out var type);

                    return Task.FromResult(ToolResult.Ok(MissionTypes.Describe(type, state()?.Ranks)));
                },
            },
        ],
    };

    /// <summary>The time, or null where no clock is wired.</summary>
    private static DateTimeOffset? Clock(DateTimeOffset now) => now == DateTimeOffset.MinValue ? null : now;

    public static string Describe(CommanderGameState? state, DateTimeOffset now, bool offered = false, bool all = false)
    {
        var missions = state?.Missions.Missions ?? [];
        var clock = Clock(now);
        var said = new StringBuilder();

        if (offered)
        {
            said.Append("I only see missions after you accept them. ");
        }

        if (missions.Count == 0)
        {
            return said.Append("There are no missions on your board.").ToString();
        }

        var ranked = state!.Missions.Ranked(clock, state.Location);

        if (all)
        {
            return said.Append(DescribeAll(ranked, clock)).ToString();
        }

        said.Append(missions.Count == 1 ? "You have one mission. " : $"You have {Number(missions.Count)} missions. ");

        for (var index = 0; index < Math.Min(MaxNamed, ranked.Count); index++)
        {
            said.Append($"{Ordinal(index)}, {Name(ranked[index], clock)}. ");
        }

        if (ranked.Count > MaxNamed)
        {
            said.Append($"And {Number(ranked.Count - MaxNamed)} more. ");
        }

        if (state.Missions.Rewards() is { } rewards)
        {
            var total = rewards.Total.ToString("N0", CultureInfo.InvariantCulture);
            said.Append(rewards.Partial
                ? $"At least {total} credits in rewards."
                : $"{total} credits in rewards.");
        }

        return said.ToString().TrimEnd();
    }

    private static string DescribeAll(IReadOnlyList<Mission> ranked, DateTimeOffset? now)
    {
        var lines = new List<string>
        {
            ranked.Count == 1 ? "You have one mission." : $"You have {ranked.Count} missions, most urgent first.",
        };

        for (var index = 0; index < ranked.Count; index++)
        {
            lines.Add($"{index + 1}. {Detail(ranked[index], now)}");
        }

        return string.Join('\n', lines);
    }

    private static string Detail(Mission mission, DateTimeOffset? now)
    {
        if (!mission.HasDetail)
        {
            return $"{mission.Title}, no detail on record.";
        }

        var fields = new List<string> { mission.Title };

        if (mission.Faction is { } faction)
        {
            fields.Add($"for {faction}");
        }

        if (mission.PassengerCount is { } passengers)
        {
            fields.Add($"{passengers} {Plural(passengers, "passenger")}");
        }
        else if (mission.Count is { } count)
        {
            fields.Add($"{count} {mission.CommodityLocalised ?? mission.Commodity}".TrimEnd());
        }
        else if ((mission.CommodityLocalised ?? mission.Commodity) is { } commodity)
        {
            fields.Add(commodity);
        }

        if (mission.Destination is { } destination)
        {
            fields.Add($"to {destination}");
        }

        if (mission.Cargo is { Total: > 0 } cargo)
        {
            fields.Add($"{cargo.Delivered} of {cargo.Total} delivered");
        }

        if (now is { } clock && mission.Expiry is { } expiry)
        {
            fields.Add(TimeLeft(expiry - clock));
        }

        if (mission.Reward is { } reward)
        {
            fields.Add($"{reward.ToString("N0", CultureInfo.InvariantCulture)} credits");
        }

        return string.Join(", ", fields) + ".";
    }

    private static string Name(Mission mission, DateTimeOffset? now)
    {
        if (!mission.HasDetail)
        {
            return mission.Title;
        }

        var said = new StringBuilder(mission.Title);

        if (mission.Destination is { } destination)
        {
            said.Append($", to {destination}");
        }

        if (now is { } clock && mission.Expiry is { } expiry)
        {
            said.Append($", {TimeLeft(expiry - clock)}");
        }

        return said.ToString();
    }

    internal static string TimeLeft(TimeSpan left)
    {
        if (left <= TimeSpan.Zero)
        {
            return "expired";
        }

        var hours = (int)left.TotalHours;
        var minutes = Math.Max(1, left.Minutes);

        return hours switch
        {
            0 => $"{minutes} {Plural(minutes, "minute")} left",
            _ when left.Minutes == 0 => $"{hours} {Plural(hours, "hour")} left",
            _ => $"{hours} {Plural(hours, "hour")} {minutes} {Plural(minutes, "minute")} left",
        };
    }

    private static string Plural(int count, string unit) => count == 1 ? unit : unit + "s";

    private static string Ordinal(int index) => index switch
    {
        0 => "First",
        1 => "Second",
        _ => "Third",
    };

    internal static string Number(int count) => count switch
    {
        1 => "one",
        2 => "two",
        3 => "three",
        4 => "four",
        5 => "five",
        6 => "six",
        7 => "seven",
        8 => "eight",
        9 => "nine",
        10 => "ten",
        _ => count.ToString(CultureInfo.InvariantCulture),
    };
}
