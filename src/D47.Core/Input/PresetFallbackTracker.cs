using Microsoft.Extensions.Logging;

namespace D47.Core.Input;

/// <summary>
/// Compares each re-read of Elite's presets with the one before, line by line. <see cref="Follow"/> is called from one
/// thread at a time; <see cref="Current"/> may be read from any.
/// </summary>
/// <param name="bindingsDirectory">The user profile's Bindings folder.</param>
/// <param name="start">The presets active now.</param>
public sealed class PresetFallbackTracker(string bindingsDirectory, IReadOnlyList<ActivePreset> start, ILogger logger)
{
    /// <summary>The lines Elite changed to a shipped preset and that are not back on a custom one.</summary>
    private readonly HashSet<int> _fallen = [];

    /// <summary>The preset last found on each line.</summary>
    private IReadOnlyList<ActivePreset> _last = start;

    private PresetFallback? _current;

    /// <summary>
    /// Elite's change to a shipped preset, or null. The same object stays until every changed line is back on a custom
    /// preset or d47 loads a profile.
    /// </summary>
    public PresetFallback? Current => Volatile.Read(ref _current);

    /// <param name="presets">The presets on the lines now, or empty when Elite names none.</param>
    /// <param name="loadedByD47">D47 loaded a profile since the last call.</param>
    /// <param name="profiles">The saved profiles to name.</param>
    /// <param name="copies">How many automatic copies were made before this change.</param>
    public void Follow(
        IReadOnlyList<ActivePreset> presets, bool loadedByD47, IReadOnlyList<string> profiles, int copies = 0)
    {
        if (loadedByD47)
        {
            _last = presets;
            _fallen.Clear();
            Volatile.Write(ref _current, null);

            return;
        }

        if (presets.Count == 0)
        {
            return;
        }

        string? from = null;

        for (var line = 0; line < presets.Count; line++)
        {
            var before = _last.ElementAtOrDefault(line);

            if (before is not null && PresetFallback.IsFallback(before, presets[line], bindingsDirectory))
            {
                logger.LogInformation(
                    "Elite changed line {Line} of StartPreset from preset {From} to {To}, which it ships",
                    line + 1,
                    before.Name,
                    presets[line].Name);

                _fallen.Add(line);
                from ??= before.Name;
            }
            else if (PresetFallback.IsCustom(presets[line], bindingsDirectory))
            {
                _fallen.Remove(line);
            }
        }

        // A line whose file was not found keeps the preset last found on it.
        _last = [.. presets.Select((preset, line) => preset.SourceFile is null ? _last.ElementAtOrDefault(line) ?? preset : preset)];

        if (_fallen.Count == 0)
        {
            Volatile.Write(ref _current, null);
        }
        else if (_current is null && from is not null)
        {
            Volatile.Write(ref _current, new PresetFallback(from, profiles, copies));
        }
    }
}
