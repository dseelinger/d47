using System.Text.RegularExpressions;
using D47.Core.Storage;
using Microsoft.Extensions.Logging;

namespace D47.Core.Input;

/// <summary>The preset on one line of Elite's StartPreset file.</summary>
/// <param name="SourceFile">Its bindings file, or null when that was not found.</param>
public sealed record ActivePreset(string Name, string? SourceFile);

/// <summary>What one look at Elite's bindings found.</summary>
/// <param name="Binds">Each action's bindings, from the preset Elite uses for it.</param>
/// <param name="Presets">The general, ship, SRV and on-foot presets, or empty when Elite names none.</param>
/// <param name="Unreadable">A file was there and could not be read this time.</param>
public sealed record ResolvedBinds(EliteBinds Binds, IReadOnlyList<ActivePreset> Presets, bool Unreadable);

/// <summary>Finding the bindings file the Commander is actually using.</summary>
public static partial class BindsResolver
{
    /// <summary>General, ship, SRV and on foot.</summary>
    private const int PresetLines = 4;

    /// <summary>Where custom presets are written.</summary>
    public static string DefaultBindingsDirectory() =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Frontier Developments",
            "Elite Dangerous",
            "Options",
            "Bindings");

    /// <summary>
    /// Finds the preset on each <c>StartPreset</c> line, parses each preset once and combines their bindings. Says
    /// whether the answer is "nothing is bound" or "I could not look" (#24).
    /// </summary>
    /// <param name="bindingsDirectory">The user profile's Bindings folder.</param>
    /// <param name="gameDirectories">
    /// Install locations to search for shipped presets.
    /// </param>
    public static ResolvedBinds Resolve(
        IFileSystem fileSystem,
        string bindingsDirectory,
        IEnumerable<string> gameDirectories,
        ILogger logger)
    {
        var names = ActivePresetNames(fileSystem, bindingsDirectory, logger, out var locked);

        if (names.Count == 0)
        {
            // Two different sentences, because they point at different fixes: "locked" is not "missing" (#24).
            if (locked)
            {
                logger.LogWarning(
                    "The StartPreset file under {Directory} could not be read this time; "
                    + "D47 does not know which binds are active yet",
                    bindingsDirectory);
            }
            else
            {
                logger.LogInformation(
                    "No StartPreset file under {Directory}; D47 cannot say which binds are active",
                    bindingsDirectory);
            }

            return new ResolvedBinds(EliteBinds.None, [], Unreadable: locked);
        }

        var searched = new List<string> { bindingsDirectory };
        searched.AddRange(gameDirectories);

        var files = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        foreach (var name in names.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            files[name] = HighestVersioned(fileSystem, searched, name, logger);

            if (files[name] is null)
            {
                // Named rather than shrugged at: knowing which preset is active and not finding its file is a
                // different problem from not knowing the preset, and points at a different fix.
                logger.LogInformation(
                    "Active preset is {Preset} but no matching .binds file was found in {Count} locations",
                    name,
                    searched.Count);
            }
        }

        if (files.Count > 1)
        {
            logger.LogInformation(
                "Elite's active presets differ: general {General}, ship {Ship}, SRV {Srv}, on foot {OnFoot}",
                names[(int)PresetLine.General],
                names[(int)PresetLine.Ship],
                names[(int)PresetLine.Srv],
                names[(int)PresetLine.OnFoot]);
        }

        var parsed = files.ToDictionary(
            entry => entry.Key,
            entry => entry.Value is { } file ? EliteBinds.Parse(fileSystem, file, entry.Key, logger) : EliteBinds.None,
            StringComparer.OrdinalIgnoreCase);

        return new ResolvedBinds(
            EliteBinds.Combine([.. names.Select(name => parsed[name])]),
            [.. names.Select(name => new ActivePreset(name, files[name]))],
            Unreadable: files.Any(entry => entry.Value is not null && !parsed[entry.Key].IsKnown));
    }

    /// <summary>
    /// The presets for the general, ship, SRV and on-foot controls, in that order; a line that is missing or empty
    /// takes the general one. Empty when there is no preset, and <paramref name="locked"/> then says whether a file was
    /// there and something else had it open.
    /// </summary>
    public static IReadOnlyList<string> ActivePresetNames(
        IFileSystem fileSystem, string bindingsDirectory, ILogger logger, out bool locked)
    {
        locked = false;

        var startFiles = fileSystem
            .Enumerate(bindingsDirectory, "StartPreset*.start")
            .Select(path => (Path: path, Version: VersionOf(Path.GetFileName(path))))
            // With VersionOrder, exactly as HighestVersioned does below.
            .OrderByDescending(entry => entry.Version, VersionOrder.Instance)
            .ToArray();

        foreach (var (path, _) in startFiles)
        {
            try
            {
                using var stream = fileSystem.OpenRead(path);

                if (stream is null)
                {
                    continue;
                }

                using var reader = new StreamReader(stream);

                var names = new List<string>();

                while (names.Count < PresetLines && reader.ReadLine() is { } line)
                {
                    var name = line.Trim();

                    if (name.Length > 0)
                    {
                        names.Add(name);
                    }
                    else if (names.Count > 0)
                    {
                        names.Add(names[0]);
                    }
                }

                if (names.Count > 0)
                {
                    return [.. names, .. Enumerable.Repeat(names[0], PresetLines - names.Count)];
                }
            }
            catch (IOException ex)
            {
                // Elite writes this file and lets go of it.
                locked = true;

                logger.LogWarning(ex, "Could not read {Path}", path);
            }
        }

        return [];
    }

    /// <summary>The highest-versioned <c>&lt;preset&gt;.*.binds</c> across every directory searched.</summary>
    private static string? HighestVersioned(
        IFileSystem fileSystem,
        IEnumerable<string> directories,
        string preset,
        ILogger logger)
    {
        var candidates = new List<(string Path, int[] Version)>();

        foreach (var directory in directories)
        {
            IEnumerable<string> files;

            try
            {
                // Recursive for the game directory: the shipped presets sit under a ControlSchemes folder
                // whose exact path has moved between game versions, and searching for the file beats
                // hardcoding the folder that holds it.
                files = fileSystem.Enumerate(directory, "*.binds", recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogDebug(ex, "Could not search {Directory} for bindings", directory);
                continue;
            }

            foreach (var file in files)
            {
                var name = Path.GetFileName(file);

                // "<preset>.binds" or "<preset>.<version>.binds", and the preset name itself can contain
                // dots, so the match is anchored on the name rather than split on them.
                if (!name.StartsWith(preset + ".", StringComparison.OrdinalIgnoreCase) &&
                    !name.Equals(preset + ".binds", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                candidates.Add((file, VersionOf(name)));
            }
        }

        return candidates
            .OrderByDescending(candidate => candidate.Version, VersionOrder.Instance)
            .Select(candidate => candidate.Path)
            .FirstOrDefault();
    }

    /// <summary>The numeric segments in a filename, in order.</summary>
    private static int[] VersionOf(string fileName) =>
        [.. VersionSegment().Matches(fileName).Select(match => int.Parse(match.Value))];

    private sealed class VersionOrder : IComparer<int[]>
    {
        public static readonly VersionOrder Instance = new();

        public int Compare(int[]? left, int[]? right)
        {
            left ??= [];
            right ??= [];

            for (var index = 0; index < Math.Max(left.Length, right.Length); index++)
            {
                var a = index < left.Length ? left[index] : 0;
                var b = index < right.Length ? right[index] : 0;

                if (a != b)
                {
                    return a.CompareTo(b);
                }
            }

            return 0;
        }
    }

    [GeneratedRegex(@"\d+")]
    private static partial Regex VersionSegment();
}
