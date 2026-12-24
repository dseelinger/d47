using System.Collections;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using D47.Core.Audio;
using D47.Core.Diagnostics;
using D47.Core.Listening;
using D47.Core.Storage;
using D47.Core.Updates;
using Microsoft.Extensions.Logging;

namespace D47.Core.Configuration;

/// <summary>Reads and writes <see cref="D47Settings"/>.</summary>
public sealed class SettingsStore(AppPaths paths, IFileSystem files, ILogger<SettingsStore> logger)
{
    internal static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
        // This is the "unknown keys are kept and named" requirement (#368).
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Where the settings file is.</summary>
    public string SettingsFile => paths.SettingsFile;

    /// <summary>
    /// The keys the last <see cref="Load"/> found that this build does not know, by their path through
    /// the document ("vr.controlers").
    /// </summary>
    public IReadOnlyList<string> UnknownKeys { get; private set; } = [];

    /// <summary>
    /// A missing file yields defaults — that is a first run, not a failure. <paramref name="published"/>
    /// is the running version for an installed build and null for a test drive; when it is newer than the
    /// version that last loaded the file, the file is backed up and its unknown keys are deleted.
    /// </summary>
    public D47Settings Load(ReleaseVersion? published = null)
    {
        UnknownKeys = [];

        if (files.Stat(paths.SettingsFile) is null)
        {
            logger.LogInformation("No settings file at {Path}; using defaults", paths.SettingsFile);
            return Defaults();
        }

        string text;
        try
        {
            text = files.ReadText(paths.SettingsFile)
                ?? throw new FileNotFoundException("The settings file disappeared while loading.", paths.SettingsFile);
        }
        catch (IOException ex)
        {
            throw new SettingsLoadException(paths.SettingsFile, "the file could not be read", ex);
        }

        D47Settings? settings;
        try
        {
            settings = JsonSerializer.Deserialize<D47Settings>(text, Json);
        }
        catch (JsonException ex)
        {
            throw new SettingsLoadException(paths.SettingsFile, ex.Message, ex);
        }

        if (settings is null)
        {
            throw new SettingsLoadException(paths.SettingsFile, "the file contained only null");
        }

        settings = settings with { Speech = GuardianVoiceFromBools(settings.Speech), Persona = WithoutShipName(settings.Persona) };
        settings = WithoutWithdrawnStoryVoices(settings);

        // Named, not refused (#368).
        var kept = new List<string>();
        var bags = new List<IDictionary<string, JsonElement>>();
        Collect(settings, string.Empty, kept, bags);

        var stamp = false;
        var previousVersion = settings.LastVersion;

        if (published is { } running && settings.LastVersion != running.ToString())
        {
            var upgraded = !ReleaseVersion.TryParse(settings.LastVersion, out var last)
                || running.IsNewerThan(last);

            if (upgraded && kept.Count > 0)
            {
                var backup = $"{paths.SettingsFile}.{settings.LastVersion ?? "unversioned"}.bak";

                try
                {
                    files.Copy(paths.SettingsFile, backup);
                }
                catch (IOException ex)
                {
                    throw new SettingsLoadException(paths.SettingsFile, $"the backup to '{backup}' failed", ex);
                }

                foreach (var bag in bags)
                {
                    bag.Clear();
                }

                logger.LogInformation(
                    "Upgraded to {Version}: deleted {Keys} from {Path}, backed up to {Backup}",
                    running,
                    string.Join(", ", kept),
                    paths.SettingsFile,
                    backup);

                kept.Clear();
            }

            settings = settings with { LastVersion = running.ToString() };
            stamp = true;
        }

        UnknownKeys = kept;

        foreach (var key in kept)
        {
            logger.LogWarning(
                "{Path} holds '{Key}', which this build does not know; kept as written",
                paths.SettingsFile,
                key);
        }

        var unknown = settings.Logging.Subsystems.Keys
            .Where(k => Subsystems.Canonical(k) is null)
            .ToArray();

        if (unknown.Length > 0)
        {
            throw new SettingsLoadException(
                paths.SettingsFile,
                $"unknown subsystem(s) under logging.subsystems: {string.Join(", ", unknown)}");
        }

        // Subsystem keys come back in whatever casing the file used.
        settings = settings with
        {
            Logging = settings.Logging with
            {
                Subsystems = settings.Logging.Subsystems.ToDictionary(
                    pair => Subsystems.Canonical(pair.Key)!,
                    pair => pair.Value,
                    StringComparer.Ordinal),
            },
        };

        // The ambient interval was in minutes and is now in seconds.
        if (settings.Callouts.AmbientMinutes is { } minutes)
        {
            const int WhatMinutesUsedToDefaultTo = 15;

            settings = settings with
            {
                Callouts = settings.Callouts with
                {
                    AmbientSeconds = minutes == WhatMinutesUsedToDefaultTo
                        ? new CalloutSettings().AmbientSeconds
                        : minutes * 60,
                    AmbientMinutes = null,
                },
            };

            logger.LogInformation(
                "The ambient interval is now in seconds; {Minutes} became {Seconds}",
                minutes,
                settings.Callouts.AmbientSeconds);
        }

        // Humor was one toggle for the cores and is now a level and a frequency per group.
        if (settings.Persona.Humor is { } humor)
        {
            settings = settings with
            {
                Persona = settings.Persona with
                {
                    CoreHumor = humor ? LegacyHumorLevel : 0,
                    CoreHumorPercent = PersonaSettings.DefaultHumorPercent,
                    Humor = null,
                },
            };

            logger.LogInformation(
                "Humor is now a level and a frequency; the cores start at {Level} and {Percent}%",
                settings.Persona.CoreHumor,
                settings.Persona.CoreHumorPercent);
        }

        // The panel pitch was the whole tilt angle and is now a trim on top of one derived from distance and
        // drop, so every value already on disk means something else than it did.
        if (settings.Vr.PitchRepaired < PitchRepair)
        {
            settings = settings with
            {
                Vr = settings.Vr with
                {
                    Panel = Retrim(settings.Vr.Panel),
                    Mini = Retrim(settings.Vr.Mini),
                    PitchRepaired = PitchRepair,
                },
            };

            logger.LogInformation(
                "The VR panel pitch is now a trim on a derived tilt; panel became {Panel:0.0}° and mini {Mini:0.0}°",
                settings.Vr.Panel.Pitch,
                settings.Vr.Mini.Pitch);
        }

        // Opacity was one of the six settings each surface kept a copy of, and is now one knob for both.
        if (settings.Vr.OpacityShared < OpacitySharing)
        {
            var shared = Shared(settings.Vr.Panel.Opacity, settings.Vr.Mini.Opacity);

            settings = settings with
            {
                Vr = settings.Vr with { Opacity = shared, OpacityShared = OpacitySharing },
            };

            logger.LogInformation(
                "Panel opacity is now one setting for both surfaces; {Panel:0.00} and {Mini:0.00} became {Shared:0.00}",
                settings.Vr.Panel.Opacity,
                settings.Vr.Mini.Opacity,
                shared);
        }

        // The mini panel gained an avatar as wide as it is tall, so a quad at the old default width would draw
        // its text smaller.
        if (settings.Vr.MiniWidened < MiniWidening)
        {
            var mini = settings.Vr.Mini;
            var widened = mini.Width == WhatMiniWidthUsedToDefaultTo && string.IsNullOrWhiteSpace(mini.Pixels);

            settings = settings with
            {
                Vr = settings.Vr with
                {
                    Mini = widened ? mini with { Width = VrSurfaceSettings.MiniWidth } : mini,
                    MiniWidened = MiniWidening,
                },
            };

            if (widened)
            {
                logger.LogInformation(
                    "The VR mini panel now carries its avatar; its width went from {Old} m to {New} m",
                    WhatMiniWidthUsedToDefaultTo,
                    VrSurfaceSettings.MiniWidth);
            }
        }

        if (stamp
            && published is { } now
            && !StalenessDefaultShipped.IsNewerThan(now)
            && (!ReleaseVersion.TryParse(previousVersion, out var before) || StalenessDefaultShipped.IsNewerThan(before))
            && settings.Trade.MaxPriceAgeHours == WhatPriceAgeUsedToDefaultTo)
        {
            settings = settings with { Trade = settings.Trade with { MaxPriceAgeHours = new TradeSettings().MaxPriceAgeHours } };

            logger.LogInformation(
                "The default price age is now three days; {Old} hours became {New}",
                WhatPriceAgeUsedToDefaultTo,
                settings.Trade.MaxPriceAgeHours);
        }

        if (stamp
            && published is { } current
            && !VariationsDefaultShipped.IsNewerThan(current)
            && (!ReleaseVersion.TryParse(previousVersion, out var earlier) || VariationsDefaultShipped.IsNewerThan(earlier))
            && settings.Llm.RewordPercent == WhatVariationsUsedToDefaultTo)
        {
            settings = settings with { Llm = settings.Llm with { RewordPercent = new LlmSettings().RewordPercent } };

            logger.LogInformation(
                "The default for Variations changed; {Old} percent became {New}",
                WhatVariationsUsedToDefaultTo,
                settings.Llm.RewordPercent);
        }

        if (stamp)
        {
            Save(settings);
        }

        logger.LogInformation("Loaded settings from {Path}", paths.SettingsFile);
        return settings;
    }

    /// <summary>Drops the core nickname keys, which no build reads, so they are not named as unknown.</summary>
    private static readonly ReleaseVersion StalenessDefaultShipped = new(1, 59, 1);

    private const int WhatPriceAgeUsedToDefaultTo = 720;

    private static readonly ReleaseVersion VariationsDefaultShipped = new(1, 93, 6);

    private const int WhatVariationsUsedToDefaultTo = 50;

    private static PersonaSettings WithoutShipName(PersonaSettings persona)
    {
        if (persona.Extra is not { Count: > 0 } extra)
        {
            return persona;
        }

        var removed = extra.Remove("shipName");
        removed |= extra.Remove("keepShipName");

        return removed ? persona with { Extra = extra.Count > 0 ? extra : null } : persona;
    }

    /// <summary>
    /// What runs with no readable settings file. Base stays selected when it is on disk, so a newer default
    /// downloads nothing unasked.
    /// </summary>
    public D47Settings Defaults()
    {
        var fresh = new D47Settings();
        var file = SpeechModels.Find(SpeechModels.BaseId)!.FileName;

        return files.Stat(Path.Combine(paths.Data, "models", file)) is null
            ? fresh
            : fresh with { Listening = fresh.Listening with { Model = SpeechModels.BaseId } };
    }

    /// <summary>
    /// Drops each story character's choice or pairing that names a voice OpenAI has withdrawn. The voice list
    /// repair covers the cores and the ship, not these.
    /// </summary>
    private D47Settings WithoutWithdrawnStoryVoices(D47Settings settings)
    {
        if (!settings.StoryVoices.Values.Any(Withdrawn)
            && !settings.StoryVoicePairings.Values.Any(paired => paired.Values.Any(Withdrawn)))
        {
            return settings;
        }

        logger.LogInformation("Removing story character voices that OpenAI has withdrawn");

        return settings with
        {
            StoryVoices = Kept(settings.StoryVoices),
            StoryVoicePairings = settings.StoryVoicePairings.ToDictionary(
                pair => pair.Key,
                pair => (IReadOnlyDictionary<string, StoryVoiceChoice>)Kept(pair.Value),
                StringComparer.OrdinalIgnoreCase),
        };

        static Dictionary<string, StoryVoiceChoice> Kept(IReadOnlyDictionary<string, StoryVoiceChoice> voices) =>
            voices.Where(pair => !Withdrawn(pair.Value)).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

        static bool Withdrawn(StoryVoiceChoice choice) =>
            string.Equals(choice.Provider, TtsProviderCatalog.OpenAiId, StringComparison.OrdinalIgnoreCase)
            && TtsProviderCatalog.WithdrawnOpenAiVoiceIds.Contains(choice.Voice, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The Guardian voice effects that were saved as a bool apiece, by id.</summary>
    private static readonly string[] GuardianVoiceBools =
        ["cylon", "pitchDown", "octaveDown", "chorus", "comb", "ringMod", "glitch", "reverb"];

    /// <summary>
    /// The Guardian voice bools, which now arrive in <see cref="SpeechSettings.Extra"/>, as the effects they
    /// ticked in the default order at default levels where the file has no effect list; removed either way.
    /// </summary>
    private SpeechSettings GuardianVoiceFromBools(SpeechSettings speech)
    {
        if (speech.Extra is not { Count: > 0 } extra)
        {
            return speech;
        }

        var ticked = new HashSet<string>(StringComparer.Ordinal);
        var found = false;

        foreach (var id in GuardianVoiceBools)
        {
            var key = $"guardianVoice{char.ToUpperInvariant(id[0])}{id[1..]}";

            if (extra.Remove(key, out var value))
            {
                found = true;

                if (value.ValueKind == JsonValueKind.True)
                {
                    ticked.Add(id);
                }
            }
        }

        if (!found)
        {
            return speech;
        }

        speech = speech with { Extra = extra.Count > 0 ? extra : null };

        if (speech.GuardianVoice.Effects is not null)
        {
            return speech;
        }

        logger.LogInformation(
            "The Guardian voice effects are now one ordered list; ticked: {Ticked}",
            ticked.Count > 0 ? string.Join(", ", ticked) : "none");

        return speech with
        {
            GuardianVoice = speech.GuardianVoice with
            {
                Effects = [.. Audio.GuardianVoice.Defaults.Select(effect => effect with { Ticked = ticked.Contains(effect.Id) })],
            },
        };
    }

    /// <summary>Which revision of the shared-opacity repair this build performs.</summary>
    private const int OpacitySharing = 1;

    /// <summary>Which of the two old values becomes the one.</summary>
    private static double Shared(double panel, double mini)
    {
        const double WhatOpacityDefaultsTo = 0.95;

        if (panel != WhatOpacityDefaultsTo)
        {
            return panel;
        }

        return mini != WhatOpacityDefaultsTo ? mini : WhatOpacityDefaultsTo;
    }

    /// <summary>Which revision of the pitch repair this build performs.</summary>
    private const int PitchRepair = 1;

    /// <summary>Which revision of the mini-width repair this build performs.</summary>
    private const int MiniWidening = 1;

    /// <summary>The mini quad's default width before it carried an avatar.</summary>
    private const double WhatMiniWidthUsedToDefaultTo = 0.34;

    /// <summary>The cores' level for a file that had humor switched on.</summary>
    private const int LegacyHumorLevel = 3;

    /// <summary>What the old pitch was in absolute degrees, expressed as a trim on the derived tilt.</summary>
    private static VrSurfaceSettings Retrim(VrSurfaceSettings surface)
    {
        const double WhatPitchUsedToDefaultTo = 12;

        if (surface.Pitch == WhatPitchUsedToDefaultTo)
        {
            return surface with { Pitch = 0 };
        }

        var derived = Vr.VrPlacementMath.EyeFacingPitch(
            (float)surface.Distance,
            (float)surface.Drop) * 180d / Math.PI;

        return surface with { Pitch = surface.Pitch - derived };
    }

    /// <summary>
    /// Every key the document carried that no property claimed, by its path through the document
    /// (#368).
    /// </summary>
    private static void Collect(
        object node, string path, List<string> found, List<IDictionary<string, JsonElement>> bags)
    {
        foreach (var property in node.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (!property.CanRead || !property.CanWrite || property.GetIndexParameters().Length > 0)
            {
                continue;
            }

            if (property.GetValue(node) is not { } value)
            {
                continue;
            }

            if (property.IsDefined(typeof(JsonExtensionDataAttribute), inherit: true))
            {
                if (value is IDictionary<string, JsonElement> { Count: > 0 } bag)
                {
                    found.AddRange(bag.Keys.Select(key => path.Length == 0 ? key : $"{path}.{key}"));
                    bags.Add(bag);
                }

                continue;
            }

            var name = JsonNamingPolicy.CamelCase.ConvertName(property.Name);
            Descend(value, path.Length == 0 ? name : $"{path}.{name}", found, bags);
        }
    }

    /// <summary>
    /// One value: a settings record is walked, a list of them is walked by index, a dictionary of them
    /// by key, and anything else — a number, a string, an enum — holds no bag and is left alone.
    /// </summary>
    private static void Descend(
        object value, string path, List<string> found, List<IDictionary<string, JsonElement>> bags)
    {
        var type = value.GetType();

        if (type.Assembly == typeof(D47Settings).Assembly && !type.IsEnum)
        {
            Collect(value, path, found, bags);
            return;
        }

        // A dictionary's value is where a record — and so a bag — can be: the voices kept per provider are
        // exactly that shape.
        if (value is IDictionary map)
        {
            foreach (DictionaryEntry entry in map)
            {
                if (entry.Value is { } held)
                {
                    Descend(held, $"{path}.{entry.Key}", found, bags);
                }
            }

            return;
        }

        if (value is not IEnumerable items || value is string)
        {
            return;
        }

        var index = 0;

        foreach (var item in items)
        {
            if (item is not null)
            {
                Descend(item, $"{path}[{index}]", found, bags);
            }

            index++;
        }
    }

    public void Save(D47Settings settings)
    {
        files.WriteText(paths.SettingsFile, JsonSerializer.Serialize(settings, Json));
        logger.LogInformation("Wrote settings to {Path}", paths.SettingsFile);
    }
}
