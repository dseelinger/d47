using System.Globalization;
using D47.Core.Adventures;

namespace D47.Core.Stories;

/// <summary>The fields each objective kind takes in a written story, by their JSON names.</summary>
public static class StoryObjectiveFields
{
    public const string System = "system";

    public const string Station = "station";

    public const string Body = "body";

    /// <summary>Not a trigger field: <see cref="WrittenStep.Find"/>.</summary>
    public const string Find = "find";

    /// <summary>One <c>field = value</c> pair of an event step; the only field that may be given more than once.</summary>
    public const string Where = "where";

    private static readonly IReadOnlyDictionary<TriggerKind, IReadOnlyList<string>> ByKind = new Dictionary<TriggerKind, IReadOnlyList<string>>
    {
        [TriggerKind.Arrive] = [System],
        [TriggerKind.Dock] = [System, Station, Find],
        [TriggerKind.Land] = [System, Body],
        [TriggerKind.Scan] = [System, Body],
        [TriggerKind.Rank] = ["career", "rank"],
        [TriggerKind.Board] = ["shipType"],
        [TriggerKind.Beacon] = [System, "jumpRange"],
        [TriggerKind.Bounty] = ["count"],
        [TriggerKind.Bond] = ["count", "faction"],
        [TriggerKind.Mission] = ["count", "faction", "missionFamily"],
        [TriggerKind.Sell] = ["count", "commodity", System, Station],
        [TriggerKind.Mine] = ["count", "commodity"],
        [TriggerKind.OnFoot] = ["count", System, Body],
        [TriggerKind.Collect] = ["count", "filter"],
        [TriggerKind.Organic] = ["count", "filter", System, Body],
        [TriggerKind.Map] = ["count", System, Body],
        [TriggerKind.Signal] = ["count", "filter", System, Body],
        [TriggerKind.Wreck] = ["count", "filter"],
        [TriggerKind.Codex] = ["count", "filter", "new"],
        [TriggerKind.DataSale] = ["count", "organic"],
        [TriggerKind.Salvage] = ["count", "filter"],
        [TriggerKind.Uss] = ["count", "filter", System],
        [TriggerKind.Rescue] = ["count", "filter"],
        [TriggerKind.Engineer] = ["engineer", "stage"],
        [TriggerKind.Srv] = ["count"],
        [TriggerKind.Crew] = ["count"],
        [TriggerKind.SuitMod] = ["count", "filter"],
        [TriggerKind.Livery] = ["count"],
        [TriggerKind.CarrierBuy] = [],
        [TriggerKind.CarrierJump] = ["count"],
        [TriggerKind.Wing] = ["count"],
        [TriggerKind.Multicrew] = ["count"],
        [TriggerKind.Squadron] = [],
        [TriggerKind.SquadronFound] = [],
        [TriggerKind.Conflict] = ["count", "faction", "filter"],
        [TriggerKind.Faction] = ["count", "faction", System],
        [TriggerKind.Reach] = [System, "jumpRange"],
        [TriggerKind.Boost] = ["count", "filter"],
        [TriggerKind.Discover] = ["count", "filter"],
        [TriggerKind.Footfall] = ["count"],
        [TriggerKind.Contribute] = ["count", "commodity"],
        [TriggerKind.Claim] = [],
        [TriggerKind.Unlock] = ["filter"],
        [TriggerKind.Pledge] = ["filter"],
        [TriggerKind.PowerRank] = ["rank"],
        [TriggerKind.Site] = [System, "filter", Body, "siteName"],
        [TriggerKind.MissionTaken] = ["handle", "missionFamily", "faction", System, Station],
        [TriggerKind.MissionDestination] = ["handle"],
        [TriggerKind.MissionComplete] = ["handle"],
        [TriggerKind.MissionAbandon] = ["handle"],
        [TriggerKind.Event] = ["count", "event", Where, "task"],
        [TriggerKind.CodexPicture] = ["count"],
        [TriggerKind.NewCodexPicture] = ["count"],
        [TriggerKind.OnFootBond] = ["count", "faction"],
        [TriggerKind.Setting] = ["key", "value", "task"],
        [TriggerKind.Activity] = ["activity", "count", System, "name", "task"],
        [TriggerKind.Course] = [System],
    };

    /// <summary>Every field any kind takes.</summary>
    public static IReadOnlySet<string> All { get; } = ByKind.Values.SelectMany(fields => fields).ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>The kinds a written story may ask for, as the document names them.</summary>
    public static IReadOnlyList<string> Kinds { get; } =
        [.. AdventureValidation.Kinds.Where(kind => AdventureValidation.TryKind(kind, out var known) && ByKind.ContainsKey(known))];

    /// <summary>The fields of <paramref name="kind"/>, or null for a kind a written story does not take.</summary>
    public static IReadOnlyList<string>? Of(TriggerKind kind) => ByKind.GetValueOrDefault(kind);

    /// <summary>Puts one field's value in <paramref name="record"/>. Returns what is wrong with the value, or null.</summary>
    internal static string? Set(AdventureStore.TriggerRecord record, string field, string value)
    {
        switch (field.ToLowerInvariant())
        {
            case System:
                record.System = value;
                return null;
            case Station:
                record.Station = value;
                return null;
            case Body:
                record.Body = value;
                return null;
            case "career":
                record.Career = value;
                return null;
            case "shiptype":
                record.ShipType = value;
                return null;
            case "faction":
                record.Faction = value;
                return null;
            case "missionfamily":
                record.MissionFamily = value;
                return null;
            case "handle":
                record.Handle = value;
                return null;
            case "commodity":
                record.Commodity = value;
                return null;
            case "filter":
                record.Filter = value;
                return null;
            case "sitename":
                record.SiteName = value;
                return null;
            case "engineer":
                record.Engineer = value;
                return null;
            case "stage":
                record.Stage = value;
                return null;
            case "event":
                record.Event = value;
                return null;
            case "key":
                record.Setting = value;
                return null;
            case "value":
                record.Value = value;
                return null;
            case "activity":
                record.Activity = value;
                return null;
            case "name":
                record.Name = value;
                return null;
            case "task":
                record.Task = value;
                return null;
            case "count":
                record.Count = Whole(value);
                return record.Count is null ? $"\"{value}\" is not a whole number d47 can count to." : null;
            case "rank":
                if (value.Trim() is ['+' or '-', ..] signed)
                {
                    record.RankUp = signed == "+1" ? true : null;
                    return record.RankUp is null ? $"\"{value}\" is not a rank d47 can count; a rank is written as its number, or as +1 for one rank up." : null;
                }

                record.Rank = Whole(value);
                return record.Rank is null ? $"\"{value}\" is not a whole number; a rank is written as its number, or as +1 for one rank up." : null;
            case "jumprange":
                record.JumpRange = double.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var range) ? range : null;
                return record.JumpRange is null ? $"\"{value}\" is not a number of light years." : null;
            case "organic":
                record.Organic = Flag(value);
                return record.Organic is null ? $"\"{value}\" is not true or false." : null;
            case "new":
                record.New = Flag(value);
                return record.New is null ? $"\"{value}\" is not true or false." : null;
            case Where:
                var equals = value.IndexOf('=', StringComparison.Ordinal);

                if (equals <= 0 || equals == value.Length - 1)
                {
                    return $"\"{value}\" is not a field and its value, such as \"Genus = Stratum\".";
                }

                (record.Where ??= []).Add(new AdventureStore.WhereRecord { Field = value[..equals].Trim(), Value = value[(equals + 1)..].Trim() });
                return null;
            default:
                throw new ArgumentOutOfRangeException(nameof(field), field, "No objective has this field.");
        }
    }

    private static int? Whole(string value) =>
        int.TryParse(value, NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var number) ? number : null;

    private static bool? Flag(string value) => bool.TryParse(value, out var flag) ? flag : null;
}
