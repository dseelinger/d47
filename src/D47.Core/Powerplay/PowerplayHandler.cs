using System.Globalization;
using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Configuration;
using D47.Core.Knowledge;
using D47.Core.Stories;

namespace D47.Core.Powerplay;

/// <summary>
/// One handler line before it is written: the Power, the handler's part and manner, and the facts, each a sentence code
/// decided.
/// </summary>
public sealed record PowerplayHandlerLine(string Power, string Part, string Manner, IReadOnlyList<string> Facts)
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
        _ => "expansion coordinator",
    };

    /// <summary>The handler's manner under <paramref name="power"/>.</summary>
    public static string MannerFor(string? power) =>
        power is { Length: > 0 } && Manners.TryGetValue(power.Trim(), out var manner) ? manner : DefaultManner;

    /// <summary>
    /// The activities that count for an order, the Power's favoured ones first and each group in table order: the
    /// Reinforcement rows for a Defend order, the Acquisition rows for a Contest or Acquire order.
    /// </summary>
    public static IReadOnlyList<PowerplayActivity> ActivitiesFor(OrderKind kind, string? power)
    {
        var rows = PowerplayActivities
            .ActivitiesFor(kind == OrderKind.Defend ? PowerplayTarget.Reinforcement : PowerplayTarget.Acquisition)
            .Where(activity => !activity.WeakOnly)
            .ToList();

        return
        [
            .. rows.Where(activity => PowerplayActivities.IsFavoured(activity, power)),
            .. rows.Where(activity => !PowerplayActivities.IsFavoured(activity, power)),
        ];
    }

    /// <summary>The briefing for the order taken: what it is, why, which activities count and what the first involves.</summary>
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
            var list = named.Count == 1 ? named[0] : $"{string.Join(", ", named.Take(named.Count - 1))} and {named[^1]}";
            var more = rest > 0 ? $", and {rest.ToString(CultureInfo.InvariantCulture)} more" : string.Empty;

            facts.Add($"These activities count there: {list}{more}.");
            facts.Add($"{activities[0].Name}: {activities[0].Does}");
        }

        return new PowerplayHandlerLine(power, PartFor(order.Kind), MannerFor(power), facts);
    }

    /// <summary>The brief the model writes a handler line from: the part, the manner and the facts.</summary>
    public static FlavourBrief Brief(PowerplayHandlerLine line)
    {
        ArgumentNullException.ThrowIfNull(line);

        return new FlavourBrief
        {
            Speaker =
                $"You are the {line.Part} for {line.Power}, a galactic Power, speaking over comms to the Commander, a pilot "
                + $"pledged to {line.Power}. Your manner is {line.Manner}.",
            Instruction =
                "The Commander has just taken this order. Brief them: what it is, why, and what to do. "
                + $"The facts, which are all you know: {line.Text} "
                + "Use these facts and no others: add no number, name, place or event you were not given. "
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

    private static string Verb(OrderKind kind) => kind switch
    {
        OrderKind.Defend => "defend",
        OrderKind.Contest => "contest",
        _ => "acquire",
    };
}
