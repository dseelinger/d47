using D47.Core.Journal;
using D47.Core.Stories;

namespace D47.Core.Adventures;

/// <summary>How to complete an objective, for the hand-off, the model's "Now:" line, the panel's popup and the spoken answer.</summary>
public static class ObjectiveHowTo
{
    /// <summary>
    /// The description for <paramref name="trigger"/>, or null for an objective with none. <paramref name="carrier"/> is read
    /// only by the steps that stock a fleet carrier.
    /// </summary>
    public static string? For(AdventureTrigger trigger, CarrierState? carrier = null)
    {
        ArgumentNullException.ThrowIfNull(trigger);

        return trigger.Kind switch
        {
            TriggerKind.Rescue => trigger.RescueHowTo(),
            TriggerKind.Bond => AdventureTrigger.BondWhere,
            TriggerKind.Mission or TriggerKind.MissionTaken => Mission(trigger.MissionFamily),
            _ => CarrierStock.HowTo(trigger, carrier),
        };
    }

    private static string? Mission(string? family) => MissionHowTo.For(family) is not { } line ? null
        : MissionHowTo.StatesLine(family) is { } states ? $"{line} {states}"
        : line;
}
