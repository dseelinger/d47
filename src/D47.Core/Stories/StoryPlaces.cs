using D47.Core.Adventures;
using D47.Core.Knowledge;

namespace D47.Core.Stories;

/// <summary>
/// Finds the systems, stations and bodies a story's document names, a setting's value included, asking for each of them once. A place in
/// <paramref name="known"/> is not asked for, and each place found is added to it.
/// </summary>
public sealed class StoryPlaces(IStarSystemService systems, IGalaxyService galaxy, FoundPlaces known)
{
    private readonly Dictionary<string, IReadOnlyList<FoundSystem>> _systems = new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<(string System, string Station), IReadOnlyList<FoundStation>> _stations = [];

    private readonly Dictionary<long, IReadOnlyList<BodySummary>> _bodies = [];

    /// <summary>
    /// The document with the ids of its places filled in, a fault for each place that is not found or is found twice, and a
    /// warning for each system that needs a permit. A search that cannot be made is one fault, and ends the search.
    /// </summary>
    public async Task<StoryDocument> FindAsync(StoryDocument document, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);

        var faults = new List<StoryFault>(document.Faults);
        var warnings = new List<StoryFault>(document.Warnings);
        var chapters = new List<WrittenChapter>();
        var asking = true;

        foreach (var chapter in document.Story.Chapters)
        {
            var objectives = new List<WrittenObjective>();

            foreach (var objective in chapter.Objectives)
            {
                var steps = new List<WrittenStep>();

                foreach (var step in objective.Steps)
                {
                    var found = step;

                    if (asking && step.Find is null && NamesAPlace(step.Trigger))
                    {
                        try
                        {
                            var (trigger, problem) = await FindAsync(step.Trigger, cancellationToken).ConfigureAwait(false);

                            found = step with { Trigger = trigger };

                            if (problem is not null)
                            {
                                faults.Add(new StoryFault(step.DocumentLine, problem));
                            }
                        }
                        catch (GalaxyUnavailableException ex)
                        {
                            asking = false;
                            faults.Add(new StoryFault(step.DocumentLine, $"The places from here on could not be checked. {ex.Message}"));
                        }
                    }

                    if (PermitSystemTable.Locked(found.Trigger.System)
                        && !warnings.Exists(warning => warning.Text == Permit(found.Trigger.System)))
                    {
                        warnings.Add(new StoryFault(step.DocumentLine, Permit(found.Trigger.System)));
                    }

                    steps.Add(found);
                }

                objectives.Add(objective with { Steps = steps });
            }

            chapters.Add(chapter with { Objectives = objectives });
        }

        return new StoryDocument(document.Story with { Chapters = chapters }, [.. faults.OrderBy(fault => fault.Line)], warnings);
    }

    private static string Permit(string? system) => $"{system} needs a permit, so a Commander without it cannot go there.";

    /// <summary>Whether the trigger has a name to look up; a beacon's address comes from the beacon table.</summary>
    private static bool NamesAPlace(AdventureTrigger trigger) =>
        trigger.Kind != TriggerKind.Beacon
        && (!string.IsNullOrWhiteSpace(trigger.System) || !string.IsNullOrWhiteSpace(trigger.Station) || IsSystemSetting(trigger));

    private static bool IsSystemSetting(AdventureTrigger trigger) =>
        trigger.Kind == TriggerKind.Setting
        && !string.IsNullOrWhiteSpace(trigger.Value)
        && StorySettings.Default.Find(trigger.Setting) is { NamesASystem: true };

    private async Task<(AdventureTrigger Trigger, string? Problem)> FindAsync(AdventureTrigger trigger, CancellationToken cancellationToken)
    {
        // The setting holds a name, so two systems of the name are as good as one.
        if (IsSystemSetting(trigger))
        {
            var named = await SystemsAsync(trigger.Value!, cancellationToken).ConfigureAwait(false);

            return named.Count == 0
                ? (trigger, $"There is no system called \"{trigger.Value}\".")
                : (trigger with { Value = named[0].Name }, null);
        }

        if (string.IsNullOrWhiteSpace(trigger.System))
        {
            return await FindStationAsync(trigger, null, cancellationToken).ConfigureAwait(false);
        }

        var matches = await SystemsAsync(trigger.System, cancellationToken).ConfigureAwait(false);

        if (matches.Count != 1)
        {
            return (trigger, matches.Count == 0
                ? $"There is no system called \"{trigger.System}\"."
                : $"There are {matches.Count} systems called \"{trigger.System}\".");
        }

        var system = matches[0];
        trigger = trigger with { System = system.Name, SystemAddress = system.SystemAddress };

        if (!string.IsNullOrWhiteSpace(trigger.Station))
        {
            return await FindStationAsync(trigger, system, cancellationToken).ConfigureAwait(false);
        }

        return string.IsNullOrWhiteSpace(trigger.Body)
            ? (trigger, null)
            : await FindBodyAsync(trigger, system, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The station in <paramref name="system"/>, or the only one of its name anywhere when that is null.</summary>
    private async Task<(AdventureTrigger Trigger, string? Problem)> FindStationAsync(
        AdventureTrigger trigger, FoundSystem? system, CancellationToken cancellationToken)
    {
        var matches = await StationsAsync(trigger.Station!, system, cancellationToken).ConfigureAwait(false);

        if (matches.Count != 1)
        {
            var where = system is null ? string.Empty : $" in {system.Name}";

            return (trigger, matches.Count == 0
                ? $"There is no station called \"{trigger.Station}\"{where}. Fleet carriers, megaships and construction sites cannot be used."
                : $"There are {matches.Count} stations called \"{trigger.Station}\"{where}{(system is null ? "; add its system" : string.Empty)}.");
        }

        var station = matches[0];

        return (trigger with
        {
            System = station.System,
            SystemAddress = station.SystemAddress ?? trigger.SystemAddress,
            Station = station.Name,
            MarketId = station.MarketId,
            LargestPad = trigger.Kind == TriggerKind.Dock ? station.LargestPad : null,
        }, null);
    }

    private async Task<(AdventureTrigger Trigger, string? Problem)> FindBodyAsync(
        AdventureTrigger trigger, FoundSystem system, CancellationToken cancellationToken)
    {
        var wanted = trigger.Body!;
        var matches = known.Body(system.SystemAddress, wanted) is { } kept
            ? [kept]
            : Matching(await BodiesAsync(system, cancellationToken).ConfigureAwait(false), system, wanted);

        if (matches.Count != 1)
        {
            return (trigger, matches.Count == 0
                ? $"There is no body called \"{wanted}\" in {system.Name}."
                : $"There are {matches.Count} bodies called \"{wanted}\" in {system.Name}.");
        }

        var body = matches[0];
        known.Add(body);

        return (trigger with { Body = body.Name, BodyId = body.BodyId }, trigger.Kind == TriggerKind.Land && !body.IsLandable ? $"{body.Name} cannot be landed on." : null);
    }

    private async Task<IReadOnlyList<FoundSystem>> SystemsAsync(string name, CancellationToken cancellationToken)
    {
        if (known.System(name) is { } kept)
        {
            return [kept];
        }

        if (!_systems.TryGetValue(name, out var matches))
        {
            var named = await systems.MatchNamesAsync(name, cancellationToken).ConfigureAwait(false);

            _systems[name] = matches =
            [
                .. named
                    .Where(match => Same(match.Name, name))
                    .DistinctBy(match => match.SystemAddress)
                    .Select(match => new FoundSystem(name, match.Name, match.SystemAddress)),
            ];

            if (matches.Count == 1)
            {
                known.Add(matches[0]);
            }
        }

        return matches;
    }

    private async Task<IReadOnlyList<FoundStation>> StationsAsync(string name, FoundSystem? system, CancellationToken cancellationToken)
    {
        if (known.Station(system?.Name, name) is { } kept)
        {
            return [kept];
        }

        var key = (system?.Name ?? string.Empty, name.ToLowerInvariant());

        if (!_stations.TryGetValue(key, out var matches))
        {
            var query = system is null ? StationQuery.Named(name) : StationQuery.Within(system.Name, name);
            var found = await galaxy.FindStationsAsync(query, cancellationToken).ConfigureAwait(false);

            _stations[key] = matches =
            [
                .. found.Stations
                    .Where(station => station is { IsFixed: true, MarketId: not null } && Same(station.Name, name) && (system is null || Same(station.SystemName, system.Name)))
                    .DistinctBy(station => station.MarketId)
                    .Select(station => new FoundStation(
                        name,
                        system?.Name,
                        station.Name,
                        station.SystemName,
                        station.SystemAddress,
                        station.MarketId!.Value,
                        station.KnownPads.Count > 0 ? station.KnownPads[^1] : null)),
            ];

            if (matches.Count == 1)
            {
                known.Add(matches[0]);
            }
        }

        return matches;
    }

    /// <summary>The bodies <paramref name="wanted"/> names; a person writes "3 c" as often as the body's full name.</summary>
    private static List<FoundBody> Matching(IReadOnlyList<BodySummary> bodies, FoundSystem system, string wanted) =>
    [
        .. bodies
            .Where(body => Same(body.Name, wanted) || Same(body.Name, $"{system.Name} {wanted}"))
            .DistinctBy(body => body.BodyId)
            .Select(body => new FoundBody(wanted, system.SystemAddress, body.Name, body.BodyId!.Value, body.IsLandable)),
    ];

    private async Task<IReadOnlyList<BodySummary>> BodiesAsync(FoundSystem system, CancellationToken cancellationToken)
    {
        if (!_bodies.TryGetValue(system.SystemAddress, out var bodies))
        {
            var found = await galaxy.FindBodiesAsync(BodyQuery.ForSystems(system.Name, [system.Name], 1), cancellationToken).ConfigureAwait(false);
            _bodies[system.SystemAddress] = bodies = [.. found.Bodies.Where(body => body.BodyId is not null && Same(body.SystemName, system.Name))];
        }

        return bodies;
    }

    private static bool Same(string first, string second) => string.Equals(first.Trim(), second.Trim(), StringComparison.OrdinalIgnoreCase);
}
