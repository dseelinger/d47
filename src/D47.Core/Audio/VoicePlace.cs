namespace D47.Core.Audio;

/// <summary>Turns where a speaker sits into the pan a line starts with.</summary>
public static class VoicePlace
{
    /// <summary>The pan at full place and full spread.</summary>
    public const float MaxPan = 0.7f;

    /// <summary>Where a speaker in the cabin, and a crew member, sits before the sign.</summary>
    public const float CabinPlace = 0.5f;

    /// <summary>Where a speaker on the radio sits before the sign.</summary>
    public const float RadioPlace = 1f;

    /// <summary>Place (-1 to 1) times spread (clamped to 0 to 1) times <see cref="MaxPan"/>.</summary>
    public static float Pan(float place, double spread) =>
        (float)(Math.Clamp(place, -1f, 1f) * Math.Clamp(spread, 0, 1) * MaxPan);

    /// <summary>
    /// Where a speaker sits, -1 to 1. A speaker with a side takes it from the lower-cased <paramref name="name"/>, or from
    /// <paramref name="voiceId"/> with no name; with neither the place is 0.
    /// </summary>
    public static float Of(VoiceRole role, string? name, string? voiceId, bool inCabin = false)
    {
        switch (role)
        {
            case VoiceRole.ShipAi or VoiceRole.Narrator:
                return 0f;
            case VoiceRole.TowerControl when !inCabin:
                return RadioPlace;
            case VoiceRole.CarrierCaptain when !inCabin:
                return -RadioPlace;
        }

        var key = !string.IsNullOrWhiteSpace(name) ? name : voiceId;

        if (string.IsNullOrWhiteSpace(key))
        {
            return 0f;
        }

        var side = SideOf(key) ? 1f : -1f;

        return role == VoiceRole.Comms && !inCabin ? side * RadioPlace : side * CabinPlace;
    }

    /// <summary>True for the right side. The same text gives the same side in every process.</summary>
    private static bool SideOf(string key)
    {
        var hash = 2166136261u;

        foreach (var character in key.Trim().ToLowerInvariant())
        {
            hash ^= character;
            hash *= 16777619u;
        }

        hash ^= hash >> 15;
        hash *= 2246822519u;
        hash ^= hash >> 13;
        hash *= 3266489917u;
        hash ^= hash >> 16;

        return (hash & 1) != 0;
    }
}
