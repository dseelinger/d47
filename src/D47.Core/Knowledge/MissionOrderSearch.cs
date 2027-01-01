namespace D47.Core.Knowledge;

/// <summary>Finds the order of a <see cref="MissionRouteProblem"/>.</summary>
/// <remarks>
/// Tonnages are settled at each hand-in, not at each purchase: a hand-in draws on the supplies already visited, as
/// far as the hold had room on every leg since.
/// </remarks>
internal sealed class MissionOrderSearch
{
    /// <summary>How many arrivals are tried: for a route short enough to be exact, and to improve a longer one.</summary>
    private const int ExactBudget = 120_000;

    private const int ImproveBudget = 12_000;

    private const int BeamWidth = 30;

    /// <summary>Distances closer than this are the same distance.</summary>
    private const double Same = 1e-6;

    /// <summary>The most groups of freight that every way of sharing cargo between is compared for.</summary>
    private const int MostSharing = 6;

    private readonly MissionRouteProblem _problem;

    /// <summary>The index that stands for where the Commander is now, after the last place.</summary>
    private readonly int _start;

    private readonly int[,] _jumps;
    private readonly double[,] _distance;
    private readonly UInt128 _known;
    private readonly UInt128 _stations;
    private readonly UInt128[] _visits;
    private readonly UInt128 _anyVisit;
    private readonly bool[] _knownErrand;
    private readonly Group[] _groups;
    private readonly int[] _need;
    private readonly int[] _aboard;
    private readonly int _free;
    private readonly int[] _supplyCommodity;
    private readonly int[][] _suppliesAt;
    private readonly int[][] _suppliesOf;
    private readonly UInt128[] _sellers;
    private readonly UInt128 _anySeller;

    /// <summary>The least jumps and light years between a place that sells and a place that is owed cargo.</summary>
    private readonly int _tripJumps;
    private readonly double _tripDistance;

    private readonly Dictionary<UInt128, (int Jumps, double Distance)> _trees = [];
    private readonly Dictionary<string, List<State>> _reached = new(StringComparer.Ordinal);

    private State? _best;
    private Score _bestScore = Score.Worst;
    private int _budget;
    private bool _skipped;

    public MissionOrderSearch(MissionRouteProblem problem)
    {
        _problem = problem;
        _start = problem.Places.Count;
        _jumps = new int[_start + 1, _start + 1];
        _distance = new double[_start + 1, _start + 1];

        for (var to = 0; to < _start; to++)
        {
            _known |= problem.Places[to].Position is not null ? Bit(to) : 0;
            _stations |= problem.Places[to].Station is not null ? Bit(to) : 0;

            for (var from = 0; from <= _start; from++)
            {
                (_jumps[from, to], _distance[from, to]) = Leg(from, to);
            }
        }

        _visits = [.. problem.Errands.Select(errand => errand.Visits.Aggregate(UInt128.Zero, (mask, visit) => mask | Bit(visit)))];
        _anyVisit = _visits.Aggregate(UInt128.Zero, (all, visits) => all | visits);
        _knownErrand = [.. problem.Errands.Select((errand, index) =>
            (_visits[index] & ~_known) == 0 && (errand.HandIn is not { } handIn || Known(handIn)))];

        var commodities = problem.Freight.Select(freight => freight.Commodity).Distinct(StringComparer.Ordinal).ToList();

        _need = [.. commodities.Select(name => problem.Freight.Where(freight => freight.Commodity == name).Sum(freight => freight.Tonnes))];
        _aboard = [.. commodities.Select((name, index) => Math.Min(_need[index], problem.Aboard.GetValueOrDefault(name)))];
        _free = Math.Clamp(problem.FreeHold ?? int.MaxValue, 0, _need.Sum());

        _supplyCommodity = [.. problem.Supplies.Select(supply => commodities.IndexOf(supply.Commodity))];
        var supplies = Enumerable.Range(0, problem.Supplies.Count).Where(supply => _supplyCommodity[supply] >= 0).ToArray();
        _suppliesAt = [.. Enumerable.Range(0, _start).Select(place => supplies.Where(supply => problem.Supplies[supply].Place == place).ToArray())];
        _suppliesOf = [.. commodities.Select((_, commodity) => supplies.Where(supply => _supplyCommodity[supply] == commodity).ToArray())];
        _sellers = [.. _suppliesOf.Select(of => of.Aggregate(UInt128.Zero, (mask, supply) => mask | Bit(problem.Supplies[supply].Place)) & _known)];

        _groups =
        [
            .. problem.Freight
                .Where(freight => freight.Tonnes > 0)
                .GroupBy(freight => (Commodity: commodities.IndexOf(freight.Commodity), freight.HandIn, freight.JumpsLeft))
                .Select(group => new Group(
                    group.Key.Commodity,
                    group.Key.HandIn,
                    group.Min(freight => freight.Rank),
                    group.Key.JumpsLeft,
                    [.. group.OrderBy(freight => freight.Tonnes).ThenBy(freight => freight.Rank)],
                    group.Sum(freight => freight.Tonnes),
                    Known(group.Key.HandIn) && _suppliesOf[group.Key.Commodity].All(supply => Known(problem.Supplies[supply].Place))))
                .OrderBy(group => group.Rank),
        ];

        _anySeller = _sellers.Aggregate(UInt128.Zero, (all, sellers) => all | sellers);

        var trips = _groups
            .Where(group => group.Known)
            .SelectMany(group => Members(_sellers[group.Commodity]).Select(seller => (Jumps: _jumps[seller, group.Place], Distance: _distance[seller, group.Place])))
            .ToList();

        _tripJumps = trips.Select(trip => trip.Jumps).DefaultIfEmpty(0).Min();
        _tripDistance = trips.Select(trip => trip.Distance).DefaultIfEmpty(0).Min();
    }

    private readonly record struct Score(int Late, int Hops, double Distance, long Cost)
    {
        public static readonly Score Worst = new(int.MaxValue, int.MaxValue, double.PositiveInfinity, long.MaxValue);

        public bool Beats(Score other) =>
            Late != other.Late ? Late < other.Late
            : Hops != other.Hops ? Hops < other.Hops
            : Math.Abs(Distance - other.Distance) > Same ? Distance < other.Distance
            : Cost < other.Cost;
    }

    /// <summary>A supply visited earlier, and the least hold space there has been from there to the next one kept.</summary>
    private readonly record struct Loaded(int Place, int Room, State At);

    /// <summary>Tonnes handed in, from a supply at a stop or, with no supply, from what was aboard at the start.</summary>
    private readonly record struct Drawn(int Group, int Tonnes, int Supply, State? From);

    /// <summary>Freight of one commodity for one place with one expiry, the smallest mission first.</summary>
    private sealed record Group(int Commodity, int Place, int Rank, int? JumpsLeft, IReadOnlyList<MissionFreight> Missions, int Tonnes, bool Known)
    {
        /// <summary>How many of the missions this many tonnes finish.</summary>
        public int Finished(int delivered)
        {
            var count = 0;

            foreach (var mission in Missions)
            {
                delivered -= mission.Tonnes;

                if (delivered < 0)
                {
                    break;
                }

                count++;
            }

            return count;
        }
    }

    /// <summary>The route so far. Not changed once it has been returned from <see cref="Arrive"/>.</summary>
    private sealed class State
    {
        public State? Previous { get; init; }

        public int Place { get; init; }

        public UInt128 Seen { get; set; }

        public UInt128 Done { get; set; }

        public required int[] Owed { get; init; }

        public required int[] Aboard { get; init; }

        /// <summary>Tonnes left at each supply; <see cref="int.MaxValue"/> where it covers all that is owed.</summary>
        public required int[] Stock { get; init; }

        public List<Loaded> Loads { get; set; } = [];

        public List<Drawn> Draws { get; init; } = [];

        public int Late { get; set; }

        public int Hops { get; init; }

        public int Jumps { get; init; }

        public double Distance { get; init; }

        public long Cost { get; set; }

        public Score Score => new(Late, Hops, Distance, Cost);

        public State Copy() => new()
        {
            Previous = Previous,
            Place = Place,
            Seen = Seen,
            Done = Done,
            Owed = [.. Owed],
            Aboard = [.. Aboard],
            Stock = [.. Stock],
            Loads = [.. Loads],
            Draws = [.. Draws],
            Late = Late,
            Hops = Hops,
            Jumps = Jumps,
            Distance = Distance,
            Cost = Cost,
        };
    }

    public MissionOrder Run()
    {
        var origin = new State
        {
            Place = _start,
            Owed = [.. _groups.Select(group => group.Tonnes)],
            Aboard = _aboard,
            Stock = [.. _problem.Supplies.Select((supply, index) =>
                _supplyCommodity[index] >= 0 && supply.Tonnes >= _need[_supplyCommodity[index]] ? int.MaxValue : supply.Tonnes)],
        };

        var nearest = Nearest(origin);
        Keep(nearest);
        Beam(origin);

        var exact = FewestStops(origin) <= MissionOrder.ExactLimit;
        _budget = exact ? ExactBudget : ImproveBudget;
        Explore(origin, exact ? 3 : 2);
        exact = exact && _budget > 0 && !_skipped;

        var chosen = Built(ByExpiry(nearest));

        if (_best is { } best && best != nearest && Built(ByExpiry(best)) is var other && other.Score.Beats(chosen.Score))
        {
            chosen = other;
        }

        return new MissionOrder(chosen.Visits, chosen.Late, exact && chosen.Visits.Count <= MissionOrder.ExactLimit);
    }

    private static UInt128 Bit(int index) => UInt128.One << index;

    private static IEnumerable<int> Members(UInt128 mask)
    {
        while (mask != 0)
        {
            yield return (int)UInt128.TrailingZeroCount(mask);
            mask &= mask - 1;
        }
    }

    private bool Known(int place) => (_known & Bit(place)) != 0;

    private bool SameSystem(int from, int to) =>
        from == to
        || (from == _start && to == _problem.DockedAt)
        || (from < _start && string.Equals(_problem.Places[from].System, _problem.Places[to].System, StringComparison.OrdinalIgnoreCase));

    private (double X, double Y, double Z)? Position(int place) => place == _start ? _problem.Start : _problem.Places[place].Position;

    private (int Jumps, double Distance) Leg(int from, int to)
    {
        if (SameSystem(from, to) || Position(from) is not { } a || Position(to) is not { } b)
        {
            return (0, 0);
        }

        var (x, y, z) = (a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        var distance = Math.Sqrt((x * x) + (y * y) + (z * z));

        return distance < Same ? (0, 0)
            : (_problem.JumpRange is > 0 and var range ? (int)Math.Ceiling((distance / range) - Same) : 1, distance);
    }

    private bool Lands(int from, int to) =>
        _problem.Places[to].Station is not null && from != to && !(from == _start && to == _problem.DockedAt);

    private bool IsDone(State state, int errand) => (state.Done & Bit(errand)) != 0;

    private int SupplyAt(int place, int commodity)
    {
        foreach (var supply in _suppliesAt[place])
        {
            if (_supplyCommodity[supply] == commodity)
            {
                return supply;
            }
        }

        return -1;
    }

    /// <summary>The least space there has been in the hold since this load.</summary>
    private static int Room(List<Loaded> loads, int index)
    {
        var room = int.MaxValue;

        for (; index < loads.Count; index++)
        {
            room = Math.Min(room, loads[index].Room);
        }

        return room;
    }

    /// <summary>Whether any of the group's cargo can be handed in from what has been visited.</summary>
    private bool CanFill(State state, int group)
    {
        var commodity = _groups[group].Commodity;

        if (state.Aboard[commodity] > 0)
        {
            return true;
        }

        for (var index = state.Loads.Count - 1; index >= 0 && state.Loads[index].Room > 0; index--)
        {
            if (SupplyAt(state.Loads[index].Place, commodity) is >= 0 and var supply && state.Stock[supply] > 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Hands in up to the tonnes asked for, those aboard at the start first, and returns how many.</summary>
    private int Fill(State state, int group, int tonnes, bool cheapest)
    {
        var commodity = _groups[group].Commodity;
        var left = tonnes;
        var aboard = Math.Min(left, state.Aboard[commodity]);

        if (aboard > 0)
        {
            state.Aboard[commodity] -= aboard;
            state.Owed[group] -= aboard;
            state.Draws.Add(new Drawn(group, aboard, -1, null));
            left -= aboard;
        }

        if (left == 0 || state.Loads.Count == 0)
        {
            return tonnes - left;
        }

        // The latest load always has the most room.
        var loads = new List<(int Index, int Supply)>();

        for (var index = state.Loads.Count - 1; index >= 0; index--)
        {
            if (SupplyAt(state.Loads[index].Place, commodity) is >= 0 and var supply)
            {
                loads.Add((index, supply));
            }
        }

        if (cheapest && loads.Count > 1)
        {
            loads = [.. loads.OrderBy(load => _problem.Supplies[load.Supply].UnitPrice)];
        }

        foreach (var (index, supply) in loads)
        {
            var taken = Math.Min(left, Math.Min(state.Stock[supply], Room(state.Loads, index)));

            if (taken <= 0)
            {
                continue;
            }

            for (var later = index; later < state.Loads.Count; later++)
            {
                state.Loads[later] = state.Loads[later] with { Room = state.Loads[later].Room - taken };
            }

            Draw(state, group, taken, supply, state.Loads[index].At);
            left -= taken;

            if (left == 0)
            {
                break;
            }
        }

        return tonnes - left;
    }

    private void Draw(State state, int group, int tonnes, int supply, State from)
    {
        if (state.Stock[supply] != int.MaxValue)
        {
            state.Stock[supply] -= tonnes;
        }

        state.Owed[group] -= tonnes;
        state.Cost += (long)_problem.Supplies[supply].UnitPrice * tonnes;
        state.Draws.Add(new Drawn(group, tonnes, supply, from));
    }

    /// <summary>
    /// The states after flying to a place, one for each way of sharing the cargo out where there is not enough for
    /// everything. None where the stop achieves nothing.
    /// </summary>
    /// <param name="state">Where the route has got to.</param>
    /// <param name="place">Where to go.</param>
    /// <param name="ways">1 for the plainest way of sharing, 2 for a few, 3 for all of them.</param>
    private List<State> Arrive(State state, int place, int ways)
    {
        var arrived = new State
        {
            Previous = state,
            Place = place,
            Seen = state.Seen | (_anyVisit & Bit(place)),
            Done = state.Done,
            Owed = [.. state.Owed],
            Aboard = [.. state.Aboard],
            Stock = [.. state.Stock],
            Loads = [.. state.Loads],
            Late = state.Late,
            Jumps = state.Jumps + _jumps[state.Place, place],
            Hops = state.Hops + _jumps[state.Place, place] + (Lands(state.Place, place) ? 1 : 0),
            Distance = state.Distance + _distance[state.Place, place],
            Cost = state.Cost,
        };

        for (var errand = 0; errand < _visits.Length; errand++)
        {
            var job = _problem.Errands[errand];

            if (!IsDone(state, errand)
                && (_visits[errand] & ~arrived.Seen) == 0
                && (job.HandIn is { } handIn ? handIn == place : (_visits[errand] & Bit(place)) != 0))
            {
                arrived.Done |= Bit(errand);
                arrived.Late += job.JumpsLeft < arrived.Jumps ? 1 : 0;
            }
        }

        var here = new List<int>();

        for (var group = 0; group < _groups.Length; group++)
        {
            if (_groups[group].Place == place && arrived.Owed[group] > 0)
            {
                here.Add(group);
            }
        }

        var progress = arrived.Done != state.Done || arrived.Seen != state.Seen;
        var results = new List<State>();

        foreach (var shared in here.Exists(group => CanFill(arrived, group)) ? Shared(arrived, here, ways) : [arrived])
        {
            foreach (var bought in Bought(shared, here, ways))
            {
                foreach (var group in here)
                {
                    if (_groups[group].JumpsLeft < bought.Jumps)
                    {
                        bought.Late += _groups[group].Finished(_groups[group].Tonnes - bought.Owed[group])
                            - _groups[group].Finished(_groups[group].Tonnes - state.Owed[group]);
                    }
                }

                if (Load(bought, place) || progress || bought.Draws.Count > 0)
                {
                    results.Add(bought);
                }
            }
        }

        return results;
    }

    /// <summary>
    /// The state after buying here what is owed here, and where that leaves too little room for the cargo passing
    /// through, the state after buying only what fits beside it.
    /// </summary>
    private List<State> Bought(State state, List<int> here, int ways)
    {
        if (_free == 0 || !here.Exists(group => state.Owed[group] > 0 && SupplyAt(state.Place, _groups[group].Commodity) is >= 0 and var supply && state.Stock[supply] > 0))
        {
            return [state];
        }

        var all = Buy(state.Copy(), int.MaxValue);

        if (ways < 3 || state.Loads.Count == 0)
        {
            return [all];
        }

        var passing = state.Copy();
        var through = 0;

        for (var group = 0; group < _groups.Length; group++)
        {
            through += _groups[group].Place != state.Place ? Fill(passing, group, passing.Owed[group], cheapest: false) : 0;
        }

        return through == 0 ? [all] : [all, Buy(state.Copy(), Math.Max(0, _free - through))];

        State Buy(State into, int most)
        {
            var bought = 0;

            foreach (var group in here)
            {
                if (SupplyAt(into.Place, _groups[group].Commodity) is >= 0 and var supply
                    && Math.Min(into.Owed[group], Math.Min(into.Stock[supply], most - bought)) is > 0 and var tonnes)
                {
                    Draw(into, group, tonnes, supply, into);
                    bought += tonnes;
                }
            }

            if (into.Loads.Count > 0)
            {
                into.Loads[^1] = into.Loads[^1] with { Room = Math.Min(into.Loads[^1].Room, Math.Max(0, _free - bought)) };
            }

            return into;
        }
    }

    /// <summary>Notes the supply at this place and forgets those with nothing left to give. Returns whether there is one here.</summary>
    private bool Load(State state, int place)
    {
        if (_need.Length == 0)
        {
            return false;
        }

        var wanted = new bool[_need.Length];
        var owed = 0;

        for (var group = 0; group < _groups.Length; group++)
        {
            owed += state.Owed[group];
            wanted[_groups[group].Commodity] |= state.Owed[group] > 0;
        }

        var kept = new List<Loaded>(state.Loads.Count + 1);

        foreach (var load in state.Loads)
        {
            if (load.Place != place && Gives(load.Place))
            {
                kept.Add(load with { Room = Math.Min(load.Room, owed) });
            }
            else if (kept.Count > 0)
            {
                kept[^1] = kept[^1] with { Room = Math.Min(kept[^1].Room, load.Room) };
            }
        }

        var gives = _free > 0 && Gives(place);

        if (gives)
        {
            kept.Add(new Loaded(place, Math.Min(_free, owed), state));
        }

        state.Loads = kept;

        return gives;

        bool Gives(int at)
        {
            foreach (var supply in _suppliesAt[at])
            {
                if (wanted[_supplyCommodity[supply]] && state.Stock[supply] > 0)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>The ways to share the cargo out between the freight due here and the freight due elsewhere.</summary>
    private List<State> Shared(State arrived, List<int> here, int ways)
    {
        here = [.. here.OrderBy(group => _groups[group].JumpsLeft < arrived.Jumps)];

        var plain = Share(arrived, here, cheapest: true, []);

        if (ways == 1)
        {
            return [plain];
        }

        // With room for everything owed, only freight of the same commodity competes.
        var roomy = arrived.Owed.Sum() <= _free;

        var others = Enumerable.Range(0, _groups.Length)
            .Where(group => _groups[group].Place != arrived.Place
                && arrived.Owed[group] > 0
                && (!roomy || here.Exists(due => _groups[due].Commodity == _groups[group].Commodity))
                && CanFill(arrived, group))
            .ToList();

        var after = plain.Copy();

        if (here.TrueForAll(group => plain.Owed[group] == 0) && others.TrueForAll(group => after.Owed[group] == Fill(after, group, after.Owed[group], cheapest: true)))
        {
            return [plain];
        }

        List<List<int>> orders = ways == 2
            ? [here, [.. others, .. here]]
            : Orders([.. here.Concat(others).Take(MostSharing)]);

        _skipped |= ways == 3 && here.Count + others.Count > MostSharing;

        var results = new List<State>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        // Handing in only what is over whole holds can save a trip later.
        var over = ways == 3 ? here.Concat(others).Where(group => arrived.Owed[group] > _free && arrived.Owed[group] % _free > 0).Take(MostSharing).ToList() : [];

        _budget -= orders.Count * (1 << over.Count) / 3;

        foreach (var order in orders)
        {
            for (var choice = 0; choice < 1 << over.Count; choice++)
            {
                var way = Share(arrived, order, cheapest: false, [.. over.Where((_, index) => (choice & (1 << index)) != 0)]);
                var draws = way.Draws.OrderBy(draw => draw.Group).ThenBy(draw => draw.Supply).Select(draw => $"{draw.Group}:{draw.Supply}:{draw.Tonnes}");

                if (seen.Add(string.Join(',', draws)))
                {
                    results.Add(way);
                }
            }
        }

        return results;
    }

    /// <summary>
    /// The state after giving cargo to each group in turn. What goes to a group due elsewhere stays aboard, and is
    /// settled when it is handed in.
    /// </summary>
    /// <param name="arrived">The state before anything is handed in.</param>
    /// <param name="order">The groups, the first to be given cargo first.</param>
    /// <param name="cheapest">Whether the cheapest cargo is given first, or the latest loaded.</param>
    /// <param name="over">The groups given no more than what they are owed over whole holds.</param>
    private State Share(State arrived, List<int> order, bool cheapest, List<int> over)
    {
        var shared = arrived.Copy();

        if (order.TrueForAll(group => _groups[group].Place == arrived.Place))
        {
            order.ForEach(group => Fill(shared, group, Most(group), cheapest));

            return shared;
        }

        var trial = arrived.Copy();
        var given = order.ConvertAll(group => (Group: group, Tonnes: Fill(trial, group, Most(group), cheapest)));

        foreach (var (group, tonnes) in given.Where(part => _groups[part.Group].Place == arrived.Place))
        {
            Fill(shared, group, tonnes, cheapest);
        }

        return shared;

        int Most(int group) => over.Contains(group) ? arrived.Owed[group] % _free : arrived.Owed[group];
    }

    private static List<List<int>> Orders(List<int> items) =>
        items.Count <= 1
            ? [items]
            : [.. items.SelectMany(item => Orders([.. items.Where(other => other != item)]).Select(rest => (List<int>)[item, .. rest]))];

    /// <summary>The places with a position where something can be done next.</summary>
    private UInt128 Next(State state)
    {
        UInt128 next = 0;

        for (var errand = 0; errand < _visits.Length; errand++)
        {
            if (IsDone(state, errand))
            {
                continue;
            }

            var left = _visits[errand] & ~state.Seen;
            next |= left == 0 && _problem.Errands[errand].HandIn is { } handIn ? Bit(handIn) : left;
        }

        for (var group = 0; group < _groups.Length; group++)
        {
            if (state.Owed[group] > 0 && _groups[group].Known)
            {
                next |= CanFill(state, group) ? Bit(_groups[group].Place) : 0;
                next |= WorthLoading(state, _groups[group].Commodity);
            }
        }

        next &= _known;

        return state.Place < _start ? next & ~Bit(state.Place) : next;
    }

    /// <summary>The sellers of a commodity that would give more of it than the supplies already visited can.</summary>
    private UInt128 WorthLoading(State state, int commodity)
    {
        var (needed, owed) = (-state.Aboard[commodity], 0);

        for (var group = 0; group < _groups.Length; group++)
        {
            needed += _groups[group].Commodity == commodity ? state.Owed[group] : 0;
            owed += state.Owed[group];
        }

        if (needed <= 0 || _free == 0)
        {
            return 0;
        }

        var (sellers, full) = (_sellers[commodity], Math.Min(_free, owed));

        foreach (var supply in _suppliesOf[commodity])
        {
            sellers &= state.Stock[supply] == 0 ? ~Bit(_problem.Supplies[supply].Place) : UInt128.MaxValue;
        }

        for (var index = state.Loads.Count - 1; index >= 0 && state.Loads[index].Room >= full; index--)
        {
            if (SupplyAt(state.Loads[index].Place, commodity) is >= 0 and var supply)
            {
                needed -= Math.Min(needed, state.Stock[supply]);
                sellers &= ~Bit(state.Loads[index].Place);
            }
        }

        return needed > 0 ? sellers : 0;
    }

    /// <summary>Keeps the state as the best where it does everything that known positions allow.</summary>
    private bool Keep(State end)
    {
        for (var errand = 0; errand < _visits.Length; errand++)
        {
            if (_knownErrand[errand] && !IsDone(end, errand))
            {
                return false;
            }
        }

        for (var group = 0; group < _groups.Length; group++)
        {
            if (_groups[group].Known && end.Owed[group] > 0)
            {
                return false;
            }
        }

        if (Next(end) != 0)
        {
            return false;
        }

        if (end.Score.Beats(_bestScore))
        {
            (_best, _bestScore) = (end, end.Score);
        }

        return true;
    }

    /// <summary>The nearest stop each time where something can be done.</summary>
    private State Nearest(State state)
    {
        while (Members(Next(state))
                   .OrderBy(place => _distance[state.Place, place])
                   .ThenBy(place => Urgency(state, place))
                   .SelectMany(place => Arrive(state, place, ways: 1))
                   .FirstOrDefault() is { } next)
        {
            state = next;
        }

        return state;
    }

    /// <summary>The place in expiry order of the first unfinished mission the place is for.</summary>
    private int Urgency(State state, int place)
    {
        var errands = _problem.Errands
            .Where((job, errand) => !IsDone(state, errand) && (job.HandIn == place || job.Visits.Contains(place)))
            .Select(job => job.Rank);

        var freight = _groups
            .Where((group, index) => state.Owed[index] > 0 && (group.Place == place || SupplyAt(place, group.Commodity) >= 0))
            .Select(group => group.Rank);

        return errands.Concat(freight).DefaultIfEmpty(int.MaxValue).Min();
    }

    /// <summary>Looks for a better end by keeping the most promising few states after each stop.</summary>
    private void Beam(State origin)
    {
        var level = new List<State> { origin };

        while (level.Count > 0)
        {
            var children = new Dictionary<string, (State State, Score Least)>(StringComparer.Ordinal);

            foreach (var child in level.SelectMany(state => Members(Next(state)).SelectMany(place => Arrive(state, place, ways: 2))))
            {
                var least = Least(child);

                if (!least.Beats(_bestScore) || Keep(child))
                {
                    continue;
                }

                var key = Key(child);

                if (!children.TryGetValue(key, out var known) || least.Beats(known.Least))
                {
                    children[key] = (child, least);
                }
            }

            level =
            [
                .. children.Values
                    .OrderBy(child => child.Least.Late)
                    .ThenBy(child => child.Least.Hops)
                    .ThenBy(child => child.Least.Distance)
                    .ThenBy(child => child.Least.Cost)
                    .Take(BeamWidth)
                    .Select(child => child.State),
            ];
        }
    }

    /// <summary>Tries every order not already known to be worse, nearest stop first, until the budget runs out.</summary>
    private void Explore(State state, int ways)
    {
        if (Keep(state) || Dominated(state))
        {
            return;
        }

        foreach (var place in Members(Next(state)).OrderBy(place => _distance[state.Place, place]))
        {
            foreach (var child in Arrive(state, place, ways))
            {
                if (--_budget <= 0)
                {
                    return;
                }

                if (Least(child).Beats(_bestScore))
                {
                    Explore(child, ways);
                }
            }
        }
    }

    /// <summary>Whether the same work left from the same place was reached at no greater cost.</summary>
    private bool Dominated(State state)
    {
        var key = Key(state);

        if (!_reached.TryGetValue(key, out var others))
        {
            _reached[key] = [state];
            return false;
        }

        if (others.Exists(other => NoWorse(other, state)))
        {
            return true;
        }

        others.RemoveAll(other => NoWorse(state, other));
        others.Add(state);

        return false;

        static bool NoWorse(State a, State b) =>
            a.Late <= b.Late && a.Hops <= b.Hops && a.Jumps <= b.Jumps && a.Distance <= b.Distance + Same && a.Cost <= b.Cost;
    }

    /// <summary>Everything that decides what is left to do and how it can be done.</summary>
    private string Key(State state)
    {
        UInt128 wanted = 0;

        for (var errand = 0; errand < _visits.Length; errand++)
        {
            wanted |= IsDone(state, errand) ? 0 : _visits[errand];
        }

        var key = new List<int>(9 + state.Owed.Length + state.Aboard.Length + state.Stock.Length + (2 * state.Loads.Count)) { state.Place };

        foreach (var mask in new[] { state.Seen & wanted, state.Done })
        {
            for (var part = 0; part < 4; part++)
            {
                key.Add(unchecked((int)(uint)(mask >> (32 * part))));
            }
        }

        key.AddRange(state.Owed);
        key.AddRange(state.Aboard);
        key.AddRange(state.Stock);

        foreach (var load in state.Loads)
        {
            key.Add(load.Place);
            key.Add(load.Room);
        }

        return string.Create(key.Count * 2, key, static (text, values) =>
        {
            for (var index = 0; index < values.Count; index++)
            {
                text[index * 2] = unchecked((char)(values[index] >>> 16));
                text[(index * 2) + 1] = unchecked((char)values[index]);
            }
        });
    }

    /// <summary>A score no way of finishing from here can beat.</summary>
    private Score Least(State state)
    {
        var (at, late, landings) = (state.Place, state.Late, 0);
        var (jumps, distance) = (0, 0.0);
        UInt128 due = 0;

        for (var errand = 0; errand < _visits.Length; errand++)
        {
            if (IsDone(state, errand))
            {
                continue;
            }

            var job = _problem.Errands[errand];
            var left = _visits[errand] & ~state.Seen;
            due |= left | (job.HandIn is { } last ? Bit(last) : 0);

            if (_knownErrand[errand] && job.JumpsLeft is { } allowed)
            {
                var toFinish = job.HandIn is { } end ? _jumps[at, end] : 0;

                foreach (var visit in Members(left))
                {
                    toFinish = Math.Max(toFinish, _jumps[at, visit] + (job.HandIn is { } then ? _jumps[visit, then] : 0));
                }

                late += allowed < state.Jumps + toFinish ? 1 : 0;
            }
        }

        for (var group = 0; group < _groups.Length; group++)
        {
            due |= _groups[group].Known && state.Owed[group] > 0 ? Bit(_groups[group].Place) : 0;
        }

        due &= _known;

        var (sellers, supplied, loadings) = (UInt128.Zero, UInt128.Zero, 0);

        for (var group = 0; group < _groups.Length; group++)
        {
            var freight = _groups[group];

            if (!freight.Known || state.Owed[group] == 0)
            {
                continue;
            }

            var selling = _sellers[freight.Commodity];
            supplied |= selling & Bit(freight.Place);

            var toFinish = _jumps[at, freight.Place];

            if (!CanFill(state, group) && selling != 0)
            {
                var (fewest, nearest) = (int.MaxValue, double.PositiveInfinity);

                foreach (var seller in Members(selling))
                {
                    fewest = Math.Min(fewest, _jumps[at, seller] + _jumps[seller, freight.Place]);
                    nearest = Math.Min(nearest, _distance[at, seller] + _distance[seller, freight.Place]);
                }

                toFinish = fewest;
                (jumps, distance) = (Math.Max(jumps, fewest), Math.Max(distance, nearest));

                // Two commodities with no seller in common take two landings.
                if ((selling & (due | sellers)) == 0)
                {
                    sellers |= selling;
                    loadings++;
                }
            }

            late += freight.JumpsLeft < state.Jumps + toFinish
                ? freight.Missions.Count - freight.Finished(freight.Tonnes - state.Owed[group])
                : 0;
        }

        // Each time the hold is filled takes a landing to fill it and, between two of them, one to empty it.
        if ((_anySeller & due) == 0 && Fetches(state) is > 0 and var fetches)
        {
            loadings = Math.Max(loadings, fetches);
            (jumps, distance) = (Math.Max(jumps, ((2 * fetches) - 1) * _tripJumps), Math.Max(distance, ((2 * fetches) - 1) * _tripDistance));
        }

        landings += loadings - (loadings > 0 && at == _start && _problem.DockedAt is { } dock && (_anySeller & Bit(dock)) != 0 ? 1 : 0);

        // More than a full hold owed at one place takes more than one landing there.
        foreach (var place in _free > 0 ? Members(due & ~supplied) : [])
        {
            var owed = 0;

            for (var group = 0; group < _groups.Length; group++)
            {
                owed += _groups[group].Place == place ? Math.Max(0, state.Owed[group] - state.Aboard[_groups[group].Commodity]) : 0;
            }

            landings += owed > _free ? ((owed + _free - 1) / _free) - 1 : 0;
        }

        landings += (int)UInt128.PopCount(due & _stations & ~(at == _start && _problem.DockedAt is { } docked ? Bit(docked) : 0));

        var away = at < _start ? due & ~Bit(at) : due;

        if (away != 0)
        {
            var tree = Tree(away);
            var (first, nearest) = (int.MaxValue, double.PositiveInfinity);

            foreach (var place in Members(away))
            {
                first = Math.Min(first, _jumps[at, place]);
                nearest = Math.Min(nearest, _distance[at, place]);
            }

            (jumps, distance) = (Math.Max(jumps, first + tree.Jumps), Math.Max(distance, nearest + tree.Distance));
        }

        return new Score(late, state.Hops + jumps + landings, state.Distance + distance, state.Cost);
    }

    /// <summary>How many more times, at the least, the hold has to be filled.</summary>
    private int Fetches(State state)
    {
        if (_free == 0)
        {
            return 0;
        }

        var toFetch = state.Loads.Count > 0 ? -state.Loads[^1].Room : 0;

        for (var commodity = 0; commodity < _need.Length; commodity++)
        {
            var owed = -state.Aboard[commodity];

            for (var group = 0; group < _groups.Length; group++)
            {
                owed += _groups[group].Known && _groups[group].Commodity == commodity ? state.Owed[group] : 0;
            }

            toFetch += Math.Max(0, owed);
        }

        return toFetch > 0 ? (toFetch + _free - 1) / _free : 0;
    }

    /// <summary>The least jumps, and the least light years, that join a set of places up.</summary>
    private (int Jumps, double Distance) Tree(UInt128 places)
    {
        if (_trees.TryGetValue(places, out var known))
        {
            return known;
        }

        int[] members = [.. Members(places)];

        return _trees[places] = ((int)Joined((from, to) => _jumps[from, to]), Joined((from, to) => _distance[from, to]));

        double Joined(Func<int, int, double> length)
        {
            var (total, current) = (0.0, 0);
            var joined = new bool[members.Length];
            var nearest = new double[members.Length];
            Array.Fill(nearest, double.PositiveInfinity);

            for (var step = 1; step < members.Length; step++)
            {
                joined[current] = true;
                var next = -1;

                for (var other = 0; other < members.Length; other++)
                {
                    if (joined[other])
                    {
                        continue;
                    }

                    nearest[other] = Math.Min(nearest[other], length(members[current], members[other]));
                    next = next < 0 || nearest[other] < nearest[next] ? other : next;
                }

                total += nearest[next];
                current = next;
            }

            return total;
        }
    }

    /// <summary>The fewest stops any route can have.</summary>
    private int FewestStops(State origin)
    {
        var due = _anyVisit;

        foreach (var errand in _problem.Errands)
        {
            due |= errand.HandIn is { } handIn ? Bit(handIn) : 0;
        }

        foreach (var group in _groups)
        {
            due |= Bit(group.Place);
        }

        var (sellers, selling, toFetch, landings) = (UInt128.Zero, 0, 0, 0);

        foreach (var at in _groups.GroupBy(group => group.Place))
        {
            // Goods sold where they are owed are handed in without another stop.
            var fetched = at
                .Where(group => (_sellers[group.Commodity] & Bit(at.Key)) == 0)
                .GroupBy(group => group.Commodity)
                .Sum(groups => Math.Max(0, groups.Sum(group => group.Tonnes) - origin.Aboard[groups.Key]));

            toFetch += fetched;
            landings += Holds(fetched);
        }

        for (var group = 0; group < _groups.Length; group++)
        {
            var sold = _sellers[_groups[group].Commodity];

            if (sold != 0 && (sold & (due | sellers)) == 0 && !CanFill(origin, group))
            {
                sellers |= sold;
                selling++;
            }
        }

        // Each stop to buy or load fills the hold once at most.
        return (int)UInt128.PopCount(due) + landings + ((_anySeller & due) == 0 ? Math.Max(selling, Holds(toFetch) + (toFetch > 0 ? 1 : 0)) : selling);

        // The holds it takes beyond the first.
        int Holds(int tonnes) => _free > 0 && tonnes > 0 ? (tonnes - 1) / _free : 0;
    }

    /// <summary>Does whatever is left, the soonest expiry first, whether or not its places have positions.</summary>
    private State ByExpiry(State state)
    {
        while (_problem.Errands
                   .Select((job, errand) => (job.Rank, Place: ErrandStep(state, job, errand)))
                   .Concat(_groups.Select((group, index) => (group.Rank, Place: FreightStep(state, group, index))))
                   .Where(step => step.Place >= 0)
                   .OrderBy(step => step.Rank)
                   .SelectMany(step => Arrive(state, step.Place, ways: 1))
                   .FirstOrDefault() is { } next)
        {
            state = next;
        }

        return state;
    }

    /// <summary>The next place the errand needs, or -1 when it needs none.</summary>
    private int ErrandStep(State state, MissionErrand job, int errand)
    {
        if (IsDone(state, errand))
        {
            return -1;
        }

        foreach (var visit in job.Visits)
        {
            if ((state.Seen & Bit(visit)) == 0)
            {
                return visit;
            }
        }

        return job.HandIn ?? -1;
    }

    /// <summary>The next place the freight needs, or -1 when nothing more can be done for it.</summary>
    private int FreightStep(State state, Group group, int index)
    {
        if (state.Owed[index] == 0)
        {
            return -1;
        }

        var fills = CanFill(state, index);
        var wanted = Math.Min(state.Owed[index], Math.Max(1, _free));

        if (!fills || Fill(state.Copy(), index, wanted, cheapest: false) < wanted)
        {
            foreach (var supply in _free > 0 ? _suppliesOf[group.Commodity] : [])
            {
                var place = _problem.Supplies[supply].Place;

                if (state.Stock[supply] > 0 && !state.Loads.Where((load, held) => load.Place == place && Room(state.Loads, held) >= wanted).Any())
                {
                    return place;
                }
            }
        }

        return fills ? group.Place : -1;
    }

    private sealed record Route(IReadOnlyList<MissionVisit> Visits, IReadOnlyList<long> Late, Score Score);

    /// <summary>The stops with their work, without those where nothing was done.</summary>
    private Route Built(State end)
    {
        var states = new List<State>();

        for (var state = end; state.Previous is not null; state = state.Previous)
        {
            states.Insert(0, state);
        }

        var freight = Cheapest(states);
        var owed = _problem.Freight.ToDictionary(freight => freight.Id, freight => freight.Tonnes);
        var visits = new List<MissionVisit>();
        var late = new List<long>();
        var (at, jumps, hops, total, cost) = (_start, 0, 0, 0.0, 0L);
        var (seen, done) = (UInt128.Zero, UInt128.Zero);

        for (var index = 0; index < states.Count; index++)
        {
            var (state, place) = (states[index], states[index].Place);
            var handed = freight.Where(part => part.To == index).ToList();
            var visited = _problem.Errands.Where((_, errand) => (_visits[errand] & ~seen & Bit(place)) != 0).Select(job => job.Id).ToList();
            var ended = _problem.Errands.Where((_, errand) => (state.Done & ~done & Bit(errand)) != 0).ToList();

            var takes = freight
                .Where(part => part.Supply >= 0 && part.From == index)
                .GroupBy(part => part.Supply)
                .Select(group => new MissionTake(_problem.Supplies[group.Key].Commodity, group.Sum(part => part.Tonnes), _problem.Supplies[group.Key].UnitPrice))
                .OrderByDescending(take => take.Tonnes)
                .ToList();

            if (visited.Count == 0 && ended.Count == 0 && takes.Count == 0 && handed.Count == 0)
            {
                continue;
            }

            jumps += _jumps[at, place];
            hops += _jumps[at, place] + (Lands(at, place) ? 1 : 0);
            total += _distance[at, place];
            cost += takes.Sum(take => (long)take.UnitPrice * take.Tonnes);
            late.AddRange(ended.Where(job => job.JumpsLeft < jumps).Select(job => job.Id));

            var drops = new List<MissionDrop>();

            foreach (var parts in handed.GroupBy(part => part.Group))
            {
                var left = parts.Sum(part => part.Tonnes);

                foreach (var mission in _groups[parts.Key].Missions)
                {
                    if (Math.Min(left, owed[mission.Id]) is > 0 and var given)
                    {
                        drops.Add(new MissionDrop(mission.Id, given, owed[mission.Id]));
                        owed[mission.Id] -= given;
                        left -= given;

                        if (owed[mission.Id] == 0 && mission.JumpsLeft < jumps)
                        {
                            late.Add(mission.Id);
                        }
                    }
                }
            }

            var measured = SameSystem(at, place) || (Position(at) is not null && Position(place) is not null);

            visits.Add(new MissionVisit(
                place,
                measured ? _distance[at, place] : null,
                takes,
                visited,
                [.. ended.Where(job => job.HandIn is not null).Select(job => job.Id)],
                drops));

            (at, seen, done) = (place, seen | Bit(place), state.Done);
        }

        return new Route(visits, late, new Score(late.Count, hops, total, cost));
    }

    /// <summary>Tonnes taken at one stop and handed in at another, as indexes into the stops; aboard from the start with no supply.</summary>
    private readonly record struct Part(int Group, int Tonnes, int Supply, int From, int To);

    /// <summary>
    /// What is carried between the stops, moved to cheaper supplies on the same route as far as the hold, the stock and
    /// the expiry times allow.
    /// </summary>
    private List<Part> Cheapest(List<State> states)
    {
        var parts = states
            .SelectMany((state, to) => state.Draws.Select(draw => new Part(draw.Group, draw.Tonnes, draw.Supply, draw.From is { } from ? states.IndexOf(from) : 0, to)))
            .ToList();

        // Goods bought where they are owed share the hold with whatever is passing through.
        if (parts.Exists(part => part.Supply >= 0 && part.From == part.To))
        {
            return parts;
        }

        var carried = new int[states.Count];
        var stock = _problem.Supplies.Select(supply => supply.Tonnes).ToArray();

        foreach (var part in parts.Where(part => part.Supply >= 0))
        {
            Carry(part, part.Tonnes);
        }

        while (MoveOne())
        {
        }

        return parts;

        void Carry(Part part, int tonnes)
        {
            stock[part.Supply] -= tonnes;

            for (var leg = part.From; leg < part.To; leg++)
            {
                carried[leg] += tonnes;
            }
        }

        bool MoveOne()
        {
            for (var index = 0; index < parts.Count; index++)
            {
                var part = parts[index];

                foreach (var other in part.Supply >= 0 ? Cheaper(part) : [])
                {
                    var tonnes = Math.Min(part.Tonnes, stock[other.Supply]);

                    for (var leg = other.From; leg < other.To; leg++)
                    {
                        tonnes = leg >= part.From && leg < part.To ? tonnes : Math.Min(tonnes, _free - carried[leg]);
                    }

                    if (tonnes <= 0)
                    {
                        continue;
                    }

                    Carry(part, -tonnes);
                    Carry(other, tonnes);
                    parts[index] = part with { Tonnes = part.Tonnes - tonnes };
                    parts.Add(other with { Tonnes = tonnes });
                    parts.RemoveAll(empty => empty.Tonnes == 0);

                    return true;
                }
            }

            return false;
        }

        IEnumerable<Part> Cheaper(Part part)
        {
            var due = _groups[part.Group];

            return
                from supply in _suppliesOf[due.Commodity]
                where _problem.Supplies[supply].UnitPrice < _problem.Supplies[part.Supply].UnitPrice
                orderby _problem.Supplies[supply].UnitPrice
                from start in Enumerable.Range(0, states.Count)
                where states[start].Place == _problem.Supplies[supply].Place
                from to in Enumerable.Range(start + 1, states.Count - start - 1)
                where states[to].Place == due.Place
                    && (to <= part.To || due.JumpsLeft is null || states[to].Jumps <= due.JumpsLeft)
                select new Part(part.Group, 0, supply, start, to);
        }
    }
}
