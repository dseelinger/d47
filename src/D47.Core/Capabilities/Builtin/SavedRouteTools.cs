using System.Globalization;
using D47.Core.Knowledge;

namespace D47.Core.Capabilities.Builtin;

/// <summary>Saving the live plan under a name, and listing, opening and following the routes saved that way.</summary>
internal static class SavedRouteTools
{
    public const string SaveTool = "save_route";

    public const string ListTool = "list_saved_routes";

    public const string OpenTool = "open_saved_route";

    public const string FollowTool = "follow_saved_route";

    public const string NoneSaved = "No routes are saved. Plot one, then ask me to save it under a name.";

    private const string Unavailable = "Saved routes are not available.";

    /// <summary>How many routes a spoken list names.</summary>
    private const int MostSpoken = 3;

    /// <summary>How a plot date is listed and matched, in local time.</summary>
    private const string PlottedFormat = "yyyy-MM-dd HH:mm";

    private static readonly string[] Kinds = ["neutron", "riches", "trade", "exobiology", "carrier", "outfitting"];

    public static IEnumerable<ToolDefinition> All(
        SavedRouteBook? saved,
        RoutePlanBook? plans,
        Func<DateTimeOffset>? now) =>
    [
        new ToolDefinition
        {
            Name = SaveTool,
            Exercise =
                "Plot a trade route, then say \"save this trade route as tritium loop\". The reply names it, and "
                + "Saved routes on Astrometrics › Plan lists it.",
            Description =
                "Save a copy of the plotted route under a name, to open or follow later. Without a kind it is the "
                + "route plotted most recently.",
            Parameters =
            [
                ToolParameter.Text("name", "What to call it, in the Commander's words. Defaults to the route's own headline."),
                ToolParameter.OneOf("kind", "Which plotted route to save.", Kinds),
            ],
            Handler = (arguments, _) => Task.FromResult(Save(saved, plans, now, arguments)),
        },
        new ToolDefinition
        {
            Name = ListTool,
            Exercise =
                "Save a route, then say \"list my saved routes\". The reply gives each route's name and kind, three "
                + "at most, and counts the rest.",
            Description =
                "List the Commander's saved routes by name, kind and plot date. Name at most three out loud and "
                + "count the rest.",
            Commands =
            [
                new ToolCommandPhrase("list my saved routes"),
                new ToolCommandPhrase("list saved routes"),
                new ToolCommandPhrase("what are my saved routes"),
            ],
            Handler = (_, _) => Task.FromResult(List(saved)),
        },
        new ToolDefinition
        {
            Name = OpenTool,
            Exercise =
                "With a route saved as tritium loop, say \"open the tritium loop route\". The panel shows it, view only.",
            Description = "Show a saved route on d47's panel, view only. It does not become the route being followed.",
            Parameters = Naming(),
            Handler = (arguments, _) => Task.FromResult(Open(saved, arguments)),
        },
        new ToolDefinition
        {
            Name = FollowTool,
            Exercise =
                "With a route saved as tritium loop, say \"follow the tritium loop route\". The reply names the route "
                + "and its first stop, and \"plot next trade stop\" then plots from it.",
            Description =
                "Follow a saved route from its first stop. A copy of it replaces the plotted route of the same kind, "
                + "which plot_next_stop then works through. The saved route does not change.",
            Parameters = Naming(),
            Handler = (arguments, _) => Task.FromResult(Follow(saved, plans, now, arguments)),
        },
    ];

    private static IReadOnlyList<ToolParameter> Naming() =>
    [
        ToolParameter.Text("name", "The saved route's name, as listed.", required: true),
        ToolParameter.OneOf("kind", "The route's kind, when two share the name.", Kinds),
        ToolParameter.Text("plotted", $"When it was plotted, as listed, when two share the name and kind: {PlottedFormat}."),
    ];

    private static ToolResult Save(
        SavedRouteBook? saved, RoutePlanBook? plans, Func<DateTimeOffset>? now, ToolArguments arguments)
    {
        if (saved is null || plans is null)
        {
            return ToolResult.Error(Unavailable);
        }

        var kind = Kind(arguments);
        var plan = kind is { } asked
            ? plans.Last(asked)
            : Enum.GetValues<RoutePlanKind>()
                .Select(each => plans.Last(each))
                .OfType<StoredRoutePlan>()
                .MaxBy(each => each.PlottedAt);

        if (plan is null)
        {
            var which = kind is { } missing ? $"{RouteCapability.Noun(missing)} route" : "route";

            return ToolResult.Ok($"No {which} is plotted, so there is nothing to save.");
        }

        var route = saved.Save(plan, arguments.Text("name"), now?.Invoke() ?? default);

        return ToolResult.Ok($"Saved the {RouteCapability.Noun(route.Kind)} route as \"{route.Name}\".");
    }

    private static ToolResult List(SavedRouteBook? saved)
    {
        if (saved is null)
        {
            return ToolResult.Error(Unavailable);
        }

        var routes = saved.For();

        if (routes.Count == 0)
        {
            return ToolResult.Ok(NoneSaved);
        }

        var count = routes.Count == 1 ? "1 saved route" : $"{routes.Count} saved routes";
        var spoken = routes.Take(MostSpoken).Select(route => $"{route.Name}, {RouteCapability.Noun(route.Kind)}");
        var more = routes.Count > MostSpoken ? $"; and {routes.Count - MostSpoken} more" : string.Empty;

        return ToolResult.Ok($"{count}: {Listed(routes)}.", $"{count}: {string.Join("; ", spoken)}{more}.");
    }

    private static ToolResult Open(SavedRouteBook? saved, ToolArguments arguments)
    {
        if (Find(saved, arguments, out var route) is { } refusal)
        {
            return refusal;
        }

        return ToolResult.Ok($"Opened the saved {RouteCapability.Noun(route.Kind)} route \"{route.Name}\" on the panel.") with
        {
            Page = PageRef.SavedRoute(route.Id, route.Name),
        };
    }

    private static ToolResult Follow(
        SavedRouteBook? saved, RoutePlanBook? plans, Func<DateTimeOffset>? now, ToolArguments arguments)
    {
        if (plans is null)
        {
            return ToolResult.Error(Unavailable);
        }

        if (Find(saved, arguments, out var route) is { } refusal)
        {
            return refusal;
        }

        var noun = RouteCapability.Noun(route.Kind);

        if (RouteCapability.Stops(route.Plan) is not { Count: > 0 } stops)
        {
            return ToolResult.Ok($"The saved {noun} route \"{route.Name}\" has no stops to follow.");
        }

        var at = now?.Invoke() ?? default;

        plans.Follow(route.Plan, at);

        var first = stops[0].Station is { Length: > 0 } station ? $"{stops[0].System}, {station}" : stops[0].System;
        var reply = $"Following the saved {noun} route \"{route.Name}\". The first stop is {first}.";

        if (route.Kind is RoutePlanKind.Trade or RoutePlanKind.Outfitting && at - route.PlottedAt > TimeSpan.FromDays(1))
        {
            var plotted = route.PlottedAt == default
                ? "When it was plotted is not known"
                : $"It was plotted {Persona.TelemetryDelta.Spoken(at - route.PlottedAt)} ago";

            reply += $" {plotted}, so what the stations buy and sell may have changed.";
        }

        return ToolResult.Ok(NextPhrase(route.Kind) is { } phrase ? $"{reply} Say '{phrase}' to plot the next stop." : reply);
    }

    /// <summary>What to say for plot_next_stop, or null for a kind it does not plot.</summary>
    private static string? NextPhrase(RoutePlanKind kind) => kind switch
    {
        RoutePlanKind.Jump => "plot next neutron jump",
        RoutePlanKind.Riches => "plot next riches stop",
        RoutePlanKind.Trade => "plot next trade stop",
        RoutePlanKind.Exobiology => "plot next exobiology stop",
        RoutePlanKind.Outfitting => "plot next outfitting stop",
        _ => null,
    };

    /// <summary>
    /// The shown Commander's saved route the arguments name. Otherwise the reply to give: what is saved when the
    /// name is unknown, or a question when several routes have it.
    /// </summary>
    private static ToolResult? Find(SavedRouteBook? saved, ToolArguments arguments, out SavedRoute route)
    {
        route = null!;

        if (saved is null)
        {
            return ToolResult.Error(Unavailable);
        }

        if (arguments.Text("name")?.Trim() is not { Length: > 0 } name)
        {
            return ToolResult.Error("No saved route was named.");
        }

        var all = saved.For();

        if (all.Count == 0)
        {
            return ToolResult.Ok(NoneSaved);
        }

        var named = all.Where(each => string.Equals(each.Name, name, StringComparison.OrdinalIgnoreCase)).ToList();

        if (named.Count == 0)
        {
            return ToolResult.Ok(
                $"No saved route is called \"{name}\". Saved: {Listed(all)}. Name at most three out loud and count "
                + "the rest. Ask the Commander before using one of these instead.");
        }

        var kind = Kind(arguments);
        var plotted = arguments.Text("plotted")?.Trim();

        var matches = named
            .Where(each => kind is null || each.Kind == kind)
            .Where(each => plotted is not { Length: > 0 } || PlottedText(each).StartsWith(plotted, StringComparison.Ordinal))
            .ToList();

        // Routes of one kind plotted in the same minute cannot be told apart by the answer; the newest is used.
        if (matches.DistinctBy(each => (each.Kind, PlottedText(each))).Count() != 1)
        {
            return ToolResult.Ok(
                $"Saved as \"{name}\": {Listed(matches.Count == 0 ? named : matches)}. Ask the Commander which one, "
                + "by kind or plot date.");
        }

        route = matches[0];

        return null;
    }

    private static RoutePlanKind? Kind(ToolArguments arguments) =>
        arguments.TryGetString("kind", out var value) && RouteCapability.TryParseKind(value, out var kind) ? kind : null;

    private static string Listed(IEnumerable<SavedRoute> routes) =>
        string.Join("; ", routes.Select(route =>
            $"\"{route.Name}\", {RouteCapability.Noun(route.Kind)}, plotted {PlottedText(route)}"));

    private static string PlottedText(SavedRoute route) =>
        route.PlottedAt == default
            ? "at an unknown time"
            : route.PlottedAt.ToLocalTime().ToString(PlottedFormat, CultureInfo.InvariantCulture);
}
