using System.Globalization;
using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Configuration;
using D47.Core.Knowledge;
using D47.Core.Stories;

namespace D47.Core.Powerplay;

/// <summary>What a handler line is about.</summary>
public enum HandlerBeat
{
    Briefing,
    Merits,
    Standing,
    CycleReport,
    Assignments,
}

/// <summary>
/// One handler line before it is written: the Power, the handler's part and manner, and the facts, each a sentence code
/// decided.
/// </summary>
public sealed record PowerplayHandlerLine(string Power, string Part, string Manner, IReadOnlyList<string> Facts, HandlerBeat Beat = HandlerBeat.Briefing)
{
    /// <summary>The facts as one passage, which is also what is said when the model writes nothing.</summary>
    public string Text => string.Join(" ", Facts);
}

/// <summary>The facts of the pledged Power's handler briefing, the brief the model writes it from, and the handler's voice.</summary>
public static class PowerplayHandler
{
    /// <summary>Who the line is credited to.</summary>
    public const string Speaker = "Handler";

    /// <summary>The most activities a briefing names.</summary>
    public const int MostActivities = 3;

    /// <summary>The most activities an Undermine briefing names as ones the rival is weak to.</summary>
    public const int MostWeaknesses = 2;

    private const string DefaultManner = "professional and courteous";

    private static readonly Dictionary<string, string> Manners = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Aisling Duval"] = "warm and idealistic; you speak of the people and of freedom",
        ["Archon Delaine"] = "blunt and menacing; you speak of territory, tribute and the Kumo Crew",
        ["A. Lavigny-Duval"] = "formal and martial; you speak of honour, law and the Empire",
        ["Denton Patreus"] = "smooth and calculating; you speak of debts, leverage and the fleet",
        ["Edmund Mahon"] = "courteous and diplomatic; you speak of trade, treaties and the Alliance",
        ["Felicia Winters"] = "earnest and compassionate; you speak of aid, citizens and reform",
        ["Jerome Archer"] = "firm and orderly; you speak of security and the Federation",
        ["Li Yong-Rui"] = "brisk and commercial; you speak of contracts, margins and Sirius",
        ["Nakato Kaine"] = "plain and principled; you speak of fairness and the Alliance's member worlds",
        ["Pranav Antal"] = "calm and visionary; you speak of Utopia and the common good",
        ["Yuri Grom"] = "terse and guarded; you speak of discipline and sovereignty",
        ["Zemina Torval"] = "patrician and exacting; you speak of tradition, property and dues owed",
    };

    /// <summary>The handler's part for a kind of order.</summary>
    public static string PartFor(OrderKind kind) => kind switch
    {
        OrderKind.Defend => "defence coordinator",
        OrderKind.Contest => "field coordinator",
        OrderKind.Undermine => "strike coordinator",
        _ => "expansion coordinator",
    };

    /// <summary>The handler's manner under <paramref name="power"/>.</summary>
    public static string MannerFor(string? power) =>
        power is { Length: > 0 } && Manners.TryGetValue(power.Trim(), out var manner) ? manner : DefaultManner;

    /// <summary>
    /// The activities that count for an order, the Power's favoured ones first and each group in table order: the
    /// Reinforcement rows for a Defend order, the Undermining rows for an Undermine order, the Acquisition rows for a
    /// Contest or Acquire order. Rows open against one Power only are left out.
    /// </summary>
    public static IReadOnlyList<PowerplayActivity> ActivitiesFor(OrderKind kind, string? power)
    {
        var target = kind switch
        {
            OrderKind.Defend => PowerplayTarget.Reinforcement,
            OrderKind.Undermine => PowerplayTarget.Undermining,
            _ => PowerplayTarget.Acquisition,
        };

        var rows = PowerplayActivities
            .ActivitiesFor(target)
            .Where(activity => !activity.WeakOnly)
            .ToList();

        return
        [
            .. rows.Where(activity => PowerplayActivities.IsFavoured(activity, power)),
            .. rows.Where(activity => !PowerplayActivities.IsFavoured(activity, power)),
        ];
    }

    /// <summary>
    /// The briefing for the order taken: what it is, why, which activities count and what the first involves. An
    /// Undermine order adds what the rival is weak to and, in a Stronghold system, what counts at its Stronghold Carrier.
    /// </summary>
    public static PowerplayHandlerLine Briefing(PowerplayOrder order, string power)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentException.ThrowIfNullOrWhiteSpace(power);

        var facts = new List<string> { $"The order is to {Verb(order.Kind)} {order.System}.", order.Reason };
        var activities = ActivitiesFor(order.Kind, power);

        if (activities.Count > 0)
        {
            var named = activities.Take(MostActivities).Select(activity => activity.Name).ToList();
            var rest = activities.Count - named.Count;
            var list = Joined(named);
            var more = rest > 0 ? $", and {rest.ToString(CultureInfo.InvariantCulture)} more" : string.Empty;

            facts.Add($"These activities count there: {list}{more}.");
            facts.Add($"{activities[0].Name}: {activities[0].Does}");
        }

        if (order.Kind == OrderKind.Undermine && order.Rival is { Length: > 0 } rival)
        {
            var weak = PowerplayActivities.WeakTo(rival).Take(MostWeaknesses).Select(activity => activity.Name).ToList();

            if (weak.Count > 0)
            {
                facts.Add($"{rival} is weak to {Joined(weak)}.");
            }

            if (string.Equals(order.State, PowerplayTiers.Stronghold, StringComparison.Ordinal) && CarrierRule(rival) is { } rule)
            {
                facts.Add(rule);
            }
        }

        return new PowerplayHandlerLine(power, PartFor(order.Kind), MannerFor(power), facts);
    }

    /// <summary>The acknowledgement of the merits earned while in the order's system since the order was taken.</summary>
    public static PowerplayHandlerLine Merits(OrderKind kind, string power, string system, long merits)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(power);
        ArgumentException.ThrowIfNullOrWhiteSpace(system);

        return new PowerplayHandlerLine(
            power,
            PartFor(kind),
            MannerFor(power),
            [$"You have earned {Count(merits)} while in {system} since you took the order."],
            HandlerBeat.Merits);
    }

    /// <summary>The report that reinforcement now leads undermining in the Defend order's system.</summary>
    public static PowerplayHandlerLine Standing(string power, string system)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(power);
        ArgumentException.ThrowIfNullOrWhiteSpace(system);

        return new PowerplayHandlerLine(
            power,
            PartFor(OrderKind.Defend),
            MannerFor(power),
            [$"Reinforcement now leads undermining in {system}."],
            HandlerBeat.Standing);
    }

    /// <summary>The report on a finished cycle: the merits earned while in the order's system, and all the merits earned for the Power.</summary>
    public static PowerplayHandlerLine CycleReport(OrderKind kind, string power, string system, long inSystem, long total)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(power);
        ArgumentException.ThrowIfNullOrWhiteSpace(system);

        return new PowerplayHandlerLine(
            power,
            PartFor(kind),
            MannerFor(power),
            [
                "The Powerplay cycle has ended.",
                $"While in {system} that cycle you earned {Count(inSystem)}.",
                $"In all you earned {Count(total)} for {power} that cycle.",
            ],
            HandlerBeat.CycleReport);
    }

    /// <summary>The account of the week's assignments, from <see cref="PowerplayAssignmentFacts"/>.</summary>
    public static PowerplayHandlerLine Assignments(
        string power,
        IReadOnlyList<PowerplayAssignment> rows,
        Func<string, bool> onOrders,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(power);

        return new PowerplayHandlerLine(
            power,
            PowerplayAssignmentFacts.Part,
            MannerFor(power),
            PowerplayAssignmentFacts.Of(power, rows, onOrders, now),
            HandlerBeat.Assignments);
    }

    /// <summary>
    /// The brief the model writes a handler line from: the part, the manner, the facts and the rules the line keeps. The
    /// Power and the facts are in quotation marks, since <see cref="ModelReasoning"/> refuses a reply that repeats the
    /// words outside them.
    /// </summary>
    public static FlavourBrief Brief(PowerplayHandlerLine line)
    {
        ArgumentNullException.ThrowIfNull(line);

        var rules = "Use these facts and no others: add no number, name, place or event you were not given.";

        if (line.Beat is not (HandlerBeat.Briefing or HandlerBeat.Assignments))
        {
            rules += " " + Campaigns.CampaignLiaison.NoShareRule;
        }

        return new FlavourBrief
        {
            Speaker =
                $"You are the {line.Part} for \"{line.Power}\", a galactic Power, speaking over comms to the Commander, a pilot "
                + $"pledged to \"{line.Power}\". Your manner is {line.Manner}.",
            Instruction =
                $"{Asking(line.Beat)} The facts, which are all you know: \"{line.Text}\" {rules} "
                + "Say it in two or three short sentences, as yourself. Mention no game, developer or AI.",
            NeedsPersona = false,
            NeedsGameState = false,
            NeedsAboutMe = false,
            NeedsScenario = false,
        };
    }

    /// <summary>
    /// The handler's voice on the comms voices' provider: a voice picked by the Power's name, the same in every session,
    /// heard through a clear comms link. Null with no voice to give.
    /// </summary>
    public static PinnedVoice? Voice(string power, SpeechSettings speech, Func<string, VoiceCast> casting)
    {
        ArgumentNullException.ThrowIfNull(speech);
        ArgumentNullException.ThrowIfNull(casting);

        var provider = VoiceGroups.ProviderFor(speech, VoiceGroups.Of(VoiceRole.Comms));

        if (string.Equals(provider, TtsProviderCatalog.NoneId, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var cast = casting(provider);
        var voice = cast.Lasting(power) ?? cast.For(VoiceRole.Comms).VoiceId;

        return voice is { Length: > 0 } ? new PinnedVoice(provider, voice) { Link = Campaigns.CampaignLiaison.Link } : null;
    }

    private static string Asking(HandlerBeat beat) => beat switch
    {
        HandlerBeat.Merits => "Briefly acknowledge the Commander's merits.",
        HandlerBeat.Standing => "What the Commander is defending has changed. Tell them.",
        HandlerBeat.CycleReport => "Deliver the closing report to the Commander.",
        HandlerBeat.Assignments => "The Commander has just been read a list of tasks. Explain them: what each involves, where it counts and why.",
        _ => "The Commander has just taken this order. Brief them: what it is, why, and what to do.",
    };

    private static string Count(long merits) => merits switch
    {
        <= 0 => "no merits",
        1 => "1 merit",
        _ => $"{merits.ToString("N0", CultureInfo.InvariantCulture)} merits",
    };

    private static string Verb(OrderKind kind) => kind switch
    {
        OrderKind.Defend => "defend",
        OrderKind.Contest => "contest",
        OrderKind.Undermine => "undermine",
        _ => "acquire",
    };

    /// <summary>The rule <see cref="PowerplayActivities.AtStrongholdCarrier"/> gives for the rival's Stronghold Carrier.</summary>
    private static string? CarrierRule(string rival)
    {
        var undermining = PowerplayActivities.AtStrongholdCarrier(rival)
            .Where(activity => activity.Target == PowerplayTarget.Undermining)
            .Select(activity => activity.Name)
            .ToList();

        return undermining.Count == 0
            ? null
            : $"At {rival}'s Stronghold Carrier only {string.Join(", ", undermining)} and the activities particular to the carrier count; other undermining does not count against the carrier.";
    }

    private static string Joined(IReadOnlyList<string> items) =>
        items.Count == 1 ? items[0] : $"{string.Join(", ", items.Take(items.Count - 1))} and {items[^1]}";
}
