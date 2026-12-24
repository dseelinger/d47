namespace D47.Core.Knowledge;

/// <summary>A place on a passenger route.</summary>
/// <param name="System">The system it is in.</param>
/// <param name="Station">The station to hand in at, or null for a sight and for a hand-in that names no station.</param>
/// <param name="Position">Galactic coordinates of the system, or null when they are not known.</param>
public sealed record PassengerStop(string System, string? Station, (double X, double Y, double Z)? Position);

/// <summary>One mission's part in a route. Every sight is visited before the hand-in.</summary>
/// <param name="Id">The mission's id.</param>
/// <param name="Sights">Indexes of the stops to visit first, in any order.</param>
/// <param name="HandIn">Index of the stop that ends the mission, or null when it is not known.</param>
/// <param name="JumpsLeft">The most jumps that can be made before the mission expires, or null for no limit.</param>
public sealed record PassengerJob(long Id, IReadOnlyList<int> Sights, int? HandIn, int? JumpsLeft);

/// <summary>One visit in flying order.</summary>
/// <param name="Stop">Index of the stop.</param>
/// <param name="IsHandIn">Whether missions are handed in here rather than shown the sights.</param>
/// <param name="Jobs">The ids of the missions this visit is for.</param>
/// <param name="Distance">Straight-line light years from the previous place, or null when unknown.</param>
public sealed record PassengerLeg(int Stop, bool IsHandIn, IReadOnlyList<long> Jobs, double? Distance);

/// <summary>A route and the missions it delivers late.</summary>
/// <param name="Legs">The visits in flying order.</param>
/// <param name="Late">The ids of the missions handed in after they expire.</param>
/// <param name="Exact">Whether every order was compared; otherwise the nearest allowed stop was taken each time.</param>
public sealed record PassengerPlan(IReadOnlyList<PassengerLeg> Legs, IReadOnlyList<long> Late, bool Exact);

/// <summary>Puts the stops of passenger missions into flying order.</summary>
public static class PassengerRoute
{
    /// <summary>Distances closer than this are the same distance.</summary>
    private const double Same = 1e-6;

    /// <summary>
    /// The order with the fewest late missions, then the fewest light years. Above
    /// <see cref="SourcingRoute.ExactLimit"/> measurable stops it is the nearest allowed stop each time, whatever
    /// expires. A stop with no position, and a hand-in that has to follow one, come last.
    /// </summary>
    /// <param name="start">Where the Commander is, or null when not known.</param>
    /// <param name="stops">Every stop once; a stop two missions share is one entry.</param>
    /// <param name="jobs">The missions, soonest expiry first.</param>
    /// <param name="jumpRange">Light years per jump, or null to ignore expiry.</param>
    public static PassengerPlan Order(
        (double X, double Y, double Z)? start,
        IReadOnlyList<PassengerStop> stops,
        IReadOnlyList<PassengerJob> jobs,
        double? jumpRange)
    {
        ArgumentNullException.ThrowIfNull(stops);
        ArgumentNullException.ThrowIfNull(jobs);

        var measurable = new Problem(
            start,
            stops,
            [.. jobs.Where(job => job.Sights.Append(job.HandIn ?? -1).All(stop => stop < 0 || stops[stop].Position is not null))],
            [.. jobs.SelectMany(job => job.Sights).Distinct().Where(stop => stops[stop].Position is not null)],
            jumpRange);

        var exact = measurable.StopCount <= SourcingRoute.ExactLimit;
        var sequence = exact ? measurable.Best() : measurable.Nearest();

        return Fly(start, stops, jobs, jumpRange, sequence, exact);
    }

    private static double Between((double X, double Y, double Z) a, (double X, double Y, double Z) b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        var dz = a.Z - b.Z;

        return Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
    }

    private static int Jumps(double distance, double? range) =>
        range is > 0 and var ly ? (int)Math.Ceiling(distance / ly) : 0;

    /// <summary>The sequence as legs, followed by every stop it leaves out, soonest expiry first.</summary>
    private static PassengerPlan Fly(
        (double X, double Y, double Z)? start,
        IReadOnlyList<PassengerStop> stops,
        IReadOnlyList<PassengerJob> jobs,
        double? jumpRange,
        IReadOnlyList<int> sequence,
        bool exact)
    {
        var progress = new Progress(jobs, [.. jobs.SelectMany(job => job.Sights).Distinct()]);
        var legs = new List<PassengerLeg>();
        var late = new List<long>();
        var at = start;
        var jumps = 0;

        foreach (var stop in sequence)
        {
            Visit(stop);
        }

        while (progress.Allowed(returning: false).ToList() is { Count: > 0 } allowed)
        {
            Visit(allowed.MinBy(stop => (progress.Urgency(stop), stop)));
        }

        return new PassengerPlan(legs, late, exact);

        void Visit(int stop)
        {
            double? distance = null;

            if (legs.Count > 0 && string.Equals(stops[legs[^1].Stop].System, stops[stop].System, StringComparison.OrdinalIgnoreCase))
            {
                distance = 0;
            }
            else
            {
                if (at is { } from && stops[stop].Position is { } to)
                {
                    distance = Between(from, to);
                    jumps += Jumps(distance.Value, jumpRange);
                }

                at = stops[stop].Position;
            }

            var isHandIn = !progress.IsSight(stop);
            var served = progress.Visit(stop);

            if (isHandIn)
            {
                late.AddRange(served.Where(job => job.JumpsLeft < jumps).Select(job => job.Id));
            }

            legs.Add(new PassengerLeg(stop, isHandIn, [.. served.Select(job => job.Id)], distance));
        }
    }

    /// <summary>Which sights have been visited and which missions handed in.</summary>
    private sealed class Progress(IReadOnlyList<PassengerJob> jobs, IReadOnlyList<int> sights)
    {
        private readonly HashSet<int> _sights = [.. sights];
        private readonly HashSet<int> _seen = [];
        private readonly HashSet<int> _delivered = [];

        public bool IsSight(int stop) => _sights.Contains(stop);

        private bool Ready(PassengerJob job) => job.Sights.All(_seen.Contains);

        private IEnumerable<int> Pending() =>
            Enumerable.Range(0, jobs.Count).Where(job => jobs[job].HandIn is not null && !_delivered.Contains(job));

        /// <summary>
        /// The stops that can come next: any sight not visited, and a hand-in once every mission due there is ready,
        /// or with <paramref name="returning"/> once any is, leaving the rest for a later visit.
        /// </summary>
        public IEnumerable<int> Allowed(bool returning) =>
            _sights.Where(stop => !_seen.Contains(stop))
                .Concat(Pending()
                    .GroupBy(job => jobs[job].HandIn!.Value)
                    .Where(due => returning ? due.Any(job => Ready(jobs[job])) : due.All(job => Ready(jobs[job])))
                    .Select(due => due.Key));

        /// <summary>The place in expiry order of the first unfinished mission the stop is for.</summary>
        public int Urgency(int stop) =>
            Enumerable.Range(0, jobs.Count)
                .FirstOrDefault(job => !_delivered.Contains(job) && (jobs[job].HandIn == stop || jobs[job].Sights.Contains(stop)), jobs.Count);

        /// <summary>Marks the stop visited and returns the missions the visit was for.</summary>
        public IReadOnlyList<PassengerJob> Visit(int stop)
        {
            if (_sights.Contains(stop))
            {
                _seen.Add(stop);
                return [.. jobs.Where(job => job.Sights.Contains(stop))];
            }

            var ready = Pending().Where(job => jobs[job].HandIn == stop && Ready(jobs[job])).ToList();
            _delivered.UnionWith(ready);

            return [.. ready.Select(job => jobs[job])];
        }
    }

    /// <summary>The missions whose every stop has a position, and every sight that has one.</summary>
    private sealed class Problem(
        (double X, double Y, double Z)? start,
        IReadOnlyList<PassengerStop> stops,
        IReadOnlyList<PassengerJob> jobs,
        IReadOnlyList<int> sights,
        double? jumpRange)
    {
        private readonly int[] _handIns = [.. jobs.Select(job => job.HandIn).OfType<int>().Distinct()];

        private List<int> _best = [];
        private int _bestLate = int.MaxValue;
        private double _bestDistance = double.PositiveInfinity;

        public int StopCount => sights.Count + _handIns.Length;

        private double From((double X, double Y, double Z)? at, int stop) =>
            at is { } from ? Between(from, stops[stop].Position!.Value) : 0;

        public IReadOnlyList<int> Nearest()
        {
            var progress = new Progress(jobs, sights);
            var sequence = new List<int>();
            var at = start;

            while (progress.Allowed(returning: false).ToList() is { Count: > 0 } allowed)
            {
                var next = allowed.MinBy(stop => (From(at, stop), progress.Urgency(stop)));

                _ = progress.Visit(next);
                sequence.Add(next);
                at = stops[next].Position;
            }

            return sequence;
        }

        /// <summary>
        /// One visit to each stop is never longer than two, so a second visit to a hand-in is tried only when one visit
        /// each delivers something late.
        /// </summary>
        public IReadOnlyList<int> Best()
        {
            var seen = new bool[stops.Count];
            var delivered = new bool[jobs.Count];

            Search(start, 0, 0, 0, [], seen, delivered, returning: false);

            if (_bestLate > 0)
            {
                Search(start, 0, 0, 0, [], seen, delivered, returning: true);
            }

            return _best;
        }

        private void Search(
            (double X, double Y, double Z)? at,
            double distance,
            int jumps,
            int late,
            List<int> chosen,
            bool[] seen,
            bool[] delivered,
            bool returning)
        {
            var certain = late;
            var left = sights.Any(stop => !seen[stop]);

            for (var job = 0; job < jobs.Count; job++)
            {
                if (jobs[job].HandIn is not null && !delivered[job])
                {
                    left = true;
                    certain += jobs[job].JumpsLeft < jumps ? 1 : 0;
                }
            }

            // Of two orders as short as each other, the one with fewer visits is kept.
            if (certain > _bestLate
                || (certain == _bestLate
                    && (distance > _bestDistance + Same || (distance > _bestDistance - Same && chosen.Count >= _best.Count))))
            {
                return;
            }

            if (!left)
            {
                (_best, _bestLate, _bestDistance) = ([.. chosen], late, distance);
                return;
            }

            foreach (var stop in sights)
            {
                if (seen[stop])
                {
                    continue;
                }

                var leg = From(at, stop);

                seen[stop] = true;
                chosen.Add(stop);
                Search(stops[stop].Position, distance + leg, jumps + Jumps(leg, jumpRange), late, chosen, seen, delivered, returning);
                chosen.RemoveAt(chosen.Count - 1);
                seen[stop] = false;
            }

            foreach (var stop in _handIns)
            {
                var due = Enumerable.Range(0, jobs.Count).Where(job => jobs[job].HandIn == stop && !delivered[job]).ToArray();
                var ready = due.Where(job => jobs[job].Sights.All(sight => seen[sight])).ToArray();

                if (ready.Length == 0 || (!returning && ready.Length < due.Length))
                {
                    continue;
                }

                var leg = From(at, stop);
                var then = jumps + Jumps(leg, jumpRange);

                foreach (var job in ready)
                {
                    delivered[job] = true;
                }

                chosen.Add(stop);
                Search(
                    stops[stop].Position,
                    distance + leg,
                    then,
                    late + ready.Count(job => jobs[job].JumpsLeft < then),
                    chosen,
                    seen,
                    delivered,
                    returning);
                chosen.RemoveAt(chosen.Count - 1);

                foreach (var job in ready)
                {
                    delivered[job] = false;
                }
            }
        }
    }
}
