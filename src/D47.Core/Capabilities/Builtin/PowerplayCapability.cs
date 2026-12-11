using System.Globalization;
using D47.Core.Configuration;
using D47.Core.Conversation;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Powerplay;

namespace D47.Core.Capabilities.Builtin;

/// <summary>What a Powerplay rank gives, for the Commander's own Power or any other the table lists.</summary>
public static class PowerplayCapability
{
    public const string Id = "powerplay";

    public const string Tool = "get_powerplay_rewards";

    public const string ActivitiesTool = "get_powerplay_activities";

    public const string ReadAssignmentsTool = "read_powerplay_assignments";

    public const string RecordAssignmentTool = "record_powerplay_assignment";

    public const string AssignmentsTool = "get_powerplay_assignments";

    public const string OrdersTool = "get_powerplay_orders";

    public const string TakeOrderTool = "take_powerplay_order";

    public const string NextOrderTool = "next_powerplay_order";

    public const string DropOrderTool = "drop_powerplay_order";

    private const int MaxNamed = 3;

    /// <param name="capture">What takes the picture <c>look_at_screen</c> takes, or null where nothing composed one.</param>
    /// <param name="orders">The pledged Power's last fetched lists and ranked orders.</param>
    /// <param name="orderStore">The order each Commander has taken.</param>
    public static CapabilityDescriptor Create(
        Func<CommanderGameState?> state,
        SettingsService? settings = null,
        IScreenCapture? capture = null,
        IStarSystemService? starSystems = null,
        PowerplayAssignmentStore? assignments = null,
        Func<DateTimeOffset>? now = null,
        Func<PowerplayOrdersSnapshot?>? orders = null,
        PowerplayOrderStore? orderStore = null) =>
        Build(state, settings, capture, starSystems, assignments, now ?? (() => DateTimeOffset.MinValue), orders ?? (() => null), orderStore);

    /// <summary>"take the order in X" for each ranked order, while the Commander is pledged and the orders are theirs.</summary>
    public static IEnumerable<DynamicCommand> Phrases(Func<CommanderGameState?> state, Func<PowerplayOrdersSnapshot?> orders)
    {
        if (PowerplayOrdersAnswer.Usable(state(), orders()) is not { } snapshot)
        {
            yield break;
        }

        foreach (var order in snapshot.Orders)
        {
            yield return new DynamicCommand(
                $"take the order in {order.System}",
                Id,
                TakeOrderTool,
                new Dictionary<string, string>(StringComparer.Ordinal) { ["system"] = order.System });
        }
    }

    /// <summary>The start of the Powerplay cycle <paramref name="now"/> falls in: Thursday 07:00 UTC.</summary>
    public static DateTimeOffset CycleStart(DateTimeOffset now) =>
        now.UtcDateTime < DateTime.MinValue.AddDays(8)
            ? DateTimeOffset.MinValue
            : CommodityLedger.Week(now, DayOfWeek.Thursday, 7).From;

    private static CapabilityDescriptor Build(
        Func<CommanderGameState?> state,
        SettingsService? settings,
        IScreenCapture? capture,
        IStarSystemService? starSystems,
        PowerplayAssignmentStore? assignments,
        Func<DateTimeOffset> now,
        Func<PowerplayOrdersSnapshot?> orders,
        PowerplayOrderStore? orderStore) => new()
    {
        Id = Id,
        Group = "Knowledge",
        Name = "Powerplay",
        Summary = "What a Powerplay rank gives: perks, rebuy reductions, modules, the next rank and the merits to reach it.",
        Examples =
        [
            "what does my next Powerplay rank give me",
            "what would Mahon give me",
            "when do I get the first Powerplay module",
            "what counts here for my power",
            "read my powerplay assignments",
            "what are my powerplay assignments",
            "what are my powerplay orders",
            "take the order",
        ],
        Display = new CapabilityDisplay { PanelTitle = "Powerplay", Order = 29, ShowOnPanel = false },
        Tools =
        [
            new ToolDefinition
            {
                Name = Tool,
                Exercise =
                    "Ask D47 what your next Powerplay rank gives you. The reply lists the perks, rebuy "
                    + "reduction and modules at that rank and the next perk and module.",
                Description =
                    "What a Powerplay rank gives: each perk and rebuy reduction held at that rank, the modules "
                    + "unlocked (three named, the rest counted), what the next rank gives, and the next perk and "
                    + "module with their ranks. Merits to reach a rank are given for the Commander's own Power only. "
                    + "Defaults to the pledged Power at the Commander's rank; for another Power it defaults to rank 100.",
                Parameters =
                [
                    ToolParameter.OneOf(
                        "power",
                        "The Power to ask about. Defaults to the Power the Commander is pledged to.",
                        PowerplayRanks.Powers),
                    ToolParameter.Integer(
                        "rank",
                        "A rank from 1 to 100. Defaults to the Commander's rank for their own Power, and to 100 "
                            + "for any other."),
                ],
                Handler = (arguments, _) => Task.FromResult(Answer(state(), arguments)),
            },
            new ToolDefinition
            {
                Name = ActivitiesTool,
                Exercise =
                    "Ask D47 what counts here for your Power. In a system of your Power it lists the "
                    + "reinforcement activities, in a rival's the undermining ones, with your Power's favoured ones first.",
                Description =
                    "What a Powerplay activity involves, or which activities count for a target. With an activity, "
                    + "what it involves in each target it counts in and whether the Power favours it there. With a "
                    + "target, the activities that count there, the Power's favoured ones first. With neither, the "
                    + "target is where the Commander is: reinforcement in the pledged Power's system, undermining in "
                    + "a rival's, acquisition in an unoccupied one. Three activities are named aloud and the rest "
                    + "counted. Defaults to the pledged Power.",
                Parameters =
                [
                    ToolParameter.OneOf(
                        "activity",
                        "One activity to ask about. Optional.",
                        PowerplayActivityAnswer.ActivityIds),
                    ToolParameter.OneOf(
                        "target",
                        "What the activities count towards. Defaults to where the Commander is.",
                        PowerplayActivityAnswer.TargetNames),
                    ToolParameter.OneOf(
                        "power",
                        "The Power to ask about. Defaults to the Power the Commander is pledged to.",
                        PowerplayRanks.Powers),
                ],
                Handler = (arguments, _) => Task.FromResult(PowerplayActivityAnswer.Answer(state(), arguments)),
            },
            new ToolDefinition
            {
                Name = ReadAssignmentsTool,
                Exercise =
                    "With Let the model look at the screen on and the Transactions tab of Elite's left panel showing "
                    + "Powerplay Assignments, ask D47 to read your Powerplay assignments. D47 records each row it reads, "
                    + "and \"what are my powerplay assignments\" then says them.",
                Description =
                    "Take a picture of the Commander's screen, as look_at_screen does, to read Elite's Powerplay "
                    + "Assignments list on the left panel's Transactions tab, and record each row with "
                    + RecordAssignmentTool + ". Use it when the Commander asks D47 to read their Powerplay assignments.",
                ReturnsImage = true,
                Handler = (_, cancellationToken) => PowerplayAssignmentAnswer.ReadAsync(settings, capture, cancellationToken),
            },
            new ToolDefinition
            {
                Name = RecordAssignmentTool,
                Exercise =
                    "After D47 has read the Powerplay Assignments from the screen, ask \"what are my powerplay "
                    + "assignments\". Each row read is named with its place and progress.",
                Description =
                    "Record one row of the Powerplay Assignments list read with " + ReadAssignmentsTool + ", for the "
                    + "pledged Commander and this cycle, replacing that row. Call it once per row. A system is kept "
                    + "only when it is a known system.",
                Parameters =
                [
                    ToolParameter.Integer("row", "The row's position in the list, from 1 at the top to 5.", required: true),
                    ToolParameter.OneOf(
                        "activity",
                        "The activity, or other where none fits. " + PowerplayAssignmentAnswer.ActivityNames,
                        PowerplayAssignmentAnswer.ActivityValues,
                        required: true),
                    ToolParameter.OneOf(
                        "system_type",
                        "The kind of system the row names, as in \"in reinforcement systems\". Optional.",
                        PowerplayAssignmentAnswer.SystemTypes),
                    ToolParameter.Text("system", "The system the row names. Optional."),
                    ToolParameter.Integer("target", "The number to reach: the figure after the slash.", required: true),
                    ToolParameter.Integer("progress", "The number done so far: the figure before the slash.", required: true),
                ],
                Handler = (arguments, cancellationToken) =>
                    PowerplayAssignmentAnswer.RecordAsync(state(), starSystems, assignments, now(), arguments, cancellationToken),
            },
            new ToolDefinition
            {
                Name = AssignmentsTool,
                Exercise =
                    "Ask D47 \"what are my powerplay assignments\". With assignments read this cycle it names up to "
                    + "three with their place and progress, counts the rest, and says when they were read. With none "
                    + "it says to open the Transactions tab and ask D47 to read them.",
                Description =
                    "The Powerplay assignments recorded for this cycle from the screen: each one's activity, place and "
                    + "progress of target, and when they were read. Three are named aloud and the rest counted.",
                Commands =
                [
                    new ToolCommandPhrase("what are my powerplay assignments"),
                    new ToolCommandPhrase("what are my power play assignments"),
                ],
                Handler = (_, _) => Task.FromResult(PowerplayAssignmentAnswer.Describe(state(), assignments, now())),
            },
            new ToolDefinition
            {
                Name = OrdersTool,
                Exercise =
                    "Pledged to a Power and in a system, wait a minute, then ask D47 \"what are my powerplay orders\". "
                    + "It names up to three orders, each as Defend, Contest, Acquire or Undermine with its system and reason, and "
                    + "counts the rest.",
                Description =
                    "The pledged Power's orders, ranked by d47 from the Power's most undermined systems, the "
                    + "unoccupied systems it is acquiring near the Commander and the systems other Powers control near "
                    + "the Commander, fetched in the background, and the Commander's own reading of the current system: "
                    + "Defend where undermining leads reinforcement, Contest where another Power also has progress, "
                    + "Acquire where the Power has progress alone, Undermine in systems another Power controls, "
                    + "fewest control points of undermining to drop a tier first. "
                    + "Three are named aloud with their reason and the rest counted; the content lists them all with "
                    + "distance where it is known, and says when the lists were fetched. The ranking is d47's; do not "
                    + "reorder it or add orders.",
                Commands =
                [
                    new ToolCommandPhrase("what are my powerplay orders"),
                    new ToolCommandPhrase("what are my power play orders"),
                    new ToolCommandPhrase("powerplay orders"),
                    new ToolCommandPhrase("power play orders"),
                    new ToolCommandPhrase("what does my power need"),
                ],
                Handler = (_, _) => Task.FromResult(PowerplayOrdersAnswer.Describe(
                    state(), orders(), now(), PowerplayOrderTaking.Current(state(), orderStore, now()))),
            },
            new ToolDefinition
            {
                Name = TakeOrderTool,
                Exercise =
                    "With orders listed by \"what are my powerplay orders\", say \"take the order\". The reply names the "
                    + "top order's kind, system and reason, and \"what are my powerplay orders\" then names it first as the "
                    + "one taken.",
                Description =
                    "Take one Powerplay order to work. With no arguments it takes the top-ranked order; with a system it "
                    + "takes the order in that system, and says so and changes nothing when there is none. Replaces the "
                    + "order taken before. The taken order lasts until the next Powerplay cycle. The Commander's own decision.",
                Parameters =
                [
                    ToolParameter.Text("system", "The star system of the order; leave out to take the top-ranked order."),
                ],
                Protected = true,
                RefusalExample = "take the order",
                Commands = [new ToolCommandPhrase("take the order")],
                Handler = (arguments, _) => Task.FromResult(PowerplayOrderTaking.Take(state(), orders(), orderStore, now(), arguments)),
            },
            new ToolDefinition
            {
                Name = NextOrderTool,
                Exercise = "Say \"next order\". The reply names the order ranked after the one taken, and that order is now the one taken.",
                Description =
                    "Take the order ranked after the one taken, and the first order after the last. With none taken it "
                    + "takes the top-ranked order. The Commander's own decision.",
                Protected = true,
                RefusalExample = "next order",
                Commands = [new ToolCommandPhrase("next order")],
                Handler = (_, _) => Task.FromResult(PowerplayOrderTaking.Next(state(), orders(), orderStore, now())),
            },
            new ToolDefinition
            {
                Name = DropOrderTool,
                Exercise = "With an order taken, say \"drop the order\". The reply says the order is dropped.",
                Description = "Stop working the order taken. The Commander's own decision.",
                Protected = true,
                RefusalExample = "drop the order",
                Commands = [new ToolCommandPhrase("drop the order")],
                Handler = (_, _) => Task.FromResult(PowerplayOrderTaking.Drop(state(), orderStore, now())),
            },
        ],
    };

    public static string Describe(CommanderGameState? state, string? power = null, int? rank = null)
    {
        var pledge = state?.Pledge ?? PowerplayPledge.None;

        if (power is not { Length: > 0 })
        {
            if (!pledge.IsPledged)
            {
                return (pledge.IsKnown ? "You are not pledged to a Power." : "I do not know which Power you are pledged to.")
                    + " Name a Power and I will say what it gives.";
            }

            power = pledge.Power;
        }

        var rewards = PowerplayRanks.RewardsFor(power);

        if (rewards.Count == 0)
        {
            return $"I have no rank table for {power}.";
        }

        var name = rewards[0].Power;
        var own = pledge.IsPledged && string.Equals(pledge.Power, name, StringComparison.OrdinalIgnoreCase);

        if (rank is null)
        {
            if (own && pledge.Rank <= 0)
            {
                return $"I do not know your rank with {name} yet. Give me a rank and I will say what it holds.";
            }

            rank = own ? pledge.Rank : PowerplayRanks.LastTabulatedRank;
        }

        var held = Math.Min(rank.Value, PowerplayRanks.LastTabulatedRank);
        var merits = own ? pledge.Merits : null;
        var said = new List<string> { $"Rank {rank} with {name}." };

        said.AddRange(Held(rewards, held, name));

        if (held >= PowerplayRanks.LastTabulatedRank)
        {
            said.Add($"Every rank past {PowerplayRanks.LastTabulatedRank} gives a full care package.");

            return string.Join(' ', said);
        }

        var next = rewards.Where(r => r.Rank == held + 1).ToList();

        if (next.Count > 0)
        {
            var gives = JoinWords(next.Select(r => Gives(r, name)));

            var away = Away(held + 1, merits);

            said.Add($"Rank {held + 1}{away}{(away.Length > 0 ? "," : "")} gives {gives}.");
        }

        if (rewards.FirstOrDefault(r => r.Rank > held + 1 && IsPerk(r)) is { } perk)
        {
            said.Add($"The next perk is at rank {perk.Rank}{Away(perk.Rank, merits)}: {PowerplayWording.PerkPhrase(perk, name)}.");
        }

        if (rewards.FirstOrDefault(r => r.Rank > held + 1 && r.Kind == PowerplayRewardKind.Module) is { } module)
        {
            var which = rewards.Any(r => r.Kind == PowerplayRewardKind.Module && r.Rank <= held) ? "next" : "first";

            said.Add($"The {which} module is the {PowerplayWording.ModuleName(module)} at rank {module.Rank}{Away(module.Rank, merits)}.");
        }

        return string.Join(' ', said);
    }

    private static ToolResult Answer(CommanderGameState? state, ToolArguments arguments)
    {
        int? rank = null;

        if (arguments.TryGetString("rank", out var raw) && raw.Length > 0)
        {
            if (!arguments.TryGetInt32("rank", out var parsed) || parsed < 1 || parsed > PowerplayRanks.LastTabulatedRank)
            {
                return ToolResult.Error($"rank must be a whole number from 1 to {PowerplayRanks.LastTabulatedRank}.");
            }

            rank = parsed;
        }

        arguments.TryGetString("power", out var power);

        return ToolResult.Ok(Describe(state, power, rank));
    }

    private static IEnumerable<string> Held(IReadOnlyList<PowerplayReward> rewards, int held, string name)
    {
        var current = rewards
            .Where(r => r.Rank <= held && IsPerk(r))
            .GroupBy(r => (r.Kind, r.Subject))
            .Select(g => (First: g.First(), Last: g.Last()))
            .OrderBy(g => g.First.Kind)
            .ThenBy(g => g.First.Rank);

        foreach (var (_, reward) in current)
        {
            var percent = Math.Abs(reward.Value ?? 0).ToString(CultureInfo.InvariantCulture);
            var lower = reward.Value < 0;

            yield return reward.Kind switch
            {
                PowerplayRewardKind.RebuyOwnTerritory =>
                    $"In {name}'s territory your rebuy is {percent}% {(lower ? "lower" : "higher")}.",
                PowerplayRewardKind.RebuyRival =>
                    $"When a rival Power's ship kills you outside {name}'s territory your rebuy is {percent}% {(lower ? "lower" : "higher")}.",
                _ => $"In {name}'s territory, {PowerplayWording.PerkLabel(reward)} {(lower ? "down" : "up")} {percent}%.",
            };
        }

        var modules = rewards.Where(r => r.Kind == PowerplayRewardKind.Module && r.Rank <= held).ToList();

        if (modules.Count > 0)
        {
            var named = modules.Take(MaxNamed).Select(PowerplayWording.ModuleName).ToList();
            var more = modules.Count - named.Count;

            yield return more > 0
                ? $"Modules unlocked: {string.Join(", ", named)} and {more} more."
                : $"Modules unlocked: {JoinWords(named)}.";
        }
    }

    private static bool IsPerk(PowerplayReward reward) =>
        reward.Kind is PowerplayRewardKind.Perk
            or PowerplayRewardKind.RebuyOwnTerritory
            or PowerplayRewardKind.RebuyRival;

    private static string Gives(PowerplayReward reward, string name) => reward.Kind switch
    {
        PowerplayRewardKind.Decal => $"a {reward.Subject} decal",
        PowerplayRewardKind.CarePackage => $"a {reward.Subject} care package",
        PowerplayRewardKind.Module => $"the {PowerplayWording.ModuleName(reward)}",
        _ => PowerplayWording.PerkPhrase(reward, name),
    };

    private static string Away(int rank, long? merits) =>
        merits is { } have && PowerplayRanks.MeritsNeeded(rank) is { } needed && needed > have
            ? $", {needed - have:N0} merits away"
            : "";

    private static string JoinWords(IEnumerable<string> items)
    {
        var list = items.ToList();

        return list.Count <= 1
            ? string.Concat(list)
            : $"{string.Join(", ", list.Take(list.Count - 1))} and {list[^1]}";
    }
}
