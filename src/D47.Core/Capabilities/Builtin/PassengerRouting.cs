using System.Globalization;
using System.Text;
using D47.Core.Callouts;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Capabilities.Builtin;

/// <summary>The stops of the accepted passenger missions, in flying order.</summary>
internal static class PassengerRouting
{
    /// <param name="now">The time, or null to ignore expiry.</param>
    public static async Task<string> AnswerAsync(
        CommanderGameState? state,
        DateTimeOffset? now,
        IStarSystemService? systems,
        PassengerStopOffer? offer,
        CancellationToken cancellationToken)
    {
        offer?.Withdraw();

        var missions = state?.Missions.BySoonest()
            .Where(mission => mission.PassengerMission && !(mission.Expiry <= now))
            .ToList() ?? [];

        if (missions.Count == 0)
        {
            return "You have no passenger missions on your board.";
        }

        var plan = Plan(state!.Missions, missions);
        var here = state.Location.StarSystem;
        var start = state.Location.StarPos is { } at ? (at.X, at.Y, at.Z) : ((double X, double Y, double Z)?)null;
        var positions = await PositionsAsync(plan.Places.Select(place => place.System), here, start, systems, cancellationToken).ConfigureAwait(false);

        var range = state.Ship.MaxJumpRange is > 0 and var known ? known : (double?)null;

        var route = PassengerRoute.Order(
            positions is null ? null : start ?? (here is not null && positions.TryGetValue(here, out var found) ? found : null),
            [.. plan.Places.Select(place => new PassengerStop(
                place.System,
                place.Station,
                positions is not null && positions.TryGetValue(place.System, out var position) ? position : null))],
            [.. plan.Trips.Select(trip => new PassengerJob(
                trip.Mission.Id,
                trip.Sights,
                trip.HandIn,
                now is { } clock && range is not null && trip.Mission.Expiry is { } expiry
                    ? (int)Math.Min(int.MaxValue, (expiry - clock).Ticks / MissionCallout.TimePerJump.Ticks)
                    : null))],
            range);

        var said = Describe(missions, plan, route, measured: positions is not null, rangeKnown: range is not null);

        if (route.Legs.Count > 0
            && plan.Places[route.Legs[0].Stop].System is var first
            && !string.Equals(first, here, StringComparison.OrdinalIgnoreCase))
        {
            offer?.Open(first);

            if (offer is not null)
            {
                said += $"\nSay '{PassengerStopOffer.FirstPhrase}' to set it in the galaxy map.";
            }
        }

        return said;
    }

    /// <summary>A system to see, or a station or system to hand in at.</summary>
    private sealed record Place(string System, string? Station, bool IsHandIn);

    /// <summary>One mission's stops, as indexes into <see cref="Stops.Places"/>.</summary>
    private sealed record Trip(Mission Mission, IReadOnlyList<int> Sights, int? HandIn);

    private sealed record Stops(IReadOnlyList<Place> Places, IReadOnlyList<Trip> Trips, IReadOnlyList<Mission> LeftOut);

    private static Stops Plan(MissionBoard board, IReadOnlyList<Mission> missions)
    {
        var places = new List<Place>();
        var trips = new List<Trip>();
        var leftOut = new List<Mission>();

        foreach (var mission in missions)
        {
            if (mission.DestinationSystems.Count == 0)
            {
                leftOut.Add(mission);
            }
            else if (mission.IsSightseeing)
            {
                trips.Add(new Trip(
                    mission,
                    [.. board.SightsLeft(mission).Select(system => IndexOf(new Place(system, null, IsHandIn: false))).Distinct()],
                    mission.IssuedAt is { } issuer ? IndexOf(new Place(issuer.System, issuer.Station, IsHandIn: true)) : null));
            }
            else
            {
                trips.Add(new Trip(mission, [], IndexOf(new Place(mission.DestinationSystems[0], mission.DestinationStation, IsHandIn: true))));
            }
        }

        return new Stops(places, trips, leftOut);

        int IndexOf(Place place)
        {
            var index = places.FindIndex(known =>
                known.IsHandIn == place.IsHandIn
                && string.Equals(known.System, place.System, StringComparison.OrdinalIgnoreCase)
                && string.Equals(known.Station, place.Station, StringComparison.OrdinalIgnoreCase));

            if (index < 0)
            {
                places.Add(place);
                index = places.Count - 1;
            }

            return index;
        }
    }

    /// <summary>Each system's position by name, without those the service has no exact match for; null when it cannot answer.</summary>
    internal static async Task<Dictionary<string, (double X, double Y, double Z)>?> PositionsAsync(
        IEnumerable<string> systemNames,
        string? here,
        (double X, double Y, double Z)? start,
        IStarSystemService? systems,
        CancellationToken cancellationToken)
    {
        var positions = new Dictionary<string, (double X, double Y, double Z)>(StringComparer.OrdinalIgnoreCase);
        var names = systemNames.ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (names.Count == 0)
        {
            return positions;
        }

        if (here is not null)
        {
            if (start is { } known)
            {
                positions[here] = known;
                names.Remove(here);
            }
            else
            {
                names.Add(here);
            }
        }

        if (names.Count > 0 && systems is null)
        {
            return null;
        }

        try
        {
            var matches = await Task.WhenAll(names.Select(async name =>
                (await systems!.MatchNamesAsync(name, cancellationToken).ConfigureAwait(false))
                    .FirstOrDefault(match => string.Equals(match.Name, name, StringComparison.OrdinalIgnoreCase)))).ConfigureAwait(false);

            foreach (var match in matches.OfType<SystemNameMatch>())
            {
                positions[match.Name] = (match.Position.X, match.Position.Y, match.Position.Z);
            }

            return positions;
        }
        catch (GalaxyUnavailableException)
        {
            return null;
        }
    }

    private static string Describe(IReadOnlyList<Mission> missions, Stops plan, PassengerPlan route, bool measured, bool rangeKnown)
    {
        var said = new StringBuilder($"You have {MissionsCapability.Number(missions.Count)} passenger mission{(missions.Count == 1 ? string.Empty : "s")}");

        if (route.Legs.Count == 0)
        {
            said.AppendLine(", and no stop I can put on a route.");
        }
        else
        {
            said.Append($", {route.Legs.Count} stop{(route.Legs.Count == 1 ? string.Empty : "s")}");
            said.AppendLine(measured
                ? $", {Total(route.Legs)}. In flying order:"
                : ". Distances are not available, so the stops are listed by expiry:");
        }

        var byId = missions.ToDictionary(mission => mission.Id);

        for (var index = 0; index < route.Legs.Count; index++)
        {
            var leg = route.Legs[index];
            var place = plan.Places[leg.Stop];
            var where = (leg.IsHandIn, place.Station) switch
            {
                (false, _) => $"See the sights at {place.System}",
                (true, { } station) => $"Hand in at {station} ({place.System})",
                (true, null) => $"Go to {place.System}",
            };

            var distance = !measured ? string.Empty : leg.Distance is { } ly ? $", {LightYears(ly)}" : ", distance unknown";

            said.AppendLine($"  {index + 1}. {where}{distance}: {Titles(leg.Jobs.Select(id => byId[id]))}.");
        }

        if (route.Late.Count > 0)
        {
            said.AppendLine(
                $"Expected late, at {MissionCallout.TimePerJump.TotalMinutes.ToString("0", CultureInfo.InvariantCulture)} minutes a jump: "
                + $"{Titles(route.Late.Select(id => byId[id]))}.");
        }

        if (measured && !route.Exact)
        {
            said.AppendLine(
                $"With more than {SourcingRoute.ExactLimit} stops I take the nearest one next, so a shorter order may exist, and the order does not allow for expiry.");
        }

        if (measured && !rangeKnown && plan.Trips.Any(trip => trip.Mission.Expiry is not null))
        {
            said.AppendLine("I don't know your ship's jump range, so the order does not allow for expiry.");
        }

        var noHandIn = plan.Trips.Where(trip => trip.HandIn is null).Select(trip => trip.Mission).ToList();

        if (noHandIn.Count > 0)
        {
            said.AppendLine($"The journal has not shown which station to return to, so the hand-in is left out for: {Titles(noHandIn)}.");
        }

        if (plan.LeftOut.Count > 0)
        {
            said.AppendLine($"Left out, because the journal has not shown a destination: {Titles(plan.LeftOut)}.");
        }

        return said.ToString().TrimEnd();
    }

    private static string Titles(IEnumerable<Mission> missions) => string.Join(", ", missions.Select(mission => mission.Title));

    private static string Total(IReadOnlyList<PassengerLeg> legs)
    {
        var known = legs.Where(leg => leg.Distance is not null).Sum(leg => leg.Distance!.Value);

        return legs.All(leg => leg.Distance is not null) ? LightYears(known)
            : legs.All(leg => leg.Distance is null) ? "distance unknown"
            : $"at least {LightYears(known)}";
    }

    private static string LightYears(double distance) => $"{distance.ToString("N1", CultureInfo.InvariantCulture)} ly";
}
