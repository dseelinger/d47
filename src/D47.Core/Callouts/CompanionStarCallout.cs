using System.Globalization;
using D47.Core.Journal;
using D47.Core.Knowledge;
using Microsoft.Extensions.Logging;

namespace D47.Core.Callouts;

/// <summary>
/// On arrival at a neutron star or white dwarf, the nearest star in the system that can be scooped, for a ship
/// known to have a Fuel Scoop and room in its tank.
/// </summary>
public sealed class CompanionStarCallout(ILogger<CompanionStarCallout> logger) : ICallout
{
    public const string Key = "route.companion";

    /// <summary>Shares the route toggle with <see cref="RouteCallout"/>.</summary>
    public string Id => "route";

    /// <summary>The furthest from the arrival star a companion is named.</summary>
    internal const double MaxLightSeconds = 1_000;

    /// <summary>The share of the main tank at which it counts as nearly full.</summary>
    internal const double NearlyFull = 0.9;

    /// <summary>The service to ask, or null when there is none.</summary>
    public Func<IStarSystemService?> StarSystems { get; set; } = () => null;

    /// <summary>Starts the lookup off the tick thread; must return without waiting for it.</summary>
    public Action<Func<Task>> Dispatch { get; set; } = work => _ = Task.Run(work);

    private sealed record Answer(string? Line);

    /// <summary>One arrival and its lookup's answer, written by the lookup and read on the tick.</summary>
    private sealed class Arrival(long systemAddress)
    {
        private volatile Answer? _answer;

        public long SystemAddress { get; } = systemAddress;

        public Answer? Answer
        {
            get => _answer;
            set => _answer = value;
        }
    }

    /// <summary>The arrival waiting for its answer; null once it is answered or the Commander leaves.</summary>
    private Arrival? _waiting;

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        var arrived = false;

        foreach (var journalEvent in context.Events)
        {
            if (journalEvent.Kind == "FSDJump")
            {
                arrived = true;
                _waiting = null;
            }
            else if (journalEvent.Kind == "StartJump" && journalEvent.String("JumpType") == "Hyperspace")
            {
                arrived = false;
                _waiting = null;
            }
        }

        if (context.IsPriming || context.State is not { } state)
        {
            _waiting = null;
            yield break;
        }

        if (arrived
            && state.Location.SystemAddress is { } address
            && CanRefuel(context.Status, state)
            && StarSystems() is { } service)
        {
            var arrival = _waiting = new Arrival(address);
            Dispatch(() => LookUp(service, arrival));
        }

        if (_waiting is not { } waiting)
        {
            yield break;
        }

        if (waiting.SystemAddress != state.Location.SystemAddress)
        {
            _waiting = null;
            yield break;
        }

        if (waiting.Answer is not { } answer)
        {
            yield break;
        }

        _waiting = null;

        if (answer.Line is { } line)
        {
            yield return new Announcement(Key, line);
        }
    }

    /// <summary>At a neutron star or white dwarf, in a ship known to have a scoop and a tank known not to be nearly full.</summary>
    private bool CanRefuel(GameStatus status, CommanderGameState state) =>
        (StarClasses.IsNeutron(state.Location.StarClass) || StarClasses.IsWhiteDwarf(state.Location.StarClass))
        && !status.Has2(StatusFlags2.InTaxi)
        && !status.Has2(StatusFlags2.InMulticrew)
        && state.Location.FuelMain is { } fuel
        && state.Fitted(ShipLoadout.FuelScoop, "FSDJump", logger) is true
        && state.FlownShip.FuelCapacity is { } capacity
        && fuel < capacity * NearlyFull;

    private async Task LookUp(IStarSystemService service, Arrival arrival)
    {
        try
        {
            var profile = await service.ProfileAsync(arrival.SystemAddress, CancellationToken.None).ConfigureAwait(false);
            arrival.Answer = new Answer(Line(profile));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not read the galaxy record of system {SystemAddress} to find a star to refuel at", arrival.SystemAddress);
            arrival.Answer = new Answer(null);
        }
    }

    /// <summary>The line for the nearest scoopable star in reach whose type is confirmed, or null when there is none.</summary>
    private static string? Line(StarSystemProfile? profile)
    {
        var nearest = profile?.Bodies
            .Where(body => body is { Scoopable: true, TypeUnconfirmed: false, DistanceToArrival: > 0 and <= MaxLightSeconds })
            .MinBy(body => body.DistanceToArrival);

        if (nearest is null)
        {
            return null;
        }

        var prefix = profile!.Name + " ";
        var star = nearest.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? $"the {nearest.Name[prefix.Length..]} star"
            : nearest.Name;
        var distance = Math.Max(1, (int)Math.Round(nearest.DistanceToArrival!.Value));

        return string.Create(
            CultureInfo.InvariantCulture,
            $"You can refuel here: {star} is scoopable, {distance:N0} light second{(distance == 1 ? "" : "s")} out.");
    }
}
