using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace D47.Core.Input;

/// <summary>What a save, load or delete of a binding profile did, as a sentence to say back.</summary>
public sealed record BindingProfileOutcome(bool Done, string Reply);

/// <summary>
/// Named copies of Elite's bindings: every <c>StartPreset*.start</c> file and every custom
/// <c>.binds</c> file they name, copied into a folder per name and copied back on request.
/// </summary>
/// <param name="bindingsDirectory">Elite's Bindings folder.</param>
/// <param name="profilesDirectory">Where the named copies live, one folder per profile.</param>
/// <param name="eliteRunning">Whether Elite is running; a load then says how Elite picks the files up.</param>
public sealed partial class BindingProfiles(
    string bindingsDirectory,
    string profilesDirectory,
    Func<bool> eliteRunning,
    ILogger logger)
{
    /// <summary>The profile a load saves the replaced set under.</summary>
    public const string BeforeLastLoad = "before last load";

    /// <summary>How many automatic copies are kept.</summary>
    public const int AutomaticCopies = 5;

    /// <summary>One save, load, delete or automatic copy at a time, so none reads a set another is writing.</summary>
    private readonly Lock _gate = new();

    private int _loads;

    /// <summary>Moves before and after a load writes Elite's files, so it is odd during the write.</summary>
    public int Loads => Volatile.Read(ref _loads);

    /// <summary>Raised after a save, a delete or an automatic copy changes the list.</summary>
    public event Action? Changed;

    /// <summary>The Commander's profiles in alphabetical order, then the automatic copies, newest first.</summary>
    public IReadOnlyList<string> Names
    {
        get
        {
            try
            {
                if (!Directory.Exists(profilesDirectory))
                {
                    return [];
                }

                var names = Directory.EnumerateDirectories(profilesDirectory)
                    .Select(Path.GetFileName)
                    .OfType<string>()
                    .Where(IsValidName)
                    .ToLookup(IsAutomatic);

                return
                [
                    .. names[false].Order(StringComparer.OrdinalIgnoreCase),
                    .. names[true].OrderByDescending(LastMatched).ThenByDescending(name => name, StringComparer.OrdinalIgnoreCase),
                ];
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(ex, "Could not list the binding profiles in {Directory}", profilesDirectory);
                return [];
            }
        }
    }

    /// <summary>The files that make up the current set, by full path.</summary>
    public IReadOnlyList<string> CurrentSet()
    {
        if (!Directory.Exists(bindingsDirectory))
        {
            return [];
        }

        var starts = Directory.EnumerateFiles(bindingsDirectory, "StartPreset*.start").ToArray();

        var presets = starts
            .SelectMany(File.ReadLines)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var binds = Directory
            .EnumerateFiles(bindingsDirectory, "*.binds")
            .Where(path => presets.Any(preset => IsPresetFile(Path.GetFileName(path), preset)));

        return [.. starts.Concat(binds).Order(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>Copies the current set under <paramref name="name"/>, replacing a profile of that name.</summary>
    public BindingProfileOutcome Save(string name)
    {
        if (Refusal(name) is { } refused)
        {
            return refused;
        }

        if (IsAutomatic(name))
        {
            return new(false, "Names of that form are kept for automatic copies. Choose another name.");
        }

        name = name.Trim();

        using var one = _gate.EnterScope();

        try
        {
            var files = CurrentSet();

            if (files.Count == 0)
            {
                return new(false, "I could not find any Elite bindings to save.");
            }

            var target = Path.Combine(profilesDirectory, name);
            var staging = Path.Combine(profilesDirectory, ".saving");

            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, recursive: true);
            }

            Directory.CreateDirectory(staging);

            foreach (var file in files)
            {
                File.Copy(file, Path.Combine(staging, Path.GetFileName(file)));
            }

            // The old copy goes only once the new one is complete.
            if (Directory.Exists(target))
            {
                Directory.Delete(target, recursive: true);
            }

            Directory.Move(staging, target);

            logger.LogInformation("Saved {Count} binding files as the profile {Name}", files.Count, name);
            Changed?.Invoke();

            return new(true, $"Saved your bindings as \"{name}\".");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not save the binding profile {Name}", name);
            return new(false, $"I could not save \"{name}\": {ex.Message}");
        }
    }

    /// <summary>
    /// Copies the current set under a name made from <paramref name="now"/>, or marks the automatic copy it matches
    /// as the newest, and removes the oldest past <see cref="AutomaticCopies"/>. Reads files; not for the tick thread.
    /// </summary>
    public void KeepAutomaticCopy(DateTimeOffset now)
    {
        using var one = _gate.EnterScope();

        var staging = Path.Combine(profilesDirectory, ".saving-automatic");

        try
        {
            var files = ReadCurrentSet();

            if (files.Count == 0)
            {
                return;
            }

            var copies = Names.Where(IsAutomatic).ToArray();

            // Later than every other copy even when the clock has been set back.
            var matched = copies
                .Select(copy => LastMatched(copy).AddMilliseconds(1))
                .Append(now.UtcDateTime)
                .Max();

            if (copies.FirstOrDefault(copy => Holds(copy, files)) is { } same)
            {
                Directory.SetLastWriteTimeUtc(Path.Combine(profilesDirectory, same), matched);

                if (same != copies[0])
                {
                    Changed?.Invoke();
                }

                return;
            }

            RemoveStaging(staging);
            Directory.CreateDirectory(staging);

            foreach (var (fileName, bytes) in files)
            {
                File.WriteAllBytes(Path.Combine(staging, fileName), bytes);
            }

            Directory.SetLastWriteTimeUtc(staging, matched);

            var name = AutomaticName(now);
            Directory.Move(staging, Path.Combine(profilesDirectory, name));

            logger.LogInformation("Kept {Count} binding files as {Name}", files.Count, name);

            RemoveOldCopies();
            Changed?.Invoke();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not keep an automatic copy of the bindings");
            RemoveStaging(staging);
        }
    }

    /// <summary>
    /// Whether the named profile has exactly the current set's files; false when either cannot be read. Reads files; not
    /// for the tick thread.
    /// </summary>
    public bool HoldsCurrentSet(string name)
    {
        try
        {
            return Holds(name, ReadCurrentSet());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not compare the bindings with the profile {Name}", name);
            return false;
        }
    }

    /// <summary>Copies a saved profile back into Elite's Bindings folder.</summary>
    public BindingProfileOutcome Load(string name)
    {
        if (Refusal(name) is { } refused)
        {
            return refused;
        }

        using var one = _gate.EnterScope();

        if (Find(name) is not { } found)
        {
            return new(false, NotFound(name));
        }

        try
        {
            // Read first: the backup below may replace the profile being loaded.
            var files = Directory
                .GetFiles(Path.Combine(profilesDirectory, found))
                .Select(path => (Name: Path.GetFileName(path), Bytes: File.ReadAllBytes(path)))
                .ToArray();

            if (!files.Any(file => IsStartFile(file.Name)))
            {
                return new(false, $"\"{found}\" has no StartPreset file, so Elite would not use it.");
            }

            var kept = CurrentSet().Count > 0 && Save(BeforeLastLoad).Done;

            Interlocked.Increment(ref _loads);

            try
            {
                Directory.CreateDirectory(bindingsDirectory);

                foreach (var (fileName, bytes) in files)
                {
                    File.WriteAllBytes(Path.Combine(bindingsDirectory, fileName), bytes);
                }

                // Removed after the profile is written: a start file the profile does not carry would outrank the
                // profile's own when it has a higher version.
                foreach (var start in Directory.EnumerateFiles(bindingsDirectory, "StartPreset*.start").ToArray())
                {
                    if (!files.Any(file => string.Equals(file.Name, Path.GetFileName(start), StringComparison.OrdinalIgnoreCase)))
                    {
                        File.Delete(start);
                    }
                }
            }
            finally
            {
                Interlocked.Increment(ref _loads);
            }

            logger.LogInformation("Loaded {Count} binding files from the profile {Name}", files.Length, found);

            var reply = eliteRunning()
                ? $"Loaded the \"{found}\" bindings. Open Options, Controls in Elite and press Cancel to use them."
                : $"Loaded the \"{found}\" bindings. Elite will use them when it next starts.";

            return new(true, kept ? $"{reply} The set they replaced is saved as \"{BeforeLastLoad}\"." : reply);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not load the binding profile {Name}", found);
            return new(false, $"I could not load \"{found}\": {ex.Message}");
        }
    }

    /// <summary>Removes a saved profile. Elite's own files are not touched.</summary>
    public BindingProfileOutcome Delete(string name)
    {
        using var one = _gate.EnterScope();

        if (Find(name) is not { } found)
        {
            return new(false, NotFound(name));
        }

        try
        {
            Directory.Delete(Path.Combine(profilesDirectory, found), recursive: true);
            logger.LogInformation("Deleted the binding profile {Name}", found);
            Changed?.Invoke();

            return new(true, $"Deleted the \"{found}\" bindings profile.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not delete the binding profile {Name}", found);
            return new(false, $"I could not delete \"{found}\": {ex.Message}");
        }
    }

    /// <summary>Whether a name can be a profile: letters, digits, spaces, hyphens and underscores.</summary>
    public static bool IsValidName(string? name) =>
        name is not null
        && name.Trim().Length is > 0 and <= 40
        && ValidName().IsMatch(name.Trim())
        && !ReservedName().IsMatch(name.Trim());

    /// <summary>Whether a name is one d47 gives its automatic copies, such as "automatic 2026-12-04 1830".</summary>
    public static bool IsAutomatic(string name) => AutomaticCopyName().IsMatch(name.Trim());

    /// <summary>When an automatic copy was made or last matched the current set: its folder's write time.</summary>
    private DateTime LastMatched(string copy) =>
        Directory.GetLastWriteTimeUtc(Path.Combine(profilesDirectory, copy));

    /// <summary>The name for a copy made now, numbered from 2 when the minute already has one.</summary>
    private string AutomaticName(DateTimeOffset now)
    {
        var first = $"automatic {now.ToString("yyyy-MM-dd HHmm", CultureInfo.InvariantCulture)}";
        var name = first;

        for (var number = 2; Directory.Exists(Path.Combine(profilesDirectory, name)); number++)
        {
            name = $"{first} {number}";
        }

        return name;
    }

    /// <summary>The current set by file name. Throws when Elite still has a file open for writing.</summary>
    private Dictionary<string, byte[]> ReadCurrentSet() =>
        CurrentSet().ToDictionary(path => Path.GetFileName(path), File.ReadAllBytes, StringComparer.OrdinalIgnoreCase);

    /// <summary>Whether an automatic copy has exactly these files. A copy that cannot be read does not match.</summary>
    private bool Holds(string copy, Dictionary<string, byte[]> files)
    {
        try
        {
            var kept = Directory.GetFiles(Path.Combine(profilesDirectory, copy));

            return kept.Length == files.Count
                && kept.All(path => files.TryGetValue(Path.GetFileName(path), out var bytes)
                    && bytes.AsSpan().SequenceEqual(File.ReadAllBytes(path)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not read the automatic bindings copy {Name}", copy);
            return false;
        }
    }

    private void RemoveOldCopies()
    {
        foreach (var old in Names.Where(IsAutomatic).Skip(AutomaticCopies))
        {
            try
            {
                Directory.Delete(Path.Combine(profilesDirectory, old), recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(ex, "Could not remove the automatic bindings copy {Name}", old);
            }
        }
    }

    private void RemoveStaging(string staging)
    {
        try
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, recursive: true);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not remove {Directory}", staging);
        }
    }

    private static bool IsStartFile(string fileName) =>
        fileName.StartsWith("StartPreset", StringComparison.OrdinalIgnoreCase)
        && fileName.EndsWith(".start", StringComparison.OrdinalIgnoreCase);

    private BindingProfileOutcome? Refusal(string name)
    {
        if (!IsValidName(name))
        {
            return new(false, "A profile name is letters, digits, spaces, hyphens and underscores, up to forty characters.");
        }

        return null;
    }

    private string? Find(string name) =>
        Names.FirstOrDefault(saved => string.Equals(saved, name.Trim(), StringComparison.OrdinalIgnoreCase));

    private string NotFound(string name) =>
        Names is { Count: > 0 } names
            ? $"There is no \"{name.Trim()}\" bindings profile. Saved: {string.Join(", ", names)}."
            : "There are no saved bindings profiles yet.";

    /// <summary>"&lt;preset&gt;.binds" or "&lt;preset&gt;.&lt;version&gt;.binds".</summary>
    private static bool IsPresetFile(string fileName, string preset) =>
        fileName.Equals(preset + ".binds", StringComparison.OrdinalIgnoreCase)
        || (fileName.StartsWith(preset + ".", StringComparison.OrdinalIgnoreCase)
            && PresetVersion().IsMatch(fileName[(preset.Length + 1)..]));

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9 _-]*$")]
    private static partial Regex ValidName();

    [GeneratedRegex(@"^automatic [0-9]{4}-[0-9]{2}-[0-9]{2} [0-9]{4}(?: [0-9]+)?$", RegexOptions.IgnoreCase)]
    private static partial Regex AutomaticCopyName();

    /// <summary>Windows device names, which cannot be folder names.</summary>
    [GeneratedRegex(@"^(?:con|prn|aux|nul|com[0-9]|lpt[0-9])$", RegexOptions.IgnoreCase)]
    private static partial Regex ReservedName();

    [GeneratedRegex(@"^\d+(\.\d+)*\.binds$", RegexOptions.IgnoreCase)]
    private static partial Regex PresetVersion();
}
