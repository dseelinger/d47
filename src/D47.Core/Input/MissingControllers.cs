namespace D47.Core.Input;

/// <summary>A run of Elite that could not find a controller its bindings use.</summary>
/// <param name="EliteStarted">When that run of Elite started.</param>
/// <param name="Devices">The hex device ids Elite wrote, for the log only.</param>
public sealed record MissingControllers(DateTimeOffset EliteStarted, IReadOnlyList<string> Devices)
{
    private const string Marker = "Missing devices:";

    /// <summary>The ids on every "Missing devices:" line, or null when there is no such line.</summary>
    public static IReadOnlyList<string>? Parse(TextReader log)
    {
        List<string>? devices = null;

        while (log.ReadLine() is { } line)
        {
            var at = line.IndexOf(Marker, StringComparison.OrdinalIgnoreCase);

            if (at < 0)
            {
                continue;
            }

            devices ??= [];
            devices.AddRange(line[(at + Marker.Length)..].Split([' ', ',', '\t'], StringSplitOptions.RemoveEmptyEntries));
        }

        return devices;
    }
}
