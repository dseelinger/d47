using D47.Core.Input;
using D47.Core.Journal;

namespace D47.Core.Actions;

/// <summary>Asks the Commander to repeat "hardpoints out" inside a no-fire zone before it is pressed.</summary>
public sealed class NoFireZoneWarning
{
    public const string Line = "We are in the no-fire zone. Say it again and I'll deploy them.";

    /// <summary>How long after the warning a repeat is pressed.</summary>
    public static readonly TimeSpan RepeatWithin = TimeSpan.FromSeconds(15);

    private readonly Lock _gate = new();

    private DateTimeOffset? _warnedAt;

    /// <summary>Whether the Commander is in a no-fire zone; false when it is not known.</summary>
    public Func<bool> InZone { get; init; } = () => false;

    public TimeProvider Time { get; init; } = TimeProvider.System;

    /// <summary>Whether to say <see cref="Line"/> instead of pressing. A true result starts the time for the repeat.</summary>
    public bool Stops(GameAction action, DesiredState wanted, GameStatus status)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(status);

        if (action.Id != "hardpoints"
            || wanted == DesiredState.Off
            || status.Has(StatusFlags.HardpointsDeployed)
            || !InZone())
        {
            return false;
        }

        lock (_gate)
        {
            var now = Time.GetUtcNow();
            var repeated = _warnedAt is { } at && now - at <= RepeatWithin;

            _warnedAt = repeated ? null : now;
            return !repeated;
        }
    }
}
