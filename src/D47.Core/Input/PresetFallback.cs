namespace D47.Core.Input;

/// <summary>Elite changed from a preset of the Commander's own to one it ships.</summary>
/// <param name="From">The preset that was on the changed line before.</param>
/// <param name="Profiles">The saved binding profiles at the time that the Commander named.</param>
/// <param name="Copies">How many automatic copies were made before the change.</param>
public sealed record PresetFallback(string From, IReadOnlyList<string> Profiles, int Copies = 0)
{
    /// <summary>
    /// Whether a line went from a file in <paramref name="bindingsDirectory"/> to a file outside it.
    /// False when either file is unknown.
    /// </summary>
    public static bool IsFallback(ActivePreset before, ActivePreset after, string bindingsDirectory) =>
        before.SourceFile is { } from
        && after.SourceFile is { } to
        && IsUnder(from, bindingsDirectory)
        && !IsUnder(to, bindingsDirectory);

    /// <summary>Whether the preset's file is in <paramref name="bindingsDirectory"/>.</summary>
    public static bool IsCustom(ActivePreset preset, string bindingsDirectory) =>
        preset.SourceFile is { } file && IsUnder(file, bindingsDirectory);

    /// <summary>The profiles the Commander named: not <see cref="BindingProfiles.BeforeLastLoad"/> or an automatic copy.</summary>
    public static IReadOnlyList<string> Named(IEnumerable<string> profiles) =>
        [.. profiles.Where(name => !string.Equals(name, BindingProfiles.BeforeLastLoad, StringComparison.OrdinalIgnoreCase)
            && !BindingProfiles.IsAutomatic(name))];

    /// <summary>
    /// How many automatic copies were made before the current set was. The newest is left out when it holds the current
    /// set, because it was then made from it.
    /// </summary>
    /// <param name="profiles">Profile names, the automatic copies newest first as in <see cref="BindingProfiles.Names"/>.</param>
    public static int CopiesBefore(IEnumerable<string> profiles, Func<string, bool> holdsCurrentSet)
    {
        string[] copies = [.. profiles.Where(BindingProfiles.IsAutomatic)];

        return copies.Length > 0 && holdsCurrentSet(copies[0]) ? copies.Length - 1 : copies.Length;
    }

    private static bool IsUnder(string file, string directory) =>
        file.StartsWith(
            Path.TrimEndingDirectorySeparator(directory) + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);
}
