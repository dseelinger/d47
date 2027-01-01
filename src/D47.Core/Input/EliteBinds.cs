using System.Xml.Linq;
using D47.Core.Hotas;
using D47.Core.Storage;
using Microsoft.Extensions.Logging;

namespace D47.Core.Input;

/// <summary>One key or button assignment, as the bindings file states it.</summary>
/// <param name="Action">Elite's own action name — "YawLeftButton", "UseBoostJuice".</param>
/// <param name="Slot">"Primary" or "Secondary".</param>
/// <param name="Device">"Keyboard", "Mouse", or a joystick's device name.</param>
/// <param name="Key">Elite's key symbol — "Key_LeftAlt", "Key_W".</param>
public sealed record EliteBinding(string Action, string Slot, string Device, string Key)
{
    /// <summary>Held modifiers, which are part of the binding rather than separate from it.</summary>
    public IReadOnlyList<string> Modifiers { get; init; } = [];

    public bool IsKeyboard => string.Equals(Device, "Keyboard", StringComparison.OrdinalIgnoreCase);

    /// <summary>The binding as a comparable gesture: modifiers in a fixed order, then the key.</summary>
    public string Gesture()
    {
        var parts = Modifiers
            .Select(Friendly)
            .Order(StringComparer.OrdinalIgnoreCase)
            .Append(Friendly(Key));

        return string.Join("+", parts);
    }

    /// <summary>
    /// Elite's key symbols to the spelling the rest of d47 uses. "Key_LeftAlt" becomes "LeftAlt", which
    /// is what a gesture parser and a Commander both expect to see.
    /// </summary>
    public static string Friendly(string key) =>
        key.StartsWith("Key_", StringComparison.OrdinalIgnoreCase) ? key[4..] : key;
}

/// <summary>What Elite binds to one controller button.</summary>
/// <param name="Interfaces">
/// How many interfaces Windows shows for the button's controller: 0 when the controller was not found and
/// every device was searched, 1 when the bindings are certainly on this button. Above 1, Elite's
/// <c>DeviceIndex</c> picks one of them and cannot be matched to the one the button is on.
/// </param>
public sealed record ButtonSharing(IReadOnlyList<EliteBinding> Bindings, int Interfaces)
{
    public bool Certain => Interfaces == 1;
}

/// <summary>The Commander's control bindings, parsed.</summary>
public sealed record EliteBinds
{
    public static readonly EliteBinds None = new();

    /// <summary>The general preset, per StartPreset.</summary>
    public string? PresetName { get; init; }

    /// <summary>The general preset's file, for saying where an answer came from.</summary>
    public string? SourceFile { get; init; }

    /// <summary>Each action's bindings, from the preset Elite uses for it.</summary>
    public IReadOnlyList<EliteBinding> Bindings { get; init; } = [];

    /// <summary>The other presets <see cref="Bindings"/> were taken from.</summary>
    public IReadOnlyList<string> OtherPresets { get; init; } = [];

    /// <summary>The kinds of control whose preset's bindings were not found or not readable.</summary>
    public IReadOnlyList<PresetLine> Unread { get; init; } = [];

    public bool IsKnown => SourceFile is not null;

    /// <summary>Every preset the bindings were taken from, as a sentence names them: "Custom, Travel".</summary>
    public string? PresetsInUse => PresetName is null ? null : string.Join(", ", [PresetName, .. OtherPresets]);

    /// <summary>
    /// Takes each action from the preset Elite uses for it, once per preset. Nothing is known when the general preset
    /// is not.
    /// </summary>
    /// <param name="lines">The bindings of each <see cref="PresetLine"/>, in order.</param>
    public static EliteBinds Combine(IReadOnlyList<EliteBinds> lines)
    {
        var general = lines[(int)PresetLine.General];

        if (!general.IsKnown || lines.All(line => IsSamePreset(line, general)))
        {
            return general;
        }

        var presets = lines
            .Where(line => line.IsKnown)
            .DistinctBy(line => line.PresetName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return general with
        {
            Bindings = [.. presets.SelectMany(preset => preset.Bindings.Where(binding =>
                PresetLines.Of(binding.Action).Any(line => IsSamePreset(lines[(int)line], preset))))],
            OtherPresets = [.. presets.Skip(1).Select(preset => preset.PresetName).OfType<string>()],
            Unread = [.. Enum.GetValues<PresetLine>().Where(line => !lines[(int)line].IsKnown)],
        };
    }

    private static bool IsSamePreset(EliteBinds one, EliteBinds other) =>
        one.IsKnown
        && other.IsKnown
        && string.Equals(one.PresetName, other.PresetName, StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether a preset the action is taken from was read, so that no binding means it is unbound.</summary>
    public bool Covers(string action) =>
        IsKnown && (Unread.Count == 0 || PresetLines.Of(action).Any(line => !Unread.Contains(line)));

    /// <summary>Every slot bound to one Elite action, in file order.</summary>
    public IReadOnlyList<EliteBinding> For(string action) =>
        [.. Bindings.Where(binding =>
            string.Equals(binding.Action, action, StringComparison.OrdinalIgnoreCase))];

    /// <summary>Every action a keyboard gesture is already bound to.</summary>
    public IReadOnlyList<EliteBinding> Using(string gesture) =>
        [.. Bindings.Where(binding =>
            binding.IsKeyboard &&
            string.Equals(Normalise(binding.Gesture()), Normalise(gesture), StringComparison.OrdinalIgnoreCase))];

    /// <summary>Every binding on a controller button of this index, whichever device (Phase 53).</summary>
    public IReadOnlyList<EliteBinding> UsingJoystickButton(int button) =>
        UsingJoystickButton(button, device: null);

    /// <summary>
    /// The same, narrowed to one device — everything Elite binds to a given button of a given stick
    /// (#147).
    /// </summary>
    public IReadOnlyList<EliteBinding> UsingJoystickButton(int button, string? device)
    {
        // Elite counts from one and HotasReading counts from zero, which is the off-by-one this whole feature
        // is most likely to ship.
        var name = $"Joy_{button + 1}";

        return [.. Bindings.Where(binding =>
            !binding.IsKeyboard
            && string.Equals(binding.Key, name, StringComparison.OrdinalIgnoreCase)
            && (device is not { Length: > 0 }
                || string.Equals(binding.Device, device, StringComparison.OrdinalIgnoreCase)))];
    }

    /// <summary>
    /// What Elite binds to a button of this number on the controller the button is on, found among
    /// <paramref name="readings"/>. Every device is searched when the controller is not among them. A motion
    /// controller button is not a joystick button, so nothing shares it.
    /// </summary>
    public ButtonSharing SharingButton(HotasButton button, IReadOnlyList<HotasReading> readings)
    {
        if (Vr.MotionControllerButtons.IsMotionController(button.DeviceId))
        {
            return new ButtonSharing([], Interfaces: 0);
        }

        if (readings.FirstOrDefault(reading => reading.Id == button.DeviceId) is not { } controller)
        {
            return new ButtonSharing(UsingJoystickButton(button.Button), Interfaces: 0);
        }

        var device = $"{controller.VendorId:X4}{controller.ProductId:X4}";
        var interfaces = readings.Count(reading =>
            reading.VendorId == controller.VendorId && reading.ProductId == controller.ProductId);

        return new ButtonSharing(UsingJoystickButton(button.Button, device), interfaces);
    }

    /// <summary>
    /// A gesture reduced to something comparable: modifier aliases folded together, order fixed, case
    /// ignored, and a key named by d47 or by Elite reduced to its virtual-key code ("Scroll" and "ScrollLock"
    /// match). "Ctrl+Alt+X" from the settings file and "LeftControl+LeftAlt+X" from the bindings file
    /// are the same key to the Commander pressing it.
    /// </summary>
    public static string Normalise(string gesture)
    {
        var parts = gesture
            .Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => EliteBinding.Friendly(part))
            .Select(part => part.ToLowerInvariant() switch
            {
                "leftcontrol" or "rightcontrol" or "ctrl" or "control" => "control",
                "leftalt" or "rightalt" or "alt" => "alt",
                "leftshift" or "rightshift" or "shift" => "shift",
                "leftwin" or "rightwin" or "win" or "meta" or "cmd" => "win",
                var other => other,
            })
            .Select(part => IsModifier(part) || EliteKeys.GestureCode(part) is not { } code
                ? part
                : "vk" + code.ToString("X2"))
            .ToArray();

        var modifiers = parts.Where(IsModifier).Distinct().Order(StringComparer.Ordinal);
        var keys = parts.Where(part => !IsModifier(part));

        return string.Join("+", modifiers.Concat(keys));

        static bool IsModifier(string part) => part is "control" or "alt" or "shift" or "win";
    }

    /// <summary>Parses one .binds file.</summary>
    public static EliteBinds Parse(IFileSystem fileSystem, string path, string? presetName, ILogger logger)
    {
        XDocument document;

        try
        {
            using var stream = fileSystem.OpenRead(path) ?? throw new FileNotFoundException("The bindings file is missing.", path);

            document = XDocument.Load(stream);
        }
        catch (Exception ex) when (ex is IOException or System.Xml.XmlException)
        {
            logger.LogWarning(ex, "Could not read the bindings file {Path}", path);
            return None;
        }

        if (document.Root is null)
        {
            return None;
        }

        var bindings = new List<EliteBinding>();

        // The shape is <Root><ActionName><Primary Device= Key=/><Secondary .../></ActionName>…>.
        foreach (var action in document.Root.Elements())
        {
            foreach (var slot in action.Elements())
            {
                if (slot.Name.LocalName is not ("Primary" or "Secondary"))
                {
                    continue;
                }

                var device = slot.Attribute("Device")?.Value;
                var key = slot.Attribute("Key")?.Value;

                // Elite writes Device="{NoDevice}" and an empty Key for an unbound slot, which is most of the
                // file.
                if (string.IsNullOrWhiteSpace(device) ||
                    string.IsNullOrWhiteSpace(key) ||
                    device.Equals("{NoDevice}", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var modifiers = slot.Elements("Modifier")
                    .Select(modifier => modifier.Attribute("Key")?.Value)
                    .Where(value => !string.IsNullOrWhiteSpace(value))
                    .Select(value => value!)
                    .ToArray();

                bindings.Add(new EliteBinding(action.Name.LocalName, slot.Name.LocalName, device, key)
                {
                    Modifiers = modifiers,
                });
            }
        }

        logger.LogInformation(
            "Parsed {Count} bindings from {Path} (preset {Preset})",
            bindings.Count,
            path,
            presetName ?? "unknown");

        return new EliteBinds
        {
            PresetName = presetName,
            SourceFile = path,
            Bindings = bindings,
        };
    }
}
