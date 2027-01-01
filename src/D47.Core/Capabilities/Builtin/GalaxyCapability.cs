using System.Globalization;
using System.Text;
using D47.Core.Knowledge;
using D47.Core.Listening;

namespace D47.Core.Capabilities.Builtin;

/// <summary>Looking things up in the galaxy (Phase 14, "Galaxy Search").</summary>
/// <param name="Names">
/// Their own catalogue, read at call time rather than captured — a system they jumped into a minute ago
/// is one they may be about to say.
/// </param>
/// <param name="Watch">
/// Which name is being waited on, and whether they have been asked once already.
/// </param>
/// <param name="Learn">Told about a correction that resolved.</param>
public sealed record SpokenNamesSurface(
    Func<Listening.SpokenNames> Names,
    Listening.MishearingWatch Watch,
    Action<string, string> Learn)
{
    /// <summary>A name resolved: learn the correction if one was outstanding.</summary>
    public void Confirm(string resolved)
    {
        if (Watch.Confirmed(resolved) is { } correction)
        {
            Learn(correction.Heard, correction.Meant);
        }
    }
}

public static class GalaxyCapability
{
    /// <summary>The descriptor's id, named once so a help link cannot spell it differently.</summary>
    public const string Id = "galaxy";

    /// <summary>The voice-only tool that runs a quick search and plots to its first result.</summary>
    public const string CourseToQuickSearch = "course_to_quick_search";

    /// <summary>How far the commodity search looks when nobody said (#157).</summary>
    private const double DefaultDistance = 500;

    /// <summary>
    /// How stale a quoted price may be when nobody said, in hours — one month, the bound the trade
    /// planner already uses.
    /// </summary>
    internal const int DefaultPriceAgeHours = 72;

    /// <summary>
    /// The oldest price the search will consider, a year, matching <see cref="TradeQuery"/>'s own
    /// bound.
    /// </summary>
    private const int MaxPriceAgeHours = 8_760;

    /// <summary>How many results the station search returns when nobody said.</summary>
    private const int DefaultLimit = 25;

    /// <summary>The most <c>limit</c> will return, and the fewest.</summary>
    private const int MaxLimit = 100;

    /// <summary>The other end of the same bound.</summary>
    private const int MinLimit = 1;

    /// <summary>How many close names a system name with no exact match is answered with.</summary>
    private const int CloseSystemNames = 3;

    /// <summary>
    /// <param name="galaxy"> The service, or null where none is composed — under the designer and in a
    /// test that is not about it.
    /// </summary>
    /// <param name="galaxy">
    /// The service, or null where none is composed — under the designer and in a test that is not about
    /// it.
    /// </param>
    /// <param name="trade">
    /// The trade planner, which is where whole markets already live (Phase 49).
    /// </param>
    public static CapabilityDescriptor Create(
        IGalaxyService? galaxy,
        Func<string?> currentSystem,
        Configuration.SettingsService settings,
        ITradePlanService? trade = null,
        Func<string?>? currentStation = null,
        CommodityBoard? board = null,
        Func<DateTimeOffset>? now = null,

        // What this Commander has met, and what their transcriber gets wrong (#134).
        SpokenNamesSurface? heard = null,

        // Where a nearest-first search puts its winner (#325): a commodity search on the clipboard, the same way
        // plot_course does, and every nearest-first search into `lastFound` so "set a course" has something to mean.
        IClipboard? clipboard = null,
        Conversation.LastFoundSystem? lastFound = null,

        // The minor factions this Commander's journals name, which a spoken faction is corrected against.
        Func<IReadOnlyCollection<string>>? factions = null,

        // The Powerplay pledge, which how_to_get reads to name the rank that unlocks a module.
        Func<Journal.CommanderGameState?>? gameState = null,

        // Where every galaxy search answer is posted on its way out, for the search pages.
        GalaxySearchBoard? searches = null,

        // One system's record, and the address of the system the Commander is in.
        IStarSystemService? systems = null,
        Func<long?>? currentAddress = null,

        // Elite's own list of the systems this Commander has visited.
        Journal.VisitedStarsBook? visits = null,

        // The last 25 searches per Commander.
        SearchHistory? history = null,

        // The time of the last BGS tick, or null when none is held.
        Func<DateTimeOffset?>? bgsTick = null,

        // The daily index of FSS signals, or null where none is composed.
        ISignalIndexSource? signalIndex = null,

        // The signals this Commander has scanned, and where they are now.
        Journal.SignalSightings? signals = null,
        Func<Journal.StarPosition?>? currentPosition = null,

        // The minor faction each Commander has named for their squadron.
        SquadronFactions? squadronFactions = null,

        // The published rare index, or null where none is composed.
        IRareIndexSource? rareIndex = null,

        // The live Status.json, whose Destination is the navigation panel's selection.
        Func<Journal.GameStatus>? gameStatus = null,

        // What the quick-search course command plots through.
        NavigationSurface? navigation = null,

        // The Commander's own record of a system, which a body search is corrected by.
        Func<long, CancellationToken, Journal.OwnSystem?>? ownScans = null,

        // The published commodity price index, or null where none is composed.
        ICommodityIndexSource? commodityIndex = null,

        // The markets the Commander has opened, which hold Elite's galactic averages.
        Func<IReadOnlyList<MarketSnapshot>>? markets = null) => new()
    {
        Id = Id,
        Group = "Knowledge",
        Name = "Galaxy search",
        Summary = "Look up star systems, and work out how far apart two of them are.",
        Examples =
        [
            "how far is Colonia",
            "find a high tech system within 30 light years",
            "what's the nearest Federation system",
            "where's the nearest Earth-like world",
            "find me a painite hotspot",
            "have I been to Lave",
        ],

        // No keywords.
        Tools =
        [
            new ToolDefinition
            {
                Name = "search_systems",
                Exercise =
                    "Ask D47 for systems within twenty light years with a high-security Industrial economy. The reply lists matching systems nearest first, each with its distance; nothing it names fails the filters you gave.",
                Description =
                    "Find star systems matching some criteria, nearest first unless order_by says otherwise. Filters: "
                    + $"{GalaxyFilters.Names(GalaxySearchKind.Systems)}, and no others. Ranges take one number for an upper "
                    + "bound (\"20\"), a minimum with a trailing dash (\"200-\"), or two separated by a dash (\"10-50\"). "
                    + "A Stronghold system may have no Stronghold Carrier; search_stations finds carriers.",
                Parameters =
                [
                    ToolParameter.Text(
                        "near",
                        "Measure from this system. Defaults to theirs."),
                    .. GalaxyFilters.For(GalaxySearchKind.Systems).Select(Parameter),
                    .. SortParameters(GalaxySearchKind.Systems),
                    ReportAgeParameter,
                    LimitParameter,
                    PageParameter,
                ],
                Handler = (arguments, cancellationToken) =>
                    SearchAsync(
                        galaxy, currentSystem, currentPosition, settings, factions, searches, Remember(history), now, gameState, lastFound,
                        arguments, cancellationToken),
            },
            new ToolDefinition
            {
                Name = "search_stations",
                Exercise =
                    "Ask D47 for the nearest station with a large landing pad and a material trader. The reply names stations nearest first, each with its system and distance from you; a fleet carrier is left out.",
                Description =
                    "Find stations by type, landing pad, distance from arrival, services, material trader, "
                    + "technology broker, a module or ship sold there, or their system's filters, nearest first unless order_by says otherwise. "
                    + "Leaves out fleet carriers unless station_type names them. For where to buy a commodity, "
                    + "use find_nearest_station.",
                Parameters =
                [
                    NearParameter,
                    ToolParameter.Number(
                        "min_distance",
                        "At least this far from the search origin, in light years. Without max_distance, nothing "
                            + "limits how far."),
                    MaxDistanceParameter,
                    ToolParameter.Text(
                        "station_type",
                        "One or more, comma-separated: "
                            + $"{string.Join(", ", StationQuery.StationTypeNames)}. "
                            + "Stronghold carrier is searched on its own, with no other type, and finds "
                            + "the named power's carriers, or the pledged Power's when none is named."),
                    MinPadParameter,
                    MaxStationDistanceParameter,
                    ToolParameter.Text(
                        "services",
                        "Services the station must all have, comma-separated: "
                            + $"{string.Join(", ", StationQuery.ServiceNames.Select(service => service.Name))}."),
                    ToolParameter.OneOf(
                        "material_trader",
                        "A material trader of this kind.",
                        StationQuery.TraderTypes),
                    ToolParameter.OneOf(
                        "technology_broker",
                        "A technology broker of this kind.",
                        StationQuery.BrokerTypes),
                    ToolParameter.Text(
                        "module",
                        "A module sold there, by name, or a vehicle: Nomad, Rhino, Scarab or Scorpion."),
                    ModuleClassParameter,
                    ModuleRatingParameter,
                    ModuleMountParameter,
                    ToolParameter.Text(
                        "ship",
                        "A ship sold there, by name."),
                    .. GalaxyFilters.For(GalaxySearchKind.Stations).Select(Parameter),
                    .. SortParameters(GalaxySearchKind.Stations),
                    StationReportAgeParameter,
                    LimitParameter,
                    PageParameter,
                ],
                Handler = (arguments, cancellationToken) =>
                    SearchStationsAsync(
                        galaxy, currentSystem, currentPosition, settings, factions, searches, Remember(history), now, gameState, lastFound,
                        arguments, cancellationToken),
            },
            new ToolDefinition
            {
                Name = CourseToQuickSearch,
                Exercise =
                    "Say \"set course for the nearest Vista Genomics\". D47 names the nearest station with that "
                    + "service and its system, then plots a course to the system. The model cannot do this: it is "
                    + "refused if it asks.",
                Description =
                    "Run one of the fixed quick searches and plot a course to its nearest result. Spoken only — "
                    + "the Commander reaches it by voice.",
                Parameters =
                [
                    ToolParameter.OneOf(
                        "search",
                        "Which quick search to run.",
                        [.. QuickSearches.All.Select(quick => quick.Name)],
                        required: true),
                ],
                Protected = true,
                SendsInput = true,
                RefusalExample = "set course for the nearest vista genomics",
                Handler = (arguments, cancellationToken) =>
                    CourseToQuickSearchAsync(
                        galaxy, currentSystem, currentPosition, settings, factions, searches, Remember(history), now, gameState, lastFound,
                        navigation, arguments, cancellationToken),
            },
            new ToolDefinition
            {
                Name = "search_outfitting",
                Exercise =
                    "Ask D47 where to buy a five A Frame Shift Drive and a six A Fuel Scoop together. The reply names stations that sell both, nearest first, with their systems and distances.",
                Description =
                    "Find stations that sell several modules, or modules and a ship, at once, nearest first. "
                    + "Every module must be sold at the one station, and a search takes at most one ship. "
                    + "Leaves out fleet carriers unless include_carriers is true.",
                Parameters =
                [
                    ToolParameter.Text(
                        "items",
                        "Comma-separated: modules by name with an optional size, rating and mount, the vehicles Nomad, "
                            + "Rhino, Scarab and Scorpion, and at most one ship, such as \"5A Frame Shift Drive (SCO), 2F Multi-Cannon gimballed, Python Mk II\".",
                        required: true),
                    NearParameter,
                    MaxDistanceParameter,
                    MinPadParameter,
                    MaxStationDistanceParameter,
                    StationReportAgeParameter,
                    ToolParameter.Flag(
                        "surface_stations",
                        "Include surface ports and settlements. Default true."),
                    ToolParameter.Flag(
                        "include_carriers",
                        "Include fleet carriers. Default false."),
                    LimitParameter,
                    PageParameter,
                ],
                Handler = (arguments, cancellationToken) =>
                    SearchOutfittingAsync(
                        galaxy, currentSystem, currentPosition, settings, searches, Remember(history), now, gameState, arguments,
                        cancellationToken),
            },
            new ToolDefinition
            {
                Name = "find_signal",
                Exercise =
                    "Ask D47 for the nearest nav beacon. The reply names the system holding one and its distance in light years; try a Hazardous resource extraction site for a second kind.",
                Description =
                    "Find the nearest signal of a kind, such as a Hazardous RES, a nav beacon or a memorial, nearest "
                    + "first. Answers from the daily signal index and the Commander's own scans, on this machine.",
                Parameters =
                [
                    ToolParameter.Text(
                        "signal",
                        $"A kind, one of {SignalSearch.AnyRes}, {string.Join(", ", SignalKind.All.Select(kind => kind.Name))}; "
                            + "or any part of a signal's name such as \"unauthorised\", \"memorial\" or \"Natalie Fraser\".",
                        required: true),
                    NearParameter,
                    ToolParameter.Number(
                        "max_distance",
                        "How far to look, in light years. Default 100."),
                    LimitParameter,
                    PageParameter,
                    ReportAgeParameter,
                ],
                Handler = (arguments, cancellationToken) =>
                    FindSignalAsync(
                        currentSystem, currentPosition, settings, systems, signals, signalIndex, searches,
                        Remember(history), now, arguments, cancellationToken),
            },
            new ToolDefinition
            {
                Name = "list_rares",
                Exercise =
                    "Ask D47 which rare goods are near you, most profitable first. The reply names the best three "
                    + "with their prices and says how many more there are.",
                Description =
                    "List the rare goods within reach of a system, ordered by distance, name, station, distance "
                    + "from the star, supply, buy price, profit (far sell price minus buy price), total (supply "
                    + "times far sell price) or report time. Supply and prices come from the published rare index "
                    + "and are not quoted live; for one named rare use find_nearest_station.",
                Parameters =
                [
                    NearParameter,
                    ToolParameter.Number(
                        "max_distance",
                        "How far to look, in light years. Default 200."),
                    ToolParameter.OneOf(
                        "order_by",
                        "What to sort by. Default distance.",
                        RareListing.Orders),
                    ToolParameter.OneOf(
                        "order",
                        "asc or desc. Default is descending for supply, profit, total and report time, ascending otherwise.",
                        ["asc", "desc"]),
                    LimitParameter,
                    PageParameter,
                ],
                Handler = (arguments, cancellationToken) =>
                    ListRaresAsync(
                        galaxy, currentSystem, currentPosition, settings, rareIndex, searches, now, arguments,
                        cancellationToken),
            },
            new ToolDefinition
            {
                Name = "list_commodities",
                Exercise =
                    "Ask D47 what the average price of tritium is. The reply gives its galactic average, what "
                    + "stations pay and charge for it on average, and the highest sell and lowest buy prices.",
                Description =
                    "Prices of market commodities across the galaxy, in credits per tonne: one commodity by name, or "
                    + "a list to compare them. Each has Elite's galactic average, the average and highest sell price "
                    + "(what a station pays), the average and lowest buy price (what a station charges), and the "
                    + "profit between them. Names no station; for where to buy or sell use find_nearest_station, and "
                    + "for rare goods list_rares.",
                Parameters =
                [
                    ToolParameter.Text(
                        "commodity",
                        "One commodity, by name. Leave out to list them."),
                    ToolParameter.OneOf(
                        "category",
                        "Only this category. Default all.",
                        [.. CommodityListing.Categories]),
                    ToolParameter.OneOf(
                        "order_by",
                        "What to sort by. Default category, then name.",
                        CommodityListing.Orders),
                    ToolParameter.OneOf(
                        "order",
                        "asc or desc. Default is ascending for category, name, average_buy and lowest_buy, "
                            + "descending otherwise.",
                        ["asc", "desc"]),
                    LimitParameter,
                    PageParameter,
                ],
                Handler = (arguments, cancellationToken) =>
                    ListCommoditiesAsync(commodityIndex, markets, searches, now, arguments, cancellationToken),
            },
            new ToolDefinition
            {
                Name = "find_rare_run",
                Exercise =
                    "Pledged to a Power, ask D47 for a rare run. The reply names the nearest rare and up to three "
                    + "stations at least 200 light years from it in systems your Power is acquiring, with each "
                    + "system's acquisition progress.",
                Description =
                    "Plan a Powerplay rare run: for a rare good, or the nearest rares, the stations with a market at "
                    + "least min_distance light years from the rare's system, in Unoccupied systems the Power is "
                    + "acquiring, nearest first, with each system's acquisition progress.",
                Parameters =
                [
                    ToolParameter.Text(
                        "rare",
                        "One rare good by name. Without it, the nearest rares are planned."),
                    ToolParameter.Text(
                        "power",
                        "The Power acquiring the systems to sell in: \"mine\" for the Commander's pledged Power, or "
                            + $"one of {string.Join(", ", GalaxyFilters.Powers)}. Default mine."),
                    ToolParameter.Number(
                        "min_distance",
                        "How far from the rare's system to sell, at least, in light years. Default 200."),
                    ToolParameter.Text(
                        "near",
                        "Where the nearest rares are measured from. Defaults to the Commander's system."),
                    ToolParameter.Number(
                        "max_rares",
                        $"How many of the nearest rares to plan, 1 to {MostRareRuns}. Default {MostRareRuns}."),
                ],
                Handler = (arguments, cancellationToken) =>
                    FindRareRunAsync(
                        galaxy, currentSystem, currentPosition, settings, rareIndex, gameState, now, arguments,
                        cancellationToken),
            },
            new ToolDefinition
            {
                Name = "distance_between",
                Exercise =
                    "Ask D47 how far Sol is from Alpha Centauri. The reply gives the straight-line distance "
                    + "in light years. Leave out the first system to measure from where you are.",
                AlwaysLoaded = true,
                Description =
                    "The straight-line distance in light years between two star systems. "
                    + "Leave 'from' out to measure from where the Commander is now.",
                Parameters =
                [
                    ToolParameter.Text(
                        "to",
                        "The system to measure to.",
                        required: true),
                    ToolParameter.Text(
                        "from",
                        "The system to measure from. Defaults to theirs."),
                ],
                Handler = (arguments, cancellationToken) =>
                    DistanceAsync(galaxy, currentSystem, settings, heard, arguments, cancellationToken),
            },
            new ToolDefinition
            {
                Name = "describe_system",
                Exercise =
                    "Ask D47 to describe Sol. The reply gives its government, allegiance, economy, population and controlling faction, and the System page opens on the panel. Leave the name out to describe the system you are in.",
                Description =
                    "One star system's government, allegiance, economy, population, controlling faction, "
                    + "Powerplay, main star and stations, as last reported, and opens its page on the panel. "
                    + "Leave 'system' out for the one the Commander is in.",
                Parameters =
                [
                    ToolParameter.Text(
                        "system",
                        "The system to describe. Defaults to theirs."),
                ],
                Handler = (arguments, cancellationToken) =>
                    DescribeSystemAsync(
                        systems,
                        currentSystem,
                        currentAddress,
                        settings,
                        heard,
                        Visits(visits, gameState),
                        Remember(history),
                        now,
                        arguments,
                        cancellationToken),
            },
            new ToolDefinition
            {
                Name = TargetTool,
                Exercise =
                    "Target a planet you have scanned in the navigation panel and say \"tell me about my target\". "
                    + "The reply names it and gives its gravity in g, whether it is landable, its atmosphere and its "
                    + "signals, says for a landable planet whether first footfall has been made, and says which "
                    + "parts come from your own scans and which from the galaxy record.",
                AlwaysLoaded = true,
                Description =
                    "Everything known about what the Commander has targeted. A locked ship: its hull, pilot, rank, "
                    + "faction, legal status and bounty, and for a Commander's ship only that it is one. A selection in the "
                    + "navigation panel: a body's type, "
                    + "landing, first footfall, gravity, atmosphere, temperature, pressure, volcanism, terraforming, "
                    + "radius, distance, "
                    + "rings, signals, genera, stations and materials; a station's type, body, faction, government, "
                    + "economy, pads and services; or a system's description. 'No first footfall available' "
                    + "means somebody has walked there or the system is populated. Says which parts come from the "
                    + "Commander's own scans and which from the galaxy record. Answer follow-up questions about the "
                    + "target from this.",
                Parameters = [],
                Commands = [.. TargetQuestions.Select(phrase => new ToolCommandPhrase(phrase))],
                Handler = (_, cancellationToken) =>
                    TargetAsync(systems, gameStatus, gameState, Visits(visits, gameState), cancellationToken),
            },
            new ToolDefinition
            {
                Name = "system_visits",
                Exercise =
                    "Ask D47 whether you have been to a system you know you have visited. The reply gives how "
                    + "many times and the day of your last visit.",
                AlwaysLoaded = true,
                Description =
                    "Whether the Commander has been to a star system, how many times, and the day of the last "
                    + "visit, from the list of visited systems Elite keeps on this PC. Leave 'system' out for "
                    + "the one the Commander is in.",
                Parameters =
                [
                    ToolParameter.Text(
                        "system",
                        "The system to check. Defaults to theirs."),
                ],
                Handler = (arguments, cancellationToken) =>
                    SystemVisitsAsync(
                        systems,
                        currentSystem,
                        currentAddress,
                        settings,
                        heard,
                        Visits(visits, gameState),
                        arguments,
                        cancellationToken),
            },
            new ToolDefinition
            {
                Name = FindUndiscoveredTool,
                Exercise =
                    "Outside the bubble, say \"find an undiscovered system near here\". The reply names up to three "
                    + "systems with no record, each with the distance it is within, and says they are "
                    + "probably undiscovered. Say \"set a course\" and the galaxy map plots to the first.",
                Description =
                    "Up to three systems near the Commander that are probably undiscovered: numbers missing from the "
                    + "system names on the galaxy record. Where there is none, the nearest recorded systems with no "
                    + "body count, which somebody has already reported. Tell the Commander what the claim rests on.",
                Parameters = [],
                Commands = [.. FindUndiscoveredPhrases.Select(phrase => new ToolCommandPhrase(phrase))],
                Handler = (_, cancellationToken) =>
                    FindUndiscoveredAsync(
                        systems, currentPosition, currentAddress, Visits(visits, gameState), lastFound, cancellationToken),
            },
            new ToolDefinition
            {
                Name = FindStolenCargoBuyerTool,
                Exercise =
                    "Say \"where can I sell this stolen cargo\". The reply names one station with a black market and a "
                    + "pad your ship fits, its distance and how old the report is, and says the station may still refuse "
                    + "the cargo.",
                Description =
                    "The nearest station with a black market whose pads admit the Commander's ship, for selling stolen "
                    + "cargo. Leaves out fleet carriers and reports older than three days. Keep the caveats in the "
                    + "answer: a listed black market does not prove the station takes the cargo.",
                Parameters = [NearParameter],
                Commands = [.. FindStolenCargoBuyerPhrases.Select(phrase => new ToolCommandPhrase(phrase))],
                Handler = (arguments, cancellationToken) =>
                    FindStolenCargoBuyerAsync(
                        galaxy, currentSystem, currentPosition, now, gameState, lastFound, arguments, cancellationToken),
            },
            new ToolDefinition
            {
                Name = "find_nearest_station",
                Exercise =
                    "Ask D47 where to buy a Frame Shift Drive. The reply names the nearest station selling "
                    + "one and its distance.",
                AlwaysLoaded = true,
                Description =
                    "Find the nearest station selling a named module, ship or vehicle, or trading a commodity "
                    + "— cargo carried in tonnes, never an engineering material. A rare good answers "
                    + "with its one selling station and the quantity currently on offer there. For "
                    + "something that may not be for sale, use how_to_get. For a station by service "
                    + "(Vista Genomics, Universal Cartographics), use search_stations.",
                Parameters =
                [
                    ToolParameter.Text(
                        "commodity",
                        "A commodity traded there, by name. Up to five at one station as a list, each with "
                        + "optional tonnes after a colon: \"Painite: 40, Gold\"."),
                    ToolParameter.Flag(
                        "selling",
                        "Sell it rather than buy it."),
                    ToolParameter.Integer(
                        "tonnes",
                        "How many tonnes, if they said."),
                    ToolParameter.Text(
                        "module",
                        "A module to be sold there, by name — \"Frame Shift Drive\" — or an SRV or ship-launched "
                            + "vehicle: Nomad, Rhino, Scarab or Scorpion."),
                    ToolParameter.Text(
                        "ship",
                        "A ship to be sold there, by name — \"Krait Mk II\"."),
                    ModuleClassParameter,
                    ModuleRatingParameter,
                    ModuleMountParameter,
                    NearParameter,
                    MaxDistanceParameter,
                    ToolParameter.Flag(
                        "large_pad",
                        "Only stations with a large landing pad."),
                    // The commodity half's own two knobs (#157).
                    ToolParameter.Integer(
                        "max_price_age_hours",
                        "How stale a quoted price or station report may be, in hours; 0 for any age. Default 72, three days."),
                    ToolParameter.Flag(
                        "include_carriers",
                        "Also fleet carriers, whose prices are player-set and can move."),
                    LimitParameter,
                    // The four INARA has and this did not (#296).
                    MaxStationDistanceParameter,
                    ToolParameter.Integer(
                        "min_supply",
                        "Least in stock, or least demand when selling."),
                    ToolParameter.Flag(
                        "surface_stations",
                        "Also planetary ports and settlements. Default false."),
                    ToolParameter.OneOf(
                        "order_by",
                        "Nearest first, or best price first. Default price.",
                        ["distance", "price"]),
                    ToolParameter.OneOf(
                        "order",
                        "asc or desc, over the whole answer rather than the rows shown. Default is nearest "
                            + "first for distance and best price first for price: desc for a seller, asc for a buyer.",
                        ["asc", "desc"]),
                    // Carried onto the posting so a page reading the shared CommodityBoard can tell its own
                    // baked question apart from any other (#303).
                    ToolParameter.Text(
                        "tag",
                        "Internal. Leave unset."),
                ],
                Handler = (arguments, cancellationToken) =>
                    FindStationAsync(
                        galaxy, trade, currentSystem, currentPosition, currentStation, settings, board, now, clipboard, lastFound,
                        gameState, arguments, cancellationToken),
            },
            new ToolDefinition
            {
                Name = "find_body",
                Exercise =
                    "Ask D47 for the nearest Earth-like world. The reply names a body with its system and distance; ask for a body with a biological signal to check the signal filter.",
                Description =
                    "Find the nearest planets, moons or stars matching some criteria — a body type, a "
                    + "surface signal, a ring to mine, a surface material, a codex entry, volcanism, atmosphere or gravity.",
                Parameters =
                [
                    ToolParameter.Text(
                        "body_type",
                        "The kind of body, by name — \"Earth-like world\", \"Class I gas giant\"."),
                    ToolParameter.Text(
                        "signal",
                        "A signal on the body's surface: \"Biological\", \"Geological\", \"Human\", "
                            + "\"Guardian\" or \"Thargoid\"."),
                    ToolParameter.Integer(
                        "signal_count",
                        "Exactly how many of that signal — not a minimum. Omit unless they asked "
                            + "for a number."),
                    ToolParameter.Text(
                        "hotspot",
                        "A mining hotspot material in the body's rings — \"Painite\", \"Void Opal\"."),
                    ToolParameter.Integer(
                        "hotspot_count",
                        "Exactly how many overlapping hotspots — not a minimum. A triple is 3."),
                    ToolParameter.Text(
                        "ring_type",
                        "Ring composition: Icy, Rocky, Metal Rich or Metallic. Several, separated by commas, "
                            + "need a ring of each. None is a body with no rings."),
                    ToolParameter.Flag(
                        "rings_exactly",
                        "With ring_type, only bodies whose rings are of those types and no other."),
                    ToolParameter.OneOf(
                        "reserve_level",
                        "How rich the rings are.",
                        BodyCatalogue.ReserveLevels),
                    ToolParameter.Flag(
                        "landable",
                        "Only bodies that can be landed on."),
                    ToolParameter.Flag(
                        "terraformable",
                        "True for terraforming candidates, which are worth far more to map, and bodies being "
                            + "or already terraformed. False for bodies that cannot be terraformed."),
                    ToolParameter.OneOf(
                        "luminosity",
                        "A star's luminosity band.",
                        BodyCatalogue.Luminosities),
                    ToolParameter.Text(
                        "codex_entry",
                        "A species or geological feature to find, by its codex name — \"Bacterium Cerbrus\", "
                            + "\"Water Ice Fumarole\". A colour variant is searched as its species."),
                    ToolParameter.Text(
                        "region",
                        "Only bodies in this codex region, by name — \"Norma Arm\", \"Inner Orion Spur\"."),
                    ToolParameter.Text(
                        "volcanism",
                        "Volcanism by name — \"Water Geysers\", \"Minor Rocky Magma\"."),
                    ToolParameter.Text(
                        "atmosphere",
                        "Atmosphere by name — \"Thin Ammonia\", \"No atmosphere\"."),
                    ToolParameter.Flag(
                        "tidally_locked",
                        "Only tidally locked bodies."),
                    ToolParameter.Text(
                        "gravity",
                        "Surface gravity in g: \"0.5\" is up to, \"0.1-0.5\" between."),
                    ToolParameter.Text(
                        "temperature",
                        "Surface temperature in kelvin, as a range like gravity."),
                    ToolParameter.Number(
                        "max_arrival_distance",
                        "Light seconds from the arrival star, at most."),
                    ToolParameter.Text(
                        "material",
                        "A raw surface material the body carries — \"Polonium\"."),
                    .. SortParameters(GalaxySearchKind.Bodies),
                    .. GalaxyFilters.For(GalaxySearchKind.Bodies).Select(Parameter),
                    NearParameter,
                    ToolParameter.Number(
                        "max_distance",
                        "How far to look, in light years. Default 500, at most 101,000. A codex_entry search, or a "
                            + "body_type in a region, with no max_distance has no limit."),
                    LimitParameter,
                    PageParameter,
                ],
                Handler = (arguments, cancellationToken) =>
                    FindBodyAsync(
                        galaxy, currentSystem, currentPosition, settings, searches, Remember(history), now, ownScans, arguments,
                        cancellationToken),
            },
            new ToolDefinition
            {
                Name = "how_to_get",
                Exercise =
                    "Ask D47 how to get a Krait Mk II. The reply gives the method first, then the nearest "
                    + "place to buy it when buying is the method.",
                Description =
                    "How to get anything — a ship, module, suit, hand weapon, modification, material, "
                    + "ship-locker item or commodity: the method first, and the nearest place when "
                    + "buying, mining or trading is the method.",
                Parameters =
                [
                    ToolParameter.Text(
                        "item",
                        "The thing to get, by name.",
                        required: true),
                    NearParameter,
                ],
                Handler = (arguments, cancellationToken) =>
                    HowToGetAsync(galaxy, trade, currentSystem, settings, gameState, arguments, cancellationToken),
            },
            MissionStations.Definition(galaxy, currentSystem, settings, gameState),
            new ToolDefinition
            {
                Name = "get_bgs_tick",
                Exercise =
                    "Say \"when was the last tick\". The reply gives the time of the last BGS tick in UTC and "
                    + "how long ago it was.",
                Description = "When the last BGS tick was, in UTC and as how long ago.",
                Parameters = [],
                Commands = [.. BgsTickQuestions.Select(phrase => new ToolCommandPhrase(phrase))],
                Handler = (_, _) => Task.FromResult(
                    ToolResult.Ok(DescribeBgsTick(
                        bgsTick?.Invoke(),
                        now?.Invoke() ?? DateTimeOffset.UtcNow))),
            },
            new ToolDefinition
            {
                Name = SuggestHomeSystemTool,
                Exercise =
                    "Ask D47 to suggest a home system. The reply names up to three systems, each with a "
                    + "reason and its two strongest careers, and does not set the home system.",
                Description =
                    "Suggest up to three systems the Commander could make their home, each with the reason and its two "
                    + "strongest careers. Say the answer; setting the home system is the Commander's own request.",
                Parameters = [],
                Handler = (_, cancellationToken) =>
                    SuggestHomeSystemAsync(galaxy, currentSystem, settings, gameState, squadronFactions, cancellationToken),
            },
            new ToolDefinition
            {
                Name = FactionReportTool,
                Exercise =
                    "Say \"faction report\". The reply gives the squadron faction's government, allegiance, "
                    + "systems, up to three conflicts, its three weakest controlled systems, and its retreats and "
                    + "expansions.",
                Description =
                    "How a minor faction is doing: government, allegiance, systems present and controlled, conflicts, "
                    + "its lowest influence where it controls, and retreats and expansions. Defaults to the "
                    + "squadron's faction.",
                Parameters =
                [
                    ToolParameter.Text(
                        "faction",
                        "The minor faction's exact name. Defaults to the squadron's faction."),
                ],
                Commands = [.. FactionReportQuestions.Select(phrase => new ToolCommandPhrase(phrase))],
                Handler = (arguments, cancellationToken) => FactionReportAsync(
                    galaxy, gameState, squadronFactions, arguments, cancellationToken),
            },
            new ToolDefinition
            {
                Name = SetSquadronFactionTool,
                Exercise =
                    "Say \"my squadron's faction is\" followed by the name of a minor faction. The reply says "
                    + "whether the faction was stored.",
                Description =
                    "Store the minor faction the Commander says their squadron backs, after checking the galaxy "
                    + "service knows a faction by that name. The Commander's own decision.",
                Parameters =
                [
                    ToolParameter.Text(
                        "faction",
                        "The minor faction's exact name, as the Commander said it.",
                        required: true),
                ],
                Protected = true,
                RefusalExample = "my squadron's faction is Hutton Truckers",
                Handler = (arguments, cancellationToken) => SetSquadronFactionAsync(
                    galaxy, currentSystem, settings, factions, gameState, squadronFactions, arguments, cancellationToken),
            },
        ],
        Settings =
        [
            new SettingRow
            {
                Key = EddnKey,
                Exercise =
                    "Open Settings › Providers › Outside sources, group Sharing, and turn Share with EDDN on (it is "
                    + "off by default; it is a protected setting, so the model cannot change it and the Commander sets "
                    + "it by hand). In the game, dock at a station and open its market, then check an EDDN listener or "
                    + "a market site that reads EDDN for your prices. Jumping to a system and scanning also send data. "
                    + "With the row off nothing is sent. Needs a network connection and a running game; leave it off if"
                    + " another program already sends your data to EDDN.",
                Label = "Share with EDDN",
                Help =
                    "Sends the market prices your game shows you to EDDN, the relay the galaxy sites read, so "
                    + "other Commanders' searches see them. The modules a station sells are sent when "
                    + "you open its outfitting. The system you jump to, the station you dock at and what you scan "
                    + "are sent with the system's position, and nothing of your own state: no fines, fuel, "
                    + "reputation or position on a planet. "
                    + "The signals and body counts your scanner finds are sent too, as are codex discoveries, settlements "
                    + "you approach, nav beacon scans and routes you plot; a route is where you intend to go. Your Commander name is not sent; a random number "
                    + "made on this PC for your Commander stands in for it. If another program already sends "
                    + "your game data to EDDN, leave this off: sending it twice adds nothing. Off by default; "
                    + "see [Privacy](privacy).",
                Kind = SettingKind.Toggle,
                DefaultDisplay = "off",
                Protected = true,
                DocsAnchor = "eddn",
                Binding = SettingBinding.Toggle(
                    s => s.Contribution.Eddn,
                    (s, on) => s with { Contribution = s.Contribution with { Eddn = on } }),
            },
        ],
        Display = new CapabilityDisplay { PanelTitle = "Galaxy search", Order = 47 },
    };

    public const string TargetTool = "get_target";

    private static readonly string[] TargetQuestions = ["what have i targeted", "tell me about my target", "what is my target"];

    private static async Task<ToolResult> TargetAsync(
        IStarSystemService? systems,
        Func<Journal.GameStatus>? gameStatus,
        Func<Journal.CommanderGameState?>? gameState,
        Func<long, Journal.VisitLookup> visits,
        CancellationToken cancellationToken)
    {
        var ship = gameState?.Invoke()?.Target;

        if (gameStatus?.Invoke().Destination is not { } destination)
        {
            return ToolResult.Ok(TargetAnswer.WithShip(ship, null));
        }

        StarSystemProfile? record = null;
        var unavailable = systems is null ? Unavailable : null;

        if (systems is not null)
        {
            try
            {
                record = await systems.ProfileAsync(destination.System, cancellationToken).ConfigureAwait(false);
            }
            catch (GalaxyUnavailableException ex)
            {
                unavailable = ex.Message;
            }
        }

        var state = gameState?.Invoke();
        var target = NavTarget.Resolve(
            destination,
            state?.Scans ?? Journal.BodyScans.Empty,
            state?.Bodies ?? Journal.BodySignals.Empty,
            record);

        var navigation = target is NavTarget.StarSystem system
            ? await SystemAnswerAsync(system.Record, visits, cancellationToken).ConfigureAwait(false)
            : TargetAnswer.Describe(target, unavailable);

        return ToolResult.Ok(TargetAnswer.WithShip(
            ship,
            navigation == TargetAnswer.NothingTargeted ? null : navigation));
    }

    public const string SetSquadronFactionTool = "set_squadron_faction";

    public const string FactionReportTool = "get_faction_report";

    private static readonly string[] FactionReportQuestions = ["how is my squadron's faction doing", "faction report"];

    private static async Task<ToolResult> FactionReportAsync(
        IGalaxyService? galaxy,
        Func<Journal.CommanderGameState?>? gameState,
        SquadronFactions? squadronFactions,
        ToolArguments arguments,
        CancellationToken cancellationToken)
    {
        var state = gameState?.Invoke();
        var faction = arguments.TryGetString("faction", out var named) && !string.IsNullOrWhiteSpace(named)
            ? named.Trim()
            : Journal.SquadronFactionResolver.Resolve(state, squadronFactions);

        if (faction is null)
        {
            return ToolResult.Ok(
                "D47 doesn't know your squadron's faction yet. Name one, or say 'my squadron's faction is' and its name.");
        }

        if (galaxy is null)
        {
            return ToolResult.Error(Unavailable);
        }

        try
        {
            var report = await galaxy.FactionAsync(faction, cancellationToken).ConfigureAwait(false);

            return ToolResult.Ok(FactionReportAnswer.Describe(report, state?.Standings ?? Journal.SystemStandings.Empty));
        }
        catch (GalaxyUnavailableException ex)
        {
            return ToolResult.Error(ex.Message);
        }
    }

    public const string SuggestHomeSystemTool = "suggest_home_system";

    /// <summary>Sending market prices to EDDN.</summary>
    public const string EddnKey = "contribution.eddn";

    private static readonly ToolParameter LimitParameter =
        ToolParameter.Integer("limit", "How many to return, 1 to 100. Default 25.");
    private static readonly ToolParameter PageParameter =
        ToolParameter.Integer(
            "page",
            "Which page of results, from 1; each page holds limit results. Ask for page 2 and on only to continue "
                + "the search just answered.");
    private static readonly ToolParameter NearParameter =
        ToolParameter.Text("near", "Search out from this system. Defaults to theirs.");
    private static readonly ToolParameter MaxDistanceParameter =
        ToolParameter.Number("max_distance", "How far to look, in light years. Default 500.");
    private static readonly ToolParameter MinPadParameter =
        ToolParameter.OneOf("min_pad", "Large, or Medium for at least one medium pad.", StationQuery.MinPads);
    private static readonly ToolParameter MaxStationDistanceParameter =
        ToolParameter.Number("max_station_distance", "Furthest from the star, in light seconds.");
    private static readonly ToolParameter ModuleClassParameter =
        ToolParameter.OneOf("module_class", "Module size, 0 to 8.", OutfittingCatalogue.Classes);
    private static readonly ToolParameter ModuleRatingParameter =
        ToolParameter.OneOf("module_rating", "Module rating, A to I.", OutfittingCatalogue.Ratings);
    private static readonly ToolParameter ModuleMountParameter =
        ToolParameter.OneOf("module_mount", "A weapon mount.", OutfittingItem.MountNames);

    private static readonly string[] BgsTickQuestions =
    [
        "when was the tick", "when was the last tick", "when was the bgs tick", "when did the bgs tick",
        "has the bgs ticked", "bgs tick",
    ];

    /// <summary>The answer to a question about the last BGS tick; in-game time is UTC.</summary>
    internal static string DescribeBgsTick(DateTimeOffset? last, DateTimeOffset now)
    {
        if (last is not { } tick)
        {
            return "I haven't read the tick time yet.";
        }

        var age = now - tick;
        var minutes = (long)Math.Max(0, Math.Floor(age.TotalMinutes));
        var ago = minutes < 60
            ? minutes == 0 ? "less than a minute ago" : $"{Plural(minutes, "minute")} ago"
            : $"{Plural(minutes / 60, "hour")} ago";

        return $"The last BGS tick was at {tick.UtcDateTime.ToString("HH:mm", CultureInfo.InvariantCulture)} UTC on "
               + $"{tick.UtcDateTime.ToString("d MMMM", CultureInfo.InvariantCulture)}, {ago}.";

        static string Plural(long count, string unit) =>
            count == 1 ? $"1 {unit}" : $"{count.ToString(CultureInfo.InvariantCulture)} {unit}s";
    }

    /// <summary>The <c>order_by</c> and <c>order</c> parameters of a search of <paramref name="kind"/>.</summary>
    private static IEnumerable<ToolParameter> SortParameters(GalaxySearchKind kind) =>
    [
        ToolParameter.OneOf(
            "order_by",
            kind == GalaxySearchKind.Bodies
                ? "What to sort by. Default distance, nearest first. \"material\" keeps the richest in the "
                  + $"material among the {BodyQuery.RichestOf} nearest carrying it, and needs material."
                : "What to sort by across the whole search, not only the rows shown. Default distance, "
                  + "nearest first.",
            [.. SearchSorts.For(kind).Select(field => field.Name)]),
        ToolParameter.OneOf(
            "order",
            "asc or desc. Default is the usual direction for order_by: desc for "
                + $"{string.Join(", ", SearchSorts.For(kind).Where(field => field.FirstDescending).Select(field => field.Name))}"
                + ", asc for the rest.",
            ["asc", "desc"]),
    ];

    /// <summary>A filter as a tool parameter.</summary>
    private static ToolParameter Parameter(GalaxyFilter filter)
    {
        var description = filter.Several
            ? $"{filter.Description} One or more, comma-separated: {string.Join(", ", filter.Choices)}."
            : filter.Description;
        return filter.Kind == GalaxyFilterKind.Flag
            ? ToolParameter.Flag(filter.Name, description)
            : ToolParameter.OneOf(
                filter.Name,
                description,
                filter.Kind == GalaxyFilterKind.Choice && !filter.Several ? filter.Choices : []);
    }

    private static async Task<ToolResult> SuggestHomeSystemAsync(
        IGalaxyService? galaxy,
        Func<string?> currentSystem,
        Configuration.SettingsService settings,
        Func<Journal.CommanderGameState?>? gameState,
        SquadronFactions? squadronFactions,
        CancellationToken cancellationToken)
    {
        if (galaxy is null)
        {
            return ToolResult.Error(
                "Suggesting a home system needs galaxy search, which is not available.");
        }

        if (currentSystem() is not { Length: > 0 } here)
        {
            return ToolResult.Error("I don't know where the Commander is right now, so I can't search around them.");
        }

        var state = gameState?.Invoke();
        var rating = settings.Current.CareerRatings;
        var power = state?.Pledge.Power is { Length: > 0 } pledged && PowerCapitals.TryGet(pledged, out _) ? pledged : null;
        var member = state?.Squadron.IsMember == true;
        var faction = member && state is not null
            ? Journal.SquadronFactionResolver.Resolve(state.SquadronFactions, state.Squadron, squadronFactions?.For(state.Identity.FrontierId, state.Squadron))
            : null;
        var claims = state?.Colonisation.Claims ?? [];

        var request = new HomeSystemRequest
        {
            CurrentSystem = here,
            Weights = Stories.CareerWeights.From(
                new Dictionary<Stories.Career, int>
                {
                    [Stories.Career.Combat] = rating.Combat,
                    [Stories.Career.Trading] = rating.Trading,
                    [Stories.Career.Mining] = rating.Mining,
                    [Stories.Career.Exploration] = rating.Exploration,
                    [Stories.Career.Exobiology] = rating.Exobiology,
                    [Stories.Career.Passengers] = rating.Passengers,
                    [Stories.Career.SearchAndRescue] = rating.SearchAndRescue,
                    [Stories.Career.Crime] = rating.Crime,
                },
                state?.Statistics ?? Journal.CareerStatistics.Empty),
            Claims = claims,
            Power = power,
            SquadronFaction = faction,
        };

        try
        {
            var suggestions = await new HomeSystemGatherer(galaxy).SuggestAsync(request, cancellationToken).ConfigureAwait(false);

            var architect = claims.Any(claim => claim.BeaconDeployedAt is not null);
            var skipped = member && string.IsNullOrWhiteSpace(faction) && !architect;

            var said = new StringBuilder();
            said.Append(CultureInfo.InvariantCulture, $"Case: {(architect ? "architect" : (faction, power) switch
            {
                ({ }, { }) => "squadron and power",
                ({ }, null) => "squadron",
                (null, { }) => "power",
                _ => "interests",
            })}. ");

            if (skipped)
            {
                said.Append("The squadron case was skipped because no minor faction is stored for the squadron; ask the Commander for it. ");
            }

            if (suggestions.Count == 0)
            {
                said.Append("No system qualified.");
                return ToolResult.Ok(said.ToString().TrimEnd());
            }

            foreach (var suggestion in suggestions)
            {
                said.Append(CultureInfo.InvariantCulture, $"{suggestion.Name} ({ReasonText(suggestion.Reason)}");

                foreach (var strength in suggestion.Strengths)
                {
                    said.Append(CultureInfo.InvariantCulture, $"; {strength.Career}: {strength.Feature}");
                }

                said.Append("). ");
            }

            return ToolResult.Ok(said.ToString().TrimEnd());
        }
        catch (GalaxyUnavailableException ex)
        {
            return ToolResult.Error(ex.Message);
        }
    }

    private static string ReasonText(HomeSystemReason reason) => reason switch
    {
        HomeSystemReason.Architect => "claimed by the Commander",
        HomeSystemReason.SquadronAndPower => "squadron and power",
        HomeSystemReason.Squadron => "squadron",
        HomeSystemReason.Power => "pledged power",
        _ => "suits their interests",
    };

    private static async Task<ToolResult> SetSquadronFactionAsync(
        IGalaxyService? galaxy,
        Func<string?> currentSystem,
        Configuration.SettingsService settings,
        Func<IReadOnlyCollection<string>>? factions,
        Func<Journal.CommanderGameState?>? gameState,
        SquadronFactions? store,
        ToolArguments arguments,
        CancellationToken cancellationToken)
    {
        if (store is null || gameState?.Invoke() is not { } state)
        {
            return ToolResult.Error("I can't keep a squadron faction here.");
        }

        if (state.Identity.FrontierId is not { Length: > 0 } frontierId)
        {
            return ToolResult.Error("Nobody is flying, so there is no Commander to keep a squadron faction for.");
        }

        if (!state.Squadron.IsMember)
        {
            return ToolResult.Error("You are not in a squadron, so there is no squadron faction to keep.");
        }

        if (!arguments.TryGetString("faction", out var said) || string.IsNullOrWhiteSpace(said))
        {
            return ToolResult.Error("Which minor faction is it?");
        }

        if (galaxy is null)
        {
            return ToolResult.Error(
                "Checking a faction name needs galaxy search, which is not available.");
        }

        var given = said.Trim();
        var spelled = factions?.Invoke() is { } met && Catalogue.Match([.. met], given) is { } known ? known : given;

        if (!GalaxyQuery.TryParse(
                currentSystem(),
                new Dictionary<string, string>(StringComparer.Ordinal) { ["faction"] = spelled },
                1,
                out var query,
                out var failure))
        {
            return ToolResult.Error(failure);
        }

        try
        {
            var result = await galaxy.SearchAsync(query, cancellationToken).ConfigureAwait(false);

            if (result.Systems.Count == 0)
            {
                return ToolResult.Error($"I found no minor faction called {given}, so I have not stored it.");
            }

            var exact = result.Systems
                .SelectMany(system => system.Factions)
                .Select(faction => faction.Name)
                .FirstOrDefault(name => string.Equals(name, spelled, StringComparison.OrdinalIgnoreCase))
                ?? spelled;

            if (!store.Set(frontierId, state.Squadron, exact))
            {
                return ToolResult.Error("I couldn't save that squadron faction.");
            }

            return state.SquadronFactions.For(state.Squadron.Key) is { } sighted
                ? ToolResult.Ok($"Elite names {sighted} as your squadron's faction, so D47 uses that.")
                : ToolResult.Ok($"Your squadron's minor faction is {exact}.");
        }
        catch (GalaxyUnavailableException ex)
        {
            return ToolResult.Error(ex.Message);
        }
    }

    private static async Task<ToolResult> CourseToQuickSearchAsync(
        IGalaxyService? galaxy,
        Func<string?> currentSystem,
        Func<Journal.StarPosition?>? currentPosition,
        Configuration.SettingsService settings,
        Func<IReadOnlyCollection<string>>? factions,
        GalaxySearchBoard? searches,
        Action<SearchHistoryEntry>? remember,
        Func<DateTimeOffset>? now,
        Func<Journal.CommanderGameState?>? gameState,
        Conversation.LastFoundSystem? lastFound,
        NavigationSurface? navigation,
        ToolArguments arguments,
        CancellationToken cancellationToken)
    {
        if (!arguments.TryGetString("search", out var name)
            || QuickSearches.All.FirstOrDefault(
                quick => string.Equals(quick.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase)) is not { } quick)
        {
            return ToolResult.Error("No quick search was named.");
        }

        if (navigation is null)
        {
            return ToolResult.Error("Plotting is not available here.");
        }

        var found = lastFound ?? new Conversation.LastFoundSystem();
        found.Remember(null);

        var search = new ToolArguments(new Dictionary<string, string>(quick.Arguments, StringComparer.Ordinal));

        var searched = quick.Tool == "search_stations"
            ? await SearchStationsAsync(
                galaxy, currentSystem, currentPosition, settings, factions, searches, remember, now, gameState, found, search, cancellationToken)
                .ConfigureAwait(false)
            : await SearchAsync(
                galaxy, currentSystem, currentPosition, settings, factions, searches, remember, now, gameState, found, search, cancellationToken)
                .ConfigureAwait(false);

        if (searched.IsError)
        {
            return searched;
        }

        if (found.System is not { Length: > 0 } system)
        {
            return ToolResult.Ok($"Nothing was found for {quick.Name}, so I have plotted nothing.");
        }

        navigation.Actions.Acknowledge(
            found.Station is { Length: > 0 } station
                ? $"Closest {quick.Name} is {station} in {system}."
                : $"Closest {quick.Name} is {system}.");

        var plotted = await NavigationCapability
            .Plot(
                new ToolArguments(new Dictionary<string, string>(StringComparer.Ordinal) { ["system"] = system }),
                navigation,
                cancellationToken)
            .ConfigureAwait(false);

        return plotted.IsError ? plotted : ToolResult.Relay(plotted.Content);
    }

    /// <summary>
    /// The Commander's journal position when <c>near</c> is empty or their own system, so a system Spansh has
    /// no record of can still be searched from; null when it names another system or the position is unknown.
    /// </summary>
    private static Journal.StarPosition? OwnPosition(
        ToolArguments arguments,
        Func<string?> currentSystem,
        Func<Journal.StarPosition?>? currentPosition)
    {
        var asked = arguments.Text("near");

        return string.IsNullOrWhiteSpace(asked)
               || (currentSystem() is { } here && asked.Trim().Equals(here, StringComparison.OrdinalIgnoreCase))
            ? currentPosition?.Invoke()
            : null;
    }

    /// <summary>What the model reads after a search for Stronghold systems.</summary>
    private const string StrongholdsWithoutCarriers =
        " A Stronghold does not always have a Stronghold Carrier; search_stations finds them.";

    private static async Task<ToolResult> SearchAsync(
        IGalaxyService? galaxy,
        Func<string?> currentSystem,
        Func<Journal.StarPosition?>? currentPosition,
        Configuration.SettingsService settings,
        Func<IReadOnlyCollection<string>>? factions,
        GalaxySearchBoard? searches,
        Action<SearchHistoryEntry>? remember,
        Func<DateTimeOffset>? now,
        Func<Journal.CommanderGameState?>? gameState,
        Conversation.LastFoundSystem? lastFound,
        ToolArguments arguments,
        CancellationToken cancellationToken)
    {
        if (galaxy is null)
        {
            return ToolResult.Error(Unavailable);
        }

        IReadOnlyList<string> known = factions?.Invoke() is { } met ? [.. met] : [];
        var (requested, corrected, unknown) =
            ReadFilters(GalaxyFilters.For(GalaxySearchKind.Systems), arguments, known);

        if (ResolveMine(requested, gameState) is { } unpledged)
        {
            return ToolResult.Error(unpledged);
        }

        var near = arguments.Text("near") ?? currentSystem();

        if (!arguments.TryGetInt32("limit", out var limit))
        {
            limit = DefaultLimit;
        }

        if (ReportAge(arguments, "max_report_age_hours", out var reportAge) is { } badAge)
        {
            return ToolResult.Error(badAge);
        }

        if (!GalaxyQuery.TryParse(
                near, requested, limit, out var query, out var failure, Text(arguments, "order_by"), Text(arguments, "order")))
        {
            return ToolResult.Error(failure);
        }

        query = query with { MaxReportAgeHours = reportAge, Page = PageAsked(arguments) };

        var from = OwnPosition(arguments, currentSystem, currentPosition);

        if (from is { } point)
        {
            query = query with { ReferenceSystem = null, ReferencePosition = point };
        }

        try
        {
            var result = await galaxy.SearchAsync(query, cancellationToken).ConfigureAwait(false);

            if (from is not null)
            {
                result = result with { Reference = result.Reference ?? near };
            }

            if (query.Page == 1 && query.Sort?.Words is null)
            {
                lastFound?.Remember(result.Systems.Count > 0 ? result.Systems[0].Name : null);
            }

            var notes = FactionNotes(corrected, result.Systems.Count == 0 ? unknown : [], known);
            var said = notes + Describe(result, query) + ReportAgeSaid(reportAge);

            var posting = new GalaxySearchPosting(
                GalaxySearchKind.Systems,
                SearchArguments(arguments),
                result.Reference,
                result,
                said,
                now?.Invoke() ?? DateTimeOffset.UtcNow) { Notes = notes.TrimEnd(), Pages = query.Page, More = result.More };

            Answered(searches, remember, "search_systems", posting);

            var strongholds = query.Criteria.Any(criterion =>
                criterion.Filter.Name == "power_state"
                && criterion.Choices.Contains(StrongholdCarrier.PowerState, StringComparer.OrdinalIgnoreCase));

            return (strongholds ? ToolResult.Ok(said + StrongholdsWithoutCarriers, said) : ToolResult.Ok(said)) with { Page = PageRef.Search(GalaxySearchKind.Systems) };
        }
        catch (GalaxyUnavailableException ex)
        {
            return ToolResult.Error(ex.Message);
        }
    }

    /// <summary>
    /// The vocabulary filters among <paramref name="arguments"/>, with each faction name corrected against
    /// <paramref name="known"/> where it matches one.
    /// </summary>
    /// <summary>Replaces acquiring_power "mine" with the pledged Power; returns the refusal when there is none.</summary>
    private static string? ResolveMine(Dictionary<string, string> requested, Func<Journal.CommanderGameState?>? gameState)
    {
        if (!requested.TryGetValue("acquiring_power", out var asked)
            || !string.Equals(asked.Trim(), "mine", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (gameState?.Invoke()?.Pledge is { IsPledged: true, Power: { Length: > 0 } power })
        {
            requested["acquiring_power"] = power;
            return null;
        }

        return "The Commander isn't pledged to a Power, so there is no Power of theirs to look for. Name one instead.";
    }

    private static (Dictionary<string, string> Requested, List<string> Corrected, List<string> Unknown) ReadFilters(
        IEnumerable<GalaxyFilter> filters,
        ToolArguments arguments,
        IReadOnlyList<string> known)
    {
        var requested = new Dictionary<string, string>(StringComparer.Ordinal);
        var corrected = new List<string>();
        var unknown = new List<string>();

        foreach (var filter in filters)
        {
            if (!arguments.TryGetString(filter.Name, out var value) || string.IsNullOrWhiteSpace(value))
            {
                continue;
            }

            if (filter.Kind == GalaxyFilterKind.Name)
            {
                var given = value.Trim();

                if (Catalogue.Match(known, given) is { } spelled)
                {
                    if (!string.Equals(spelled, given, StringComparison.Ordinal))
                    {
                        corrected.Add(spelled);
                    }

                    value = spelled;
                }
                else
                {
                    unknown.Add(given);
                }
            }

            requested[filter.Name] = value;
        }

        return (requested, corrected, unknown);
    }

    private static async Task<ToolResult> SearchStationsAsync(
        IGalaxyService? galaxy,
        Func<string?> currentSystem,
        Func<Journal.StarPosition?>? currentPosition,
        Configuration.SettingsService settings,
        Func<IReadOnlyCollection<string>>? factions,
        GalaxySearchBoard? searches,
        Action<SearchHistoryEntry>? remember,
        Func<DateTimeOffset>? now,
        Func<Journal.CommanderGameState?>? gameState,
        Conversation.LastFoundSystem? lastFound,
        ToolArguments arguments,
        CancellationToken cancellationToken)
    {
        if (galaxy is null)
        {
            return ToolResult.Error(Unavailable);
        }

        IReadOnlyList<string> known = factions?.Invoke() is { } met ? [.. met] : [];
        var (requested, corrected, unknown) =
            ReadFilters(GalaxyFilters.For(GalaxySearchKind.Stations), arguments, known);

        if (ResolveMine(requested, gameState) is { } unpledged)
        {
            return ToolResult.Error(unpledged);
        }

        var near = arguments.Text("near") ?? currentSystem();

        if (string.IsNullOrWhiteSpace(near))
        {
            return ToolResult.Error(
                "I don't know where the Commander is right now, so I need a system to search out from.");
        }

        var limit = Limit(arguments, out var askedLimit);

        var search = new StationSearch
        {
            ReferenceSystem = near,
            MinDistance = arguments.TryGetDouble("min_distance", out var minDistance) ? minDistance : null,
            MaxDistance = arguments.TryGetDouble("max_distance", out var maxDistance) ? maxDistance : null,
            Size = limit,
            StationTypes = Text(arguments, "station_type"),
            MinPad = Text(arguments, "min_pad"),
            MaxStationDistance =
                arguments.TryGetDouble("max_station_distance", out var furthest) ? furthest : null,
            OrderBy = Text(arguments, "order_by"),
            Order = Text(arguments, "order"),
            Services = Text(arguments, "services"),
            MaterialTrader = Text(arguments, "material_trader"),
            TechnologyBroker = Text(arguments, "technology_broker"),
            Module = Text(arguments, "module"),
            ModuleClass = Text(arguments, "module_class"),
            ModuleRating = Text(arguments, "module_rating"),
            ModuleMount = Text(arguments, "module_mount"),
            Ship = Text(arguments, "ship"),
            Filters = requested,
        };

        if (ReportAge(arguments, "max_report_age_hours", out var reportAge, DefaultPriceAgeHours) is { } badAge)
        {
            return ToolResult.Error(badAge);
        }

        if (!StationQuery.TryParse(search, out var query, out var failure))
        {
            return ToolResult.Error(failure);
        }

        query = query with { MaxReportAgeHours = reportAge, Page = PageAsked(arguments) };

        var from = OwnPosition(arguments, currentSystem, currentPosition);

        if (from is { } point)
        {
            query = query with { ReferenceSystem = null, ReferencePosition = point };
        }

        try
        {
            var result = await galaxy.FindStationsAsync(query, cancellationToken).ConfigureAwait(false);

            if (from is not null)
            {
                result = result with { Reference = result.Reference ?? near };
            }

            if (query.Page == 1 && query.Sort?.Words is null)
            {
                lastFound?.Remember(
                    result.Stations.Count > 0 ? result.Stations[0].SystemName : null,
                    result.Stations.Count > 0 ? result.Stations[0].Name : null);
            }

            var docking = result.Stations.Count > 0 ? result.Docking : null;

            var said = FactionNotes(corrected, result.Stations.Count == 0 ? unknown : [], known)
                       + DescribeStations(result, query)
                       + LeftOutSaid(result.LeftOut, result.Pledged)
                       + StockLeftOutSaid(result.StockLeftOut, query.Ship)
                       + LimitRefused(askedLimit)
                       + ReportAgeSaid(reportAge)
                       + (docking is null ? string.Empty : $" {docking}");

            var posting = new GalaxySearchPosting(
                GalaxySearchKind.Stations,
                SearchArguments(arguments),
                result.Reference,
                result,
                said,
                now?.Invoke() ?? DateTimeOffset.UtcNow) { Notes = docking ?? string.Empty, Pages = query.Page, More = result.More };

            Answered(searches, remember, "search_stations", posting);

            return ToolResult.Ok(said) with { Page = PageRef.Search(GalaxySearchKind.Stations) };
        }
        catch (GalaxyUnavailableException ex)
        {
            return ToolResult.Error(ex.Message);
        }

        static string? Text(ToolArguments arguments, string name) =>
            arguments.TryGetString(name, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;
    }

    private static async Task<ToolResult> SearchOutfittingAsync(
        IGalaxyService? galaxy,
        Func<string?> currentSystem,
        Func<Journal.StarPosition?>? currentPosition,
        Configuration.SettingsService settings,
        GalaxySearchBoard? searches,
        Action<SearchHistoryEntry>? remember,
        Func<DateTimeOffset>? now,
        Func<Journal.CommanderGameState?>? gameState,
        ToolArguments arguments,
        CancellationToken cancellationToken)
    {
        if (galaxy is null)
        {
            return ToolResult.Error(Unavailable);
        }

        var near = arguments.Text("near") ?? currentSystem();

        if (string.IsNullOrWhiteSpace(near))
        {
            return ToolResult.Error(
                "I don't know where the Commander is right now, so I need a system to search out from.");
        }

        var limit = Limit(arguments, out var askedLimit);

        var search = new OutfittingSearch
        {
            ReferenceSystem = near,
            MaxDistance = arguments.TryGetDouble("max_distance", out var maxDistance) ? maxDistance : null,
            Size = limit,
            Items = arguments.TryGetString("items", out var items) ? items : null,
            MinPad = arguments.Text("min_pad"),
            MaxStationDistance =
                arguments.TryGetDouble("max_station_distance", out var furthest) ? furthest : null,
            SurfaceStations = !arguments.TryGetBoolean("surface_stations", out var surface) || surface,
            IncludeCarriers = arguments.TryGetBoolean("include_carriers", out var carriers) && carriers,
        };

        if (ReportAge(arguments, "max_report_age_hours", out var reportAge, DefaultPriceAgeHours) is { } badAge)
        {
            return ToolResult.Error(badAge);
        }

        if (!StationQuery.TryParse(search, out var query, out var failure))
        {
            return ToolResult.Error(failure);
        }

        query = query with { MaxReportAgeHours = reportAge, Page = PageAsked(arguments) };

        var from = OwnPosition(arguments, currentSystem, currentPosition);

        if (from is { } point)
        {
            query = query with { ReferenceSystem = null, ReferencePosition = point };
        }

        try
        {
            var result = await galaxy.FindStationsAsync(query, cancellationToken).ConfigureAwait(false);

            if (from is not null)
            {
                result = result with { Reference = result.Reference ?? near };
            }

            var said = Describe(result, query, gameState?.Invoke()?.Ranks) + LeftOutSaid(result.LeftOut, result.Pledged) + StockLeftOutSaid(result.StockLeftOut, query.Ship) + LimitRefused(askedLimit)
                       + ReportAgeSaid(reportAge);

            var posting = new GalaxySearchPosting(
                GalaxySearchKind.Outfitting,
                SearchArguments(arguments),
                result.Reference,
                result,
                said,
                now?.Invoke() ?? DateTimeOffset.UtcNow) { Pages = query.Page, More = result.More };

            Answered(searches, remember, "search_outfitting", posting);

            return ToolResult.Ok(said) with { Page = PageRef.Search(GalaxySearchKind.Outfitting) };
        }
        catch (GalaxyUnavailableException ex)
        {
            return ToolResult.Error(ex.Message);
        }
    }

    /// <summary>
    /// What a faction filter was read as, and, when nothing matched, that an unmatched name may be misspelled.
    /// An empty result for an unmatched name says nothing about whether the faction is present.
    /// </summary>
    private static string FactionNotes(
        IReadOnlyList<string> corrected,
        IReadOnlyList<string> unmatched,
        IReadOnlyList<string> known)
    {
        var notes = new StringBuilder();

        foreach (var name in corrected)
        {
            notes.Append($"Read as {name}. ");
        }

        foreach (var name in unmatched)
        {
            notes.Append(
                $"'{name}' may be misspelled: faction names must match exactly, and your journals hold no "
                + "faction by that name.");

            if (Catalogue.Near(known, name) is { Count: > 0 } near)
            {
                notes.Append($" Did you mean {string.Join(", ", near)}?");
            }

            notes.Append(' ');
        }

        return notes.ToString();
    }

    /// <summary>A name that will not resolve now asks rather than shrugging (#134).</summary>
    private static ToolResult CouldNotFind(
        SpokenNamesSurface? heard,
        string from,
        string to,
        string current)
    {
        // Where the Commander is standing was written by Elite, not said by anybody.
        if (!string.Equals(from, current, StringComparison.OrdinalIgnoreCase)
            && heard?.Names() is { IsKnown: true } catalogue
            && !catalogue.Knows(to)
            && catalogue.Knows(from))
        {
            return ToolResult.Error(Ask(heard, from));
        }

        return heard is null
            ? ToolResult.Error($"I couldn't find one of those systems — '{from}' or '{to}'.")
            : ToolResult.Error(Ask(heard, to));

        static string Ask(SpokenNamesSurface heard, string spoken)
        {
            var near = heard.Names().Near(spoken);

            return MishearingWatch.Ask("system", spoken, near, heard.Watch.Rejected(spoken, near.Count > 0));
        }
    }

    private static async Task<ToolResult> DistanceAsync(
        IGalaxyService? galaxy,
        Func<string?> currentSystem,
        Configuration.SettingsService settings,
        SpokenNamesSurface? heard,
        ToolArguments arguments,
        CancellationToken cancellationToken)
    {
        if (galaxy is null)
        {
            return ToolResult.Error(Unavailable);
        }

        if (!arguments.TryGetString("to", out var to) || string.IsNullOrWhiteSpace(to))
        {
            return ToolResult.Error("No destination system was named.");
        }

        var from = arguments.Text("from") ?? currentSystem();

        if (string.IsNullOrWhiteSpace(from))
        {
            return ToolResult.Error(
                "I don't know where the Commander is right now, so I need the system to measure from.");
        }

        try
        {
            var distance = await galaxy.DistanceAsync(from, to, cancellationToken).ConfigureAwait(false);

            if (distance is null)
            {
                return CouldNotFind(heard, from, to, currentSystem() ?? string.Empty);
            }

            // **The correction is the retry, and this is where it is noticed** (#134).
            heard?.Confirm(to);

            return ToolResult.Ok(
                $"{to} is {distance.Value.ToString("N2", CultureInfo.InvariantCulture)} light years from {from}.");
        }
        catch (GalaxyUnavailableException ex)
        {
            return ToolResult.Error(ex.Message);
        }
    }

    private static Func<long, Journal.VisitLookup> Visits(
        Journal.VisitedStarsBook? visits,
        Func<Journal.CommanderGameState?>? gameState) =>
        address => visits?.Find(gameState?.Invoke()?.Identity.FrontierId, address)
                   ?? new Journal.VisitLookup(Journal.VisitState.Unreadable);

    private static async Task<ToolResult> SystemVisitsAsync(
        IStarSystemService? systems,
        Func<string?> currentSystem,
        Func<long?>? currentAddress,
        Configuration.SettingsService settings,
        SpokenNamesSurface? heard,
        Func<long, Journal.VisitLookup> visits,
        ToolArguments arguments,
        CancellationToken cancellationToken)
    {
        var named = arguments.Text("system")?.Trim();
        var here = currentSystem();

        long address;
        string name;

        if (named is null || string.Equals(named, here, StringComparison.OrdinalIgnoreCase))
        {
            if (currentAddress?.Invoke() is not { } current)
            {
                return ToolResult.Error(
                    "I don't know where the Commander is right now, so I need a system to check.");
            }

            address = current;
            name = here ?? current.ToString(CultureInfo.InvariantCulture);
        }
        else if (systems is null)
        {
            return ToolResult.Error(
                "Galaxy lookups are not available, so I can only check the system the Commander is in"
                + (here is null ? "." : $", {here}."));
        }
        else
        {
            try
            {
                var matches = await systems.MatchNamesAsync(named, cancellationToken).ConfigureAwait(false);
                var exact = matches.FirstOrDefault(
                    match => string.Equals(match.Name, named, StringComparison.OrdinalIgnoreCase));

                if (exact is null)
                {
                    return ToolResult.Error(
                        matches.Count == 0
                            ? $"No system is named {named}."
                            : $"No system is named exactly {named}. Close names: "
                              + $"{string.Join(", ", matches.Take(CloseSystemNames).Select(match => match.Name))}.");
                }

                address = exact.SystemAddress;
                name = exact.Name;
                heard?.Confirm(name);
            }
            catch (GalaxyUnavailableException ex)
            {
                return ToolResult.Error(ex.Message);
            }
        }

        var lookup = await Task.Run(() => visits(address), cancellationToken).ConfigureAwait(false);

        return lookup.State switch
        {
            Journal.VisitState.Visited => ToolResult.Ok($"Yes. The Commander has been to {name} {VisitSentence(lookup.Visits)}"),
            Journal.VisitState.NotListed => ToolResult.Ok(
                $"Elite's list of visited systems on this PC has no record of a visit to {name}. "
                + "That is not proof the Commander has never been there."),
            _ => ToolResult.Error("I can't read Elite's list of visited systems for this Commander on this PC."),
        };
    }

    public const string FindUndiscoveredTool = "find_undiscovered_system";

    private static readonly string[] FindUndiscoveredPhrases =
    [
        "find an undiscovered system", "find an undiscovered system near here", "find me an undiscovered system",
    ];

    private static async Task<ToolResult> FindUndiscoveredAsync(
        IStarSystemService? systems,
        Func<Journal.StarPosition?>? currentPosition,
        Func<long?>? currentAddress,
        Func<long, Journal.VisitLookup> visits,
        Conversation.LastFoundSystem? lastFound,
        CancellationToken cancellationToken)
    {
        if (systems is null)
        {
            return ToolResult.Error(Unavailable);
        }

        if (currentPosition?.Invoke() is not { } here)
        {
            return ToolResult.Error(
                "I don't know where the Commander is right now, so I can't look for systems nearby.");
        }

        var current = currentAddress?.Invoke();

        try
        {
            var found = await UndiscoveredSearch.FindAsync(
                systems,
                here,
                address => address == current || visits(address).State == Journal.VisitState.Visited,
                cancellationToken).ConfigureAwait(false);

            lastFound?.Remember(found.Gaps.FirstOrDefault()?.Name ?? found.Uncounted.FirstOrDefault()?.Name);

            return ToolResult.Ok(DescribeUndiscovered(found));
        }
        catch (GalaxyUnavailableException ex)
        {
            return ToolResult.Error(ex.Message);
        }
    }

    internal static string DescribeUndiscovered(UndiscoveredSystems found)
    {
        if (found.Gaps.Count > 0)
        {
            var named = found.Gaps.Select(gap =>
                $"{gap.Name}, within {Math.Ceiling(gap.WithinLightYears).ToString("N0", CultureInfo.InvariantCulture)} light years");

            return (found.Gaps.Count == 1
                       ? "One system near you has no record on Spansh, so it is probably undiscovered: "
                       : $"{found.Gaps.Count} systems near you have no record on Spansh, so they are probably undiscovered: ")
                   + $"{string.Join("; ", named)}. Somebody who did not upload may have been there. {OfferCourse(found.Gaps[0].Name)}";
        }

        if (found.Uncounted.Count > 0)
        {
            var named = found.Uncounted.Select(system =>
                $"{system.Name}, {system.Distance?.ToString("N2", CultureInfo.InvariantCulture)} light years");

            return "I found no unvisited system missing from the record near you. "
                   + (found.Uncounted.Count == 1
                       ? "One system is on record with no body count: "
                       : $"{found.Uncounted.Count} systems are on record with no body count: ")
                   + $"{string.Join("; ", named)}. {OfferCourse(found.Uncounted[0].Name)}";
        }

        return $"I looked for undiscovered systems and found nothing within {found.SearchedLightYears} light years.";

        static string OfferCourse(string system) =>
            $"Say \"{CommunityGoalCourse.SetCourse}\" to plot to {system}.";
    }

    public const string FindStolenCargoBuyerTool = "find_stolen_cargo_buyer";

    private static readonly string[] FindStolenCargoBuyerPhrases =
    [
        "where can i sell this stolen cargo", "where can i sell stolen cargo", "where can i sell stolen goods",
        "where do i sell stolen cargo",
    ];

    private static async Task<ToolResult> FindStolenCargoBuyerAsync(
        IGalaxyService? galaxy,
        Func<string?> currentSystem,
        Func<Journal.StarPosition?>? currentPosition,
        Func<DateTimeOffset>? now,
        Func<Journal.CommanderGameState?>? gameState,
        Conversation.LastFoundSystem? lastFound,
        ToolArguments arguments,
        CancellationToken cancellationToken)
    {
        if (galaxy is null)
        {
            return ToolResult.Error(Unavailable);
        }

        var near = arguments.Text("near") ?? currentSystem();

        if (string.IsNullOrWhiteSpace(near))
        {
            return ToolResult.Error(
                "I don't know where the Commander is right now, so I need a system to search out from.");
        }

        PadSize? needed =
            gameState?.Invoke()?.Ship.Type is { } ship
            && Enum.TryParse<PadSize>(EliteSpecifications.Ship(ship)?.Pad, ignoreCase: true, out var size)
                ? size
                : null;

        // MinPad Medium leaves out stations with only large pads, so only Large is sent.
        var search = new StationSearch
        {
            ReferenceSystem = near,
            Size = DefaultLimit,
            Services = "Black Market",
            MinPad = needed is PadSize.Large ? nameof(PadSize.Large) : null,
        };

        if (!StationQuery.TryParse(search, out var query, out var failure))
        {
            return ToolResult.Error(failure);
        }

        query = query with { MaxReportAgeHours = DefaultPriceAgeHours };

        if (OwnPosition(arguments, currentSystem, currentPosition) is { } point)
        {
            query = query with { ReferenceSystem = null, ReferencePosition = point };
        }

        try
        {
            var result = await galaxy.FindStationsAsync(query, cancellationToken).ConfigureAwait(false);
            var buyer = result.Stations.FirstOrDefault(station => needed is not { } pad || station.Admits(pad));

            lastFound?.Remember(buyer?.SystemName, buyer?.Name);

            if (buyer is not null)
            {
                return ToolResult.Ok(
                    DescribeStolenCargoBuyer(buyer, needed is not null, now?.Invoke() ?? DateTimeOffset.UtcNow));
            }

            var none = result.Stations.Count > 0
                ? "None of the black markets I found has a pad your ship fits."
                : $"I found no black market {(needed is PadSize.Large ? "with a large pad " : string.Empty)}"
                  + $"within {query.MaxDistance.ToString("N0", CultureInfo.InvariantCulture)} light years.";

            return ToolResult.Ok(none + ReportAgeSaid(DefaultPriceAgeHours));
        }
        catch (GalaxyUnavailableException ex)
        {
            return ToolResult.Error(ex.Message);
        }
    }

    private static string DescribeStolenCargoBuyer(StationSummary station, bool padChecked, DateTimeOffset now)
    {
        var said = new StringBuilder($"The nearest black market is {station.Name} in {station.SystemName}");

        if (station.Distance is { } distance)
        {
            said.Append($", {distance.ToString("N1", CultureInfo.InvariantCulture)} light years away");
        }

        said.Append(
            station.KnownPads.Count > 0
                ? $", with a {station.KnownPads[^1].ToString().ToLowerInvariant()} pad."
                : ". Its landing pads are not known.");

        if (!padChecked)
        {
            said.Append(" I don't know what pad your ship needs, so I did not check that it fits.");
        }

        said.Append(
            station.UpdatedAt is { } updated
                ? $" Reported {Journal.EventReadings.Age(updated, now)}."
                : " The report's age is not known.");

        return said
            .Append(" A listed black market does not prove the station takes your cargo.")
            .Append(" Stations run by criminal factions may also buy stolen goods on the open market.")
            .ToString();
    }

    /// <summary>"3 times, last on 2 October 2026." — the tail of both visit answers.</summary>
    private static string VisitSentence(Journal.SystemVisits visits) =>
        (visits.Count == 1 ? "once, on " : $"{visits.Count.ToString(CultureInfo.InvariantCulture)} times, last on ")
        + visits.LastVisit.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)
        + ".";

    private static Action<SearchHistoryEntry>? Remember(
        SearchHistory? history) =>
        history is null ? null : history.Add;

    private static void Remember(Action<SearchHistoryEntry>? remember, string tool, GalaxySearchPosting posting) =>
        remember?.Invoke(SearchHistoryEntry.Of(
            tool, posting.Arguments, posting.Reference, null, posting.Result, posting.AskedAt));

    /// <summary>Posts page 1 and remembers it; a later page only extends the answer on the board.</summary>
    private static void Answered(
        GalaxySearchBoard? searches, Action<SearchHistoryEntry>? remember, string tool, GalaxySearchPosting posting)
    {
        if (posting.Pages > 1)
        {
            searches?.Extend(posting);
            return;
        }

        searches?.Post(posting);
        Remember(remember, tool, posting);
    }

    /// <summary>The page asked for, from 1.</summary>
    private static int PageAsked(ToolArguments arguments) =>
        GalaxyQuery.PageOf(arguments.TryGetInt32("page", out var page) ? page : 1);

    /// <summary>A posting's arguments: the search as asked, without the page, so it is saved and asked again whole.</summary>
    private static Dictionary<string, string> SearchArguments(ToolArguments arguments)
    {
        var search = new Dictionary<string, string>(arguments.Values, StringComparer.Ordinal);
        search.Remove("page");
        return search;
    }

    private const double DefaultSignalDistance = 100;

    private static async Task<ToolResult> FindSignalAsync(
        Func<string?> currentSystem,
        Func<Journal.StarPosition?>? currentPosition,
        Configuration.SettingsService settings,
        IStarSystemService? systems,
        Journal.SignalSightings? signals,
        ISignalIndexSource? signalIndex,
        GalaxySearchBoard? searches,
        Action<SearchHistoryEntry>? remember,
        Func<DateTimeOffset>? now,
        ToolArguments arguments,
        CancellationToken cancellationToken)
    {
        if (!arguments.TryGetString("signal", out var signal) || string.IsNullOrWhiteSpace(signal))
        {
            return ToolResult.Error("Say which signal to look for, such as a Hazardous RES or a nav beacon.");
        }

        var index = signalIndex is not null
            ? await signalIndex.GetAsync(cancellationToken).ConfigureAwait(false)
            : null;
        var own = signals?.Snapshot() ?? [];

        var asked = arguments.Text("near")?.Trim();

        if (asked is not null
            && currentSystem() is { } where
            && asked.Equals(where, StringComparison.OrdinalIgnoreCase)
            && currentPosition?.Invoke() is not null)
        {
            asked = null;
        }

        Journal.StarPosition origin;
        string? reference;

        if (asked is null)
        {
            if (currentPosition?.Invoke() is not { } here)
            {
                return ToolResult.Error(
                    "I don't know where the Commander is right now, so I need a system to search out from.");
            }

            origin = here;
            reference = currentSystem();
        }
        else if (SignalSearch.Place(asked, own, index) is { } placed)
        {
            origin = placed;
            reference = asked;
        }
        else if (systems is not null)
        {
            try
            {
                var matches = await systems.MatchNamesAsync(asked, cancellationToken).ConfigureAwait(false);
                var exact = matches.FirstOrDefault(
                    match => string.Equals(match.Name, asked, StringComparison.OrdinalIgnoreCase));

                if (exact is null)
                {
                    return ToolResult.Error(
                        matches.Count == 0
                            ? $"No system is named {asked}."
                            : $"No system is named exactly {asked}. Close names: "
                              + $"{string.Join(", ", matches.Take(CloseSystemNames).Select(match => match.Name))}.");
                }

                origin = exact.Position;
                reference = exact.Name;
            }
            catch (GalaxyUnavailableException ex)
            {
                return ToolResult.Error(ex.Message);
            }
        }
        else
        {
            return ToolResult.Error(
                $"I don't know where {asked} is: no signal I hold is in that system, and Galaxy search is not available, "
                + "so I can't look it up. The Commander can name a system a signal has been seen in.");
        }

        var maxDistance = arguments.TryGetDouble("max_distance", out var given) && given > 0
            ? given
            : DefaultSignalDistance;
        var limit = Limit(arguments, out var askedLimit);
        var (matcher, byKind) = SignalSearch.Matcher(signal);

        if (ReportAge(arguments, "max_report_age_hours", out var reportAge) is { } badAge)
        {
            return ToolResult.Error(badAge);
        }

        var at = now?.Invoke() ?? DateTimeOffset.UtcNow;
        DateTimeOffset? notBefore = reportAge is { } hours ? at - TimeSpan.FromHours(hours) : null;

        var page = PageAsked(arguments);

        var result = await Task.Run(
            () => SignalSearch.Find(origin, reference, matcher, maxDistance, limit, own, index, notBefore, page),
            cancellationToken).ConfigureAwait(false);

        var distance = maxDistance.ToString("0.##", CultureInfo.InvariantCulture);
        var from = string.IsNullOrWhiteSpace(reference) ? "here" : reference;

        var source = index is null
            ? " Searched your own scans only; the signal index could not be loaded."
            : string.Empty;

        if (signals is { HistoryFolded: false })
        {
            source += " Your own scans are still loading.";
        }

        string said;

        if (result.Signals.Count == 0 && page > 1)
        {
            said = NothingOnPage(page, result.More);
        }
        else if (result.Signals.Count == 0)
        {
            said = $"No {signal.Trim()} found within {distance} light years of {from}."
                   + (byKind
                       ? string.Empty
                       : " Names are matched as they were uploaded, in the uploader's game language, so a memorial "
                         + "may be listed under another language's name (\"Sol-Pilotengedenkstätte\").");
        }
        else if (page > 1)
        {
            said = PageLead("Signals", page, limit, result.Signals.Count, result.Total) + LastPage(page, result.More);
        }
        else
        {
            var nearest = result.Signals[0];
            var seen = (at.UtcDateTime.Date - nearest.LastSeen.UtcDateTime.Date).Days switch
            {
                <= 0 => "today",
                1 => "yesterday",
                _ => Since(at - nearest.LastSeen),
            };

            said = $"The nearest is {nearest.Signal} in {nearest.System}, "
                   + $"{nearest.Distance.ToString("0.00", CultureInfo.InvariantCulture)} light years from {from}, "
                   + $"last seen {seen}{(nearest.OwnScan ? " by you" : string.Empty)}."
                   + (result.Total > 1 ? $" {result.Total - 1} more within {distance} light years." : string.Empty);
        }

        said += source + ReportAgeSaid(reportAge) + LimitRefused(askedLimit);

        var posting = new GalaxySearchPosting(
            GalaxySearchKind.Signals,
            SearchArguments(arguments),
            reference,
            result,
            said,
            at)
        {
            Notes = source.Trim(),
            Pages = page,
            More = result.More,
        };

        Answered(searches, remember, "find_signal", posting);

        return ToolResult.Ok(said) with { Page = PageRef.Search(GalaxySearchKind.Signals) };
    }

    private const double DefaultRareDistance = 200;

    private static async Task<ToolResult> ListRaresAsync(
        IGalaxyService? galaxy,
        Func<string?> currentSystem,
        Func<Journal.StarPosition?>? currentPosition,
        Configuration.SettingsService settings,
        IRareIndexSource? rareIndex,
        GalaxySearchBoard? searches,
        Func<DateTimeOffset>? now,
        ToolArguments arguments,
        CancellationToken cancellationToken)
    {
        var orderBy = arguments.Text("order_by")?.Trim().ToLowerInvariant() ?? "distance";

        if (!RareListing.Orders.Contains(orderBy))
        {
            return ToolResult.Error($"order_by is one of {string.Join(", ", RareListing.Orders)}.");
        }

        var direction = arguments.Text("order")?.Trim().ToLowerInvariant();

        if (direction is not (null or "asc" or "desc"))
        {
            return ToolResult.Error("order is asc or desc.");
        }

        var descending = direction is null ? RareListing.DescendingByDefault(orderBy) : direction == "desc";

        var (origin, reference, refused) = await RareOriginAsync(
            galaxy, currentSystem, currentPosition, settings, arguments.Text("near")?.Trim(), cancellationToken)
            .ConfigureAwait(false);

        if (refused is not null)
        {
            return ToolResult.Error(refused);
        }

        var maxDistance = arguments.TryGetDouble("max_distance", out var given) && given > 0
            ? given
            : DefaultRareDistance;
        var limit = Limit(arguments, out var askedLimit);
        var page = PageAsked(arguments);

        var index = rareIndex is null
            ? null
            : await rareIndex.GetAsync(cancellationToken).ConfigureAwait(false);

        var rows = await Task.Run(
            () => RareListing.Within(origin, maxDistance, index, orderBy, descending),
            cancellationToken).ConfigureAwait(false);

        var from = string.IsNullOrWhiteSpace(reference) ? "here" : reference;
        var distance = maxDistance.ToString("0.##", CultureInfo.InvariantCulture);
        var note = index is null
            ? " The rare index could not be fetched, so supply and prices are not known."
            : string.Empty;

        var at = now?.Invoke() ?? DateTimeOffset.UtcNow;

        // The page draws every rare, not the spoken page, so a later spoken page posts the same answer.
        searches?.Post(new GalaxySearchPosting(
            GalaxySearchKind.Rares,
            SearchArguments(arguments),
            reference,
            new RareSearchResult(rows, index is null),
            string.Empty,
            at));

        var rares = PageRef.Search(GalaxySearchKind.Rares);

        if (rows.Count == 0)
        {
            return ToolResult.Ok($"No rare good is sold within {distance} light years of {from}.{note}") with { Page = rares };
        }

        var shown = rows.Skip((page - 1) * limit).Take(limit).ToArray();

        if (shown.Length == 0)
        {
            return ToolResult.Ok(NothingOnPage(page, more: false) + note) with { Page = rares };
        }

        var said = new StringBuilder(
            $"{PageLead("Rares", page, limit, shown.Length, rows.Count)} within {distance} light years of {from}, "
            + $"by {orderBy}: ");

        said.Append(string.Join("; ", shown.Take(CloseSystemNames).Select(row => RareLine(row, at))));
        said.Append('.');

        if (shown.Length > CloseSystemNames)
        {
            said.Append(
                CultureInfo.InvariantCulture,
                $" {shown.Length - CloseSystemNames} more on this page.");
        }

        said.Append(note);
        said.Append(LastPage(page, more: page * limit < rows.Count));
        said.Append(LimitRefused(askedLimit));

        return ToolResult.Ok(said.ToString()) with { Page = rares };
    }

    private static async Task<ToolResult> ListCommoditiesAsync(
        ICommodityIndexSource? commodityIndex,
        Func<IReadOnlyList<MarketSnapshot>>? markets,
        GalaxySearchBoard? searches,
        Func<DateTimeOffset>? now,
        ToolArguments arguments,
        CancellationToken cancellationToken)
    {
        var orderBy = arguments.Text("order_by")?.Trim().ToLowerInvariant() ?? CommodityListing.DefaultOrder;

        if (!CommodityListing.Orders.Contains(orderBy))
        {
            return ToolResult.Error($"order_by is one of {string.Join(", ", CommodityListing.Orders)}.");
        }

        var direction = arguments.Text("order")?.Trim().ToLowerInvariant();

        if (direction is not (null or "asc" or "desc"))
        {
            return ToolResult.Error("order is asc or desc.");
        }

        var descending = direction is null ? CommodityListing.DescendingByDefault(orderBy) : direction == "desc";

        string? category = null;

        if (arguments.Text("category")?.Trim() is { Length: > 0 } askedCategory)
        {
            category = Catalogue.Match(CommodityListing.Categories, askedCategory);

            if (category is null)
            {
                return ToolResult.Error($"category is one of {string.Join(", ", CommodityListing.Categories)}.");
            }
        }

        MaterialEntry? one = null;

        if (arguments.Text("commodity")?.Trim() is { Length: > 0 } named)
        {
            one = CommodityListing.Find(named);

            if (one is null)
            {
                return ToolResult.Error(Catalogue.Unknown("commodity", named, CommodityListing.Near(named)));
            }

            if (one.Ledger == MaterialLedger.RareCargo)
            {
                return ToolResult.Ok(
                    $"{one.Name} is a rare good, so it is not among the commodity prices. The rare goods list, "
                    + "list_rares, has its prices.");
            }
        }

        var limit = Limit(arguments, out var askedLimit);
        var page = PageAsked(arguments);

        var index = commodityIndex is null
            ? null
            : await commodityIndex.GetAsync(cancellationToken).ConfigureAwait(false);

        var opened = markets?.Invoke() ?? [];
        var at = now?.Invoke() ?? DateTimeOffset.UtcNow;
        var note = index switch
        {
            null => " The commodity index could not be fetched, so the prices other than the galactic average are not known.",
            { PricesAt: { } priced } => $" The prices other than the galactic average were collected {Since(at - priced)}.",
            _ => string.Empty,
        };

        if (one is not null)
        {
            var row = CommodityListing
                .List(index, opened, one.Category, CommodityListing.DefaultOrder, descending: false)
                .First(listed => listed.Commodity.Symbol == one.Symbol);

            var inCategory = CommodityListing.List(
                index, opened, one.Category, CommodityListing.DefaultOrder, descending: false);

            searches?.Post(new GalaxySearchPosting(
                GalaxySearchKind.Commodities,
                new Dictionary<string, string>(StringComparer.Ordinal) { ["category"] = one.Category! },
                null,
                new CommoditySearchResult(
                    inCategory, index?.PricesAt, index is null, !CommodityListing.AnyGalacticAverage(opened), one.Symbol),
                string.Empty,
                at));

            return ToolResult.Ok(
                $"{CommodityLine(row)}, in credits per tonne.{CommodityUnknowns(row, index is not null)}{note}")
                with { Page = PageRef.Search(GalaxySearchKind.Commodities) };
        }

        var rows = CommodityListing.List(index, opened, category, orderBy, descending);
        var commodities = PageRef.Search(GalaxySearchKind.Commodities);

        // The page draws every commodity asked for, so a later spoken page posts the same answer.
        var search = SearchArguments(arguments);
        search.Remove("limit");
        search.Remove("commodity");
        search.Remove("category");

        if (category is not null)
        {
            search["category"] = category;
        }

        searches?.Post(new GalaxySearchPosting(
            GalaxySearchKind.Commodities,
            search,
            null,
            new CommoditySearchResult(rows, index?.PricesAt, index is null, !CommodityListing.AnyGalacticAverage(opened)),
            string.Empty,
            at));

        if (rows.All(row => row.GalacticAverage is null))
        {
            note = " No galactic average is known for these until a commodity market that lists them is opened." + note;
        }

        var shown = rows.Skip((page - 1) * limit).Take(limit).ToArray();

        if (shown.Length == 0)
        {
            return ToolResult.Ok(NothingOnPage(page, more: false) + note) with { Page = commodities };
        }

        var said = new StringBuilder(
            PageLead("Commodities", page, limit, shown.Length, rows.Count)
            + (category is null ? string.Empty : $" in {category}")
            + $", by {orderBy.Replace('_', ' ')}, in credits per tonne: ");

        said.Append(string.Join("; ", shown.Take(SpokenCommodities).Select(CommodityLine)));
        said.Append('.');

        if (shown.Length > SpokenCommodities)
        {
            said.Append(
                CultureInfo.InvariantCulture,
                $" {shown.Length - SpokenCommodities} more on this page.");
        }

        said.Append(note);
        said.Append(LastPage(page, more: page * limit < rows.Count));
        said.Append(LimitRefused(askedLimit));

        return ToolResult.Ok(said.ToString()) with { Page = commodities };
    }

    /// <summary>The most commodities one answer names.</summary>
    private const int SpokenCommodities = 3;

    private static readonly (string Label, Func<CommodityListingRow, int?> Value)[] CommodityFigures =
    [
        ("galactic average", row => row.GalacticAverage),
        ("average sell price", row => row.AverageSell),
        ("average buy price", row => row.AverageBuy),
        ("average profit", row => row.AverageProfit),
        ("highest sell price", row => row.HighestSell),
        ("lowest buy price", row => row.LowestBuy),
        ("highest profit", row => row.HighestProfit),
    ];

    /// <summary>One listed commodity: name, category and every figure known for it.</summary>
    private static string CommodityLine(CommodityListingRow row) =>
        $"{row.Name} ({row.Category})"
        + string.Concat(CommodityFigures
            .Where(figure => figure.Value(row) is not null)
            .Select(figure => string.Create(CultureInfo.InvariantCulture, $", {figure.Label} {figure.Value(row):N0}")));

    /// <summary>
    /// The sentence naming the figures one commodity has no value for. Without the index only the galactic average is
    /// named, as the answer says the rest are not known.
    /// </summary>
    private static string CommodityUnknowns(CommodityListingRow row, bool indexed)
    {
        var missing = CommodityFigures
            .Take(indexed ? CommodityFigures.Length : 1)
            .Where(figure => figure.Value(row) is null)
            .Select(figure => figure.Label)
            .ToArray();

        return missing.Length == 0 ? string.Empty : $" Not known: {string.Join(", ", missing)}.";
    }

    /// <summary>
    /// Where rares are measured from: the Commander's position when <paramref name="asked"/> is empty or their
    /// own system, a rare's system from the catalogue, or any other system through Galaxy search.
    /// </summary>
    private static async Task<(Journal.StarPosition Origin, string? Reference, string? Refused)> RareOriginAsync(
        IGalaxyService? galaxy,
        Func<string?> currentSystem,
        Func<Journal.StarPosition?>? currentPosition,
        Configuration.SettingsService settings,
        string? asked,
        CancellationToken cancellationToken)
    {
        var here = currentSystem();

        if (string.IsNullOrEmpty(asked)
            || (here is not null && asked.Equals(here, StringComparison.OrdinalIgnoreCase)))
        {
            return currentPosition?.Invoke() is { } known
                ? (known, here, null)
                : (default, null, "I don't know where the Commander is right now, so I need a system to search out from.");
        }

        if (RareCatalogue.All.FirstOrDefault(
                rare => rare.System.Equals(asked, StringComparison.OrdinalIgnoreCase)) is { } sold)
        {
            return (sold.Position, sold.System, null);
        }

        if (galaxy is null)
        {
            return (default, null,
                $"I don't know where {asked} is, and Galaxy search is not available, so I can't look it up. The "
                + "Commander can name the system a rare is sold in.");
        }

        try
        {
            return await galaxy.PositionAsync(asked, cancellationToken).ConfigureAwait(false) is { } placed
                ? (placed, asked, null)
                : (default, null, $"No system is named {asked}.");
        }
        catch (GalaxyUnavailableException ex)
        {
            return (default, null, ex.Message);
        }
    }

    private const int MostRareRuns = 5;

    private const double DefaultRareRunDistance = RareRunSearch.DefaultMinDistance;

    /// <summary>Systems asked for per rare; the stations are taken from them in order.</summary>
    private const int RareRunSystems = 25;

    private const int RareRunStations = 3;

    private sealed record RareRunStop(string Station, string System, double Distance, double? Progress);

    private static async Task<ToolResult> FindRareRunAsync(
        IGalaxyService? galaxy,
        Func<string?> currentSystem,
        Func<Journal.StarPosition?>? currentPosition,
        Configuration.SettingsService settings,
        IRareIndexSource? rareIndex,
        Func<Journal.CommanderGameState?>? gameState,
        Func<DateTimeOffset>? now,
        ToolArguments arguments,
        CancellationToken cancellationToken)
    {
        if (galaxy is null)
        {
            return ToolResult.Error(Unavailable);
        }

        var requested = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["acquiring_power"] = arguments.Text("power")?.Trim() is { Length: > 0 } named ? named : "mine",
            ["power_state"] = RareRunSearch.PowerState,
        };

        if (ResolveMine(requested, gameState) is { } unpledged)
        {
            return ToolResult.Error(unpledged);
        }

        if (Catalogue.Match(GalaxyFilters.Powers, requested["acquiring_power"]) is not { } power)
        {
            return ToolResult.Error($"power is \"mine\" or one of {string.Join(", ", GalaxyFilters.Powers)}.");
        }

        requested["acquiring_power"] = power;

        var minDistance = arguments.TryGetDouble("min_distance", out var given) && given > 0
            ? given
            : DefaultRareRunDistance;
        requested["distance"] = $"{minDistance.ToString("0.##", CultureInfo.InvariantCulture)}-";

        var index = rareIndex is null
            ? null
            : await rareIndex.GetAsync(cancellationToken).ConfigureAwait(false);

        IReadOnlyList<RareListingRow> rares;
        string? from;

        if (arguments.Text("rare")?.Trim() is { Length: > 0 } rareName)
        {
            var names = RareCatalogue.All.Select(rare => rare.Name).ToArray();

            if (Catalogue.Match(names, rareName) is not { } spelled)
            {
                return ToolResult.Error($"{rareName} is not a rare good I know.");
            }

            var entry = RareCatalogue.All.First(rare => rare.Name == spelled);
            var reached = currentPosition?.Invoke() ?? entry.Position;

            rares = [.. RareListing.Within(reached, double.MaxValue, index, "distance", descending: false)
                .Where(row => row.Rare.Name == spelled)];
            from = null;
        }
        else
        {
            var (origin, reference, refused) = await RareOriginAsync(
                galaxy, currentSystem, currentPosition, settings, arguments.Text("near")?.Trim(), cancellationToken)
                .ConfigureAwait(false);

            if (refused is not null)
            {
                return ToolResult.Error(refused);
            }

            var count = arguments.TryGetDouble("max_rares", out var most)
                ? Math.Clamp((int)most, 1, MostRareRuns)
                : MostRareRuns;

            rares = [.. RareListing.Within(origin, double.MaxValue, index, "distance", descending: false).Take(count)];
            from = string.IsNullOrWhiteSpace(reference) ? "here" : reference;
        }

        var runs = new List<(RareListingRow Rare, IReadOnlyList<RareRunStop> Stops, int Searched)>();

        try
        {
            // One at a time, so the rares are asked for nearest first and the service sees one request at once.
            foreach (var rare in rares)
            {
                if (!GalaxyQuery.TryParse(rare.Rare.System, requested, RareRunSystems, out var query, out var failure))
                {
                    return ToolResult.Error(failure);
                }

                var found = await galaxy.SearchAsync(query, cancellationToken).ConfigureAwait(false);

                runs.Add((rare, RareRunStops(found, power), found.Systems.Count));
            }
        }
        catch (GalaxyUnavailableException ex)
        {
            return ToolResult.Error(ex.Message);
        }

        var at = now?.Invoke() ?? DateTimeOffset.UtcNow;

        return RareRunSaid(runs, power, minDistance, from, at, index is null);
    }

    /// <summary>The first stations with a market in fixed stations, nearest system first.</summary>
    private static IReadOnlyList<RareRunStop> RareRunStops(GalaxySearchResult found, string power) =>
    [
        .. found.Systems
            .SelectMany(system => system.Stations
                .Where(station => station.HasMarket == true
                                  && StationQuery.IsFixedType(station.Type)
                                  && !station.Name.Contains("Construction Site:", StringComparison.OrdinalIgnoreCase))
                .OrderBy(station => station.DistanceToArrival ?? double.MaxValue)
                .Select(station => new RareRunStop(
                    station.Name,
                    system.Name,
                    system.Distance ?? 0,
                    system.Acquiring.FirstOrDefault(
                        conflict => conflict.Power.Equals(power, StringComparison.OrdinalIgnoreCase))?.Progress)))
            .Take(RareRunStations),
    ];

    /// <summary>The rares in order with their stations, three stations at most, and a count of the rest.</summary>
    private static ToolResult RareRunSaid(
        IReadOnlyList<(RareListingRow Rare, IReadOnlyList<RareRunStop> Stops, int Searched)> runs,
        string power,
        double minDistance,
        string? from,
        DateTimeOffset at,
        bool noIndex)
    {
        var distance = minDistance.ToString("0.##", CultureInfo.InvariantCulture);
        var lead = $"Rare runs to systems {power} is acquiring, at least {distance} light years from each rare's system";

        if (from is not null)
        {
            lead += $", for the {runs.Count} rare{(runs.Count == 1 ? "" : "s")} nearest {from}";
        }

        var said = new StringBuilder(lead).Append('.');
        var named = 0;
        var told = 0;

        foreach (var (rare, stops, searched) in runs)
        {
            if (named >= RareRunStations)
            {
                break;
            }

            var shown = stops.Take(RareRunStations - named).ToArray();

            said.AppendLine().AppendLine().Append(RareLine(rare, at)).Append(". ");
            said.Append(
                shown.Length > 0 ? "Sell at " + string.Join("; ", shown.Select(StopLine)) + "."
                : searched == 0 ? $"No system {power} is acquiring is reported beyond {distance} light years of it."
                : $"None of the {searched} nearest systems {power} is acquiring beyond {distance} light years of it "
                  + "has a station with a market.");

            if (stops.Count > shown.Length)
            {
                said.Append(CultureInfo.InvariantCulture, $" {stops.Count - shown.Length} more stations for it.");
            }

            named += shown.Length;
            told++;
        }

        if (runs.Count > told)
        {
            var rest = runs.Skip(told).ToArray();
            var stations = rest.Sum(run => run.Stops.Count);

            said.AppendLine().AppendLine().Append(
                CultureInfo.InvariantCulture,
                $"{rest.Length} more rare{(rest.Length == 1 ? " is" : "s are")} planned, with {stations} "
                + $"station{(stations == 1 ? "" : "s")} between them.");
        }

        if (noIndex)
        {
            said.AppendLine().AppendLine().Append("The rare index could not be fetched, so supply and prices are not known.");
        }

        return ToolResult.Ok(said.ToString().TrimEnd());

        static string StopLine(RareRunStop stop) =>
            $"{stop.Station} in {stop.System}, {stop.Distance.ToString("0.0", CultureInfo.InvariantCulture)} light years"
            + (stop.Progress is { } progress ? $", acquisition {PowerConflicts.Percent(progress)}" : string.Empty);
    }

    /// <summary>One listed rare: name, place, distance and every figure the index holds for it.</summary>
    private static string RareLine(RareListingRow row, DateTimeOffset at)
    {
        var line = new StringBuilder();

        line.Append(
            CultureInfo.InvariantCulture,
            $"{row.Rare.Name} at {row.Rare.Station} in {row.Rare.System}, "
            + $"{row.Distance.ToString("0.0", CultureInfo.InvariantCulture)} light years");

        if (row.Rare.DistanceToArrival is { } ls)
        {
            line.Append(CultureInfo.InvariantCulture, $" and {ls:0} light seconds from its star");
        }

        if (row.Supply is { } supply)
        {
            line.Append(CultureInfo.InvariantCulture, $", {supply} on offer");
        }

        if (row.Price is { } price)
        {
            line.Append(CultureInfo.InvariantCulture, $", bought at {price:N0}");
        }

        if (row.FarPrice is { } far)
        {
            line.Append(CultureInfo.InvariantCulture, $", sold far away at {far:N0}");
        }

        if (row.Profit is { } profit)
        {
            line.Append(CultureInfo.InvariantCulture, $", profit {profit:N0}");
        }

        if (row.Total is { } total)
        {
            line.Append(CultureInfo.InvariantCulture, $", {total:N0} for the lot");
        }

        if (row.ReportedAt is { } reported)
        {
            line.Append(CultureInfo.InvariantCulture, $", reported {Since(at - reported)}");
        }

        return line.ToString();
    }

    private static async Task<ToolResult> DescribeSystemAsync(
        IStarSystemService? systems,
        Func<string?> currentSystem,
        Func<long?>? currentAddress,
        Configuration.SettingsService settings,
        SpokenNamesSurface? heard,
        Func<long, Journal.VisitLookup> visits,
        Action<SearchHistoryEntry>? remember,
        Func<DateTimeOffset>? now,
        ToolArguments arguments,
        CancellationToken cancellationToken)
    {
        if (systems is null)
        {
            return ToolResult.Error(Unavailable);
        }

        var named = arguments.Text("system")?.Trim();

        try
        {
            long address;
            string name;

            if (named is null && currentAddress?.Invoke() is { } here)
            {
                address = here;
                name = currentSystem() ?? here.ToString(CultureInfo.InvariantCulture);
            }
            else
            {
                name = named ?? currentSystem() ?? string.Empty;

                if (name.Length == 0)
                {
                    return ToolResult.Error(
                        "I don't know where the Commander is right now, so I need a system to describe.");
                }

                var matches = await systems.MatchNamesAsync(name, cancellationToken).ConfigureAwait(false);
                var exact = matches.FirstOrDefault(
                    match => string.Equals(match.Name, name, StringComparison.OrdinalIgnoreCase));

                if (exact is null)
                {
                    return ToolResult.Error(
                        matches.Count == 0
                            ? $"No system is named {name}."
                            : $"No system is named exactly {name}. Close names: "
                              + $"{string.Join(", ", matches.Take(CloseSystemNames).Select(match => match.Name))}.");
                }

                address = exact.SystemAddress;
                name = exact.Name;
            }

            var profile = await systems.ProfileAsync(address, cancellationToken).ConfigureAwait(false);

            if (profile is null)
            {
                return ToolResult.Error($"There is no record of {name}.");
            }

            if (named is not null)
            {
                heard?.Confirm(profile.Name);
            }

            var said = await SystemAnswerAsync(profile, visits, cancellationToken).ConfigureAwait(false);

            if (named is not null)
            {
                remember?.Invoke(SearchHistoryEntry.Of(
                    "describe_system",
                    new Dictionary<string, string>(StringComparer.Ordinal) { ["system"] = profile.Name },
                    profile.Name,
                    address,
                    null,
                    now?.Invoke() ?? DateTimeOffset.UtcNow));
            }

            return ToolResult.Ok(said) with { Page = PageRef.System(address) };
        }
        catch (GalaxyUnavailableException ex)
        {
            return ToolResult.Error(ex.Message);
        }
    }

    /// <summary>The <c>describe_system</c> answer: the summary, then the visit sentence for a visited system.</summary>
    private static async Task<string> SystemAnswerAsync(
        StarSystemProfile profile,
        Func<long, Journal.VisitLookup> visits,
        CancellationToken cancellationToken)
    {
        var lookup = await Task.Run(() => visits(profile.SystemAddress), cancellationToken).ConfigureAwait(false);

        return lookup.State == Journal.VisitState.Visited
            ? $"{DescribeProfile(profile)} The Commander has been here {VisitSentence(lookup.Visits)}"
            : DescribeProfile(profile);
    }

    /// <summary>The spoken summary of one system; the page holds the rest.</summary>
    internal static string DescribeProfile(StarSystemProfile profile)
    {
        var said = new StringBuilder(profile.Name).Append(':');

        string?[] politics =
        [
            profile.Government,
            profile.Allegiance,
            profile.PrimaryEconomy is { Length: > 0 } economy ? $"{economy} economy" : null,
            profile.Population is { } population
                ? $"population {population.ToString("N0", CultureInfo.InvariantCulture)}"
                : null,
        ];
        var known = politics.Where(part => !string.IsNullOrWhiteSpace(part)).ToArray();

        said.Append(' ').Append(known.Length > 0 ? string.Join(", ", known) : "no government on record").Append('.');

        if (profile.ControllingFaction is { Length: > 0 } controller)
        {
            var states = profile.Factions
                .FirstOrDefault(faction => string.Equals(faction.Name, controller, StringComparison.OrdinalIgnoreCase))
                ?.ActiveStates.Where(state => !string.Equals(state, "None", StringComparison.OrdinalIgnoreCase))
                .ToArray() ?? [];

            said.Append(" Controlled by ").Append(controller)
                .Append(states.Length > 0 ? $", in {string.Join(" and ", states)}." : ", in no state.");
        }

        if (profile.Powerplay is { } powerplay
            && (powerplay.ControllingPower is { Length: > 0 } || powerplay.State is { Length: > 0 }))
        {
            string?[] parts = [powerplay.ControllingPower, powerplay.State];
            said.Append(" Powerplay: ")
                .Append(string.Join(", ", parts.Where(part => !string.IsNullOrWhiteSpace(part))))
                .Append('.');
        }

        if (profile.MainStar is { } star)
        {
            var kind = star.SpectralClass is { } spectral
                ? $"{spectral} {star.Luminosity}".TrimEnd()
                : star.SubType;

            if (!string.IsNullOrWhiteSpace(kind))
            {
                said.Append(" Main star: ").Append(kind)
                    .Append(star.Scoopable switch { true => ", scoopable", false => ", not scoopable", null => "" })
                    .Append('.');
            }
        }

        var stations = profile.Stations
            .GroupBy(station => station.Kind)
            .OrderBy(group => group.Key)
            .Select(group => Count(group.Count(), StationWord(group.Key)))
            .ToArray();

        said.Append(stations.Length > 0 ? $" Stations: {string.Join(", ", stations)}." : " No stations on record.");

        if (profile.ReportedAt is { } reported)
        {
            said.Append(" It was last reported on ")
                .Append(reported.ToString("d MMMM yyyy", CultureInfo.InvariantCulture))
                .Append('.');
        }

        return said.ToString();

        static string Count(int count, string word) => count == 1 ? $"1 {word}" : $"{count} {word}s";

        static string StationWord(StationKind kind) => kind switch
        {
            StationKind.Starport => "starport",
            StationKind.Outpost => "outpost",
            StationKind.SurfacePort => "surface port",
            StationKind.Settlement => "settlement",
            StationKind.Megaship => "megaship",
            StationKind.FleetCarrier => "fleet carrier",
            _ => "other station",
        };
    }

    private static async Task<ToolResult> FindStationAsync(
        IGalaxyService? galaxy,
        ITradePlanService? trade,
        Func<string?> currentSystem,
        Func<Journal.StarPosition?>? currentPosition,
        Func<string?>? currentStation,
        Configuration.SettingsService settings,
        CommodityBoard? board,
        Func<DateTimeOffset>? now,
        IClipboard? clipboard,
        Conversation.LastFoundSystem? lastFound,
        Func<Journal.CommanderGameState?>? gameState,
        ToolArguments arguments,
        CancellationToken cancellationToken)
    {
        // Several commodities at one station come as a list, split first so each name is checked on its own.
        IReadOnlyList<CommodityWant> wants = [];

        if (arguments.TryGetString("commodity", out var listed) && !string.IsNullOrWhiteSpace(listed))
        {
            int? tonnes = arguments.TryGetInt32("tonnes", out var asked) && asked > 0 ? asked : null;

            if (CommodityWant.Parse(listed, tonnes, out var refusal) is not { } read)
            {
                return ToolResult.Error(refusal ?? "I could not read that list of commodities.");
            }

            wants = read;
        }

        // **A material is not cargo, and d47 holds the table that says so** (<a
        // href=".com/dseelinger/d47/issues/54">#54</a>).
        foreach (var want in wants)
        {
            if (MaterialCatalogue.Find(want.Commodity) is
                { Ledger: not (MaterialLedger.Cargo or MaterialLedger.RareCargo) } material)
            {
                return ToolResult.Ok(MaterialSeam.NotThisOne(material, MaterialSeam.MarketTool));
            }
        }

        arguments.TryGetBoolean("selling", out var selling);

        // A rare good is sold at one station and nowhere else, so the radius sweep cannot answer for it
        // (#118). The table names the station and the one market's quote gives the quantity.
        if (wants is [var only] && Rare(only.Commodity) is { } rare)
        {
            var answer = await RareAsync(rare, trade, settings, now, cancellationToken).ConfigureAwait(false);

            // Where a rare can be sold is a different question, and the index does answer that one.
            if (!selling || galaxy is null)
            {
                return ToolResult.Ok(answer);
            }

            var sold = await FindCommodityAsync(
                    trade, currentSystem, currentStation, board, now, clipboard, lastFound, arguments,
                    [only with { Commodity = rare.Name }], cancellationToken)
                .ConfigureAwait(false);

            return ToolResult.Ok($"{answer} {sold.Content}");
        }

        // A rare's one station is usually far outside the radius, so a list search would not reach it.
        if (wants.Count > 1)
        {
            if (!selling
                && wants.Select(want => Rare(want.Commodity)).FirstOrDefault(found => found is not null) is
                    { } listedRare)
            {
                return ToolResult.Ok(
                    $"{listedRare.Name} is a rare good sold only at {listedRare.Station} in {listedRare.System}, "
                    + "which a search for several commodities around you does not reach. Ask for it on its own.");
            }

            wants = [.. wants.Select(want =>
                Rare(want.Commodity) is { } sold ? want with { Commodity = sold.Name } : want)];
        }

        // A misheard commodity gets the same nearest-name offer ships, engineers and modules already get,
        // checked against the cargo and rare-cargo ledgers only so a material near-miss still falls through
        // to the index below (#117).
        foreach (var want in wants)
        {
            if (MaterialCatalogue.Find(want.Commodity) is null
                && Rare(want.Commodity) is null
                && MaterialCatalogue.Near(want.Commodity, MaterialLedger.Cargo, MaterialLedger.RareCargo) is
                    { Count: > 0 } nearCommodities)
            {
                return ToolResult.Ok(Catalogue.Unknown("commodity", want.Commodity, nearCommodities));
            }
        }

        if (galaxy is null)
        {
            return ToolResult.Error(Unavailable);
        }

        // The commodity half is a different source and a different ranking, so it forks here rather than
        // threading a second kind of answer through the module search (Phase 49).
        if (wants.Count > 0)
        {
            return await FindCommodityAsync(
                trade, currentSystem, currentStation, board, now, clipboard, lastFound, arguments, wants,
                cancellationToken)
                .ConfigureAwait(false);
        }

        arguments.TryGetString("module", out var module);
        arguments.TryGetString("ship", out var ship);
        arguments.TryGetString("module_class", out var moduleClass);
        arguments.TryGetString("module_rating", out var moduleRating);
        arguments.TryGetString("module_mount", out var moduleMount);

        var near = arguments.Text("near") ?? currentSystem();

        if (string.IsNullOrWhiteSpace(near))
        {
            return ToolResult.Error(
                "I don't know where the Commander is right now, so I need a system to search out from.");
        }

        arguments.TryGetBoolean("large_pad", out var largePad);

        double? maxDistance = arguments.Values.TryGetValue("max_distance", out var raw)
                              && double.TryParse(
                                  raw,
                                  System.Globalization.NumberStyles.Float,
                                  CultureInfo.InvariantCulture,
                                  out var parsed)
            ? parsed
            : null;

        var limit = Limit(arguments, out var askedLimit);

        if (ReportAge(arguments, "max_price_age_hours", out var reportAge, DefaultPriceAgeHours) is { } badAge)
        {
            return ToolResult.Error(badAge);
        }

        if (!StationQuery.TryParse(
                near, module, moduleClass, moduleRating, ship, largePad, maxDistance, limit,
                out var query,
                out var failure,
                moduleMount))
        {
            return ToolResult.Error(failure);
        }

        query = query with { MaxReportAgeHours = reportAge };

        var from = OwnPosition(arguments, currentSystem, currentPosition);

        if (from is { } point)
        {
            query = query with { ReferenceSystem = null, ReferencePosition = point };
        }

        try
        {
            var result = await galaxy.FindStationsAsync(query, cancellationToken).ConfigureAwait(false);

            if (from is not null)
            {
                result = result with { Reference = result.Reference ?? near };
            }

            return ToolResult.Ok(
                Describe(result, query, gameState?.Invoke()?.Ranks) + LeftOutSaid(result.LeftOut, result.Pledged) + StockLeftOutSaid(result.StockLeftOut, query.Ship) + LimitRefused(askedLimit) + ReportAgeSaid(reportAge));
        }
        catch (GalaxyUnavailableException ex)
        {
            return ToolResult.Error(ex.Message);
        }
    }

    /// <summary>
    /// The rare good a name means, unless the name is already an ordinary commodity: "Gold" is Gold, not
    /// Sothis Crystalline Gold.
    /// </summary>
    private static RareEntry? Rare(string commodity) =>
        MaterialCatalogue.Find(commodity) is { Ledger: MaterialLedger.Cargo } ? null : RareCatalogue.Find(commodity);

    /// <summary>Where to buy a commodity or several at one station, or where to dump them (Phase 49).</summary>
    private static async Task<ToolResult> FindCommodityAsync(
        ITradePlanService? trade,
        Func<string?> currentSystem,
        Func<string?>? currentStation,
        CommodityBoard? board,
        Func<DateTimeOffset>? now,
        IClipboard? clipboard,
        Conversation.LastFoundSystem? lastFound,
        ToolArguments arguments,
        IReadOnlyList<CommodityWant> wants,
        CancellationToken cancellationToken)
    {
        if (trade is null)
        {
            return ToolResult.Error(
                "I can find modules and ships, but I have nothing composed that reads commodity markets, "
                + "so I cannot price one.");
        }

        var near = arguments.Text("near") ?? currentSystem();

        if (string.IsNullOrWhiteSpace(near))
        {
            return ToolResult.Error(
                "I don't know where the Commander is right now, so I need a system to search out from.");
        }

        arguments.TryGetBoolean("large_pad", out var largePad);
        arguments.TryGetBoolean("selling", out var selling);

        var limit = Limit(arguments, out var askedLimit);

        // No upper clamp (#157).
        var maxDistance = arguments.Values.TryGetValue("max_distance", out var raw)
                          && double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
                          && parsed > 0
            ? parsed
            : DefaultDistance;

        arguments.TryGetBoolean("include_carriers", out var includeCarriers);

        var askedAge = arguments.TryGetInt32("max_price_age_hours", out var hours) && hours >= 0
            ? hours
            : (int?)null;

        var maxPriceAge = Math.Clamp(askedAge ?? DefaultPriceAgeHours, 0, MaxPriceAgeHours);

        // The four knobs INARA's search has and this one lacked (#296).
        double? maxStationDistance = arguments.TryGetDouble("max_station_distance", out var lightSeconds)
                                     && lightSeconds > 0
            ? lightSeconds
            : null;

        int? minAvailable = arguments.TryGetInt32("min_supply", out var least) && least > 0 ? least : null;

        arguments.TryGetBoolean("surface_stations", out var surfaceStations);

        var orderBy = arguments.TryGetString("order_by", out var order)
                      && string.Equals(order, "distance", StringComparison.OrdinalIgnoreCase)
            ? CommodityOrder.Distance
            : CommodityOrder.Price;

        bool? descending = null;

        if (arguments.TryGetString("order", out var direction) && !string.IsNullOrWhiteSpace(direction))
        {
            if (string.Equals(direction.Trim(), "asc", StringComparison.OrdinalIgnoreCase))
            {
                descending = false;
            }
            else if (string.Equals(direction.Trim(), "desc", StringComparison.OrdinalIgnoreCase))
            {
                descending = true;
            }
            else
            {
                return ToolResult.Error($"order is asc or desc, not '{direction.Trim()}'.");
            }
        }

        // Carried straight through to the posting (#303): a caller who baked this question — the Community
        // Goal search is the one that does — can tag it, so a page reading the shared board back knows this
        // answer is its own kind rather than whichever search ran last.
        arguments.TryGetString("tag", out var tag);

        var query = new CommodityQuery(
            wants[0].Commodity.Trim(),
            selling ? TradeSide.Selling : TradeSide.Buying,
            wants[0].Tonnes,
            maxDistance,
            largePad,
            includeCarriers,
            limit,
            maxStationDistance,
            minAvailable,
            surfaceStations,
            orderBy,
            tag,
            descending,
            wants.Count > 1 ? [.. wants.Skip(1)] : null);

        try
        {
            var answer = await trade
                .FindCommodityAsync(
                    new CommoditySearch(near, currentStation?.Invoke(), query, maxPriceAge), cancellationToken)
                .ConfigureAwait(false);

            var carriersOnly = false;

            if (answer.Offers.Count == 0 && !query.IncludeCarriers)
            {
                var retried = query with { IncludeCarriers = true };

                var withCarriers = await trade
                    .FindCommodityAsync(
                        new CommoditySearch(near, currentStation?.Invoke(), retried, maxPriceAge), cancellationToken)
                    .ConfigureAwait(false);

                if (withCarriers.Offers.Count > 0)
                {
                    query = retried;
                    answer = withCarriers;
                    carriersOnly = true;
                }
            }

            // Posted on the way out, so the Astrometrics tab draws the answer the Commander was just told rather
            // than running a second search that could disagree with it (Phase 49; the arrangement
            // RoutePlanBook already makes for routes).
            if (board is not null)
            {
                board.Post(new CommodityPosting(
                    query, answer, near, now?.Invoke() ?? DateTimeOffset.UtcNow, carriersOnly));

                board.Announce();
            }

            var said = DescribeCommodity(query, answer, near, maxPriceAge, askedAge, askedLimit)
                       + LeftOutSaid(answer.LeftOut, answer.Pledged);

            if (carriersOnly)
            {
                said = query.More is { Count: > 0 }
                    ? $"No station has them all; carriers only, at carrier prices, and those listings move. {said}"
                    : $"No station has it; carriers only, at carrier prices, and those listings move. {said}";
            }

            // Nearest first means the nearest is the answer, and the answer is a place to go (#325) — so the
            // winning system goes on the clipboard unconditionally, the same way plot_course puts one there,
            // and is remembered for "set a course" and "set a course and take us out" to act on without the
            // Commander repeating it.
            if (query.NearestFirst)
            {
                var winner = answer.Offers.Count > 0 ? answer.Offers[0].Market.System : null;

                lastFound?.Remember(winner);

                if (winner is not null && clipboard is not null
                    && await clipboard.SetTextAsync(winner, cancellationToken).ConfigureAwait(false))
                {
                    said += " System is on your clipboard.";
                }
            }

            return ToolResult.Ok(said);
        }
        catch (GalaxyUnavailableException ex)
        {
            return ToolResult.Error(ex.Message);
        }
    }

    /// <summary>The answer, and the date on every price in it.</summary>
    /// <param name="query">What was asked, knobs and all.</param>
    /// <param name="answer">What came back.</param>
    /// <param name="near">The reference system.</param>
    /// <param name="maxPriceAge">The staleness bound actually used, in hours.</param>
    /// <param name="askedPriceAge">
    /// The staleness bound the model asked for, if it asked.
    /// </param>
    /// <param name="askedLimit">How many results the model asked for, if it asked.</param>
    private static string DescribeCommodity(
        CommodityQuery query,
        CommodityAnswer answer,
        string near,
        int maxPriceAge,
        int? askedPriceAge,
        int? askedLimit)
    {
        var verb = query.Side == TradeSide.Buying ? "buying" : "selling";
        var several = query.More is { Count: > 0 };
        var what = several ? Series([.. query.Wants.Select(want => want.Commodity)]) : query.Commodity;

        if (answer.Offers.Count == 0)
        {
            // The radius answered is the radius searched (#156).
            var nothing = several
                ? Missing(query, answer, near)
                : answer.Horizon is null && answer.Complete
                    ? $"Nothing within {query.MaxDistance:0} light years of {near} is {verb} {query.Commodity}"
                    : answer.Considered == 0
                        ? $"Nothing the market index sent me is {verb} {query.Commodity}"
                        : $"Nothing in the {answer.Considered} markets I could check is {verb} {query.Commodity}";

            if (!several && query.Tonnes is { } wanted)
            {
                nothing += $" in {wanted} tonne lots";
            }

            nothing += ".";

            if (answer.Horizon is { } horizon)
            {
                nothing +=
                    $" Those reach {horizon:0.#} light years of the {query.MaxDistance:0} you asked about, "
                    + "so there is more out there I have not looked at.";
            }
            else if (!answer.Complete)
            {
                // No distance, because there is none to give (#350).
                nothing +=
                    " I cannot say how far out the index looked, so that is not an answer for the "
                    + "whole radius — there is more I have not seen.";
            }

            if (answer.DroppedAsStale > 0)
            {
                nothing +=
                    $" {answer.DroppedAsStale} of the {answer.Considered} markets nearby were left out for "
                    + "quoting prices too old to trust rather than for having none.";
            }

            return nothing + AsAsked(query, maxPriceAge, askedPriceAge, askedLimit);
        }

        if (query.NearestFirst)
        {
            // Nearest first means the nearest is the answer (#296), and the ear now gets just enough of it to
            // go: what was searched for, the winning station, its system, and the distance to it (#325).
            var winner = answer.Offers[0];

            // Say where it measured from (#331).
            var nearest = CommunityGoalSearch.Whose(query.Tag) is { } whose
                ? $"Nearest to {near}, {whose}, for {verb} {what}: "
                  + $"{winner.Market.Station} ({winner.Market.System})"
                : $"Nearest for {verb} {what}, {winner.Market.Station} ({winner.Market.System})";

            if (answer.OriginKnown)
            {
                nearest += $", {winner.Distance:0.#} ly";
            }

            nearest += ".";

            if (!answer.OriginKnown)
            {
                nearest +=
                    " I could not place " + near + " from the markets I have, so this is ranked on price "
                    + "alone and the distance is unknown.";
            }

            // "Nearest" is the one claim a cut list cannot support (#350).
            if (!answer.Complete)
            {
                nearest +=
                    " The index did not send me everything inside that radius, so there may be a "
                    + "closer one it did not.";
            }

            return nearest;
        }

        var lines = new List<string>();

        foreach (var offer in answer.Offers)
        {
            var line = $"{offer.Market.Station} ({offer.Market.System})";

            if (answer.OriginKnown)
            {
                line += $", {offer.Distance:0.#} ly";
            }

            if (several)
            {
                line += Prices(query, offer);
            }
            else
            {
                line += query.Side == TradeSide.Buying
                    ? $", {offer.UnitPrice:N0} cr a tonne, {offer.Market.Quote(query.Commodity)?.Supply ?? 0:N0} in stock"
                    : $", pays {offer.UnitPrice:N0} cr a tonne, wants {offer.Market.Quote(query.Commodity)?.Demand ?? 0:N0}";
            }

            if (query.Wants.Any(want => want.Tonnes is not null))
            {
                line += $", {offer.Total:N0} cr for the load";
            }

            // The other half of "how far" (#296), said only when the index knows it: a pad 60,000 light
            // seconds out is the trip the Commander feels after the jump.
            if (offer.Market.DistanceToArrival is { } arrival)
            {
                line += $", {arrival:N0} Ls from the star";
            }

            line += $" — {Age(offer)}";

            lines.Add(line);
        }

        // The same rule on the way out (#156).
        var reach = answer.Horizon is { } far ? $"{far:0.#}" : $"{query.MaxDistance:0}";

        var heading = several
            ? $"{verb} {Series([.. query.Wants.Select(Load)])} within {reach} ly of {near}"
            : query.Tonnes is { } load
                ? $"{verb} {load} tonnes of {query.Commodity} within {reach} ly of {near}"
                : $"{verb} {query.Commodity} within {reach} ly of {near}";

        var report = $"Best for {heading}: " + string.Join("; ", lines) + ".";

        if (!answer.OriginKnown)
        {
            report +=
                " I could not place " + near + " from the markets I have, so these are ranked on price alone "
                + "and the distances are unknown.";
        }

        if (answer.DroppedAsStale > 0)
        {
            report += $" {answer.DroppedAsStale} more were left out for quoting prices too old to trust.";
        }

        // The heading above names the radius that was asked for, and a cut reply does not cover it (#350).
        if (!answer.Complete)
        {
            report +=
                $" That is the {answer.Considered} markets the index sent me rather than "
                + $"everything within {query.MaxDistance:0} light years, so there may be nearer stock "
                + "it did not send.";
        }

        report += AsAsked(query, maxPriceAge, askedPriceAge, askedLimit);

        report += " Prices are reported by other Commanders and can be out of date; supply moves fastest.";

        return report;
    }

    /// <summary>How many stations had each commodity on its own, and that none had them all.</summary>
    private static string Missing(CommodityQuery query, CommodityAnswer answer, string near)
    {
        var buying = query.Side == TradeSide.Buying;

        var where = answer.Horizon is null && answer.Complete
            ? $"within {query.MaxDistance:0} light years of {near}"
            : "in the markets the index sent me";

        var all = query.Wants.Count == 2 ? "both" : $"all {Spoken(query.Wants.Count)}";

        if (answer.Stocked.Count == 0)
        {
            return $"No station {(buying ? "sells" : "buys")} "
                   + $"{Series([.. query.Wants.Select(want => want.Commodity)])} together {where}";
        }

        var counts = answer.Stocked.Select((stock, at) => stock.Stations switch
        {
            0 => $"{(at == 0 ? "no station" : "none")} {(buying ? "sells" : "buys")} {stock.Commodity}",
            1 => $"{(at == 0 ? "1 station" : "1")} {(buying ? "sells" : "buys")} {stock.Commodity}",
            var many => $"{many}{(at == 0 ? " stations" : string.Empty)} {(buying ? "sell" : "buy")} {stock.Commodity}",
        });

        var said = Series([.. counts]);

        return $"{char.ToUpperInvariant(said[0])}{said[1..]}; none {(buying ? "sells" : "buys")} {all} {where}";

        static string Spoken(int count) => count switch
        {
            3 => "three",
            4 => "four",
            5 => "five",
            _ => count.ToString(CultureInfo.InvariantCulture),
        };
    }

    /// <summary>Every commodity's price at one station.</summary>
    private static string Prices(CommodityQuery query, CommodityOffer offer)
    {
        var priced = offer.Lots.Select(lot => $"{lot.Commodity} {lot.UnitPrice:N0} cr");

        return (query.Side == TradeSide.Buying ? ", " : ", pays ") + string.Join(", ", priced) + " a tonne";
    }

    /// <summary>One commodity as a heading names it: with its tonnage, where one was given.</summary>
    private static string Load(CommodityWant want) =>
        want.Tonnes is { } tonnes ? $"{tonnes} tonnes of {want.Commodity}" : want.Commodity;

    /// <summary>"Gold", "Gold and Painite", "Gold, Painite and Platinum".</summary>
    private static string Series(IReadOnlyList<string> items) => items.Count switch
    {
        0 => string.Empty,
        1 => items[0],
        _ => $"{string.Join(", ", items.Take(items.Count - 1))} and {items[^1]}",
    };

    /// <summary>
    /// The knobs the Commander turned, said back to them, and the one that could not be turned as far
    /// as they asked (#157).
    /// </summary>
    private static string AsAsked(
        CommodityQuery query, int maxPriceAge, int? askedPriceAge, int? askedLimit)
    {
        var refused = askedPriceAge is { } asked && asked > MaxPriceAgeHours;

        var turned = new List<string>();

        if (Math.Abs(query.MaxDistance - DefaultDistance) > 0.001)
        {
            turned.Add($"out to {query.MaxDistance:0.#} ly");
        }

        // Same rule as the radius above: a search that returned twelve and one that returned five read
        // identically otherwise (#178).
        if (query.Limit != DefaultLimit && LimitRefused(askedLimit).Length == 0)
        {
            turned.Add($"up to {query.Limit} results");
        }

        // Left out when the ask was refused, because the refusal below says the same number with the reason
        // attached.
        if (maxPriceAge != DefaultPriceAgeHours && !refused)
        {
            turned.Add(maxPriceAge == 0 ? "prices of any age" : $"prices up to {Span(maxPriceAge)} old");
        }

        if (query.IncludeCarriers)
        {
            turned.Add("fleet carriers included");
        }

        // The four from #296, under the same rule: said only when turned.
        if (query.MaxStationDistance is { } lightSeconds)
        {
            turned.Add($"pads within {lightSeconds:N0} Ls of the star");
        }

        if (query.MinAvailable is { } floor)
        {
            turned.Add(query.Side == TradeSide.Buying
                ? $"at least {floor:N0} in stock"
                : $"demand of at least {floor:N0}");
        }

        if (query.SurfaceStations)
        {
            turned.Add("surface stations included");
        }

        if (query.NearestFirst)
        {
            turned.Add("nearest first");
        }

        if (query.Reversed)
        {
            turned.Add(query.OrderBy == CommodityOrder.Distance ? "farthest first" : "worst price first");
        }

        var said = turned.Count > 0 ? $" Searched {string.Join(", ", turned)}." : string.Empty;

        if (refused)
        {
            said +=
                $" You asked for prices up to {Span(askedPriceAge!.Value)} old; max_price_age_hours "
                + $"stops at {MaxPriceAgeHours:N0} hours — {Span(MaxPriceAgeHours)} — and 0 means any age, so "
                + $"{MaxPriceAgeHours:N0} hours is what I searched.";
        }

        return said + LimitRefused(askedLimit);
    }

    private static readonly ToolParameter ReportAgeParameter = new()
    {
        Name = "max_report_age_hours",
        Type = ToolParameterType.Integer,
        Description = "Leave out reports older than this many hours, 1 to 8,760. Absent or 0 means any age.",
    };

    internal static readonly ToolParameter StationReportAgeParameter = new()
    {
        Name = "max_report_age_hours",
        Type = ToolParameterType.Integer,
        Description = "Leave out reports older than this many hours, 1 to 8,760. Default 72, three days; 0 means any age.",
    };

    /// <summary>
    /// Reads a report age: null hours for none, or an error sentence when out of range. An absent argument
    /// is <paramref name="whenAbsent"/> hours; 0 is any age.
    /// </summary>
    internal static string? ReportAge(ToolArguments arguments, string name, out int? hours, int? whenAbsent = null)
    {
        hours = null;

        if (!arguments.TryGetInt32(name, out var asked))
        {
            hours = whenAbsent;
            return null;
        }

        if (asked == 0)
        {
            return null;
        }

        if (asked is < 1 or > MaxPriceAgeHours)
        {
            return $"{name} runs from 1 to {MaxPriceAgeHours:N0} hours, and 0 or absent means any age; you gave {asked:N0}.";
        }

        hours = asked;
        return null;
    }

    /// <summary>The sentence naming the report age bound, or nothing where none applied.</summary>
    internal static string ReportAgeSaid(int? hours) =>
        hours is { } bound ? $" Only reports from the last {Span(bound)} were considered." : string.Empty;

    /// <summary>A stretch of hours in the words a Commander would use for it.</summary>
    private static string Span(int hours) => hours switch
    {
        >= 8_760 and var y when y % 8_760 == 0 => y / 8_760 == 1 ? "a year" : $"{y / 8_760} years",
        >= 48 and var d when d % 24 == 0 => $"{d / 24} days",
        1 => "an hour",
        _ => $"{hours:N0} hours",
    };

    /// <summary>
    /// How many results to return, and what the model asked for if it asked - the pair the answer needs
    /// to tell an honoured ask from a refused one (#178).
    /// </summary>
    private static int Limit(ToolArguments arguments, out int? asked)
    {
        asked = arguments.TryGetInt32("limit", out var wanted) ? wanted : null;

        return Math.Clamp(asked ?? DefaultLimit, MinLimit, MaxLimit);
    }

    /// <summary>The sentence a refused <c>limit</c> requires, or nothing at all where the ask was honoured.</summary>
    private static string LimitRefused(int? asked) => asked switch
    {
        > MaxLimit => $" You asked for {asked}; limit stops at {MaxLimit}, so that is what I looked for.",
        < MinLimit => $" You asked for {asked}; limit starts at {MinLimit}, so that is what I looked for.",
        _ => string.Empty,
    };

    private static string DistanceCapped(double? asked) => asked > BodyQuery.MaxDistanceCeiling
        ? $" I searched {BodyQuery.MaxDistanceCeiling:N0} light years, the furthest a body search goes."
        : string.Empty;

    /// <summary>How old one quote is, in the words a Commander would use.</summary>
    private static string Age(CommodityOffer offer)
    {
        if (offer.Market.UpdatedAt is not { } when)
        {
            return offer.IsTheirs ? "your own reading, undated" : "undated";
        }

        var whose = offer.IsTheirs ? "you saw it" : "reported";

        return $"{whose} {Since(DateTimeOffset.UtcNow - when)}";
    }

    /// <summary>How long ago a report was taken, in the words a Commander would use.</summary>
    internal static string Since(TimeSpan old) => old switch
    {
        { TotalHours: < 1 } => "within the hour",
        { TotalHours: < 24 } => $"{old.TotalHours:0} hours ago",
        { TotalDays: < 14 } => $"{old.TotalDays:0} days ago",
        _ => $"{old.TotalDays / 7:0} weeks ago",
    };

    /// <summary>
    /// A rare good's one station, and how much that station last reported on offer (#118). The quantity
    /// on offer is the ceiling per visit; it moves with the system's economic state, so no table holds
    /// it and the station and system are still answered where the index cannot be read.
    /// </summary>
    private static async Task<string> RareAsync(
        RareEntry rare,
        ITradePlanService? trade,
        Configuration.SettingsService settings,
        Func<DateTimeOffset>? now,
        CancellationToken cancellationToken)
    {
        var where = $"{rare.Name} is a rare good, sold at {rare.Station} in {rare.System} and nowhere else.";

        var quote = trade is not null
            ? await QuoteOrNothing(trade, rare, cancellationToken).ConfigureAwait(false)
            : null;

        if (quote is null)
        {
            return where
                   + " The amount on offer per visit is set by the station and I have no recent report of"
                   + " it. That amount, whatever it is on the day, is the ceiling on what can be bought in"
                   + " one visit.";
        }

        var reported = quote.UpdatedAt is { } when
            ? Since((now?.Invoke() ?? DateTimeOffset.UtcNow) - when)
            : "undated";

        return where
               + $" Last reported stock {quote.Stock.ToString("N0", CultureInfo.InvariantCulture)},"
               + $" {reported}. How much is on offer per visit is set by the station's economic state and"
               + " can be far higher in a boom; that amount is the ceiling on what can be bought in one"
               + " visit.";
    }

    /// <summary>Null wherever the index cannot be read, since the station and system still can be.</summary>
    private static async Task<StationQuote?> QuoteOrNothing(
        ITradePlanService trade,
        RareEntry rare,
        CancellationToken cancellationToken)
    {
        try
        {
            return await trade.QuoteAsync(rare.MarketId, rare.Symbol, cancellationToken).ConfigureAwait(false);
        }
        catch (GalaxyUnavailableException)
        {
            return null;
        }
    }

    private static async Task<ToolResult> FindBodyAsync(
        IGalaxyService? galaxy,
        Func<string?> currentSystem,
        Func<Journal.StarPosition?>? currentPosition,
        Configuration.SettingsService settings,
        GalaxySearchBoard? searches,
        Action<SearchHistoryEntry>? remember,
        Func<DateTimeOffset>? now,
        Func<long, CancellationToken, Journal.OwnSystem?>? ownScans,
        ToolArguments arguments,
        CancellationToken cancellationToken)
    {
        if (galaxy is null)
        {
            return ToolResult.Error(Unavailable);
        }

        var near = arguments.Text("near") ?? currentSystem();

        if (string.IsNullOrWhiteSpace(near))
        {
            return ToolResult.Error(
                "I don't know where the Commander is right now, so I need a system to search out from.");
        }

        var filters = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var filter in GalaxyFilters.For(GalaxySearchKind.Bodies))
        {
            if (arguments.TryGetString(filter.Name, out var value) && !string.IsNullOrWhiteSpace(value))
            {
                filters[filter.Name] = value;
            }
        }

        var request = new BodyRequest
        {
            ReferenceSystem = near,
            Subtype = Text(arguments, "body_type"),
            Signal = Text(arguments, "signal"),
            SignalCount = Count(arguments, "signal_count"),
            RingSignal = Text(arguments, "hotspot"),
            RingSignalCount = Count(arguments, "hotspot_count"),
            RingType = Text(arguments, "ring_type"),
            RingsExactly = arguments.Boolean("rings_exactly"),
            ReserveLevel = Text(arguments, "reserve_level"),
            Landable = arguments.Boolean("landable"),
            Terraformable = arguments.Boolean("terraformable"),
            Luminosity = Text(arguments, "luminosity"),
            CodexEntry = Text(arguments, "codex_entry"),
            Region = Text(arguments, "region"),
            Volcanism = Text(arguments, "volcanism"),
            Atmosphere = Text(arguments, "atmosphere"),
            TidallyLocked = arguments.Boolean("tidally_locked"),
            Gravity = Text(arguments, "gravity"),
            Temperature = Text(arguments, "temperature"),
            MaxArrivalDistance = arguments.Double("max_arrival_distance"),
            Material = Text(arguments, "material"),
            OrderBy = Text(arguments, "order_by"),
            Order = Text(arguments, "order"),
            Filters = filters,
            MaxDistance = arguments.Double("max_distance"),
            Size = arguments.TryGetInt32("limit", out var limit) ? limit : DefaultLimit,
            Page = PageAsked(arguments),
        };

        if (!BodyQuery.TryParse(request, out var query, out var failure))
        {
            return ToolResult.Error(failure);
        }

        var from = OwnPosition(arguments, currentSystem, currentPosition);

        if (from is { } point)
        {
            query = query with { ReferenceSystem = null, ReferencePosition = point };
        }

        try
        {
            var found = await galaxy.FindBodiesAsync(query, cancellationToken).ConfigureAwait(false);
            var result = query.Keep(
                await Task.Run(() => Journal.OwnBodySearch.Apply(found, query, ownScans, cancellationToken), cancellationToken)
                    .ConfigureAwait(false));

            if (from is not null)
            {
                result = result with { Reference = result.Reference ?? near };
            }

            var said = Describe(result, query) + DistanceCapped(arguments.Double("max_distance"));

            var posting = new GalaxySearchPosting(
                GalaxySearchKind.Bodies,
                SearchArguments(arguments),
                result.Reference,
                result,
                said,
                now?.Invoke() ?? DateTimeOffset.UtcNow) { Pages = query.Page, More = result.More };

            Answered(searches, remember, "find_body", posting);

            return ToolResult.Ok(said) with { Page = PageRef.Search(GalaxySearchKind.Bodies) };
        }
        catch (GalaxyUnavailableException ex)
        {
            return ToolResult.Error(ex.Message);
        }
    }

    /// <summary>
    /// How anything named is acquired: the method first, from <see cref="AcquisitionGuide"/>, then at
    /// most one search for where.
    /// </summary>
    private static async Task<ToolResult> HowToGetAsync(
        IGalaxyService? galaxy,
        ITradePlanService? trade,
        Func<string?> currentSystem,
        Configuration.SettingsService settings,
        Func<Journal.CommanderGameState?>? gameState,
        ToolArguments arguments,
        CancellationToken cancellationToken)
    {
        if (!arguments.TryGetString("item", out var item) || string.IsNullOrWhiteSpace(item))
        {
            return ToolResult.Error("Name a thing to get.");
        }

        var trimmed = item.Trim();
        var acquisition = AcquisitionGuide.For(trimmed);

        if (acquisition is null)
        {
            var near = AcquisitionGuide.Near(trimmed);

            return ToolResult.Ok(near.Count == 0
                ? $"I don't know anything called '{trimmed}'."
                : $"I don't know anything called '{trimmed}'. Did you mean {string.Join(", ", near)}?");
        }

        // A commodity defaults to a market even where the table names no method for it; everything else
        // with nothing named is not a search that can help.
        if (acquisition.Methods.Count == 0 && acquisition.Kind != AcquisitionKind.Commodity)
        {
            return ToolResult.Ok($"I know {acquisition.Name}, but I have no sourcing for it.");
        }

        var said = HowToGetSaid(acquisition, gameState?.Invoke()?.Pledge);

        if (galaxy is null)
        {
            return ToolResult.Ok(said);
        }

        var near2 = arguments.Text("near")?.Trim() ?? currentSystem();

        if (string.IsNullOrWhiteSpace(near2))
        {
            return ToolResult.Ok(said);
        }

        try
        {
            var search = await HowToGetSearch(acquisition, galaxy, trade, near2, cancellationToken)
                .ConfigureAwait(false);

            return ToolResult.Ok(search is null ? said : $"{said} {search}");
        }
        catch (GalaxyUnavailableException)
        {
            return ToolResult.Ok(said);
        }
    }

    /// <summary>What the thing is, its methods in words, the Gate, the Powerplay rank, and the Detail — in that order.</summary>
    private static string HowToGetSaid(Acquisition acquisition, Journal.PowerplayPledge? pledge)
    {
        var said = new StringBuilder();

        said.Append(acquisition.Name).Append(" is ").Append(KindWords(acquisition.Kind)).Append('.');

        if (acquisition.Methods.Count > 0)
        {
            said.Append(' ')
                .Append(SpokenText.Capitalised(string.Join(", or ", acquisition.Methods.Select(method => MethodSaid(acquisition, method)))))
                .Append('.');
        }

        if (acquisition.Gate is { Length: > 0 } gate)
        {
            said.Append(" It needs ").Append(gate).Append('.');
        }

        if (PowerplayUnlockSaid(acquisition, pledge) is { } unlock)
        {
            said.Append(' ').Append(unlock);
        }

        if (acquisition.Detail is { Length: > 0 } detail)
        {
            said.Append(' ').Append(detail);

            if (!detail.EndsWith('.'))
            {
                said.Append('.');
            }
        }

        return said.ToString();
    }

    /// <summary>The method in words; ring mining names the ring types the material comes from.</summary>
    private static string MethodSaid(Acquisition acquisition, AcquisitionMethod method)
    {
        if (method != AcquisitionMethod.RingMining)
        {
            return AcquisitionWords.Of(method);
        }

        var rows = RingMaterials.For(acquisition.Name);

        return RingMaterials.Phrase(rows) is { } phrase
            ? (rows[0].Method == MiningMethod.Core ? "cracked from core asteroids in " : "mined from ") + phrase
            : AcquisitionWords.Of(method);
    }

    /// <summary>The rank a Power unlocks a Powerplay module at, said against the pledge; null for any other item.</summary>
    private static string? PowerplayUnlockSaid(Acquisition acquisition, Journal.PowerplayPledge? pledge)
    {
        if (acquisition.Kind != AcquisitionKind.Module)
        {
            return null;
        }

        var entitlement = EliteSpecifications.Modules
            .FirstOrDefault(module => string.Equals(module.Name, acquisition.Name, StringComparison.Ordinal)
                && module.NeedsPledge)
            ?.Entitlement;

        if (entitlement is null)
        {
            return null;
        }

        if (pledge is { IsPledged: true })
        {
            if (PowerplayRanks.RankUnlocking(pledge.Power, entitlement) is not { } unlockRank)
            {
                return null;
            }

            var power = PowerplayRanks.RewardsFor(pledge.Power)[0].Power;
            var unlocks = $"{power} unlocks it at rank {unlockRank}";

            if (pledge.Rank <= 0)
            {
                return $"{unlocks}.";
            }

            if (pledge.Rank >= unlockRank)
            {
                return $"{unlocks}, and you are rank {pledge.Rank}.";
            }

            var shortBy = pledge.Merits is { } merits && PowerplayRanks.MeritsNeeded(unlockRank) is { } needed
                ? Math.Max(0, needed - merits)
                : 0;

            return shortBy > 0
                ? $"{unlocks}; you are rank {pledge.Rank}, {shortBy:N0} merits short."
                : $"{unlocks}; you are rank {pledge.Rank}.";
        }

        var soonest = PowerplayRanks.Powers
            .Select(power => (Power: power, Rank: PowerplayRanks.RankUnlocking(power, entitlement)))
            .Where(entry => entry.Rank is not null)
            .OrderBy(entry => entry.Rank)
            .FirstOrDefault();

        return soonest.Rank is { } soonestRank
            ? $"Every Power unlocks it; {soonest.Power} soonest, at rank {soonestRank}."
            : null;
    }

    /// <summary>At most one search, the first rule below that applies; null where none does.</summary>
    private static async Task<string?> HowToGetSearch(
        Acquisition acquisition,
        IGalaxyService galaxy,
        ITradePlanService? trade,
        string near,
        CancellationToken cancellationToken)
    {
        if (acquisition.Kind is AcquisitionKind.Ship or AcquisitionKind.Module
            && (acquisition.Methods.Contains(AcquisitionMethod.Shipyard)
                || acquisition.Methods.Contains(AcquisitionMethod.Outfitting)))
        {
            if (!StationQuery.TryParse(
                    near,
                    acquisition.Kind == AcquisitionKind.Module ? acquisition.Name : null,
                    null,
                    null,
                    acquisition.Kind == AcquisitionKind.Ship ? acquisition.Name : null,
                    false,
                    DefaultDistance,
                    1,
                    out var query,
                    out _))
            {
                return null;
            }

            var stations = await galaxy
                .FindStationsAsync(query with { Unbounded = true }, cancellationToken)
                .ConfigureAwait(false);

            return NearestSeller(stations);
        }

        if (acquisition.Kind == AcquisitionKind.Commodity
            && (acquisition.Methods.Count == 0 || acquisition.Methods.Contains(AcquisitionMethod.Market)))
        {
            if (trade is null)
            {
                return null;
            }

            var query = new CommodityQuery(
                acquisition.Name, TradeSide.Buying, null, DefaultDistance, false, false, 1, null, null, false,
                CommodityOrder.Distance, null);

            var answer = await trade
                .FindCommodityAsync(new CommoditySearch(near, null, query, DefaultPriceAgeHours), cancellationToken)
                .ConfigureAwait(false);

            if (answer.Offers.Count == 0)
            {
                var nothing = $"Nothing within {DefaultDistance:0} light years of {near} trades it.";

                return acquisition.Methods.Count == 0
                    ? nothing + " I have no other sourcing for it."
                    : nothing;
            }

            var winner = answer.Offers[0];

            return $"Nearest: {winner.Market.Station} ({winner.Market.System}), {winner.Distance:0.#} ly.";
        }

        if (acquisition.Methods.Contains(AcquisitionMethod.RingMining)
            && BodyCatalogue.MatchRingSignal(acquisition.Name) is not null)
        {
            if (!BodyQuery.TryParse(
                    new BodyRequest
                    {
                        ReferenceSystem = near,
                        RingSignal = acquisition.Name,
                        MaxDistance = DefaultDistance,
                        Size = 1,
                    },
                    out var query,
                    out _))
            {
                return null;
            }

            var bodies = await galaxy.FindBodiesAsync(query, cancellationToken).ConfigureAwait(false);

            return bodies.Bodies.Count == 0
                ? $"Nothing within {DefaultDistance:0} light years of {near} has that in its rings."
                : $"Nearest: {bodies.Bodies[0].Name} ({bodies.Bodies[0].SystemName})"
                  + (bodies.Bodies[0].Distance is { } distance ? $", {distance:0.#} ly." : ".");
        }

        if (acquisition.Methods.Contains(AcquisitionMethod.MaterialTrader))
        {
            var category = MaterialCatalogue.Find(acquisition.Name)?.Category;

            var stations = await galaxy
                .FindStationsAsync(StationQuery.ForTrader(near, category, DefaultDistance, 1), cancellationToken)
                .ConfigureAwait(false);

            return NearestStation(stations, DefaultDistance);
        }

        return null;
    }

    private const int FewSellers = 20;

    private static string NearestSeller(StationSearchResult result)
    {
        if (result.Total == 0 || result.Stations.Count == 0)
        {
            return "No station is reported to sell it.";
        }

        var nearest = result.Stations[0];
        var said = $"Nearest: {nearest.Name} ({nearest.SystemName})"
                   + (nearest.Distance is { } distance ? $", {distance:0.#} ly." : ".");

        return result.Total <= FewSellers && !result.Uncounted
            ? said + (result.Total == 1
                ? " Only 1 station is reported to sell it."
                : $" Only {result.Total} stations are reported to sell it.")
            : said;
    }

    private static string NearestStation(StationSearchResult result, double maxDistance) =>
        result.Stations.Count == 0
            ? $"Nowhere within {maxDistance:0} light years is reported to sell it."
            : $"Nearest: {result.Stations[0].Name} ({result.Stations[0].SystemName})"
              + (result.Stations[0].Distance is { } distance ? $", {distance:0.#} ly." : ".");

    private static string KindWords(AcquisitionKind kind) => kind switch
    {
        AcquisitionKind.Ship => "a ship",
        AcquisitionKind.Module => "a module",
        AcquisitionKind.Suit => "a suit",
        AcquisitionKind.HandWeapon => "a hand weapon",
        AcquisitionKind.SuitTool => "a suit tool",
        AcquisitionKind.SuitModification => "a suit modification",
        AcquisitionKind.WeaponModification => "a weapon modification",
        AcquisitionKind.Material => "an engineering material",
        AcquisitionKind.ShipLocker => "an Odyssey ship-locker item",
        AcquisitionKind.Commodity => "a market commodity",
        AcquisitionKind.RareCommodity => "a rare commodity",
        _ => "something",
    };

    private static string? Text(ToolArguments arguments, string name) =>
        arguments.TryGetString(name, out var value) ? value : null;

    private static int? Count(ToolArguments arguments, string name) =>
        arguments.TryGetInt32(name, out var value) ? value : null;

    /// <summary>Body results as prose, and it reads differently depending on what was asked.</summary>
    internal static string Describe(BodySearchResult result, BodyQuery query)
    {
        if (result.Bodies.Count == 0)
        {
            if (query.Page > 1)
            {
                return NothingOnPage(query.Page, result.More);
            }

            var where = query.Region is { } region ? $"in {region} " : string.Empty;
            var range = query.NoDistanceLimit ? string.Empty : $"within {query.MaxDistance:N0} light years ";

            return $"Nothing {range}{where}matches that" + (query.CodexEntry is { } none ? $", with {none} recorded." : ".");
        }

        var report = new StringBuilder();

        if (query.OrderByMaterial)
        {
            var among = Math.Min(result.Total, BodyQuery.RichestOf);

            report.Append(
                $"{GalaxyQuery.SayTotal(result.Total)} bod{(result.Total == 1 ? "y" : "ies")} matched; here are the richest "
                + $"{result.Bodies.Count} in {query.Material} among the nearest {among}");
        }
        else if (query.Page > 1)
        {
            report.Append(PageLead("Bodies", query.Page, query.Limit, result.Bodies.Count, result.Total));
        }
        else
        {
            report.Append(result.Total == result.Bodies.Count
                ? $"{GalaxyQuery.SayTotal(result.Total)} bod{(result.Total == 1 ? "y" : "ies")} matched"
                : $"{GalaxyQuery.SayTotal(result.Total)} bodies matched; {Ranked(query.Sort, result.Bodies.Count)}");
        }

        if (query.CodexEntry is { } entry)
        {
            report.Append($", with {entry} recorded");
        }

        if (query.Region is { } searched)
        {
            report.Append($", in {searched}");
        }

        if (result.Reference is not null)
        {
            report.Append($", measured from {result.Reference}");
        }

        report.AppendLine(".");

        foreach (var body in result.Bodies)
        {
            report.AppendLine();
            report.Append($"{body.Name} in {body.SystemName}");

            if (body.Distance is not null)
            {
                report.Append($" — {body.Distance.Value.ToString("N2", CultureInfo.InvariantCulture)} ly");
            }

            if (body.DistanceToArrival is not null)
            {
                report.Append(
                    $", {body.DistanceToArrival.Value.ToString("N0", CultureInfo.InvariantCulture)} ls from arrival");
            }

            var facts = new List<string>();

            if (body.Subtype is not null)
            {
                facts.Add(body.TypeUnconfirmed ? body.Subtype + ", type unconfirmed" : body.Subtype);
            }

            if (body.IsLandable)
            {
                facts.Add("landable");
            }

            if (body.TerraformingState is not null and not "Not terraformable")
            {
                facts.Add(body.TerraformingState.ToLowerInvariant());
            }

            if (query.IsAboutRings && body.ReserveLevel is not null)
            {
                facts.Add($"{body.ReserveLevel.ToLowerInvariant()} reserves");
            }

            facts.AddRange(Asked(body, query));

            if (facts.Count > 0)
            {
                report.Append($"; {string.Join(", ", facts)}");
            }

            if (query.IsAboutRings)
            {
                DescribeRings(report, body, query.RingSignal);
            }
            else if (body.Signals.Count > 0)
            {
                report.Append("; " + string.Join(
                    ", ",
                    body.Signals.Select(signal => $"{signal.Count} {signal.Kind.ToLowerInvariant()}")));
            }
        }

        return report.ToString().TrimEnd() + LastPage(query.Page, result.More);
    }

    /// <summary>The body's value for each new filter the query asked about.</summary>
    private static IEnumerable<string> Asked(BodySummary body, BodyQuery query)
    {
        if (query.Material is { } material && body.Share(material) is { } share)
        {
            yield return $"{share.ToString("0.##", CultureInfo.InvariantCulture)}% {material}";
        }

        if (query.Volcanism is not null && body.Volcanism is not null)
        {
            yield return body.Volcanism.ToLowerInvariant();
        }

        if (query.Atmosphere is not null && body.Atmosphere is not null)
        {
            yield return $"{body.Atmosphere.ToLowerInvariant()} atmosphere";
        }

        if ((query.GravityMin ?? query.GravityMax) is not null && body.Gravity is { } gravity)
        {
            yield return $"{gravity.ToString("0.##", CultureInfo.InvariantCulture)} g";
        }

        if ((query.TemperatureMin ?? query.TemperatureMax) is not null && body.SurfaceTemperature is { } kelvin)
        {
            yield return $"{kelvin.ToString("N0", CultureInfo.InvariantCulture)} K";
        }

        if (query.TidallyLocked is true && body.IsTidallyLocked)
        {
            yield return "tidally locked";
        }
    }

    private static void DescribeRings(StringBuilder report, BodySummary body, string? wanted)
    {
        foreach (var ring in body.Rings)
        {
            // Only the rings that carry what was asked for.
            var hotspots = wanted is null
                ? ring.Hotspots
                : [.. ring.Hotspots.Where(hotspot =>
                    string.Equals(hotspot.Material, wanted, StringComparison.OrdinalIgnoreCase))];

            if (hotspots.Count == 0)
            {
                continue;
            }

            report.AppendLine();
            report.Append($"  {ring.Name}");

            if (ring.Type is not null)
            {
                report.Append($" ({ring.Type})");
            }

            report.Append(": " + string.Join(
                ", ",
                hotspots.Select(hotspot => $"{hotspot.Count} {hotspot.Material}")));

            // Hotspots are crowd-reported like outfitting stock, and a report nobody has refreshed since the
            // last balance pass is a claim about a ring rather than a fact about one.
            if (ring.SignalsSeen is { } seen)
            {
                report.Append($", reported {seen:yyyy-MM-dd}");
            }
        }
    }

    /// <summary>"here are the nearest 5", or the order the results were sorted in.</summary>
    private static string Ranked(SearchSort? sort, int count) =>
        sort?.Words is { } words
            ? $"here are {count}, ordered {words.ToLowerInvariant()}"
            : $"here are the nearest {count}";

    /// <summary>"Systems 26 to 50 of 1234", the lead of a later page.</summary>
    private static string PageLead(string kind, int page, int size, int count, int total)
    {
        var first = ((page - 1) * size) + 1;

        return $"{kind} {first.ToString(CultureInfo.InvariantCulture)} to "
               + $"{(first + count - 1).ToString(CultureInfo.InvariantCulture)} of {GalaxyQuery.SayTotal(total)}";
    }

    /// <summary>"Stations 1 to 5 of those listing a 2F Multi-Cannon, gimballed": the lead of an answer whose stations the service did not count.</summary>
    private static string UncountedLead(StationQuery query, int count)
    {
        var first = ((query.Page - 1) * query.Size) + 1;
        var span = count == 1
            ? $"Station {first.ToString(CultureInfo.InvariantCulture)}"
            : $"Stations {first.ToString(CultureInfo.InvariantCulture)} to {(first + count - 1).ToString(CultureInfo.InvariantCulture)}";

        return $"{span} of those listing {Describe(query)}";
    }

    /// <summary>The answer to an uncounted search that kept no station; it says nothing of the stations it did not read.</summary>
    private static string UncheckedNone(StationQuery query) =>
        $"No station I checked lists {Describe(query)}{(query.Page > 1 ? " past the ones already shown" : string.Empty)}.";

    /// <summary>The answer to a later page that kept no rows.</summary>
    private static string NothingOnPage(int page, bool more) =>
        more
            ? $"Page {page} added nothing; page {page + 1} continues the search."
            : "Nothing more matched that search.";

    /// <summary>The sentence closing a later page that is the last.</summary>
    private static string LastPage(int page, bool more) =>
        page > 1 && !more ? " That is the last of them." : string.Empty;

    /// <summary>One sentence naming the Stronghold Carriers the Commander cannot dock at that were left out; empty when none were.</summary>
    internal static string LeftOutSaid(int leftOut, bool pledged) =>
        leftOut > 0
            ? $" Left out {leftOut} Stronghold Carrier{(leftOut == 1 ? "" : "s")}"
              + (pledged ? " of other Powers." : ", which dock only pledged Commanders.")
            : string.Empty;

    /// <summary>One sentence naming the stations left out because their last shipyard report on EDSM lacks the hull; empty when none were.</summary>
    internal static string StockLeftOutSaid(int leftOut, string? ship) =>
        leftOut > 0 && ship is not null
            ? $" Left out {leftOut} station{(leftOut == 1 ? "" : "s")} whose last shipyard report on EDSM has the {ship} out of stock."
            : string.Empty;

    /// <summary>Station results as prose, with the age of the data said out loud.</summary>
    internal static string Describe(StationSearchResult result, StationQuery query, Journal.RankState? ranks = null)
    {
        if (result.Refusal is not null)
        {
            return result.Refusal;
        }

        var wanted = Describe(query);

        if (result.Stations.Count == 0)
        {
            return (result.Uncounted
                    ? UncheckedNone(query)
                    : $"Nowhere within {query.MaxDistance:N0} light years is reported to sell {wanted}.")
                + VehicleNotes(query, stations: false);
        }

        var report = new StringBuilder();

        report.AppendLine(result.Uncounted
            ? $"{UncountedLead(query, result.Stations.Count)}, nearest first."
            : result.Total == result.Stations.Count
            ? $"{GalaxyQuery.SayTotal(result.Total)} station{(result.Total == 1 ? "" : "s")} sell {wanted}."
            : $"{GalaxyQuery.SayTotal(result.Total)} stations sell {wanted}; here are the nearest {result.Stations.Count}.");

        if (VehicleNotes(query, stations: true) is { Length: > 0 } vehicles)
        {
            report.AppendLine(vehicles.TrimStart());
        }

        if (query.Ship is not null)
        {
            report.AppendLine(CrowdReported);

            if (HullRankSaid(query.Ship, ranks) is { } rank)
            {
                report.AppendLine(rank);
            }
        }

        foreach (var station in result.Stations)
        {
            report.AppendLine();
            report.Append($"{station.Name} in {station.SystemName}");

            if (station.Distance is not null)
            {
                report.Append($" — {station.Distance.Value.ToString("N2", CultureInfo.InvariantCulture)} ly");
            }

            if (station.DistanceToArrival is not null)
            {
                report.Append(
                    $", {station.DistanceToArrival.Value.ToString("N0", CultureInfo.InvariantCulture)} ls from arrival");
            }

            if (station.Type is not null)
            {
                report.Append($"; {station.Type}");
            }

            if (station.HasLargePad)
            {
                report.Append("; large pad");
            }

            if (station.StockLastSeen is not null)
            {
                report.Append($"; stock last reported {station.StockLastSeen.Value:yyyy-MM-dd}");
            }
        }

        return report.ToString().TrimEnd();
    }

    private const string CrowdReported =
        "Shipyard stock is as other Commanders' tools last reported it, checked on EDSM for the nearest stations, up to fifteen.";

    /// <summary>The navy rank a hull needs when the Commander is below it, or null.</summary>
    private static string? HullRankSaid(string ship, Journal.RankState? ranks)
    {
        var hull = EliteSpecifications.Ship(ship);

        if (NavalRanks.Gate(hull?.Requirement) is not { } gate)
        {
            return null;
        }

        var navy = gate.Navy.ToString();
        var needed = (gate.Navy == Navy.Empire ? NavalRanks.EmpireName(gate.Rank) : NavalRanks.FederationName(gate.Rank))
                     ?? gate.Rank.ToString(CultureInfo.InvariantCulture);
        var said = $"The {hull!.Name} needs {navy} rank {needed}.";

        if (ranks is not { IsKnown: true })
        {
            return said;
        }

        var held = ranks.For(navy)?.Rank ?? 0;

        return held >= gate.Rank ? null : $"{said} {MissionTypes.Holding(navy, ranks)}";
    }

    /// <summary>A station search's answer: each station's place, type, largest pad and the asked-for services it has.</summary>
    internal static string DescribeStations(StationSearchResult result, StationQuery query)
    {
        if (result.Refusal is not null)
        {
            return result.Refusal;
        }

        if (result.Stations.Count == 0)
        {
            return (result.Uncounted && !result.More
                    ? UncheckedNone(query)
                    : query.Page > 1
                    ? NothingOnPage(query.Page, result.More)
                    : $"No station within {query.MaxDistance:N0} light years matched that search.")
                + VehicleNotes(query, stations: false);
        }

        var askedFaction = query.Criteria.Any(criterion => criterion.Filter.Kind == GalaxyFilterKind.Name);
        var askedState = query.Criteria.Any(criterion => criterion.Filter.Name == "station_state");
        var report = new StringBuilder();

        report.Append(result.Uncounted
            ? UncountedLead(query, result.Stations.Count)
            : query.Page > 1
            ? PageLead("Stations", query.Page, query.Size, result.Stations.Count, result.Total)
            : result.Total == result.Stations.Count
            ? $"{GalaxyQuery.SayTotal(result.Total)} station{(result.Total == 1 ? "" : "s")} matched"
            : $"{GalaxyQuery.SayTotal(result.Total)} stations matched; {Ranked(query.Sort, result.Stations.Count)}");

        if (result.Reference is not null)
        {
            report.Append($", measured from {result.Reference}");
        }

        report.AppendLine(".");

        if (VehicleNotes(query, stations: true) is { Length: > 0 } vehicles)
        {
            report.AppendLine(vehicles.TrimStart());
        }

        foreach (var station in result.Stations)
        {
            report.AppendLine();
            report.Append($"{station.Name} in {station.SystemName}");

            if (station.IsStrongholdCarrier && station.ControllingPower is { Length: > 0 } carrierPower)
            {
                report.Append($" ({carrierPower})");
            }

            if (station.Distance is not null)
            {
                report.Append($" — {station.Distance.Value.ToString("N2", CultureInfo.InvariantCulture)} ly");
            }

            if (station.Type is not null)
            {
                report.Append($"; {station.Type}");
            }

            var largest = station.KnownPads.Count > 0
                ? station.KnownPads[^1]
                : station.HasLargePad ? PadSize.Large : (PadSize?)null;

            if (largest is not null)
            {
                report.Append($"; {largest.Value.ToString().ToLowerInvariant()} pad");
            }

            if (station.DistanceToArrival is not null)
            {
                report.Append(
                    $"; {station.DistanceToArrival.Value.ToString("N0", CultureInfo.InvariantCulture)} ls from arrival");
            }

            var has = query.Services
                .Where(service => station.Services.Contains(service, StringComparer.OrdinalIgnoreCase))
                .Select(service => StationQuery.ServiceNames.First(name => name.Field == service).Name)
                .ToList();

            if (has.Count > 0)
            {
                report.Append($"; has {string.Join(", ", has)}");
            }

            if (askedFaction && station.ControllingFaction is not null)
            {
                report.Append($"; controlled by {station.ControllingFaction}");
            }

            if (askedState && station.ReportedState is { } state)
            {
                report.Append($"; {state}");
            }
        }

        return report.ToString().TrimEnd() + LastPage(query.Page, result.More);
    }

    /// <summary>What each vehicle asked for does not have reported; empty for none.</summary>
    private static string VehicleNotes(StationQuery query, bool stations) =>
        OutfittingVehicle.Notes(query.Modules.Select(module => module.Name), stations);

    private static string Describe(StationQuery query)
    {
        var wanted = query.Modules.Select(module => module.Said).ToList();

        if (query.Ship is not null)
        {
            wanted.Add(query.Ship);
        }

        return wanted.Count == 0 ? "that" : string.Join(" and ", wanted);
    }

    internal const string Unavailable =
        "Galaxy search is not available, so I can't look that up.";

    /// <summary>The result as prose.</summary>
    internal static string Describe(GalaxySearchResult result, GalaxyQuery query)
    {
        // Only a faction search names factions, and only a power search names powers, so other answers stay short.
        var asked = query.Criteria
            .Where(criterion => criterion.Filter.Kind == GalaxyFilterKind.Name)
            .SelectMany(criterion => criterion.Choices)
            .FirstOrDefault();

        var askedPower = query.Criteria.Any(criterion => criterion.Filter.Name is "power" or "power_state" or "acquiring_power");

        var presence = query.Criteria.Where(criterion => criterion.Filter.Presence is not null).ToList();

        if (result.Systems.Count == 0)
        {
            return result.CheckedOnly is { } read
                ? $"No {(query.Page > 1 ? "further " : string.Empty)}system I checked lists "
                  + $"{string.Join(" or ", query.ConfirmedStates ?? [])} as active. {GalaxyQuery.SayChecked(read)}"
                : query.Page > 1 ? NothingOnPage(query.Page, result.More) : "Nothing matched that search.";
        }

        // An uncounted search that did not reach the service's last row knows only what it has kept.
        var soFar = result.Uncounted && (result.More || result.CheckedOnly is not null);

        var report = new StringBuilder();

        report.Append(query.Page > 1
            ? PageLead("Systems", query.Page, query.Size, result.Systems.Count, result.Total) + (soFar ? " found so far" : string.Empty)
            : soFar
            ? $"{GalaxyQuery.SayTotal(result.Total)} system{(result.Total == 1 ? "" : "s")} found so far"
              + (result.Total > result.Systems.Count ? $"; {Ranked(query.Sort, result.Systems.Count)}" : string.Empty)
            : result.Total == result.Systems.Count
            ? $"{GalaxyQuery.SayTotal(result.Total)} system{(result.Total == 1 ? "" : "s")} matched"
            : $"{GalaxyQuery.SayTotal(result.Total)} systems matched; {Ranked(query.Sort, result.Systems.Count)}");

        if (result.Reference is not null)
        {
            report.Append($", measured from {result.Reference}");
        }

        report.AppendLine(".");

        foreach (var system in result.Systems)
        {
            report.AppendLine();
            report.Append(system.Name);

            if (system.Distance is not null)
            {
                report.Append($" — {system.Distance.Value.ToString("N2", CultureInfo.InvariantCulture)} ly");
            }

            var facts = new List<string>();

            if (system.Allegiance is not null)
            {
                facts.Add(system.Allegiance);
            }

            if (system.Government is not null)
            {
                facts.Add(system.Government);
            }

            if (system.PrimaryEconomy is not null)
            {
                facts.Add(system.PrimaryEconomy);
            }

            if (system.Security is not null)
            {
                facts.Add($"{system.Security} security");
            }

            if (system.Population is > 0)
            {
                facts.Add($"population {system.Population.Value.ToString("N0", CultureInfo.InvariantCulture)}");
            }

            if (system.StationCount is > 0)
            {
                facts.Add($"{system.StationCount} station{(system.StationCount == 1 ? "" : "s")}");
            }

            if (system.NeedsPermit)
            {
                facts.Add("permit required");
            }

            if (askedPower)
            {
                if (system.ControllingPower is not null)
                {
                    facts.Add(system.ControllingPower);
                }

                if (system.PowerState is not null)
                {
                    facts.Add(system.PowerState);
                }

                foreach (var conflict in system.Acquiring)
                {
                    facts.Add($"{conflict.Power} acquiring, {PowerConflicts.Percent(conflict.Progress)}");
                }
            }

            if (facts.Count > 0)
            {
                report.Append($"; {string.Join(", ", facts)}");
            }

            if (asked is not null || presence.Count > 0)
            {
                if (system.ControllingFaction is not null)
                {
                    report.Append($"; controlled by {system.ControllingFaction}");
                }

                if (asked is not null && system.Factions.FirstOrDefault(faction =>
                        string.Equals(faction.Name, asked, StringComparison.OrdinalIgnoreCase)) is { Influence: { } influence } present)
                {
                    report.Append(
                        $"; {present.Name} at {(influence * 100).ToString("0.0", CultureInfo.InvariantCulture)}% influence");
                }

                if (system.ReportedAt is not null)
                {
                    report.Append($"; reported {system.ReportedAt.Value:yyyy-MM-dd}");
                }
            }
        }

        return report.ToString().TrimEnd()
               + (result.CheckedOnly is { } matches
                   ? $" {GalaxyQuery.SayChecked(matches)}"
                   : LastPage(query.Page, result.More));
    }
}
