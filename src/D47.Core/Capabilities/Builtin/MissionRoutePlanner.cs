using D47.Core.Callouts;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Capabilities.Builtin;

/// <summary>Works out one flying order for every accepted mission that has a place to go.</summary>
internal static class MissionRoutePlanner
{
    private const string CollectFamily = "Mission_Collect";

    private const string DeliveryFamily = "Mission_Delivery";

    /// <summary>How many of the nearest sellers one market lookup returns.</summary>
    private const int SellersPerLookup = 60;

    /// <summary>How many market lookups run at once.</summary>
    private const int LookupsAtOnce = 6;

    /// <summary>The most sellers the order chooses between, over all commodities, unless more are needed for the tonnes.</summary>
    private const int SellersCompared = 16;

    private const int FewestSellersEach = 3;

    private const int MostSellersEach = 6;

    private readonly record struct Point(double X, double Y, double Z);

    /// <summary>Cargo a mission owes. <paramref name="Key"/> is shared by the missions the same cargo can fill.</summary>
    private sealed record Cargo(Mission Mission, int Rank, string Key, int HandIn, int Owed)
    {
        /// <summary>The place to load it, or null where it is bought or the place is not known.</summary>
        public int? LoadAt { get; init; }

        public bool IsDelivery { get; init; }

        public string Name => Mission.CommodityLocalised ?? Mission.Commodity!;
    }

    /// <summary>A station that sells at least one of the commodities.</summary>
    private sealed record Seller(string Station, string System, Point At, double Distance)
    {
        /// <summary>The price and the supply of each commodity, by symbol.</summary>
        public Dictionary<string, (int Price, int Supply)> Goods { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>The route, or null with no missions on the board.</summary>
    /// <param name="now">The time, or null to ignore expiry.</param>
    public static async Task<MissionRoutePlan?> PlanAsync(
        CommanderGameState? state,
        DateTimeOffset? now,
        ITradePlanService? trade,
        IStarSystemService? systems,
        CancellationToken cancellationToken)
    {
        if (state is null || state.Missions.Missions.Count == 0)
        {
            return null;
        }

        var draft = new Draft(state, now);
        var free = draft.FreeHold;
        var toBuy = draft.ToBuy();
        var largePadOnly = PadTooSmallCallout.NeededPad(state.FlownShip.Type) == PadSize.Large;
        var here = state.Location.StarSystem;
        var start = state.Location.StarPos is { } at ? (at.X, at.Y, at.Z) : ((double X, double Y, double Z)?)null;

        var lookingUp = PassengerRouting.PositionsAsync(draft.Places.Select(place => place.System), here, start, systems, cancellationToken);
        var (sellers, unavailable) = free == 0 || toBuy.Count == 0
            ? ([], [])
            : await SellersAsync(draft, toBuy, here, trade, largePadOnly, cancellationToken).ConfigureAwait(false);
        var positions = await lookingUp.ConfigureAwait(false);

        draft.Locate(positions);
        start = positions is null ? null : start ?? (here is not null && positions.TryGetValue(here, out var found) ? found : null);

        var range = state.Ship.MaxJumpRange is > 0 and var known ? known : (double?)null;
        var chosen = Chosen(draft, sellers, toBuy, start, range);
        var problem = draft.Problem(chosen, unavailable, start, range);
        var order = await Task.Run(() => MissionOrder.Of(problem), cancellationToken).ConfigureAwait(false);

        return draft.Plan(order, problem, largePadOnly);
    }

    private static MissionPlace PlaceOf(Seller seller, bool measured) =>
        new(seller.System, seller.Station, measured ? (seller.At.X, seller.At.Y, seller.At.Z) : null);

    /// <summary>The stations that sell any of the commodities near the hand-ins or the Commander, and the commodities no lookup answered for.</summary>
    private static async Task<(List<Seller> Sellers, HashSet<string> Unavailable)> SellersAsync(
        Draft draft,
        IReadOnlyDictionary<string, int> toBuy,
        string? here,
        ITradePlanService? trade,
        bool largePadOnly,
        CancellationToken cancellationToken)
    {
        if (trade is null)
        {
            return ([], [.. toBuy.Keys]);
        }

        using var gate = new SemaphoreSlim(LookupsAtOnce);

        var lookups = toBuy.Keys.SelectMany(symbol =>
        {
            var wanting = draft.Cargoes.Where(cargo => cargo.Key == symbol).ToList();

            return wanting.Select(cargo => draft.Places[cargo.HandIn].System)
                .Concat(here is null ? [] : [here])
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(system => LookUpAsync(symbol, wanting[0].Name, system));
        });

        var answers = await Task.WhenAll(lookups).ConfigureAwait(false);
        var sellers = new Dictionary<string, Seller>(StringComparer.OrdinalIgnoreCase);

        foreach (var (symbol, offers) in answers)
        {
            foreach (var offer in offers ?? [])
            {
                var market = offer.Market;

                if (market.IsCarrier || (largePadOnly && !market.HasLargePad) || offer.Tonnes <= 0)
                {
                    continue;
                }

                var key = $"{market.Station}\0{market.System}";

                if (!sellers.TryGetValue(key, out var seller))
                {
                    sellers[key] = seller = new Seller(market.Station, market.System, new Point(market.X, market.Y, market.Z), offer.Distance);
                }

                seller.Goods.TryAdd(symbol, (offer.UnitPrice, offer.Tonnes));
            }
        }

        return (
            [.. sellers.Values],
            [.. answers.GroupBy(answer => answer.Symbol).Where(group => group.All(answer => answer.Offers is null)).Select(group => group.Key)]);

        async Task<(string Symbol, IReadOnlyList<CommodityOffer>? Offers)> LookUpAsync(string symbol, string name, string system)
        {
            await gate.WaitAsync(cancellationToken).ConfigureAwait(false);

            try
            {
                var query = new CommodityQuery(name, LargePadOnly: largePadOnly, Limit: SellersPerLookup, OrderBy: CommodityOrder.Distance);
                var answer = await trade.FindCommodityAsync(new CommoditySearch(system, null, query), cancellationToken).ConfigureAwait(false);

                return (symbol, answer.Offers);
            }
            catch (UnknownCommodityException)
            {
                return (symbol, []);
            }
            catch (GalaxyUnavailableException)
            {
                return (symbol, null);
            }
            finally
            {
                gate.Release();
            }
        }
    }

    /// <summary>
    /// The sellers worth comparing: those at a stop the route makes anyway, the ones least out of the way for each
    /// commodity, those with several commodities, and as many more as the tonnes need.
    /// </summary>
    private static List<Seller> Chosen(
        Draft draft,
        List<Seller> sellers,
        IReadOnlyDictionary<string, int> toBuy,
        (double X, double Y, double Z)? start,
        double? range)
    {
        var spots = draft.Places
            .Select(place => place.Position)
            .Append(start)
            .OfType<(double X, double Y, double Z)>()
            .Select(at => new Point(at.X, at.Y, at.Z))
            .Distinct()
            .ToList();

        var each = Math.Clamp(SellersCompared / Math.Max(1, toBuy.Count), FewestSellersEach, MostSellersEach);
        var chosen = sellers.Where(seller => draft.IsStop(seller.Station, seller.System)).ToList();

        foreach (var (symbol, tonnes) in toBuy)
        {
            var load = Math.Min(tonnes, draft.FreeHold ?? int.MaxValue);

            var ranked = sellers
                .Where(seller => seller.Goods.ContainsKey(symbol))
                .Select(seller => (Seller: seller, Detour: Detour(seller, symbol), Good: seller.Goods[symbol]))
                .OrderBy(offer => offer.Good.Supply < load)
                .ThenBy(offer => offer.Detour.Jumps)
                .ThenBy(offer => offer.Detour.Distance)
                .ThenBy(offer => offer.Good.Price)
                .ToList();

            chosen.AddRange(ranked
                .Take(each)
                .Concat(ranked.Where(offer => offer.Seller.Goods.Count > 1).OrderByDescending(offer => offer.Seller.Goods.Count).Take(each))
                .Select(offer => offer.Seller)
                .Distinct()
                .Except(chosen)
                .ToList());

            foreach (var offer in ranked.Where(offer => !chosen.Contains(offer.Seller)).ToList())
            {
                if (chosen.Sum(seller => seller.Goods.TryGetValue(symbol, out var good) ? (long)good.Supply : 0) >= tonnes)
                {
                    break;
                }

                chosen.Add(offer.Seller);
            }
        }

        return [.. chosen.Take(MissionRouteProblem.MostPlaces - draft.Places.Count)];

        // From the nearest stop to the seller, and on to the nearest hand-in for the commodity.
        (int Jumps, double Distance) Detour(Seller seller, string symbol)
        {
            var ends = draft.Cargoes
                .Where(cargo => cargo.Key == symbol)
                .Select(cargo => draft.Places[cargo.HandIn].Position)
                .OfType<(double X, double Y, double Z)>()
                .Select(end => new Point(end.X, end.Y, end.Z))
                .ToList();

            if (ends.Count == 0)
            {
                return (0, seller.Distance);
            }

            var (there, on) = (spots.Min(spot => Between(spot, seller.At)), ends.Min(end => Between(seller.At, end)));

            return (Jumps(there) + Jumps(on), there + on);
        }

        int Jumps(double distance) => distance == 0 ? 0 : range is { } ly ? (int)Math.Ceiling(distance / ly) : 1;
    }

    private static double Between(Point a, Point b)
    {
        var (x, y, z) = (a.X - b.X, a.Y - b.Y, a.Z - b.Z);

        return Math.Sqrt((x * x) + (y * y) + (z * z));
    }

    /// <summary>The missions sorted into errands, cargo and those left out, and the places they need.</summary>
    private sealed class Draft
    {
        private readonly CommanderGameState _state;
        private readonly DateTimeOffset? _now;
        private readonly IReadOnlyList<Mission> _missions;
        private readonly List<(Mission Mission, int Rank, List<int> Visits, int? HandIn)> _errands = [];
        private readonly List<MissionLeftOut> _leftOut = [];
        private readonly List<MissionShortfall> _short = [];
        private readonly List<RoutedMission> _ownWork = [];
        private readonly Dictionary<string, int> _aboard = new(StringComparer.Ordinal);
        private readonly bool _holdRead;
        private bool _measured;

        public Draft(CommanderGameState state, DateTimeOffset? now)
        {
            _state = state;
            _now = now;
            _missions = state.Missions.BySoonest();
            _holdRead = state.Hold is { IsKnown: true, IsShip: true };
            FreeHold = _holdRead && state.Ship.CargoCapacity is { } capacity ? Math.Max(0, capacity - state.Hold.Count) : null;

            for (var rank = 0; rank < _missions.Count; rank++)
            {
                Sort(_missions[rank], rank);
            }

            TakeFromHold();
        }

        /// <summary>The space in the hold now, or null when the capacity or the hold is not known.</summary>
        public int? FreeHold { get; }

        public List<MissionPlace> Places { get; } = [];

        public List<Cargo> Cargoes { get; } = [];

        public bool IsStop(string station, string system) => Places.Exists(place => IsAt(place, system, station));

        /// <summary>The tonnes of each commodity the collect missions owe beyond what is aboard, by symbol.</summary>
        public IReadOnlyDictionary<string, int> ToBuy() => Cargoes
            .Where(cargo => !cargo.IsDelivery)
            .GroupBy(cargo => cargo.Key, StringComparer.Ordinal)
            .Select(group => (group.Key, Tonnes: group.Sum(cargo => cargo.Owed) - _aboard.GetValueOrDefault(group.Key)))
            .Where(need => need.Tonnes > 0)
            .ToDictionary(need => need.Key, need => need.Tonnes, StringComparer.Ordinal);

        public void Locate(IReadOnlyDictionary<string, (double X, double Y, double Z)>? positions)
        {
            _measured = positions is not null;

            for (var index = 0; index < Places.Count; index++)
            {
                Places[index] = Places[index] with
                {
                    Position = positions is not null && positions.TryGetValue(Places[index].System, out var at) ? at : null,
                };
            }
        }

        private static bool IsAt(MissionPlace place, string system, string? station) =>
            string.Equals(place.System, system, StringComparison.OrdinalIgnoreCase)
            && string.Equals(place.Station, station, StringComparison.OrdinalIgnoreCase);

        private int PlaceIndex(string system, string? station)
        {
            var index = Places.FindIndex(place => IsAt(place, system, station));

            if (index < 0)
            {
                Places.Add(new MissionPlace(system, station, null));
                index = Places.Count - 1;
            }

            return index;
        }

        private void Sort(Mission mission, int rank)
        {
            MissionGap? gap = !mission.HasDetail ? MissionGap.NoAccept
                : mission.DestinationSystems.Count == 0 ? MissionGap.NoDestination
                : mission.Expiry <= _now ? MissionGap.Expired
                : null;

            if (gap is { } reason)
            {
                _leftOut.Add(new MissionLeftOut(mission.Id, mission.Title, reason));
                return;
            }

            var family = MissionCatalogue.Find(mission.Name)?.Family;

            if (mission.IsSightseeing)
            {
                _errands.Add((mission, rank, [.. _state.Missions.SightsLeft(mission).Select(system => PlaceIndex(system, null)).Distinct()], Issuer()));
                return;
            }

            if (!mission.Redirected && family is CollectFamily or DeliveryFamily && MissionReadiness.Owed(mission) is > 0 and var owed)
            {
                var delivery = family == DeliveryFamily;

                Cargoes.Add(new Cargo(mission, rank, delivery ? $"mission {mission.Id}" : mission.Commodity!, Destination(), owed)
                {
                    IsDelivery = delivery,
                    LoadAt = delivery ? Issuer() : null,
                });
                return;
            }

            if (mission.Redirected || mission.PassengerMission || MissionReadiness.IsHandedInAtDestination(family))
            {
                _errands.Add((mission, rank, [], Destination()));
                return;
            }

            List<int> visits = mission.DestinationSystems.Count == 1
                ? [Destination()]
                : [.. mission.DestinationSystems.Select(system => PlaceIndex(system, null)).Distinct()];
            var handIn = Issuer();

            _ownWork.Add(new RoutedMission(mission.Id, mission.Title));
            _errands.Add((mission, rank, handIn is { } end ? [.. visits.Where(visit => visit != end)] : visits, handIn));

            int Destination() => PlaceIndex(mission.DestinationSystems[0], mission.DestinationStation);

            int? Issuer() => mission.IssuedAt is { } from ? PlaceIndex(from.System, from.Station) : null;
        }

        /// <summary>Shares the hold out: deliveries have what was loaded for them, then the other missions, soonest expiry first.</summary>
        private void TakeFromHold()
        {
            var left = _holdRead
                ? _state.Hold.Items.GroupBy(item => item.Symbol, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Sum(item => item.Count), StringComparer.Ordinal)
                : [];

            foreach (var delivery in Cargoes.Where(cargo => cargo.IsDelivery))
            {
                var symbol = delivery.Mission.Commodity!;
                var held = left.GetValueOrDefault(symbol);
                var loaded = delivery.Mission.Cargo is { } cargo
                    ? Math.Clamp(cargo.Collected - cargo.Delivered, 0, delivery.Owed)
                    : held >= delivery.Owed ? delivery.Owed : 0;

                _aboard[delivery.Key] = loaded;
                left[symbol] = Math.Max(0, held - loaded);
            }

            var bought = Cargoes.Where(cargo => !cargo.IsDelivery).Select(cargo => (cargo.Mission, cargo.Rank, cargo.Owed, Key: (string?)cargo.Key));
            var gathered = _errands
                .Where(errand => !errand.Mission.Redirected && MissionReadiness.IsCargoFamily(MissionCatalogue.Find(errand.Mission.Name)?.Family) && MissionReadiness.Owed(errand.Mission) > 0)
                .Select(errand => (errand.Mission, errand.Rank, Owed: MissionReadiness.Owed(errand.Mission), Key: (string?)null));

            foreach (var (mission, _, owed, key) in bought.Concat(gathered).OrderBy(entry => entry.Rank).ToList())
            {
                var taken = Math.Min(owed, left.GetValueOrDefault(mission.Commodity!));
                left[mission.Commodity!] = left.GetValueOrDefault(mission.Commodity!) - taken;

                if (key is not null)
                {
                    _aboard[key] = _aboard.GetValueOrDefault(key) + taken;
                }
                else if (taken < owed)
                {
                    _ownWork.Add(new RoutedMission(mission.Id, mission.Title));
                }
            }
        }

        /// <summary>The problem for the order, with each mission owing no more than can be fetched for it.</summary>
        public MissionRouteProblem Problem(
            IReadOnlyList<Seller> sellers,
            IReadOnlySet<string> unavailable,
            (double X, double Y, double Z)? start,
            double? range)
        {
            var places = new List<MissionPlace>(Places);
            var supplies = new List<MissionSupply>();

            foreach (var seller in sellers)
            {
                var place = places.FindIndex(known => IsAt(known, seller.System, seller.Station));

                if (place < 0)
                {
                    places.Add(PlaceOf(seller, _measured));
                    place = places.Count - 1;
                }

                supplies.AddRange(seller.Goods.Select(good => new MissionSupply(place, good.Key, good.Value.Price, good.Value.Supply)));
            }

            var left = new Dictionary<string, long>(StringComparer.Ordinal);
            var freight = new List<MissionFreight>();

            foreach (var cargo in Cargoes)
            {
                var aboard = _aboard.GetValueOrDefault(cargo.Key);

                if (cargo is { IsDelivery: true, LoadAt: { } loadAt } && FreeHold != 0 && cargo.Owed > aboard)
                {
                    supplies.Add(new MissionSupply(loadAt, cargo.Key, 0, cargo.Owed - aboard));
                }

                var available = left.TryGetValue(cargo.Key, out var known)
                    ? known
                    : aboard + supplies.Where(supply => supply.Commodity == cargo.Key).Sum(supply => (long)supply.Tonnes);
                var routed = (int)Math.Min(cargo.Owed, available);
                left[cargo.Key] = available - routed;

                if (routed > 0)
                {
                    freight.Add(new MissionFreight(cargo.Mission.Id, cargo.Rank, cargo.Key, routed, cargo.HandIn, JumpsLeft(cargo.Mission)));
                }

                if (routed < cargo.Owed)
                {
                    var gap = FreeHold == 0 ? MissionGap.NoFreeHold
                        : cargo.IsDelivery ? MissionGap.NoLoadingStation
                        : unavailable.Contains(cargo.Key) ? MissionGap.MarketsUnavailable
                        : supplies.Exists(supply => supply.Commodity == cargo.Key) ? MissionGap.NotEnoughSold
                        : MissionGap.NotSold;

                    _short.Add(new MissionShortfall(cargo.Mission.Id, cargo.Mission.Title, cargo.Name, cargo.Owed - routed, gap));

                    if (routed == 0)
                    {
                        _leftOut.Add(new MissionLeftOut(cargo.Mission.Id, cargo.Mission.Title, gap));
                    }
                }
            }

            var docked = _state.Location is { Docked: true, StationName: { } station, StarSystem: { } system }
                ? places.FindIndex(place => IsAt(place, system, station))
                : -1;

            return new MissionRouteProblem
            {
                Start = start,
                DockedAt = docked < 0 ? null : docked,
                Places = places,
                Errands = [.. _errands.Select(errand => new MissionErrand(errand.Mission.Id, errand.Rank, errand.Visits, errand.HandIn, JumpsLeft(errand.Mission)))],
                Freight = freight,
                Supplies = supplies,
                Aboard = _aboard,
                FreeHold = FreeHold,
                JumpRange = range,
            };

            int? JumpsLeft(Mission mission) => _measured && range is not null && _now is { } clock && mission.Expiry is { } expiry
                ? (int)Math.Min(int.MaxValue, (expiry - clock).Ticks / MissionCallout.TimePerJump.Ticks)
                : null;
        }

        public MissionRoutePlan Plan(MissionOrder order, MissionRouteProblem problem, bool largePadOnly)
        {
            var byId = _missions.ToDictionary(mission => mission.Id);
            var cargoes = Cargoes.ToLookup(cargo => cargo.Key, StringComparer.Ordinal);
            var routed = problem.Errands.Select(errand => errand.Id).Concat(problem.Freight.Select(freight => freight.Id)).ToHashSet();
            var expires = _missions.Any(mission => mission.Expiry is not null && routed.Contains(mission.Id));
            var ownFreight = Cargoes.ToDictionary(cargo => cargo.Mission.Id);

            return new MissionRoutePlan
            {
                WorkedOutAt = _now,
                From = _state.Location.StarSystem,
                Missions = _missions.Count,
                Stops = [.. order.Visits.Select(Stop)],
                Late = [.. order.Late.Select(Named)],
                LeftOut = _leftOut,
                Short = _short,
                NoHandIn = [.. problem.Errands.Where(errand => errand.HandIn is null).Select(errand => Named(errand.Id))],
                OwnWork = _ownWork,
                Measured = _measured,
                Exact = order.Exact,
                AllowsForExpiry = !expires || (_measured && _now is not null && problem.JumpRange is not null),
                CapacityKnown = Cargoes.Count == 0 || _state.Ship.CargoCapacity is not null,
                FreeHold = FreeHold,
                HoldRead = Cargoes.Count == 0 || _holdRead,
                LargePadOnly = largePadOnly,
            };

            RoutedMission Named(long id) => new(id, byId[id].Title);

            MissionRouteStop Stop(MissionVisit visit)
            {
                var place = problem.Places[visit.Place];

                return new MissionRouteStop(
                    place.System,
                    place.Station,
                    _measured ? visit.Distance : null,
                    [
                        .. visit.Visited.Select(id => new MissionWorkLine(byId[id].IsSightseeing ? MissionWork.See : MissionWork.GoTo, id, byId[id].Title)),
                        .. visit.HandedIn.Select(id => new MissionWorkLine(MissionWork.HandIn, id, byId[id].Title)),
                        .. visit.Drops.Select(drop => CargoLine(MissionWork.HandIn, ownFreight[drop.Id], drop.Tonnes) with { Owed = StillOwed(drop) }),
                        .. visit.Takes.Select(take => cargoes[take.Commodity].First() is { IsDelivery: true } delivery
                            ? CargoLine(MissionWork.Load, delivery, take.Tonnes)
                            : CargoLine(MissionWork.Buy, cargoes[take.Commodity].First(), take.Tonnes) with { MissionId = null, Title = null, UnitPrice = take.UnitPrice }),
                    ]);
            }

            // A mission the markets cannot fill owes more than the route hands in.
            int StillOwed(MissionDrop drop) => drop.Owed + _short.Where(part => part.Id == drop.Id).Sum(part => part.Tonnes);

            static MissionWorkLine CargoLine(MissionWork kind, Cargo cargo, int tonnes) => new(kind, cargo.Mission.Id, cargo.Mission.Title)
            {
                Symbol = cargo.Mission.Commodity,
                Commodity = cargo.Name,
                Tonnes = tonnes,
            };
        }
    }
}
