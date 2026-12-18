namespace D47.Core.Audio;

/// <summary>Turns where a speaker sits into the pan a line starts with.</summary>
public static class VoicePlace
{
    /// <summary>The pan at full place and full spread.</summary>
    public const float MaxPan = 0.7f;

    /// <summary>Place (-1 to 1) times spread (clamped to 0 to 1) times <see cref="MaxPan"/>.</summary>
    public static float Pan(float place, double spread) =>
        (float)(Math.Clamp(place, -1f, 1f) * Math.Clamp(spread, 0, 1) * MaxPan);
}
