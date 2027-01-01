using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Callouts;

/// <summary>
/// Says when the Commander is the genus' range from every specimen in the open set, and when they come back
/// inside it. In flight only a set's first "Far enough" is said.
/// </summary>
public sealed class SamplingRangeCallout : ICallout
{
    public string Id => "sampling-range";

    /// <summary>How far past the range, either way, a crossing counts once "Far enough" has been said.</summary>
    public const double MarginMetres = 20;

    /// <summary>The least time between two of the same line for one set.</summary>
    public static readonly TimeSpan Gap = TimeSpan.FromSeconds(30);

    private readonly record struct SetKey(long System, int Body, string Genus, DateTimeOffset SeenAt);

    /// <summary>Which line was last said for a set, and when each was.</summary>
    private sealed record LastSaid(bool Far, DateTimeOffset FarAt, DateTimeOffset? CloseAt);

    private readonly Dictionary<SetKey, LastSaid> _said = [];

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        if (context.IsPriming
            || context.State?.Sampling.MostRecent is not { } body
            || context.Status is not { HasPosition: true, PlanetRadius: { } radius } status)
        {
            yield break;
        }

        var here = new SurfaceFix(status.Latitude!.Value, status.Longitude!.Value, radius);
        var open = body.InProgress;

        foreach (var gone in _said.Keys.Except(open.Select(genus => KeyOf(body, genus))).ToList())
        {
            _said.Remove(gone);
        }

        foreach (var genus in open)
        {
            // Every specimen needs a position, and all on the body the Commander stands on.
            if (genus.Taken is < 1 or >= 3
                || genus.Specimens.Count != genus.Taken
                || genus.Specimens.Any(point => Math.Abs(point.RadiusMetres - radius) > 1)
                || ExobiologyCatalogue.ColonyDistance(genus.Genus) is not { } range)
            {
                continue;
            }

            var key = KeyOf(body, genus);
            var said = _said.GetValueOrDefault(key);
            var nearest = genus.Specimens.Min(point => point.MetresTo(here));
            var id = $"{body.SystemAddress}.{body.BodyId}.{genus.Genus}.{genus.SeenAt.Ticks}";
            var name = genus.Species ?? genus.Genus;

            if (said is not null && IsFlying(status))
            {
                continue;
            }

            if (said is { Far: true })
            {
                if (nearest < range - MarginMetres && (said.CloseAt is not { } closeAt || context.Now - closeAt >= Gap))
                {
                    _said[key] = said with { Far = false, CloseAt = context.Now };

                    yield return new Announcement($"sampling-range.close.{id}", $"Too close again for {name}.");
                }
            }
            else if (said is null
                ? nearest >= range
                : nearest >= range + MarginMetres && context.Now - said.FarAt >= Gap)
            {
                _said[key] = new LastSaid(Far: true, context.Now, said?.CloseAt);

                yield return new Announcement($"sampling-range.{id}", $"Far enough for the next {name} sample.");
            }
        }
    }

    private static SetKey KeyOf(BodySampling body, GenusProgress genus) =>
        new(body.SystemAddress, body.BodyId, genus.Genus, genus.SeenAt);

    /// <summary>
    /// Aboard a ship, fighter, taxi or Nomad that is not landed. Status.json keeps InMainShip set on foot.
    /// </summary>
    private static bool IsFlying(GameStatus status) =>
        !status.OnFoot
        && !status.Has(StatusFlags.Landed)
        && (status.InShip
            || status.InNomad
            || status.Has(StatusFlags.InFighter)
            || status.Has2(StatusFlags2.InTaxi));
}
