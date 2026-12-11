using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Capabilities.Builtin;

/// <summary>Building a list of systems to visit in order, and flying it, by voice.</summary>
public static class ExpeditionCapability
{
    public const string Id = "expeditions";

    public const string StartTool = "start_expedition";

    public const string AddStopTool = "add_expedition_stop";

    public const string ListTool = "list_expeditions";

    public const string SwitchTool = "switch_expedition";

    public const string RemoveStopTool = "remove_last_expedition_stop";

    public const string DeleteTool = "delete_expedition";

    public const string GetTool = "get_expedition";

    public const string PlotNextTool = "plot_next_expedition_stop";

    public const string SkipTool = "skip_expedition_stop";

    public const string RestoreTool = "restore_expedition_stops";

    public const string RestartTool = "restart_expedition";

    public const string NoCommander = "Nobody is flying, so there are no expeditions.";

    public const string NoneActive = "No expedition is active. Say 'start an expedition' to begin one.";

    private const int MostNearMatches = 3;

    public static CapabilityDescriptor Create(
        ExpeditionBook? book,
        Func<string> frontierId,
        Func<CommanderGameState?> commander,
        Func<DateTimeOffset> now,
        BookmarkStore? bookmarks = null,
        IStarSystemService? starSystems = null,
        NavigationSurface? navigation = null) => new()
    {
        Id = Id,
        Group = "Knowledge",
        Name = "Expeditions",
        Summary = "Build a list of systems to visit in order, and keep more than one.",
        Examples = ["start an expedition", "add this system to the expedition", "list my expeditions"],
        Display = new CapabilityDisplay { PanelTitle = "Expeditions", Order = 73, ShowOnPanel = false },
        Tools =
        [
            new ToolDefinition
            {
                Name = StartTool,
                Exercise =
                    "Say \"start an expedition\". The reply names it \"Expedition 1\" and says it is the active one; "
                    + "\"list my expeditions\" shows it.",
                Description =
                    "Create an expedition, an ordered list of systems to visit, and make it the active one. "
                    + "Without a name it is called \"Expedition N\".",
                Parameters = [ToolParameter.Text("name", "What to call the expedition. Optional.")],
                Commands =
                [
                    new ToolCommandPhrase("start an expedition", new Dictionary<string, string>(StringComparer.Ordinal)),
                    new ToolCommandPhrase("new expedition", new Dictionary<string, string>(StringComparer.Ordinal)),
                ],
                Handler = (arguments, _) =>
                    Task.FromResult(Start(book, frontierId(), now(), arguments)),
            },

            new ToolDefinition
            {
                Name = AddStopTool,
                Exercise =
                    "With an expedition active, say \"add this system to the expedition\". The reply names the "
                    + "stop's number in the expedition.",
                Description =
                    "Add a stop to the end of the active expedition. Without a system it is the Commander's "
                    + "current system. A system name is looked up in the Commander's bookmarks, then in the galaxy.",
                Parameters =
                [
                    ToolParameter.Text("system", "A system or bookmark name. Optional; omit for the current system."),
                    ToolParameter.Text("note", "A note to keep with the stop. Optional."),
                ],
                Commands =
                [
                    new ToolCommandPhrase(
                        "add this system to the expedition", new Dictionary<string, string>(StringComparer.Ordinal)),
                ],
                Handler = (arguments, cancellationToken) =>
                    AddStopAsync(
                        book, frontierId(), commander(), now(), bookmarks, starSystems, arguments, cancellationToken),
            },

            new ToolDefinition
            {
                Name = ListTool,
                Exercise =
                    "Say \"list my expeditions\". The reply gives each expedition's stops arrived of its total, "
                    + "and which is active.",
                Description = "List the Commander's expeditions, each with its stops arrived of total and which is active.",
                Commands =
                [
                    new ToolCommandPhrase("list my expeditions", new Dictionary<string, string>(StringComparer.Ordinal)),
                    new ToolCommandPhrase(
                        "what are my expeditions", new Dictionary<string, string>(StringComparer.Ordinal)),
                ],
                Handler = (_, _) => Task.FromResult(List(book, frontierId())),
            },

            new ToolDefinition
            {
                Name = SwitchTool,
                Exercise =
                    "Ask D47 to switch to an expedition by its name. \"List my expeditions\" then shows it as active.",
                Description = "Make the named expedition the active one.",
                Parameters = [ToolParameter.Text("name", "The expedition's name, as listed.", required: true)],
                Handler = (arguments, _) =>
                    Task.FromResult(Switch(book, frontierId(), commander(), now(), arguments)),
            },

            new ToolDefinition
            {
                Name = RemoveStopTool,
                Exercise =
                    "Say \"remove the last expedition stop\". The reply names the stop and the expedition it left.",
                Description = "Remove the last stop of the active expedition.",

                // A stop removed on a misheard request cannot be told from one the Commander meant to keep.
                Protected = true,
                Commands =
                [
                    new ToolCommandPhrase(
                        "remove the last expedition stop", new Dictionary<string, string>(StringComparer.Ordinal)),
                ],
                Handler = (_, _) => Task.FromResult(RemoveLastStop(book, frontierId())),
            },

            new ToolDefinition
            {
                Name = DeleteTool,
                Exercise = "Say \"delete this expedition\". The reply names it, and \"list my expeditions\" no longer shows it.",
                Description = "Delete the active expedition.",

                // Deleting an expedition loses every stop with no way back.
                Protected = true,
                Commands =
                [
                    new ToolCommandPhrase(
                        "delete this expedition", new Dictionary<string, string>(StringComparer.Ordinal)),
                ],
                Handler = (_, _) => Task.FromResult(Delete(book, frontierId())),
            },

            new ToolDefinition
            {
                Name = GetTool,
                Exercise =
                    "With an expedition active, say \"expedition status\". The reply gives its name, the stops arrived "
                    + "of total, the next stop and the distance left.",
                Description =
                    "Report the active expedition: its name, stops arrived of total, the number skipped, the next "
                    + "open stop with its distance from the Commander, and the distance left through every open stop.",
                Commands =
                [
                    new ToolCommandPhrase("expedition status", new Dictionary<string, string>(StringComparer.Ordinal)),
                    new ToolCommandPhrase(
                        "how is my expedition going", new Dictionary<string, string>(StringComparer.Ordinal)),
                    new ToolCommandPhrase(
                        "what is my next expedition stop", new Dictionary<string, string>(StringComparer.Ordinal)),
                ],
                Handler = (_, _) => Task.FromResult(Status(book, frontierId(), commander())),
            },

            new ToolDefinition
            {
                Name = PlotNextTool,
                Exercise =
                    "With an expedition active, say \"plot next expedition stop\". The next open stop is entered "
                    + "through the galaxy map and the reply says \"Stop N of M\".",
                Description = "Plot the next open stop of the active expedition through the galaxy map.",
                Commands =
                [
                    new ToolCommandPhrase(
                        "plot next expedition stop", new Dictionary<string, string>(StringComparer.Ordinal)),
                ],
                SendsInput = true,
                Handler = (_, cancellationToken) =>
                    PlotNextAsync(book, frontierId(), navigation, cancellationToken),
            },

            new ToolDefinition
            {
                Name = SkipTool,
                Exercise =
                    "Say \"skip the next expedition stop\". The reply names the stop skipped and the new next stop.",
                Description = "Skip the next open stop of the active expedition.",
                Commands =
                [
                    new ToolCommandPhrase(
                        "skip the next expedition stop", new Dictionary<string, string>(StringComparer.Ordinal)),
                ],
                Handler = (_, _) => Task.FromResult(Skip(book, frontierId())),
            },

            new ToolDefinition
            {
                Name = RestoreTool,
                Exercise =
                    "After skipping a stop, say \"restore skipped expedition stops\". The reply says how many stops "
                    + "were restored.",
                Description = "Open every skipped stop of the active expedition again.",
                Commands =
                [
                    new ToolCommandPhrase(
                        "restore skipped expedition stops", new Dictionary<string, string>(StringComparer.Ordinal)),
                ],
                Handler = (_, _) => Task.FromResult(Restore(book, frontierId())),
            },

            new ToolDefinition
            {
                Name = RestartTool,
                Exercise =
                    "Say \"restart the expedition\". The reply names it, and \"expedition status\" then shows no stop "
                    + "arrived or skipped.",
                Description = "Clear the arrival and skip of every stop of the active expedition.",

                // Restarting loses every arrival, and a misheard request cannot be told from one the Commander meant.
                Protected = true,
                Commands =
                [
                    new ToolCommandPhrase(
                        "restart the expedition", new Dictionary<string, string>(StringComparer.Ordinal)),
                ],
                Handler = (_, _) => Task.FromResult(Restart(book, frontierId(), commander(), now())),
            },
        ],
    };

    private static ToolResult Status(ExpeditionBook? book, string fid, CommanderGameState? commander)
    {
        if (Active(book, fid, out var active) is { } refusal)
        {
            return refusal;
        }

        var stops = active.Stops;
        var arrived = stops.Count(stop => stop.ArrivedAt is not null);
        var skipped = stops.Count(stop => stop.Skipped);
        var header = $"\"{active.Name}\": {arrived} of {stops.Count} stops arrived"
            + (skipped > 0 ? $", {skipped} skipped." : ".");

        if (active.NextIndex is not { } next)
        {
            return ToolResult.Ok($"{header} The expedition is complete.");
        }

        var here = commander?.Location.StarPos;
        var reply = new System.Text.StringBuilder(header)
            .Append($" Next is stop {next + 1}, {stops[next].System}");

        if (here is { } start && stops[next].Position is { } nextAt)
        {
            reply.Append($", {start.DistanceTo(nextAt):N1} light years away");
        }

        reply.Append('.');

        if (DistanceLeft(active, here) is { } left)
        {
            reply.Append($" {left:N1} light years left through the open stops.");
        }

        return ToolResult.Ok(reply.ToString());
    }

    /// <summary>From <paramref name="here"/> through every open stop in order; null when any position is missing.</summary>
    private static double? DistanceLeft(Expedition expedition, StarPosition? here)
    {
        var total = 0.0;
        var from = here;

        foreach (var stop in expedition.Stops.Where(stop => stop.IsOpen))
        {
            if (from is not { } start || stop.Position is not { } at)
            {
                return null;
            }

            total += start.DistanceTo(at);
            from = at;
        }

        return total;
    }

    private static async Task<ToolResult> PlotNextAsync(
        ExpeditionBook? book, string fid, NavigationSurface? navigation, CancellationToken cancellationToken)
    {
        if (Active(book, fid, out var active) is { } refusal)
        {
            return refusal;
        }

        if (navigation is null)
        {
            return ToolResult.Error("Navigation isn't available.");
        }

        if (active.NextIndex is not { } next)
        {
            return ToolResult.Ok($"No stop is left on \"{active.Name}\". There is nothing to plot.");
        }

        var plotted = await NavigationCapability
            .Plot(
                new ToolArguments(
                    new Dictionary<string, string>(StringComparer.Ordinal) { ["system"] = active.Stops[next].System }),
                navigation,
                cancellationToken)
            .ConfigureAwait(false);

        return plotted.IsError
            ? plotted
            : ToolResult.Relay($"{plotted.Content} Stop {next + 1} of {active.Stops.Count}.");
    }

    private static ToolResult Skip(ExpeditionBook? book, string fid)
    {
        if (Active(book, fid, out var active) is { } refusal)
        {
            return refusal;
        }

        if (active.NextIndex is not { } next)
        {
            return ToolResult.Ok($"No stop is left on \"{active.Name}\" to skip.");
        }

        if (book!.SetSkipped(active.Id, next, true, fid) is not { } changed)
        {
            return ToolResult.Error(NoneActive);
        }

        var reply = $"Skipped stop {next + 1}, {active.Stops[next].System}.";

        return ToolResult.Ok(
            changed.NextIndex is { } following
                ? $"{reply} The next stop is {following + 1}, {changed.Stops[following].System}."
                : $"{reply} No stop is left.");
    }

    private static ToolResult Restore(ExpeditionBook? book, string fid)
    {
        if (Active(book, fid, out var active) is { } refusal)
        {
            return refusal;
        }

        var skipped = Enumerable.Range(0, active.Stops.Count).Where(index => active.Stops[index].Skipped).ToList();

        if (skipped.Count == 0)
        {
            return ToolResult.Ok($"No stop of \"{active.Name}\" is skipped.");
        }

        foreach (var index in skipped)
        {
            book!.SetSkipped(active.Id, index, false, fid);
        }

        return ToolResult.Ok(
            $"Restored {skipped.Count} skipped {(skipped.Count == 1 ? "stop" : "stops")} of \"{active.Name}\".");
    }

    private static ToolResult Restart(
        ExpeditionBook? book, string fid, CommanderGameState? commander, DateTimeOffset at)
    {
        if (Active(book, fid, out var active) is { } refusal)
        {
            return refusal;
        }

        if (book!.Restart(active.Id, at, commander?.Location, fid) is not { } changed)
        {
            return ToolResult.Error(NoneActive);
        }

        var arrived = changed.Stops.Count(stop => stop.ArrivedAt is not null);

        return ToolResult.Ok($"Restarted \"{changed.Name}\", {arrived} of {changed.Stops.Count} stops arrived.");
    }

    /// <summary>The one-sentence refusal when nobody is flying or no expedition is active; null with the expedition otherwise.</summary>
    private static ToolResult? Active(ExpeditionBook? book, string fid, out Expedition active)
    {
        active = null!;

        if (book is null || fid.Length == 0)
        {
            return ToolResult.Error(NoCommander);
        }

        if (book.Active(fid) is not { } found)
        {
            return ToolResult.Error(NoneActive);
        }

        active = found;

        return null;
    }

    private static ToolResult Start(ExpeditionBook? book, string fid, DateTimeOffset at, ToolArguments arguments)
    {
        if (book is null || fid.Length == 0)
        {
            return ToolResult.Error(NoCommander);
        }

        var existing = book.For(fid);
        string name;

        if (arguments.TryGetString("name", out var given) && !string.IsNullOrWhiteSpace(given))
        {
            name = given.Trim();

            if (existing.Any(expedition => string.Equals(expedition.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                return ToolResult.Error($"You already have an expedition called \"{name}\".");
            }
        }
        else
        {
            name = LowestFreeName(existing);
        }

        var created = book.Create(name, at, fid);

        return ToolResult.Ok(
            $"Started \"{created.Name}\" and made it the active expedition. Say 'add this system to the expedition' to add its first stop.");
    }

    private static string LowestFreeName(IReadOnlyList<Expedition> existing)
    {
        for (var n = 1; ; n++)
        {
            var candidate = $"Expedition {n}";

            if (!existing.Any(expedition => string.Equals(expedition.Name, candidate, StringComparison.OrdinalIgnoreCase)))
            {
                return candidate;
            }
        }
    }

    private static async Task<ToolResult> AddStopAsync(
        ExpeditionBook? book,
        string fid,
        CommanderGameState? commander,
        DateTimeOffset at,
        BookmarkStore? bookmarks,
        IStarSystemService? starSystems,
        ToolArguments arguments,
        CancellationToken cancellationToken)
    {
        if (book is null || fid.Length == 0)
        {
            return ToolResult.Error(NoCommander);
        }

        if (book.Active(fid) is not { } active)
        {
            return ToolResult.Error(NoneActive);
        }

        var note = arguments.TryGetString("note", out var givenNote) && !string.IsNullOrWhiteSpace(givenNote)
            ? givenNote.Trim()
            : null;

        var location = commander?.Location;
        ExpeditionStop stop;
        var positionUnknown = false;

        if (arguments.TryGetString("system", out var named) && !string.IsNullOrWhiteSpace(named))
        {
            var resolved = await ResolveAsync(
                named.Trim(), note, fid, bookmarks, starSystems, cancellationToken).ConfigureAwait(false);

            if (resolved.Error is not null)
            {
                return ToolResult.Error(resolved.Error);
            }

            stop = resolved.Stop!;
            positionUnknown = resolved.PositionUnknown;
        }
        else
        {
            if (location?.StarSystem is not { Length: > 0 } here)
            {
                return ToolResult.Error("I do not know which system you are in. Name the system to add.");
            }

            stop = new ExpeditionStop(here)
            {
                SystemAddress = location.SystemAddress,
                Position = location.StarPos,
                Note = note,
            };
        }

        if (book.AddStop(active.Id, stop, at, location, frontierId: fid) is not { } changed)
        {
            return ToolResult.Error(NoneActive);
        }

        var reply = $"Added {stop.System} as stop {changed.Stops.Count} of \"{changed.Name}\".";

        return ToolResult.Ok(positionUnknown ? reply + " Its position is unknown." : reply);
    }

    private static async Task<Resolution> ResolveAsync(
        string named,
        string? note,
        string fid,
        BookmarkStore? bookmarks,
        IStarSystemService? starSystems,
        CancellationToken cancellationToken)
    {
        var bookmark = bookmarks?.For(fid).FirstOrDefault(
            candidate => string.Equals(candidate.Name, named, StringComparison.OrdinalIgnoreCase));

        if (bookmark is not null)
        {
            return new Resolution(
                new ExpeditionStop(bookmark.System)
                {
                    SystemAddress = bookmark.SystemAddress,
                    Position = bookmark.At,
                    Note = note ?? bookmark.Place,
                });
        }

        if (starSystems is null)
        {
            return Unplaced(named, note);
        }

        IReadOnlyList<SystemNameMatch> matches;

        try
        {
            matches = await starSystems.MatchNamesAsync(named, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Unplaced(named, note);
        }

        var exact = matches.FirstOrDefault(match => string.Equals(match.Name, named, StringComparison.OrdinalIgnoreCase));

        if (exact is not null)
        {
            return new Resolution(
                new ExpeditionStop(exact.Name)
                {
                    SystemAddress = exact.SystemAddress,
                    Position = exact.Position,
                    Note = note,
                });
        }

        if (matches.Count == 0)
        {
            return new Resolution(null, $"I found no system called \"{named}\", so nothing was added.");
        }

        var near = string.Join(", ", matches.Take(MostNearMatches).Select(match => match.Name));

        return new Resolution(null, $"No system is called exactly \"{named}\", so nothing was added. Near matches: {near}.");
    }

    private static Resolution Unplaced(string named, string? note) =>
        new(new ExpeditionStop(named) { Note = note }, null, PositionUnknown: true);

    private static ToolResult List(ExpeditionBook? book, string fid)
    {
        if (book is null || fid.Length == 0)
        {
            return ToolResult.Error(NoCommander);
        }

        var expeditions = book.For(fid);

        if (expeditions.Count == 0)
        {
            return ToolResult.Ok("You have no expeditions. Say 'start an expedition' to begin one.");
        }

        var lines = expeditions.Select(expedition =>
        {
            var arrived = expedition.Stops.Count(stop => stop.ArrivedAt is not null);
            var line = $"{expedition.Name}, {arrived} of {expedition.Stops.Count} stops arrived";

            return expedition.Active ? line + ", active" : line;
        });

        return ToolResult.Ok(string.Join(". ", lines) + ".");
    }

    private static ToolResult Switch(
        ExpeditionBook? book, string fid, CommanderGameState? commander, DateTimeOffset at, ToolArguments arguments)
    {
        if (book is null || fid.Length == 0)
        {
            return ToolResult.Error(NoCommander);
        }

        if (!arguments.TryGetString("name", out var name) || string.IsNullOrWhiteSpace(name))
        {
            return ToolResult.Error("Which expedition? Switching needs its name.");
        }

        var trimmed = name.Trim();
        var target = book.For(fid).FirstOrDefault(
            expedition => string.Equals(expedition.Name, trimmed, StringComparison.OrdinalIgnoreCase));

        if (target is null)
        {
            return ToolResult.Error($"There is no expedition called \"{trimmed}\".");
        }

        var changed = book.Activate(target.Id, at, commander?.Location, fid) ?? target;
        var arrived = changed.Stops.Count(stop => stop.ArrivedAt is not null);

        return ToolResult.Ok(
            $"Switched to \"{changed.Name}\", {arrived} of {changed.Stops.Count} stops arrived.");
    }

    private static ToolResult RemoveLastStop(ExpeditionBook? book, string fid)
    {
        if (book is null || fid.Length == 0)
        {
            return ToolResult.Error(NoCommander);
        }

        if (book.Active(fid) is not { } active)
        {
            return ToolResult.Error(NoneActive);
        }

        if (active.Stops.Count == 0)
        {
            return ToolResult.Error($"\"{active.Name}\" has no stops to remove.");
        }

        var last = active.Stops.Count - 1;

        return book.RemoveStop(active.Id, last, fid) is not null
            ? ToolResult.Ok($"Removed stop {last + 1}, {active.Stops[last].System}, from \"{active.Name}\".")
            : ToolResult.Error(NoneActive);
    }

    private static ToolResult Delete(ExpeditionBook? book, string fid)
    {
        if (book is null || fid.Length == 0)
        {
            return ToolResult.Error(NoCommander);
        }

        if (book.Active(fid) is not { } active)
        {
            return ToolResult.Error(NoneActive);
        }

        return book.Delete(active.Id, fid)
            ? ToolResult.Ok($"Deleted \"{active.Name}\".")
            : ToolResult.Error(NoneActive);
    }

    private sealed record Resolution(ExpeditionStop? Stop, string? Error = null, bool PositionUnknown = false);
}
