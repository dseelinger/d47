using D47.Core.Journal;

namespace D47.Core.Stories;

/// <summary>A ship the Commander owns besides the one aboard: the hull as it is said, and its remembered loadout.</summary>
public sealed record OwnedShip(string Hull, ShipLoadout Loadout);

/// <summary>The ships a draw counts: the one aboard, then each other remembered ship, each with the gates it passes.</summary>
public sealed class DrawFleet
{
    private readonly ShipLoadout aboard;

    private readonly ActivityGate aboardHeld;

    private readonly IReadOnlyList<(OwnedShip Ship, ActivityGate Held)> others;

    private DrawFleet(ShipLoadout aboard, ActivityGate aboardHeld, IReadOnlyList<(OwnedShip, ActivityGate)> others)
    {
        this.aboard = aboard;
        this.aboardHeld = aboardHeld;
        this.others = others;
    }

    /// <summary>The gates each ship passes, the ship aboard first. A row is drawable when one entry passes all its gates.</summary>
    public IReadOnlyList<ActivityGate> Held { get; private init; } = [];

    /// <summary>The ship aboard and <paramref name="others"/>, each held against the same ranks.</summary>
    public static DrawFleet Of(RankState ranks, ShipLoadout aboard, bool odyssey, IReadOnlyList<OwnedShip>? others = null)
    {
        ArgumentNullException.ThrowIfNull(ranks);
        ArgumentNullException.ThrowIfNull(aboard);

        var held = ChapterActivities.Held(ranks, aboard, odyssey);
        var rest = (others ?? []).Select(ship => (ship, ChapterActivities.Held(ranks, ship.Loadout, odyssey))).ToList();

        return new DrawFleet(aboard, held, rest) { Held = [held, .. rest.Select(entry => entry.Item2)] };
    }

    /// <summary>The fleet of <paramref name="game"/>; with <paramref name="thisShipOnly"/>, the ship aboard alone.</summary>
    public static DrawFleet Of(CommanderGameState? game, bool thisShipOnly = false) =>
        Of(game?.Ranks ?? RankState.Empty, game?.Ship ?? ShipLoadout.Unknown, odyssey: true, thisShipOnly ? [] : Others(game));

    /// <summary>The ships remembered besides the one aboard, newest seen first. A sold ship is no longer remembered.</summary>
    public static IReadOnlyList<OwnedShip> Others(CommanderGameState? game)
    {
        if (game is null)
        {
            return [];
        }

        var aboardId = game.Ship.ShipId;

        return
        [
            .. game.Loadouts.Ships
                .Where(entry => entry.Value.Loadout.IsKnown && (aboardId is null || entry.Key != aboardId))
                .OrderByDescending(entry => entry.Value.SeenAt)
                .ThenByDescending(entry => entry.Key)
                .Select(entry => new OwnedShip(entry.Value.Loadout.TypeSaid ?? entry.Value.Loadout.Type ?? "ship", entry.Value.Loadout)),
        ];
    }

    /// <summary>Whether one ship passes every gate of <paramref name="row"/>.</summary>
    public bool Passes(DrawableActivity row) => Held.Any(held => ChapterActivities.Passes(row, held));

    /// <summary>
    /// The ship whose loadout sets <paramref name="row"/>'s count, and the hull to name when it is not the ship aboard. The ship aboard
    /// when it passes the row, otherwise the passing ship with the largest hold for a tons row and the one seen last for any other;
    /// the ship aboard, unnamed, when none passes.
    /// </summary>
    public (ShipLoadout Ship, string? Named) Maker(DrawableActivity row) =>
        Maker(held => ChapterActivities.Passes(row, held), row.IsTons);

    /// <summary>The same for an event row's <paramref name="needs"/>.</summary>
    public (ShipLoadout Ship, string? Named) Maker(IReadOnlyList<string> needs) =>
        Maker(held => ChapterActivities.Passes(needs, held), tons: false);

    private (ShipLoadout Ship, string? Named) Maker(Func<ActivityGate, bool> passes, bool tons)
    {
        if (passes(aboardHeld))
        {
            return (aboard, null);
        }

        var able = others.Where(entry => passes(entry.Held)).Select(entry => entry.Ship).ToList();

        if (able.Count == 0)
        {
            return (aboard, null);
        }

        var best = tons ? able.OrderByDescending(ship => ship.Loadout.CargoCapacity ?? 0).First() : able[0];

        return (best.Loadout, best.Hull);
    }
}
