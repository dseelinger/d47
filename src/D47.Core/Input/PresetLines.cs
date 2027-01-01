namespace D47.Core.Input;

/// <summary>A kind of control that Elite keeps a preset for, numbered as its line in the StartPreset file.</summary>
public enum PresetLine
{
    General,
    Ship,
    Srv,
    OnFoot,
}

/// <summary>Which of Elite's presets an action's bindings come from.</summary>
public static class PresetLines
{
    private const ControlContext ShipContexts =
        ControlContext.AnyShip | ControlContext.Hyperspace | ControlContext.Fighter | ControlContext.Nomad;

    /// <summary>The modes each action <see cref="GameActions"/> lists works in.</summary>
    private static readonly Dictionary<string, ControlContext> Listed = GameActions.All
        .SelectMany(action => action.Variants)
        .GroupBy(variant => variant.EliteAction, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(
            variants => variants.Key,
            variants => variants.Aggregate(ControlContext.None, (all, variant) => all | variant.Contexts),
            StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The presets an action is taken from. One, except for an action <see cref="GameActions"/> does not list, which is
    /// taken from the general and the ship preset.
    /// </summary>
    /// <param name="eliteAction">The action name as the bindings file spells it.</param>
    public static IReadOnlyList<PresetLine> Of(string eliteAction)
    {
        if (eliteAction.Contains("Buggy", StringComparison.OrdinalIgnoreCase))
        {
            return [PresetLine.Srv];
        }

        if (eliteAction.Contains("Humanoid", StringComparison.OrdinalIgnoreCase))
        {
            return [PresetLine.OnFoot];
        }

        if (eliteAction.StartsWith("UI_", StringComparison.OrdinalIgnoreCase))
        {
            return [PresetLine.General];
        }

        if (!Listed.TryGetValue(eliteAction, out var contexts))
        {
            return [PresetLine.General, PresetLine.Ship];
        }

        return contexts switch
        {
            ControlContext.Srv => [PresetLine.Srv],
            ControlContext.OnFoot => [PresetLine.OnFoot],
            _ when (contexts & ~ShipContexts) == 0 => [PresetLine.Ship],
            _ => [PresetLine.General],
        };
    }
}
