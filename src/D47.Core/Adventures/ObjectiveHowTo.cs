using System.Globalization;
using D47.Core.Engineers;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Stories;

namespace D47.Core.Adventures;

/// <summary>How to complete an objective, for the model's "Now:" line, the panel's popup and the spoken answer.</summary>
public static class ObjectiveHowTo
{
    /// <summary>The method <see cref="FarmingSites"/> gives the crashed Thargoid ship.</summary>
    private const string ThargoidWreck = "crashed Thargoid ship";

    private const string OneSide = "Every one has to be for the side you helped first.";

    /// <summary>The kinds whose own description is the whole instruction. A step that stocks a fleet carrier is described whatever its kind.</summary>
    public static IReadOnlySet<TriggerKind> Plain { get; } = new HashSet<TriggerKind>
    {
        TriggerKind.Arrive,
        TriggerKind.Dock,
        TriggerKind.MissionDestination,
        TriggerKind.MissionComplete,
        TriggerKind.MissionAbandon,
        TriggerKind.Choice,
        TriggerKind.Event,
    };

    /// <summary>
    /// The description for <paramref name="trigger"/>, or null for a kind in <see cref="Plain"/>. <paramref name="carrier"/> is read only by the steps that stock a fleet carrier.
    /// </summary>
    public static string? For(AdventureTrigger trigger, CarrierState? carrier = null) =>
        InHandOff(trigger, carrier) ?? (Plain.Contains(trigger.Kind) ? null : Line(trigger));

    /// <summary>The description added to the end of a hand-off: missions of a family that has a line, rescue items, space kill bonds and carrier stocking. Null for any other.</summary>
    internal static string? InHandOff(AdventureTrigger trigger, CarrierState? carrier = null)
    {
        ArgumentNullException.ThrowIfNull(trigger);

        return trigger.Kind switch
        {
            TriggerKind.Rescue => trigger.RescueHowTo(),
            TriggerKind.Bond => AdventureTrigger.BondWhere,
            TriggerKind.Mission or TriggerKind.MissionTaken => Mission(trigger.MissionFamily),
            _ => CarrierStock.HowTo(trigger, carrier),
        };
    }

    private static string? Mission(string? family) => MissionHowTo.For(family) is not { } line ? null
        : MissionHowTo.StatesLine(family) is { } states ? $"{line} {states}"
        : line;

    private static string? Line(AdventureTrigger trigger) => trigger.Kind switch
    {
        TriggerKind.Mission => "Take a mission from a station's mission board, do what it asks and hand it in where it says. Each one handed in counts." + ForFaction(trigger.Faction),
        TriggerKind.MissionTaken => "Open the mission board at a station and accept the mission. It counts when you accept it." + ForFaction(trigger.Faction),
        TriggerKind.Bounty => "Scan a ship until it shows as Wanted, then destroy it. Each kill that pays a bounty counts, in a ship or on foot. Resource extraction sites and navigation beacons have wanted ships. Firing on a ship that is not wanted is a crime.",
        TriggerKind.OnFootBond => "Dock at a station with Frontline Solutions and sign up there: its dropship takes you to a ground conflict zone. Travelling there yourself also works. Each kill bond earned on foot counts; one earned in a ship or SRV does not.",
        TriggerKind.Conflict => Conflict(trigger.Filter),
        TriggerKind.Faction => "Influence marks are the plus signs a mission's reward shows for a faction. Each plus sign counts as one when the mission is handed in. Where there is a choice of reward, take the one with the most influence.",
        TriggerKind.Sell => string.IsNullOrWhiteSpace(trigger.Station) && trigger.MarketId is null
            ? "Sell cargo at the commodity market of a station or a fleet carrier. Each ton sold counts, wherever it came from."
            : "Sell the cargo at that station's commodity market. Each ton sold there counts, wherever it came from; a sale anywhere else does not.",
        TriggerKind.Mine => "Break fragments off asteroids with a mining laser and scoop them up: the refinery turns them into tons, and each refined ton counts. The ship needs a mining laser and a refinery. Collector limpets pick the fragments up for you.",
        TriggerKind.Map => "Fly to a planet or a ring, switch to the detailed surface scanner and fire probes until the map is complete. Each one mapped counts. The ship needs a detailed surface scanner.",
        TriggerKind.Signal => "Map a planet or a ring with the detailed surface scanner. It counts when the finished map shows signals of the kind asked for. The full spectrum system scanner shows which planets have signals before you fly to them.",
        TriggerKind.Codex => "Elite logs a codex entry the first time you scan something in a region of the galaxy. Stars and planets are logged as the ship scans them. Plants and surface features need the composition scanner from a ship or SRV, or the genetic sampler on foot.",
        TriggerKind.CodexPicture => "Take a screenshot of something already in your codex for this region, or say \"take a picture\". Then open the entry in the main window, under Commander › Ledgers › Codex › Regions, press Choose a picture and save it. Cropping an old picture again does not count.",
        TriggerKind.NewCodexPicture => "Log a codex entry that is new to you in this region, after this objective appears. Take a screenshot of it, or say \"take a picture\". Then open the entry in the main window, under Commander › Ledgers › Codex › Regions, press Choose a picture and save it.",
        TriggerKind.Wreck => Wreck(trigger),
        TriggerKind.Uss => "Signal sources appear in supercruise and in the navigation panel, and the full spectrum system scanner finds them too. Target one, fly to it and drop out there. Each one you drop into counts.",
        TriggerKind.Srv => "Land on a planet and deploy the SRV from the ship. Each launch counts, and so does driving out in a Nomad. The ship needs a vehicle hangar.",
        TriggerKind.Boost => "In supercruise, fly through the outer end of the star's jet cone until the frame shift drive is supercharged. Each supercharge counts. The ship needs a fuel scoop. The cone damages the drive, and flying too close to the star drops you out of supercruise.",
        TriggerKind.Discover => "Scan stars and planets that nobody has discovered, with the full spectrum system scanner or by flying close. Each one counts once. Look in systems where nobody lives, away from the busy routes.",
        TriggerKind.Footfall => "Scan the planet first, then land and step out on foot. It counts when the scan said nobody had walked there, once for each planet.",
        TriggerKind.DataSale => trigger.Organic switch
        {
            false => "Scan and map stars and planets, then sell the data at Universal Cartographics on a station. The credits the sale pays are what counts.",
            true => "Finish samples with the genetic sampler, then sell them at Vista Genomics on a station. The credits the sale pays count, bonuses included.",
            null => "Sell exploration data at Universal Cartographics, or organic samples at Vista Genomics. The credits the sale pays are what counts.",
        },
        TriggerKind.Organic => "Land on a planet with biological signals and use the genetic sampler, which needs an Artemis suit. Take three samples of one species, each far enough from the last. The third completes the analysis, and that counts as one.",
        TriggerKind.Salvage => "Open the cargo scoop and pick up floating cargo, or collect it on a planet with the SRV. Each piece counts. Signal sources and wreckage often have some. Collector limpets can pick it up for you.",
        TriggerKind.OnFoot => "Land on a planet and step out of the ship or the SRV. Each time counts. Stepping out at a station does not.",
        TriggerKind.Collect => "On foot, pick up items at settlements and crash sites. Each item picked up counts.",
        TriggerKind.Crew => "Hire a pilot at the Crew Lounge on a station. Each one hired counts.",
        TriggerKind.SuitMod => "Have an on-foot engineer apply a modification to a suit or weapon you own. It counts when Elite next records what you are wearing, usually the next time you step out.",
        TriggerKind.Livery => "Change the ship's paint, decals, name plates or other cosmetics in Livery on a station. It counts when Elite next records the ship's fittings, which can be some minutes later.",
        TriggerKind.CarrierBuy => "Buy a fleet carrier from the carrier vendor at a station that has one. A squadron carrier does not count.",
        TriggerKind.CarrierJump => "In Carrier Management, open Navigation and the galaxy map, and choose a system. It counts when the carrier arrives in a different system. The carrier needs tritium in its fuel depot.",
        TriggerKind.Wing => "Accept another Commander's wing invitation, or invite one who accepts. Each join counts.",
        TriggerKind.Multicrew => "Join another Commander's ship as crew. Each crew you join counts.",
        TriggerKind.Squadron => "Apply to a squadron, or accept an invitation to one. It counts when you become a member.",
        TriggerKind.SquadronFound => "Create a squadron of your own, which costs 10,000,000 credits. It counts when the squadron is created.",
        TriggerKind.Contribute => "Take the goods to a colonisation construction site and hand them over there. Each ton delivered counts. Selling goods at a market does not.",
        TriggerKind.Claim => "Claim a system through the System Colonisation contact on a station. It counts when the claim is made.",
        TriggerKind.Unlock => Unlock(trigger.Filter),
        TriggerKind.Pledge => "Choose the Power in Elite's PowerPlay screen and pledge to it. It counts when the pledge is made.",
        TriggerKind.PowerRank => "PowerPlay rank rises with merits. Work your Power rewards earns them, such as trading, bounties, missions and selling exploration data in the systems it has an interest in.",
        TriggerKind.Board => "Buy one at a shipyard that sells it, or swap into one you own. Either counts. If you are already flying one, swap to another ship and back.",
        TriggerKind.Land => "Touch down on the surface in your ship. Docking at a port on that body also counts.",
        TriggerKind.Site => trigger.Filter switch
        {
            AdventureTrigger.GuardianSite => "Fly to the site on that body's surface. It counts as you approach; you do not have to land.",
            AdventureTrigger.GenerationSite => "In supercruise, target the ship and drop out there.",
            _ => "Scan it with the ship's data-link scanner.",
        },
        TriggerKind.Rank => Rank(trigger.Career),
        TriggerKind.Engineer => Engineer(trigger.Engineer, trigger.Stage),
        TriggerKind.Scan => $"The {AdventureTrigger.ScanWays}",
        TriggerKind.Beacon => trigger.BeaconWork(),
        TriggerKind.Reach when trigger.Carrier == true => AdventureTrigger.PylonsNeedFire,
        TriggerKind.Reach => (trigger.Unarmed is null ? "The ship needs a fuel scoop and a cargo rack." : "The ship needs a fuel scoop, a cargo rack and a laser or railgun.")
            + trigger.ArrivingOrEasier(),
        _ => null,
    };

    private static string ForFaction(string? faction) =>
        string.IsNullOrWhiteSpace(faction) ? string.Empty : $" It has to be a mission for {faction.Trim()}.";

    private static string Conflict(string? war) => JournalJson.Symbol(war) switch
    {
        "war" or "civilwar" => $"Fight for one side in a conflict zone in that system. Each kill bond counts, in a ship or on foot. {OneSide}",
        "election" => $"Complete missions for one side that raise its influence in the system holding the election. Each mission counts. {OneSide}",
        _ => $"In a war or civil war, fight for one side in a conflict zone: each kill bond counts. In an election, complete missions for one side that raise its influence there: each mission counts. {OneSide}",
    };

    private static string Wreck(AdventureTrigger trigger)
    {
        if (!trigger.IsThargoidWreck)
        {
            return "Land your ship beside the wreck on a planet's surface. Each touchdown counts.";
        }

        var site = FarmingSites.All.First(site => site.Method == ThargoidWreck);

        return string.Create(
            CultureInfo.InvariantCulture,
            $"Land your ship beside a crashed Thargoid ship on a planet's surface. Each touchdown counts. There is one on {site.Body} in {site.System}, at {site.Latitude:0.0}, {site.Longitude:0.0}.");
    }

    private static string? Unlock(string? name)
    {
        if (TechBrokerCatalogue.ForName(name) is not { } row)
        {
            return null;
        }

        var broker = row.BrokerType == TechBrokerCatalogue.Guardian ? "Guardian" : "human";
        var ingredients = EngineerSay.List(
            [.. row.Blueprint.Ingredients.Select(each => $"{each.Size.ToString(CultureInfo.InvariantCulture)} {each.Material?.Name ?? each.Symbol}")]);

        return $"Take the materials to a station with a {broker} technology broker and unlock it there: {ingredients}.";
    }

    private static string? Rank(string? career)
    {
        var line = Careers.Match(career) switch
        {
            "Combat" => "Combat rank rises as you destroy ships: bounties, kill bonds and combat missions.",
            "Trade" => "Trade rank rises with the profit you make from trading, mining and missions.",
            "Explore" => "Exploration rank rises with the credits paid for cartographic data, sold at Universal Cartographics.",
            "Soldier" => "Mercenary rank rises with combat on foot: ground conflict zones and on-foot combat missions.",
            "Exobiologist" => "Exobiologist rank rises with the credits paid for organic samples, sold at Vista Genomics.",
            "CQC" => "CQC rank rises by playing CQC matches.",
            Careers.Empire => Navy(Careers.Empire),
            Careers.Federation => Navy(Careers.Federation),
            _ => null,
        };

        return line is null ? null : $"{line} The promotion completes the objective.";
    }

    private static string Navy(string power) =>
        $"Navy rank rises with missions for factions of the {power}. At 100 percent, a navy mission from one of those factions gives the promotion.";

    private static string? Engineer(string? name, string? stage)
    {
        if (EngineerDirectory.ByName(name) is not { } engineer)
        {
            return null;
        }

        List<string> said = [$"{engineer.Name} works at {engineer.Where}."];

        if (EngineerStages.Rank(stage) == 1)
        {
            if (Referral(engineer) is { } referral)
            {
                said.Add(referral);
            }

            if (engineer.Meeting is { } meeting)
            {
                said.Add($"For the invitation: {meeting}");
            }
        }
        else
        {
            said.Add(engineer.Unlock is { } unlock ? $"To unlock them: {unlock}" : "I have no record of what they ask for.");
        }

        if (engineer.IsOnFoot)
        {
            said.Add("An on-foot engineer's progress is seen the next time you load into the game.");
        }

        return string.Join(" ", said);
    }

    /// <summary>Who has to refer the engineer; null when nobody does or no referrer listed is in the directory.</summary>
    private static string? Referral(Engineer engineer)
    {
        var referrers = engineer.ReferredBy
            .Where(name => EngineerDirectory.All.Any(other => string.Equals(other.Name, name, StringComparison.Ordinal)))
            .ToList();

        return referrers.Count == 0 ? null
            : engineer.ReferralGrade is { } grade ? $"Reach grade {grade.ToString(CultureInfo.InvariantCulture)} with {EngineerSay.List(referrers)} first."
            : $"{EngineerSay.List(referrers)} {(referrers.Count == 1 ? "has" : "have")} to refer you first.";
    }
}
