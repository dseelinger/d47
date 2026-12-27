using System.Globalization;
using D47.Core.Configuration;
using D47.Core.Ships;

namespace D47.Core.Capabilities.Builtin;

/// <summary>The fleet, and what the Commander wants doing to it (Phase 26, "Ships").</summary>
public static class ShipsCapability
{
    public const string Id = "ships";

    /// <summary>The key of the row that repairs what is remembered (#128).</summary>
    public const string RescanKey = "ships.remembered";

    /// <summary>The key of the row that decides whether the large hull art is fetched (#289).</summary>
    public const string HullArtKey = "ships.art";

    /// <summary>The key of the row that draws the hull viewer through OpenGL.</summary>
    public const string HullGpuKey = "ships.hullgpu";

    /// <summary>
    /// What only the App can do for this capability (#128): read every journal on disk again and
    /// rebuild what each ship was last seen holding.
    /// </summary>
    public sealed record ShipsSurface
    {
        /// <summary>
        /// A sentence describing the stored picture as it stands — how many ships, and how stale the
        /// oldest of them is.
        /// </summary>
        public Func<string>? Remembered { get; init; }

        /// <summary>The rescan, or null where nothing composed one.</summary>
        public Func<LongPress?>? Rescan { get; init; }

        /// <summary>The conversation about each build's plan, or null where nothing composed one.</summary>
        public Func<BuildTalk?>? Talk { get; init; }
    }

    /// <summary>
    /// <param name="ships"> The Commander's builds, or null under the designer and in tests that are
    /// not about them — the capability still registers, so its documentation page exists, and every
    /// tool answers that nothing is planned rather than throwing.
    /// </summary>
    /// <param name="ships">
    /// The Commander's builds, or null under the designer and in tests that are not about them — the
    /// capability still registers, so its documentation page exists, and every tool answers that
    /// nothing is planned rather than throwing.
    /// </param>
    /// <param name="surface">
    /// What the App does for this capability, or null under the designer — the row is then absent
    /// rather than present and doing nothing.
    /// </param>
    public static CapabilityDescriptor Create(
        ShipPlanService? ships = null,
        ShipsSurface? surface = null) => new()
    {
        Id = Id,
        Group = "Knowledge",
        Name = "Ships",
        Summary = "Your fleet, the hulls you intend, and one build per ship.",
        Examples =
        [
            "what have I planned",
            "plan grade 5 dirty drives on the thrusters",
            "put that on my checklist",
        ],
        Display = new CapabilityDisplay { PanelTitle = "Ships", Order = 42 },

        // Phrases, never bare words. "ships" alone would hijack any sentence containing it.
        Keywords =
        [
            new("what have I planned", "get_ship_plans"),
            new("read my ship plans", "get_ship_plans"),
            new("what am I building", "get_ship_plans"),
        ],

        Tools =
        [
            new ToolDefinition
            {
                // Not get_fleet, which JournalCapability already has and which answers a different question:
                // that one reports what the journal saw in the racks, and this one reports what the Commander
                // means to do about it.
                Protected = true,
                Name = "get_ship_plans",
                Exercise =
                    "Say \"what have I planned\". The reply lists each ship you own and each hull you mean to buy, "
                    + "where it is and how many slots its build plans. The model cannot call it: it is refused if it "
                    + "asks.",
                Description =
                    "Every ship the Commander owns and every hull they intend to buy, with where each "
                    + "one is and how many slots its build has an opinion about.",
                Commands =
                [
                    new ToolCommandPhrase("what have I planned"),
                    new ToolCommandPhrase("read my ship plans"),
                    new ToolCommandPhrase("what am I building"),
                ],
                Handler = (_, _) => Task.FromResult(ToolResult.Ok(Fleet(ships))),
            },

            new ToolDefinition
            {
                Name = "promote_ship_plan",
                Exercise =
                    "With a ship build planned, say \"promote this plan\". Each planned slot becomes a checklist line "
                    + "for its blueprint and grade, and the reply says how many lines are on your checklist now. The "
                    + "model cannot do this: it is refused if it asks.",
                Description =
                    "Put a ship's build on the checklist. The Commander's own act: each planned slot becomes "
                    + "a line for its blueprint and grade, plus a second line when the slot names an "
                    + "experimental effect, plus a line for each ship material the plan leaves you short of, "
                    + "and the lines are written at once.",
                Protected = true,
                Parameters =
                [
                    ToolParameter.Text(
                        "ship",
                        "Which ship, by name or hull. Omit for the one the Commander is flying."),
                ],
                Commands =
                [
                    new ToolCommandPhrase("put that on my checklist")
                    {
                        When = () => FlownShipHasBuild(ships),
                    },
                    new ToolCommandPhrase("put this build on my checklist"),
                    new ToolCommandPhrase("promote this plan"),
                    new ToolCommandPhrase("add this build to my checklist"),
                ],
                Handler = (arguments, _) => Task.FromResult(Promote(ships, arguments)),
            },

            new ToolDefinition
            {
                Name = "standard_a_core_internals",
                Exercise =
                    "Aboard a ship, say \"standard A rate this ship\". Its plan under Commander › Assets › Ships now has the power "
                    + "plant, thrusters, frame shift drive and power distributor at A and life support and sensors at D, each "
                    + "at the slot's size, and the reply says how many were planned and how many were already there. An SCO "
                    + "drive stays an SCO drive. Armour, fuel tank, hardpoints, utility and optional internals are unchanged. "
                    + "The model cannot do this: it is refused if it asks.",
                Description =
                    "Plan a ship's core internals to the Standard A-Rating: power plant, thrusters, frame shift drive and power "
                    + "distributor at A, life support and sensors at D, each at the slot's size and in the family "
                    + "already planned or fitted. Written at once; armour, the fuel tank and every other slot are left "
                    + "alone.",
                Protected = true,
                Parameters =
                [
                    ToolParameter.Text(
                        "ship",
                        "Which ship, by name or hull. Omit for the one the Commander is flying."),
                ],
                Commands =
                [
                    new ToolCommandPhrase("standard A rate this ship"),
                    new ToolCommandPhrase("standard A rate my core internals"),
                ],
                Handler = (arguments, _) =>
                    Task.FromResult(PlanStandard(ships, arguments, (plans, build) => plans.StandardA(build))),
            },

            new ToolDefinition
            {
                Name = "standard_engineering",
                Exercise =
                    "Aboard a ship, say \"standard engineer this ship\". Its plan under Commander › Assets › Ships now has "
                    + "Heavy Duty with Deep Plating on the armour, Dirty Drive Tuning with Drag Drives on the thrusters and "
                    + "Increased FSD Range with Mass Manager on the frame shift drive, each at grade 5, and the reply says how "
                    + "many were planned and how many already had it. The planned modules and every other slot are unchanged. "
                    + "The model cannot do this: it is refused if it asks.",
                Description =
                    "Plan Standard Engineering on a ship, each at grade 5: Heavy Duty with Deep Plating on the armour, "
                    + "Dirty Drive Tuning with Drag Drives on the thrusters, and Increased FSD Range with Mass Manager on "
                    + "the frame shift drive. Written at once, replacing other engineering planned on those three slots; "
                    + "planned modules and every other slot are left alone.",
                Protected = true,
                Parameters =
                [
                    ToolParameter.Text(
                        "ship",
                        "Which ship, by name or hull. Omit for the one the Commander is flying."),
                ],
                Commands =
                [
                    new ToolCommandPhrase("standard engineer this ship"),
                    new ToolCommandPhrase("standard engineer my core internals"),
                ],
                Handler = (arguments, _) =>
                    Task.FromResult(PlanStandard(ships, arguments, (plans, build) => plans.StandardEngineering(build))),
            },

            new ToolDefinition
            {
                Name = "talk_about_build",
                Exercise =
                    "Open a ship's page under Ships and ask D47 to make the build jump further. The reply critiques "
                    + "the build, and any changes it suggests appear on that page without being applied. Ask \"which ship "
                    + "is best for exploring and hauling with fifty million\" and it names up to three hulls with their "
                    + "costs, and proposes nothing.",
                Description =
                    "Pass the Commander's remark about a ship's build to the build adviser: a question about "
                    + "a slot, a request for a critique, a goal such as making it jump further, or which hull "
                    + "best suits roles and a budget. It answers for the ship open on the Ships page, else the "
                    + "one being flown, and proposes changes on that ship's page without applying any.",
                Parameters =
                [
                    ToolParameter.Text("remark", "The Commander's words.", required: true),
                ],
                Handler = (arguments, cancellationToken) => TalkAsync(surface?.Talk?.Invoke(), arguments, cancellationToken),
            },

            // Protected.
            new ToolDefinition
            {
                Name = "drop_ship_plan",
                Exercise =
                    "Open a planned ship under Ships and press Drop this ship, then answer Drop it. The plan is "
                    + "gone, and so is its list on the Checklist tab. The button appears only for a planned "
                    + "hull you do not own. The model cannot do this: it is refused if it asks.",
                Description =
                    "Drop a ship's build. The Commander's own act: not offered to the model, and refused "
                    + "if it asks. For a hull the Commander does not own, the plan's list on the checklist "
                    + "is removed with it; for an owned ship, what the plan already put there is kept.",
                Protected = true,
                Parameters =
                [
                    ToolParameter.Text(
                        "ship",
                        "Which ship, by name or hull. Omit for the one the Commander is flying."),
                ],
                Handler = (arguments, _) => Task.FromResult(Drop(ships, arguments)),
            },
        ],

        Settings = Rows(surface),
    };

    /// <summary>One row, and it is a repair rather than a preference (#128).</summary>
    private static IReadOnlyList<SettingRow> Rows(ShipsSurface? surface) =>
    [
        new SettingRow
        {
            Key = RescanKey,
            Exercise =
                "Open Commander › Assets › Ships, settings strip, and find What is fitted, remembered. It"
                + " reads how many ships are remembered and how long ago the oldest was last seen, or \"No ship has"
                + " been seen inside yet. Board one and D47 will remember it.\" when none is. Press Rescan my "
                + "journals: a progress bar runs for a few seconds, then the row reads again with the ships rebuilt"
                + " from the journals on disk. Plans, checklist and settings are unchanged. Needs journals on disk "
                + "for the Commander.",
            Label = "What is fitted, remembered",
            Help =
                "What each of your ships was last seen carrying, kept in data\\loadouts.json so a "
                + "ship you last flew months ago is still answerable. It is filled in as you fly "
                + "and caught up from your journals each time D47 starts.\n\n"
                + "Not look right? Rescan. That reads every journal on disk again and rebuilds "
                + "the lot from scratch — a ship nothing in your journals supports stops existing, "
                + "and one that has been sitting there wrong is put back the way the game "
                + "described it. Nothing else is touched: your plans, your checklist and your "
                + "settings are not read and not written. It costs a few seconds and can be done "
                + "as often as you like.",
            Kind = SettingKind.Info,
            DocsAnchor = "remembered",
            PressLabel = surface?.Rescan is null ? null : "Rescan my journals",
            PressAsync = surface?.Rescan is null
                ? null
                : (progress, cancellationToken) =>
                    surface.Rescan.Invoke() is { } rescan
                        ? rescan(progress, cancellationToken)
                        : Task.FromResult<string?>(null),
            Binding = new SettingBinding
            {
                Read = _ => surface?.Remembered?.Invoke() ?? "Nothing is remembered yet.",
            },
        },

        // The pictures (#289).
        new SettingRow
        {
            Key = HullArtKey,
            Exercise =
                "Open Commander › Assets › Ships, settings strip, and find Hull pictures (on by default)."
                + " With it on, open a ship's own page for a hull you have not opened before: the large picture, "
                + "the turntable and the 3D mesh appear after a fetch, and files land in data\\ships. Needs a "
                + "network connection to GitHub. Turn the row off: fleet cards show no drawing and the ship's page "
                + "shows no picture, no turntable and no mesh, even for a hull already fetched, and nothing is "
                + "downloaded. Turn it on again and the files already on disk show without a new fetch.",
            Label = "Hull pictures",
            Help =
                "Every ship comes with a small drawing on its card, inside the download. The large "
                + "picture on a ship's own page, the turntable a card plays when you open it and "
                + "the hull's 3D mesh are far bigger — about 850 MB for the whole fleet — so "
                + "they are not carried. D47 fetches the three files for a hull the first time you open one of "
                + "those ships, from the same GitHub release the app updates itself from, and "
                + "keeps them in data\\ships.\n\n"
                + "Off, fleet cards show no drawing and a ship's own page shows no picture, no "
                + "turntable and no mesh, even for a hull already fetched. Nothing is downloaded, and files "
                + "already on disk are kept, only hidden.",
            Kind = SettingKind.Toggle,
            DocsAnchor = "hull-art",
            EgressId = EgressDisclosure.HullArt,
            Binding = SettingBinding.Toggle(
                s => s.Ui.HullArt,
                (s, on) => s with { Ui = s.Ui with { HullArt = on } }),
        },

        new SettingRow
        {
            Key = HullGpuKey,
            Exercise =
                "Open Commander › Assets › Ships, settings strip, and find Hull viewer on the graphics "
                + "card. Turn it on, then open a ship's page with the turntable and drag the hull to turn it: it "
                + "draws, best with Elite not running. Off, the processor draws it. Where the graphics card cannot "
                + "be used, the processor draws and the log file says \"The hull viewer draws on the CPU\" with a "
                + "reason. Needs a graphics card that supports OpenGL.",
            Label = "Hull viewer on the graphics card",
            Help =
                "Draws hulls on the graphics card. Best with Elite not running, since the two share it. "
                + "Off, the hull viewer is drawn on the processor, as it always has been. The window "
                + "already draws through the graphics card, so this adds work to it rather than starting "
                + "it, and the viewer only draws while it is being moved. Where the graphics card cannot "
                + "be used, the processor draws and the log says why.",
            Kind = SettingKind.Toggle,
            DocsAnchor = "hull-gpu",
            Binding = SettingBinding.Toggle(
                s => s.Ui.HullGpu,
                (s, on) => s with { Ui = s.Ui with { HullGpu = on } }),
        },
    ];

    internal static string Fleet(ShipPlanService? ships)
    {
        if (ships is null)
        {
            return "I am not tracking any ships.";
        }

        var fleet = ships.Fleet();

        if (fleet.Count == 0)
        {
            return "I have not seen your fleet yet. Dock somewhere with a shipyard and I will read it.";
        }

        var lines = fleet.Select(entry => entry.Planned > 0
            ? $"{entry.Describe()}, {entry.Planned} slot{(entry.Planned == 1 ? string.Empty : "s")} planned"
            : entry.Describe());

        return string.Join("\n", lines);
    }

    /// <summary>Whether the ship being flown has a build; reads the fleet without creating one.</summary>
    internal static bool FlownShipHasBuild(ShipPlanService? ships) =>
        ships?.Fleet().FirstOrDefault(entry => entry.IsActive)?.Build is not null;

    private static ToolResult Promote(ShipPlanService? ships, ToolArguments arguments)
    {
        if (ships is null)
        {
            return ToolResult.Error("I am not tracking any ships.");
        }

        if (Whichever(ships, arguments)?.Build is not { } build)
        {
            return ToolResult.Error("I could not tell which ship you mean, or nothing is planned for it.");
        }

        return ToolResult.Ok(ships.Promote(build.Id));
    }

    /// <summary>Runs one of the standard plans on the ship the arguments name, given the build's id.</summary>
    private static ToolResult PlanStandard(
        ShipPlanService? ships,
        ToolArguments arguments,
        Func<ShipPlanService, string, string> plan)
    {
        if (ships is null)
        {
            return ToolResult.Error("I am not tracking any ships.");
        }

        if (Whichever(ships, arguments)?.Build is not { } build)
        {
            return ToolResult.Error("I could not tell which ship you mean.");
        }

        return ToolResult.Ok(plan(ships, build.Id));
    }

    private static ToolResult Drop(ShipPlanService? ships, ToolArguments arguments)
    {
        if (ships is null)
        {
            return ToolResult.Error("I am not tracking any ships.");
        }

        if (Whichever(ships, arguments)?.Build is not { } build)
        {
            return ToolResult.Error("I could not tell which ship you mean, or nothing is planned for it.");
        }

        return ToolResult.Ok(ships.Delete(build.Id));
    }

    private static async Task<ToolResult> TalkAsync(
        BuildTalk? talk,
        ToolArguments arguments,
        CancellationToken cancellationToken)
    {
        if (talk is null)
        {
            return ToolResult.Error("Talking through a build is not available here.");
        }

        if (!arguments.TryGetString("remark", out var remark) || string.IsNullOrWhiteSpace(remark))
        {
            return ToolResult.Error("What about the build?");
        }

        if (talk.Target() is not { } build)
        {
            return ToolResult.Error("Open a ship on the Ships page, or board one, and ask again.");
        }

        if (await talk.AskAsync(build.Id, remark, talk.TurnSource(), cancellationToken).ConfigureAwait(false) is not { } advice)
        {
            return ToolResult.Error("I am still answering the last remark about that ship.");
        }

        return advice.Succeeded
            ? ToolResult.Relay(BuildTalk.Spoken(advice))
            : ToolResult.Error(advice.Refusal!);
    }

    /// <summary>The ship a tool call names, through the service's own matcher.</summary>
    private static FleetEntry? Whichever(ShipPlanService ships, ToolArguments arguments)
    {
        var named = arguments.Text("ship")?.Trim();

        return ShipPlanService.Which(ships, named) is { } build ? ships.Entry(build.Id) : null;
    }
}
