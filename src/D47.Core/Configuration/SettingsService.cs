using System.Globalization;
using D47.Core.Capabilities;
using Microsoft.Extensions.Logging;

namespace D47.Core.Configuration;

/// <summary>Who is asking.</summary>
public enum SettingsCaller
{
    /// <summary>The settings surface, driven by the Commander's own hands.</summary>
    Panel,

    /// <summary>A bound gesture.</summary>
    Hotkey,

    /// <summary>The model-free command path.</summary>
    KeywordRouter,

    /// <summary>A tool call.</summary>
    Model,

    /// <summary>A binding the Commander made, acting (Phase 35).</summary>
    ShipBinding,
}

public enum SettingApplyStatus
{
    Applied,

    /// <summary>The value was already what was asked for.</summary>
    Unchanged,

    UnknownKey,

    /// <summary>The value is not one this row accepts.</summary>
    Rejected,

    /// <summary>The caller is not allowed to change this row.</summary>
    Refused,

    /// <summary>The change was valid but could not be persisted.</summary>
    Failed,
}

public sealed record SettingApplyResult(SettingApplyStatus Status, string Message)
{
    public bool Ok => Status is SettingApplyStatus.Applied or SettingApplyStatus.Unchanged;
}

public sealed record SettingsChanged(string Key, D47Settings Settings, SettingsCaller? Caller = null);

/// <summary>One attempt to set a row, and what came of it — including the attempts that changed nothing.</summary>
public sealed record SettingApplied(string Key, SettingApplyStatus Status);

/// <summary>A binding another action holds: the question to ask, what the holder is left with, and why it cannot be done.</summary>
public sealed record BindingMove(string Key, string HolderKey, string Question, string Consequence, string? Refusal);

public sealed record SettingPressed(string Key, bool Succeeded);

/// <summary>One capability's rows, in the order the capability declared them.</summary>
public sealed record SettingsSection(CapabilityDescriptor Capability, IReadOnlyList<SettingRow> Rows);

/// <summary>The one place a setting changes.</summary>
public sealed class SettingsService
{
    private readonly SettingsStore _store;
    private readonly SecretStore _secrets;
    private readonly ILogger<SettingsService> _logger;

    private IReadOnlyList<SettingsSection>? _sections;
    private Dictionary<string, SettingRow>? _byKey;

    /// <summary>The document as it is on disk — both layers (Phase 44).</summary>
    private D47Settings _stored;

    /// <summary>Who is flying, as the journal last said, or null before anyone has been identified.</summary>
    private string? _commanderFid;

    private string? _commanderName;

    /// <summary>Per-Commander values set before Elite named anyone; the next Commander named takes them. Not saved.</summary>
    private CommanderSettings _pending = new() { CommanderFid = string.Empty };

    /// <summary>
    /// True when what this service holds is defaults standing in for a file that refused to load.
    /// </summary>
    private readonly bool _loadFailed;

    /// <summary><param name="current"> What the store loaded, or defaults if it could not.</summary>
    /// <param name="current">What the store loaded, or defaults if it could not.</param>
    /// <param name="loadFailed">
    /// Whether <paramref name="current"/> is defaults because the file refused to load (#368).
    /// </param>
    public SettingsService(
        SettingsStore store,
        SecretStore secrets,
        D47Settings current,
        ILogger<SettingsService> logger,
        bool loadFailed = false)
    {
        _store = store;
        _secrets = secrets;
        _logger = logger;
        _stored = current;
        _loadFailed = loadFailed;
        Current = current;
    }

    /// <summary>The settings as they are right now, for whoever is flying.</summary>
    public D47Settings Current { get; private set; }

    /// <summary>Re-reads the settings for the Commander the journal now says is flying (Phase 44).</summary>
    public void UseCommander(string? fid, string? name = null)
    {
        if (string.Equals(fid, _commanderFid, StringComparison.Ordinal))
        {
            _commanderName = name ?? _commanderName;
            return;
        }

        var before = Current;

        _commanderFid = fid;
        _commanderName = name;

        if (fid is { Length: > 0 })
        {
            var adopted = CommanderScope.Adopt(_stored, fid, name, _pending);

            if (!ReferenceEquals(adopted, _stored))
            {
                SaveUnlessTheFileRefusedToLoad(adopted);
                _stored = adopted;
            }

            _pending = new CommanderSettings { CommanderFid = string.Empty };
        }

        Current = Project(_stored);

        _logger.LogInformation(
            "Settings now read for Commander {Name} ({Fid})",
            name ?? "(unknown)",
            fid ?? "(nobody yet)");

        foreach (var row in CommanderRows())
        {
            if (row.Kind == SettingKind.Secret
                || !string.Equals(row.Binding?.Read(before), row.Binding?.Read(Current), StringComparison.Ordinal))
            {
                Changed?.Invoke(new SettingsChanged(row.Key, Current));
            }
        }
    }

    /// <summary>Sets the Backstory of the Commander with <paramref name="fid"/>, whoever is flying.</summary>
    public void SetBackstory(string fid, string backstory)
    {
        if (string.Equals(fid, _commanderFid, StringComparison.Ordinal))
        {
            Apply("llm.aboutMe", backstory, SettingsCaller.Panel);
            return;
        }

        var stored = CommanderScope.WithAboutMe(_stored, fid, backstory);

        if (!ReferenceEquals(stored, _stored))
        {
            SaveUnlessTheFileRefusedToLoad(stored);
            _stored = stored;
        }
    }

    /// <summary>
    /// The rows declared per Commander, or none before <see cref="Bind"/> — a service with no row table
    /// has nobody to announce to.
    /// </summary>
    private IEnumerable<SettingRow> CommanderRows() =>
        _byKey?.Values.Where(row => row.Scope == SettingScope.Commander) ?? [];

    /// <summary>
    /// Writes a change made against <see cref="Current"/> to disk, in the layer it belongs to, and
    /// re-projects.
    /// </summary>
    private bool Persist(D47Settings next)
    {
        var stored = CommanderScope.Persist(_stored, Current, next, _commanderFid, _commanderName);
        var pending = _commanderFid is { Length: > 0 }
            ? _pending
            : CommanderScope.Pending(_pending, Current, next);

        if (ReferenceEquals(stored, _stored) && pending == _pending)
        {
            return false;
        }

        if (!ReferenceEquals(stored, _stored))
        {
            SaveUnlessTheFileRefusedToLoad(stored);
        }

        _stored = stored;
        _pending = pending;
        Current = Project(stored);

        return true;
    }

    private D47Settings Project(D47Settings stored) => CommanderScope.Project(stored, _commanderFid, _pending);

    /// <summary>Writes the document, unless the file it would land on refused to load (#368).</summary>
    private void SaveUnlessTheFileRefusedToLoad(D47Settings stored)
    {
        if (_loadFailed)
        {
            _logger.LogWarning(
                "Not writing {Path}: it did not load, so what is in memory is defaults rather than "
                + "the Commander's settings",
                _store.SettingsFile);

            return;
        }

        _store.Save(stored);
    }

    /// <summary>
    /// What a Commander is told when their change took effect but cannot be written down (#368).
    /// </summary>
    private string NotRemembered(string what) =>
        $"{what}, but it will not be remembered: {_store.SettingsFile} could not be read at "
        + "startup, and writing over it would replace your settings with defaults. Fix the file "
        + "and restart.";

    /// <summary>Raised after a change is persisted.</summary>
    public event Action<SettingsChanged>? Changed;

    /// <summary>Raised after every attempt to set a row, whatever came of it.</summary>
    public event Action<SettingApplied>? Applied;

    /// <summary>Raised when a row's button has run, with whether it completed.</summary>
    public event Action<SettingPressed>? Pressed;

    public void NotePress(string key, bool succeeded) => Pressed?.Invoke(new SettingPressed(key, succeeded));

    public IReadOnlyList<SettingsSection> Sections =>
        _sections ?? throw new InvalidOperationException(
            "The settings service has no rows until Bind() is called with the capability registry.");

    /// <summary>Supplies the row table from the registry.</summary>
    public void Bind(CapabilityRegistry registry)
    {
        if (_sections is not null)
        {
            throw new InvalidOperationException("The settings service is already bound to a registry.");
        }

        _sections =
        [
            .. registry.All
                .Where(c => c.Descriptor.Settings.Count > 0)
                .OrderBy(c => c.Descriptor.Display.Order)
                .Select(c => new SettingsSection(c.Descriptor, c.Descriptor.Settings))
        ];

        _byKey = _sections
            .SelectMany(s => s.Rows)
            .ToDictionary(r => r.Key, StringComparer.OrdinalIgnoreCase);

        foreach (var row in _byKey.Values)
        {
            // A row with nothing behind it renders as a control that silently does nothing, which is worse
            // than a missing row.
            var wired = row.Kind switch
            {
                SettingKind.Secret => row.SecretName is not null,
                SettingKind.Info => row.Binding?.Read is not null || row.Press is not null || row.PressAsync is not null,
                _ => row.Binding?.Write is not null,
            };

            if (!wired)
            {
                throw new CapabilityRegistrationException(
                    $"Settings row '{row.Key}' is a {row.Kind} row with nothing bound behind it.");
            }

            // Same rule, for the button an Info row may carry: one with no words on it is a control the
            // Commander cannot know the effect of until they press it.
            if ((row.Press is not null || row.PressAsync is not null)
                && string.IsNullOrWhiteSpace(row.PressLabel)
                && row.PressLabelFor is null)
            {
                throw new CapabilityRegistrationException(
                    $"Settings row '{row.Key}' offers a button with nothing written on it.");
            }
        }

        _logger.LogInformation(
            "Settings surface bound: {Rows} rows across {Sections} sections, {Protected} protected",
            _byKey.Count,
            _sections.Count,
            _byKey.Values.Count(r => r.Protected));
    }

    public SettingRow? Find(string key) =>
        (_byKey ?? throw new InvalidOperationException("Bind() has not been called."))
        .GetValueOrDefault(key);

    /// <summary>The row's current value, or null when no choice has been made and the default stands.</summary>
    public string? Read(string key) =>
        Find(key) is { Kind: not SettingKind.Secret, Binding: { } binding } ? binding.Read(Current) : null;

    /// <summary>
    /// Whether the settings are read for the Commander <paramref name="fid"/> now and the row holds <paramref name="value"/>,
    /// ignoring case, or for a null value <see cref="IsChanged"/>. False for a secret and a read-only row.
    /// </summary>
    public bool Has(string? fid, string key, string? value)
    {
        if (!string.Equals(fid, _commanderFid, StringComparison.Ordinal)
            || Find(key) is not { Kind: not (SettingKind.Secret or SettingKind.Info), Binding: { } binding } row)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(value))
        {
            return IsChanged(key);
        }

        string? Stored(string? text) => TryNormalise(row, text?.Trim(), out var normalised) ? normalised : text?.Trim();

        return string.Equals(Stored(binding.Read(Current)), Stored(value), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Whether this row's value differs from what a fresh install would show (#61).</summary>
    public bool IsChanged(string key)
    {
        if (Find(key) is not { Kind: not SettingKind.Secret, Binding: { } binding } row)
        {
            return false;
        }

        if (row.Scope == SettingScope.Commander)
        {
            return CommanderScope.WithOneFieldForgotten(_stored, _commanderFid).Any(candidate =>
                !string.Equals(
                    binding.Read(Project(candidate)),
                    binding.Read(Current),
                    StringComparison.Ordinal));
        }

        return !string.Equals(binding.Read(Current), row.DefaultValueFor(Current), StringComparison.Ordinal);
    }

    /// <summary>Puts a row back to its default (#61).</summary>
    public SettingApplyResult Reset(string key, SettingsCaller caller)
    {
        if (Find(key) is not { } row)
        {
            return new SettingApplyResult(SettingApplyStatus.UnknownKey, $"There is no setting called '{key}'.");
        }

        if (row.Kind == SettingKind.Secret)
        {
            return new SettingApplyResult(
                SettingApplyStatus.Refused,
                $"'{row.Label}' is a stored key, not a setting with a default. Forgetting it is its own action.");
        }

        // A row that is the Commander's own resets by forgetting their answer rather than by writing a blank
        // one — see CommanderScope.WithOneFieldForgotten for why an ordinary write cannot express that.
        if (row.Scope == SettingScope.Commander && ForgetCommanderAnswer(row, caller) is { } forgotten)
        {
            return forgotten;
        }

        // A blank where a blank lands on the default. Otherwise the default's own value: push-to-talk stores a
        // blank as unbound, and a placement row keeps its current number.
        var @default = row.DefaultValueFor(Current);
        var blank = row.Binding is { Write: { } write } binding ? binding.Read(write(Current, null)) : @default;

        return Apply(key, string.Equals(blank, @default, StringComparison.Ordinal) ? null : @default, caller);
    }

    /// <summary>
    /// The bound rows a <see cref="SettingsLayout"/> place or tab place draws, in the layout's order — a
    /// single-key entry resolves to the one row with that key, a family entry to every bound row its
    /// predicate matches, in declaration order.
    /// </summary>
    public IReadOnlyList<SettingRow> RowsForPlace(string placeId) =>
        [.. EntriesForPlace(placeId).SelectMany(RowsForEntry)];

    /// <summary>
    /// "Settings › Screens › Overlay": the area and place that draw <paramref name="key"/>, or the row whose control
    /// also binds it; null when no place does.
    /// </summary>
    public string? PlaceTrailOf(string key)
    {
        foreach (var area in SettingsLayout.Areas)
        {
            foreach (var place in area.Places)
            {
                if (place.Groups
                    .SelectMany(group => group.Entries)
                    .SelectMany(RowsForEntry)
                    .Any(row => row.Key == key || row.AlsoBinds == key))
                {
                    return $"Settings › {area.Title} › {place.Title}";
                }
            }
        }

        return null;
    }

    /// <summary>Whether a group reset puts this row back: not a stored key and not text the Commander typed in.</summary>
    public static bool ResetsWithItsGroup(SettingRow row) =>
        row is { Kind: not SettingKind.Secret, Binding.Write: not null }
        && !(row.Kind == SettingKind.Text && row.Scope == SettingScope.Commander);

    /// <summary>Every changed row in one group of a <see cref="SettingsLayout"/> place, put back to its default. Text rows the Commander typed in are left alone.</summary>
    public int ResetGroup(string placeId, int groupIndex, SettingsCaller caller)
    {
        var place = SettingsLayout.Areas
            .SelectMany(area => area.Places)
            .FirstOrDefault(p => string.Equals(p.Id, placeId, StringComparison.Ordinal))
            ?? throw new ArgumentException($"There is no settings place called '{placeId}'.", nameof(placeId));

        var keys = place.Groups[groupIndex].Entries
            .SelectMany(RowsForEntry)
            .Where(ResetsWithItsGroup)
            .Select(row => row.Key)
            .Where(IsChanged)
            .ToList();

        return keys.Count(key => Reset(key, caller).Status == SettingApplyStatus.Applied);
    }

    private static IEnumerable<SettingsEntry> EntriesForPlace(string placeId)
    {
        var place = SettingsLayout.Areas
            .SelectMany(area => area.Places)
            .FirstOrDefault(p => string.Equals(p.Id, placeId, StringComparison.Ordinal));

        if (place is not null)
        {
            return place.Groups.SelectMany(g => g.Entries);
        }

        var tab = SettingsLayout.Tabs.FirstOrDefault(t => string.Equals(t.Id, placeId, StringComparison.Ordinal));

        if (tab is not null)
        {
            return tab.Entries;
        }

        throw new ArgumentException($"There is no settings place called '{placeId}'.", nameof(placeId));
    }

    /// <summary>The bound rows one <see cref="SettingsLayout"/> entry resolves to.</summary>
    public IEnumerable<SettingRow> RowsForEntry(SettingsEntry entry)
    {
        var byKey = _byKey ?? throw new InvalidOperationException("Bind() has not been called.");

        if (entry.Key is { } key)
        {
            return byKey.TryGetValue(key, out var row) ? [row] : [];
        }

        return Sections.SelectMany(s => s.Rows).Where(row => entry.Family!(row.Key));
    }

    /// <summary>
    /// Removes this Commander's own answer for a row, or null when there is nothing of theirs to remove
    /// and the ordinary write should handle it.
    /// </summary>
    private SettingApplyResult? ForgetCommanderAnswer(SettingRow row, SettingsCaller caller)
    {
        if (row.Binding is not { } binding)
        {
            return null;
        }

        var mine = binding.Read(Current);

        foreach (var candidate in CommanderScope.WithOneFieldForgotten(_stored, _commanderFid))
        {
            var without = Project(candidate);

            if (string.Equals(binding.Read(without), mine, StringComparison.Ordinal))
            {
                continue;
            }

            SaveUnlessTheFileRefusedToLoad(candidate);
            _stored = candidate;
            Current = Project(candidate);

            _logger.LogInformation("Reset {Key} to its default", row.Key);
            Changed?.Invoke(new SettingsChanged(row.Key, Current, caller));

            // The same fence, and the same telling, as an ordinary change (#368): live for this run, refused
            // as a status, so nothing counts it as remembered.
            var status = _loadFailed ? SettingApplyStatus.Failed : SettingApplyStatus.Applied;

            Applied?.Invoke(new SettingApplied(row.Key, status));

            return new SettingApplyResult(
                status,
                _loadFailed
                    ? NotRemembered($"{row.Label} is back to its default")
                    : $"{row.Label} is back to its default.");
        }

        return null;
    }

    /// <summary>Whether a secret has a value stored.</summary>
    /// <summary>Whether a secret of this name is stored, from the names alone; the secret is not read.</summary>
    public bool HoldsSecret(string secretName) => _secrets.Names.Contains(secretName);

    public bool HasSecret(string? secretName) =>
        secretName is not null && _secrets.Has(secretName);

    /// <summary>Whether this row's secret is stored, for whoever is flying when the row is the Commander's.</summary>
    public bool HasSecret(SettingRow row) => HasSecret(SecretNameFor(row));

    /// <summary>
    /// The name a secret row is stored under: its own for the installation, the flying Commander's for a
    /// Commander row, and null for a Commander row before anyone has been identified.
    /// </summary>
    internal string? SecretNameFor(SettingRow row) =>
        row.Scope != SettingScope.Commander ? row.SecretName
        : row.SecretName is { } secretName && _commanderFid is { } fid ? CommanderSecret.Name(secretName, fid)
        : null;

    /// <summary>Writes settings that are not a row.</summary>
    public void Replace(string reason, Func<D47Settings, D47Settings> change)
    {
        var next = change(Current);

        if (next == Current)
        {
            return;
        }

        try
        {
            if (!Persist(next))
            {
                return;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Losing a derived value is survivable — it is derived.
            _logger.LogError(ex, "Could not persist {Reason}", reason);
            return;
        }

        _logger.LogInformation("Stored {Reason}", reason);
        Changed?.Invoke(new SettingsChanged(reason, Current));
    }

    public SettingApplyResult Apply(string key, string? value, SettingsCaller caller)
    {
        var result = ApplyCore(key, value, caller);

        // Announced under the row's own key rather than the caller's spelling of it.
        Applied?.Invoke(new SettingApplied(Find(key)?.Key ?? key, result.Status));

        return result;
    }

    private SettingApplyResult ApplyCore(string key, string? value, SettingsCaller caller)
    {
        if (Find(key) is not { } row)
        {
            return new SettingApplyResult(SettingApplyStatus.UnknownKey, $"There is no setting called '{key}'.");
        }

        // The whole of the protected rule, in one place.
        if (caller == SettingsCaller.Model && (row.Protected || row.Kind == SettingKind.Secret))
        {
            _logger.LogWarning("Refused a model-initiated change to protected setting {Key}", key);
            return new SettingApplyResult(
                SettingApplyStatus.Refused,
                $"'{row.Label}' is protected. It can be changed from the settings panel, but not by me.");
        }

        if (row.Kind == SettingKind.Info)
        {
            return new SettingApplyResult(
                SettingApplyStatus.Refused, $"'{row.Label}' is something D47 reports, not something you set.");
        }

        // A key is data, not a mode.
        if (row.Kind != SettingKind.Secret && !row.Applies(Current))
        {
            return new SettingApplyResult(
                SettingApplyStatus.Rejected,
                $"'{row.Label}' does not apply with the current selection.");
        }

        var requested = string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        if (row.Kind == SettingKind.Secret)
        {
            return ApplySecret(row, requested, caller);
        }

        if (Invalid(row, value, requested, out var normalised) is { } invalid)
        {
            return invalid;
        }

        if (string.Equals(row.Binding!.Read(Current), normalised, StringComparison.Ordinal))
        {
            return new SettingApplyResult(SettingApplyStatus.Unchanged, $"{row.Label} is already {Described(row, normalised)}.");
        }

        if (normalised is { Length: > 0 } && HeldBy(row.Key, normalised) is { } holder)
        {
            return new SettingApplyResult(
                SettingApplyStatus.Rejected, $"{AlreadyBound(holder, row, normalised)} Clear it there first.");
        }

        var next = row.Binding.Write!(Current, normalised);

        try
        {
            // A Commander row lands in the Commander's overlay and an installation row in the file's body;
            // the row does not know which it is and does not need to (Phase 44).
            Persist(next);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Could not persist a change to {Key}", key);
            return new SettingApplyResult(
                SettingApplyStatus.Failed, $"{row.Label} could not be saved: {ex.Message}");
        }

        _logger.LogInformation("{Caller} set {Key} to {Value}", caller, key, Describe(normalised));
        // row.Key, not key, for the same reason Applied uses it — and matching what the two other raise sites
        // already do.
        Changed?.Invoke(new SettingsChanged(row.Key, Current, caller));

        if (_loadFailed)
        {
            return new SettingApplyResult(
                SettingApplyStatus.Failed,
                NotRemembered($"{row.Label} is now {Described(row, normalised)}"));
        }

        return new SettingApplyResult(SettingApplyStatus.Applied, $"{row.Label} is now {Described(row, normalised)}.");
    }

    /// <summary>The refusal for a value the row cannot take, or null with the stored form in <paramref name="normalised"/>.</summary>
    private SettingApplyResult? Invalid(SettingRow row, string? value, string? requested, out string? normalised)
    {
        if (!TryNormalise(row, requested, out normalised))
        {
            return new SettingApplyResult(
                SettingApplyStatus.Rejected,
                row.ChoicesFor(Current) is { Count: > 0 } choices
                    ? $"'{value}' is not a valid {row.Label}. Expected one of: {string.Join(", ", choices)}."
                    : $"'{value}' is not a valid {row.Label}.");
        }

        if (normalised is not null && row.Refuses?.Invoke(Current, normalised) is { } refused)
        {
            return new SettingApplyResult(SettingApplyStatus.Rejected, refused);
        }

        // Said here rather than discovered later.
        if (row.Kind == SettingKind.Hotkey && row.SystemWide
            && normalised is { Length: > 0 } gesture && !gesture.Contains('+'))
        {
            return new SettingApplyResult(
                SettingApplyStatus.Rejected,
                $"{row.Label} works everywhere, so it needs a modifier — try Ctrl, Alt or Shift with "
                + "it. On its own, that key would stop working in every other application, Elite included.");
        }

        return null;
    }

    /// <summary>The Hotkey or HotasButton row other than <paramref name="key"/> that holds <paramref name="value"/>, or null.</summary>
    public SettingRow? HeldBy(string key, string value) => HeldBy(key, value, Current);

    /// <summary><see cref="HeldBy(string, string)"/> against <paramref name="state"/> rather than the saved settings.</summary>
    public SettingRow? HeldBy(string key, string value, D47Settings state)
    {
        if (Find(key) is not { Kind: SettingKind.Hotkey or SettingKind.HotasButton } row
            || string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return Sections
            .SelectMany(section => section.Rows)
            .FirstOrDefault(other =>
                other.Kind == row.Kind
                && !string.Equals(other.Key, row.Key, StringComparison.OrdinalIgnoreCase)
                && other.Binding?.Read(state) is { Length: > 0 } held
                && SameBinding(row.Kind, held, value));
    }

    /// <summary>
    /// What binding <paramref name="value"/> to <paramref name="key"/> would take from another action, or null
    /// when no other action holds it, against <paramref name="state"/> (the saved settings by default).
    /// </summary>
    public BindingMove? MoveOf(string key, string value, D47Settings? state = null)
    {
        var at = state ?? Current;

        if (Find(key) is not { } row || HeldBy(key, value, at) is not { } holder)
        {
            return null;
        }

        var holderAction = ActionLabel(holder);
        var keeps = HalfOf(holder) is { } half && half.Binding?.Read(at) is { Length: > 0 }
            ? $"{holderAction} keeps its {(half.Kind == SettingKind.HotasButton ? "stick button" : "key")}."
            : $"{holderAction} will be unbound.";

        return new BindingMove(
            row.Key,
            holder.Key,
            $"{AlreadyBound(holder, row, value, holderAction)} Move it to {ActionLabel(row)}?",
            keeps,
            Invalid(row, value, value, out _)?.Message);
    }

    /// <summary>
    /// Binds <paramref name="value"/> to <paramref name="key"/> and clears it from the action that holds it, in
    /// one save. Nothing is written when the new row refuses the value.
    /// </summary>
    public SettingApplyResult Move(string key, string value, SettingsCaller caller)
    {
        if (caller == SettingsCaller.Model || Find(key) is not { Kind: SettingKind.Hotkey or SettingKind.HotasButton } row
            || HeldBy(key, value) is not { } holder)
        {
            return Apply(key, value, caller);
        }

        var result = MoveCore(row, holder, value);

        Applied?.Invoke(new SettingApplied(row.Key, result.Status));

        if (result.Ok)
        {
            Applied?.Invoke(new SettingApplied(holder.Key, SettingApplyStatus.Applied));
        }

        return result;
    }

    private SettingApplyResult MoveCore(SettingRow row, SettingRow holder, string value)
    {
        if (!row.Applies(Current))
        {
            return new SettingApplyResult(
                SettingApplyStatus.Rejected, $"'{row.Label}' does not apply with the current selection.");
        }

        if (Invalid(row, value, value, out var normalised) is { } invalid)
        {
            return invalid;
        }

        var next = row.Binding!.Write!(holder.Binding!.Write!(Current, null), normalised);

        try
        {
            Persist(next);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Could not persist a move of {Key} to {To}", holder.Key, row.Key);
            return new SettingApplyResult(
                SettingApplyStatus.Failed, $"{row.Label} could not be saved: {ex.Message}");
        }

        _logger.LogInformation("Panel moved {Value} from {From} to {To}", Describe(normalised), holder.Key, row.Key);
        Changed?.Invoke(new SettingsChanged(holder.Key, Current, SettingsCaller.Panel));
        Changed?.Invoke(new SettingsChanged(row.Key, Current, SettingsCaller.Panel));

        return _loadFailed
            ? new SettingApplyResult(SettingApplyStatus.Failed, NotRemembered($"{row.Label} is now {Described(row, normalised)}"))
            : new SettingApplyResult(SettingApplyStatus.Applied, $"{row.Label} is now {Described(row, normalised)}.");
    }

    /// <summary>The row whose control draws this one as its other half, or the row this one draws, or null.</summary>
    private SettingRow? HalfOf(SettingRow row) =>
        row.AlsoBinds is { } also
            ? Find(also)
            : Sections.SelectMany(section => section.Rows).FirstOrDefault(other => other.AlsoBinds == row.Key);

    /// <summary>The action a binding row belongs to: the key row's label for a stick button drawn beside it.</summary>
    private string ActionLabel(SettingRow row) =>
        Sections.SelectMany(section => section.Rows).FirstOrDefault(other => other.AlsoBinds == row.Key)?.Label ?? row.Label;

    /// <summary>"Ctrl+L is already bound to Focus the ask box."</summary>
    public string AlreadyBound(SettingRow holder, SettingRow row, string value) =>
        AlreadyBound(holder, row, value, holder.Label);

    private string AlreadyBound(SettingRow holder, SettingRow row, string value, string holderLabel) =>
        $"{Described(row, value)} is already bound to {holderLabel}.";

    private static bool SameBinding(SettingKind kind, string a, string b)
    {
        if (kind == SettingKind.HotasButton)
        {
            return Hotas.HotasButton.Parse(a) is { } left && Hotas.HotasButton.Parse(b) is { } right
                ? left == right
                : string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        var first = Chord(a);
        var second = Chord(b);

        return first.Count == second.Count && first.SetEquals(second);
    }

    private static HashSet<string> Chord(string gesture) =>
        new(
            gesture.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries),
            StringComparer.OrdinalIgnoreCase);

    private SettingApplyResult ApplySecret(SettingRow row, string? value, SettingsCaller caller)
    {
        if (SecretNameFor(row) is not { } name)
        {
            return new SettingApplyResult(
                SettingApplyStatus.Refused,
                "No Commander has been identified yet. Start Elite Dangerous or pick a Commander, then set this key.");
        }

        if (value is null)
        {
            var removed = _secrets.Remove(name);
            if (removed)
            {
                // A key change alters what the provider can do, so it announces itself like any other setting
                // even though the value never entered D47Settings.
                Changed?.Invoke(new SettingsChanged(row.Key, Current, caller));
            }

            return new SettingApplyResult(
                removed ? SettingApplyStatus.Applied : SettingApplyStatus.Unchanged,
                removed ? $"{row.Label} cleared." : $"There was no {row.Label} to clear.");
        }

        _secrets.Set(name, value);
        _logger.LogInformation("{Caller} stored a new value for {Key}", caller, row.Key);
        Changed?.Invoke(new SettingsChanged(row.Key, Current, caller));

        return new SettingApplyResult(SettingApplyStatus.Applied, $"{row.Label} stored.");
    }

    /// <summary>Produces the canonical string to store.</summary>
    private bool TryNormalise(SettingRow row, string? value, out string? normalised)
    {
        // Clearing is always legal: it restores the default, which is what the placeholder has been
        // advertising all along.
        normalised = null;

        if (value is null)
        {
            return true;
        }

        switch (row.Kind)
        {
            case SettingKind.Toggle:
                normalised = SettingRow.ToggleValue(value);

                return normalised is not null;

            case SettingKind.Number:
                // Float rather than Integer, and the row's own format on the way out.
                if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
                {
                    return false;
                }

                normalised = number.ToString(row.NumberFormat, CultureInfo.InvariantCulture);
                return true;

            case SettingKind.Choice:
                var choices = row.ChoicesFor(Current);
                normalised = choices.FirstOrDefault(c => string.Equals(c, value, StringComparison.OrdinalIgnoreCase));

                if (normalised is not null)
                {
                    return true;
                }

                // Fail-soft by contract: an endpoint d47 has never seen still has model names, so a row that
                // says so accepts a value it cannot offer (Phase 4).
                normalised = row.AllowsFreeText ? value : null;
                return normalised is not null;

            default:
                normalised = value;
                return true;
        }
    }

    private static string Describe(string? value) => value ?? "(default)";

    /// <summary>A value as the row writes it for a person.</summary>
    private string Described(SettingRow row, string? value) =>
        value is null ? Describe(value) : row.DescriberFor(Current)(value);
}
