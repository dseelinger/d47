using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using D47.Core.Capabilities.Builtin;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Stories;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace D47.Core.Callouts;

/// <summary>Missions that hand in at the station docked at or left, and a mission about to expire (#662).</summary>
public sealed class MissionCallout : ICallout
{
    public string Id => "missions";

    public const string HandInKey = "missions.hand-in";

    public const string UnclaimedKey = "missions.unclaimed";

    public const string ExpiryKey = "missions.expiry";

    public const string ReadyKey = "missions.ready";

    public const string RedirectedKey = "missions.redirected";

    public const string AcceptedKey = "missions.accepted";

    public const string TripKey = "missions.trip";

    public const string SlateKey = "missions.slate";

    /// <summary>Time allowed per jump, including scooping and the run to the station, when judging a trip against its expiry.</summary>
    public static readonly TimeSpan TimePerJump = TimeSpan.FromMinutes(5);

    /// <summary>The markets the Commander has seen; without it a collect mission says nothing about supply.</summary>
    public MarketBook? Markets { get; init; }

    /// <summary>Opened on a redirect, withdrawn once the mission is off the board.</summary>
    public HandInOffer? Offer { get; init; }

    /// <summary>The warnings, furthest first.</summary>
    private static readonly (string Name, TimeSpan Before, string Said)[] Warnings =
    [
        ("hour", TimeSpan.FromHours(1), "an hour"),
        ("ten", TimeSpan.FromMinutes(10), "ten minutes"),
    ];

    /// <summary>How far past its mark a warning can be and still be said.</summary>
    private static readonly TimeSpan Grace = TimeSpan.FromMinutes(1);

    /// <summary>The running story's asides, or null when stories are not wired.</summary>
    public StoryMissionAsides? StoryAsides { get; set; }

    /// <summary>The service to ask, or null when there is none.</summary>
    public Func<IGalaxyService?> Galaxy { get; set; } = () => null;

    /// <summary>Starts the lookup off the tick thread; must return without waiting for it.</summary>
    public Action<Func<Task>> Dispatch { get; init; } = work => _ = Task.Run(work);

    public ILogger Log { get; init; } = NullLogger.Instance;

    private readonly HashSet<(long Id, string Warning)> _warned = [];

    /// <summary>The cargo missions already announced as ready, while they stay on the board.</summary>
    private readonly HashSet<long> _readySaid = [];

    private static readonly HashSet<string> FilledByCommander = new(StringComparer.OrdinalIgnoreCase)
    {
        "Mission_Collect", "Mission_Mining", "Mission_Altruism", "Mission_Piracy",
    };

    private readonly ConcurrentQueue<Trip> _trips = new();

    private bool _acceptedSinceDock;

    /// <summary>Whether the Commander was out of the ship as of the end of the last tick.</summary>
    private bool? _wasOnFoot;

    /// <summary>A redirect made out of the ship, offered for plotting once the Commander boards.</summary>
    private Redirected? _deferred;

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        var board = context.State?.Missions ?? MissionBoard.Empty;
        var hold = context.State?.Hold ?? CargoHold.Empty;
        var onFootAtEnd = context.State?.Location.Mode == FlightMode.OnFoot;
        var onFoot = _wasOnFoot ?? onFootAtEnd;
        _wasOnFoot = onFootAtEnd;

        while (_trips.TryDequeue(out var trip))
        {
            if (board.For(trip.MissionId) is not null)
            {
                yield return new Announcement($"{TripKey}.{trip.MissionId}", trip.Said);
            }
        }

        if (context.IsPriming)
        {
            _acceptedSinceDock = false;
            _deferred = null;
            Prime(board, hold, context.Now);
            yield break;
        }

        if (Offer is { MissionId: { } offered } && board.For(offered) is null)
        {
            Offer.Withdraw();
        }

        if (_deferred is { } deferred && board.For(deferred.MissionId) is null)
        {
            _deferred = null;
        }

        foreach (var journalEvent in context.Events)
        {
            var station = journalEvent.String("StationName");

            if (journalEvent.Kind == "Disembark")
            {
                onFoot = true;
            }
            else if (journalEvent.Kind == "Embark")
            {
                onFoot = journalEvent.Bool("SRV");

                if (!onFoot && Boarded(board, journalEvent.String("StarSystem") ?? context.State?.Location.StarSystem) is { } plot)
                {
                    yield return plot;
                }
            }

            if (journalEvent.Kind == "MissionAccepted")
            {
                _acceptedSinceDock = true;
                StartTripCheck(journalEvent, context);
            }
            else if (journalEvent.Kind == "Docked")
            {
                _acceptedSinceDock = false;
            }

            switch (journalEvent.Kind)
            {
                case "MissionRedirected" when Redirect(journalEvent, board, context.State?.Location.StarSystem, onFoot) is { } redirect:
                    yield return redirect;
                    break;

                case "MissionAccepted" when Accepted(journalEvent, context.State) is { } accepted:
                    yield return accepted;
                    break;

                case "Docked" when HandIns(board, station, hold) is { Count: > 0 } here:
                    yield return new Announcement(HandInKey, HandInSentence(here));
                    break;

                case "Undocked" when HandIns(board, station, hold).Count > 0:
                    yield return new Announcement(UnclaimedKey, $"You're leaving with a hand-in unclaimed at {station}.");
                    break;
            }

            if (journalEvent.Kind == "Undocked" && _acceptedSinceDock)
            {
                _acceptedSinceDock = false;

                if (Slate(board, context.Now) is { } slate)
                {
                    yield return new Announcement(SlateKey, slate);
                }
            }
        }

        _warned.RemoveWhere(warned => board.For(warned.Id) is null);
        _readySaid.RemoveWhere(id => board.For(id) is null);

        foreach (var mission in FreshlyReady(board, hold))
        {
            yield return CargoAboard(mission, context.State?.Location);
        }

        foreach (var mission in board.BySoonest())
        {
            if (Warn(mission, context.Now) is { } warning)
            {
                yield return new Announcement($"{ExpiryKey}.{mission.Id}.{warning.Name}", $"A mission expires in {warning.Said}: {mission.Title}.");
            }
        }
    }

    /// <summary>
    /// Wanted passengers, or a mission's cargo against the hold and a collect mission's commodity against the docked
    /// market, with the running story's aside. With an aside and no facts the line has no text, for the model to write.
    /// </summary>
    private Announcement? Accepted(JournalEvent journalEvent, CommanderGameState? state)
    {
        if (Mission.Of(journalEvent) is not { } mission)
        {
            return null;
        }

        var facts = Facts(mission, state);
        var aside = StoryAsides?.Take(mission);

        return facts is not null || aside is not null
            ? new Announcement($"{AcceptedKey}.{mission.Id}", facts ?? string.Empty) { StoryAside = aside }
            : null;
    }

    private string? Facts(Mission mission, CommanderGameState? state)
    {
        if (mission.PassengersWanted)
        {
            return $"The passengers for {mission.Title} are wanted. A security scan can put a bounty on you.";
        }

        if (mission is not { CommodityLocalised: { } commodity, Count: > 0 and var count } || mission.PassengerMission)
        {
            return null;
        }

        var said = new List<string>();

        if (state?.Ship.CargoCapacity is > 0 and var capacity && count > capacity)
        {
            var trips = (count + capacity - 1) / capacity;
            said.Add($"That's {count} tons against a {capacity}-ton hold. {Words(trips)} trips, or a bigger ship.");
        }

        if (mission.Name.StartsWith("Mission_Collect", StringComparison.OrdinalIgnoreCase)
            && state?.Location is { Docked: true } here
            && Markets?.At(here.StarSystem, here.StationName)?.Quote(commodity) is { Supply: > 0 })
        {
            said.Add($"They sell {commodity} here.");
        }

        return said.Count > 0 ? string.Join(' ', said) : null;
    }

    /// <summary>Queues a distance lookup to each of the mission's destination systems; the answer is said on a later tick.</summary>
    private void StartTripCheck(JournalEvent journalEvent, CalloutContext context)
    {
        if (Mission.Of(journalEvent) is not { DestinationSystems: { Count: > 0 } destinations, Expiry: { } expiry } mission
            || context.State?.Location.StarSystem is not { Length: > 0 } from
            || context.State.Ship.MaxJumpRange is not > 0
            || Galaxy() is not { } galaxy)
        {
            return;
        }

        var range = context.State.Ship.MaxJumpRange.GetValueOrDefault();
        var left = expiry - context.Now;

        if (left <= TimeSpan.Zero)
        {
            return;
        }

        Dispatch(() => CheckTrip(galaxy, mission.Id, from, destinations, range, left));
    }

    /// <summary>Judges the trip by the destination furthest from <paramref name="from"/>; one with no known position is left out.</summary>
    private async Task CheckTrip(IGalaxyService galaxy, long id, string from, IReadOnlyList<string> destinations, double range, TimeSpan left)
    {
        try
        {
            var distances = await Task.WhenAll(destinations.Select(async system =>
                (System: system, LightYears: await galaxy.DistanceAsync(from, system, CancellationToken.None).ConfigureAwait(false)))).ConfigureAwait(false);

            if (distances.MaxBy(entry => entry.LightYears) is not (var destination, { } distance))
            {
                return;
            }

            var jumps = (int)Math.Ceiling(distance / range);

            if (jumps > 0 && jumps * TimePerJump.Ticks > left.Ticks)
            {
                _trips.Enqueue(new Trip(id, $"{destination} is about {jumps} jumps. That's tight for {Deadline(left)} deadline."));
            }
        }
        catch (Exception ex)
        {
            Log.LogWarning(ex, "Could not measure the trip to {Destination} for mission {MissionId}", string.Join(", ", destinations), id);
        }
    }

    private static string Deadline(TimeSpan left) =>
        left.TotalHours >= 1
            ? $"a {Math.Round(left.TotalHours).ToString(CultureInfo.InvariantCulture)}-hour"
            : $"a {Math.Max(1, Math.Round(left.TotalMinutes)).ToString(CultureInfo.InvariantCulture)}-minute";

    private readonly record struct Trip(long MissionId, string Said);

    /// <summary>
    /// The new hand-in, with the plot offer only when it is in another system and the Commander is in the ship;
    /// out of the ship the offer waits for <see cref="Boarded"/>.
    /// </summary>
    private Announcement? Redirect(JournalEvent journalEvent, MissionBoard board, string? here, bool onFoot)
    {
        if (journalEvent.Long("MissionID") is not { } id
            || board.For(id) is null
            || journalEvent.String("NewDestinationSystem") is not { Length: > 0 } system)
        {
            return null;
        }

        var title = journalEvent.String("LocalisedName") is { Length: > 0 } named ? named : board.For(id)!.Title;
        var station = journalEvent.String("NewDestinationStation");
        var moved = station is { Length: > 0 } ? $"{station} in {system}" : system;
        var said = $"Mission done: {title}. Hand-in moved to {moved}.";
        _deferred = null;

        if (string.Equals(here, system, StringComparison.OrdinalIgnoreCase))
        {
            return new Announcement($"{RedirectedKey}.{id}", said);
        }

        if (onFoot)
        {
            _deferred = new Redirected(id, title, system);
            return new Announcement($"{RedirectedKey}.{id}", said);
        }

        Offer?.Open(id, system);
        return new Announcement($"{RedirectedKey}.{id}", $"{said} Say plot it to set the course.");
    }

    /// <summary>The deferred plot offer, opened on boarding the ship unless the Commander is already in its system.</summary>
    private Announcement? Boarded(MissionBoard board, string? here)
    {
        if (_deferred is not { } deferred)
        {
            return null;
        }

        _deferred = null;

        if (board.For(deferred.MissionId) is null || string.Equals(here, deferred.System, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        Offer?.Open(deferred.MissionId, deferred.System);
        return new Announcement(
            $"{RedirectedKey}.{deferred.MissionId}.plot",
            $"Hand-in for {deferred.Title} is in {deferred.System}. Say plot it to set the course.");
    }

    private sealed record Redirected(long MissionId, string Title, string System);

    /// <summary>The count on the board and the unexpired mission due soonest, or null with an empty board.</summary>
    private static string? Slate(MissionBoard board, DateTimeOffset now)
    {
        var count = board.Missions.Count;

        if (count == 0)
        {
            return null;
        }

        var tightest = board.BySoonest().FirstOrDefault(mission => mission.Expiry is null || mission.Expiry > now);
        var heading = count == 1 ? "One mission on the board" : $"{Words(count)} missions on the board";

        if (tightest is null)
        {
            return $"{heading}.";
        }

        var said = new StringBuilder(tightest.Title);

        if (tightest.HasDetail)
        {
            if ((tightest.DestinationStation ?? tightest.DestinationSystemsSaid) is { } destination)
            {
                said.Append($", to {destination}");
            }

            if (tightest.Expiry is { } expiry)
            {
                said.Append($", {MissionsCapability.TimeLeft(expiry - now)}");
            }
        }

        return count == 1 ? $"{heading}: {said}." : $"{heading}. The tightest is {said}.";
    }

    /// <summary>The missions the Commander fills themselves that the hold now covers and that have not been announced; each is marked as said.</summary>
    private List<Mission> FreshlyReady(MissionBoard board, CargoHold hold) =>
        [.. MissionReadiness.Ready(board.Missions, hold).Where(IsFilledByCommander).Where(mission => _readySaid.Add(mission.Id))];

    private static bool IsFilledByCommander(Mission mission) =>
        !mission.Redirected && MissionCatalogue.Find(mission.Name)?.Family is { } family && FilledByCommander.Contains(family);

    /// <summary>Says the cargo is aboard and where it goes, opening the plot offer when the hand-in is in another system.</summary>
    private Announcement CargoAboard(Mission mission, JournalLocation? where)
    {
        var commodity = mission.CommodityLocalised ?? mission.Commodity;
        var aboard = $"All {mission.Count} tons of {commodity} aboard.";
        var key = $"{ReadyKey}.{mission.Id}";
        var system = mission.NextSystemFrom(where?.StarSystem);
        var station = mission.DestinationStation;

        if (system is not { Length: > 0 })
        {
            return new Announcement(key, aboard);
        }

        var here = mission.IsBoundFor(where?.StarSystem);

        if (!here)
        {
            Offer?.Open(mission.Id, system);
            var place = station is { Length: > 0 } ? $"Hand in at {station} in {mission.DestinationSystemsSaid}." : $"Hand-in is in {mission.DestinationSystemsSaid}.";
            return new Announcement(key, $"{aboard} {place} Say plot it to set the course.");
        }

        if (station is not { Length: > 0 })
        {
            return new Announcement(key, $"{aboard} Hand-in is in {mission.DestinationSystemsSaid}.");
        }

        return where is { Docked: true } && string.Equals(where.StationName, station, StringComparison.OrdinalIgnoreCase)
            ? new Announcement(key, $"{aboard} Hand it in here.")
            : new Announcement(key, $"{aboard} Hand in at {station}.");
    }

    /// <summary>Marks every warning already behind a mission as said, so a restart does not repeat it.</summary>
    private void Prime(MissionBoard board, CargoHold hold, DateTimeOffset now)
    {
        _warned.Clear();
        _readySaid.Clear();

        foreach (var mission in MissionReadiness.Ready(board.Missions, hold).Where(IsFilledByCommander))
        {
            _readySaid.Add(mission.Id);
        }

        foreach (var mission in board.Missions)
        {
            if (mission.Expiry is not { } expiry)
            {
                continue;
            }

            var left = expiry - now;

            foreach (var (name, before, _) in Warnings)
            {
                // The hour warning is not repeated anywhere inside the hour; the ten-minute one is said
                // again only if it fell due within the last minute.
                if (name == "hour" ? left <= before : left < before - Grace)
                {
                    _warned.Add((mission.Id, name));
                }
            }
        }
    }

    /// <summary>The nearest fresh warning now due for the mission; every due one is marked as said.</summary>
    private (string Name, string Said)? Warn(Mission mission, DateTimeOffset now)
    {
        if (mission.Expiry is not { } expiry)
        {
            return null;
        }

        var left = expiry - now;
        (string, string)? nearest = null;

        foreach (var (name, before, said) in Warnings)
        {
            if (left > before || !_warned.Add((mission.Id, name)))
            {
                continue;
            }

            if (left >= before - Grace)
            {
                nearest = (name, said);
            }
        }

        return nearest;
    }

    private static IReadOnlyList<Mission> HandIns(MissionBoard board, string? station, CargoHold hold) =>
        MissionReadiness.ReadyAt(board, station, hold);

    private static string HandInSentence(IReadOnlyList<Mission> missions)
    {
        var count = missions.Count == 1 ? "One mission concludes" : $"{Words(missions.Count)} missions conclude";
        var reward = missions.Sum(mission => mission.Reward ?? 0);

        return reward > 0
            ? $"{count} here. {Credits(reward)} waiting."
            : $"{count} here.";
    }

    private static string Credits(long amount) =>
        amount < 1_000_000 ? $"{SpokenCredits.Band(amount)} credits" : SpokenCredits.Band(amount);

    private static string Words(int count) => count switch
    {
        2 => "Two",
        3 => "Three",
        4 => "Four",
        5 => "Five",
        6 => "Six",
        7 => "Seven",
        8 => "Eight",
        9 => "Nine",
        10 => "Ten",
        _ => count.ToString(System.Globalization.CultureInfo.InvariantCulture),
    };
}
