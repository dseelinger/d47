using System.Globalization;
using D47.Core.Capabilities;

namespace D47.Core.Stories;

/// <summary>One setting as a story's check knows it.</summary>
/// <param name="Choices">The values a choice takes; empty when the check cannot know them, such as the voices on one PC.</param>
public sealed record StorySetting(
    string Key,
    SettingKind Kind,
    IReadOnlyList<string> Choices,
    double? Minimum,
    double? Maximum,
    bool NamesASystem);

/// <summary>
/// The settings d47 has, for checking a story where no capability registry is built. Read from <c>StorySettings.tsv</c>,
/// which is written from the registry by <c>EveryStorySettingIsOneTheRegistryHas</c>.
/// </summary>
public sealed class StorySettings
{
    private const string Resource = "D47.Core.StorySettings";

    private static readonly Lazy<StorySettings> Shipped = new(() => Parse(Read()), LazyThreadSafetyMode.ExecutionAndPublication);

    private readonly Dictionary<string, StorySetting> _byKey;

    private StorySettings(IEnumerable<StorySetting> settings) => _byKey = settings.ToDictionary(setting => setting.Key, StringComparer.OrdinalIgnoreCase);

    public static StorySettings Default => Shipped.Value;

    /// <summary>Reads the table's text: key, kind, minimum, maximum, whether it names a system, and its choices joined by "|".</summary>
    public static StorySettings Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return new StorySettings(text.ReplaceLineEndings("\n").Split('\n')
            .Where(line => line.Length > 0 && line[0] != '#')
            .Select(line => line.Split('\t'))
            .Select(cells => new StorySetting(
                cells[0],
                Enum.Parse<SettingKind>(cells[1]),
                cells[5].Split('|', StringSplitOptions.RemoveEmptyEntries),
                Number(cells[2]),
                Number(cells[3]),
                cells[4] == "yes")));
    }

    public StorySetting? Find(string? key) => key is null ? null : _byKey.GetValueOrDefault(key.Trim());

    /// <summary>
    /// What is wrong with a story asking for the setting <paramref name="key"/> to have <paramref name="value"/>, worded to follow
    /// "The objective"; null for nothing, and for no key.
    /// </summary>
    public string? Problem(string? key, string? value)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        if (Find(key) is not { } setting)
        {
            return $"names the setting \"{key.Trim()}\", which d47 does not have.";
        }

        return setting.Kind switch
        {
            SettingKind.Secret => $"names {setting.Key}, which is a stored key; a story cannot ask for one.",
            SettingKind.Info => $"names {setting.Key}, which is a button or something d47 reports, and has no value to set.",
            _ when string.IsNullOrWhiteSpace(value) => null,
            SettingKind.Toggle when SettingRow.ToggleValue(value.Trim()) is null => $"gives {setting.Key} the value \"{value.Trim()}\"; it takes on or off.",
            SettingKind.Number when !InRange(setting, value) => $"gives {setting.Key} the value \"{value.Trim()}\"; it takes {Range(setting)}.",
            SettingKind.Choice when setting.Choices.Count > 0 && !setting.Choices.Contains(value.Trim(), StringComparer.OrdinalIgnoreCase) =>
                $"gives {setting.Key} the value \"{value.Trim()}\"; it takes {string.Join(", ", setting.Choices)}.",
            _ => null,
        };
    }

    private static bool InRange(StorySetting setting, string value) =>
        Number(value) is { } number && !(number < setting.Minimum) && !(number > setting.Maximum);

    private static string Range(StorySetting setting) => (setting.Minimum, setting.Maximum) switch
    {
        ({ } least, { } most) => string.Create(CultureInfo.InvariantCulture, $"a number from {least} to {most}"),
        ({ } least, null) => string.Create(CultureInfo.InvariantCulture, $"a number of {least} or more"),
        (null, { } most) => string.Create(CultureInfo.InvariantCulture, $"a number of {most} or less"),
        _ => "a number",
    };

    private static double? Number(string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;

    private static string Read()
    {
        using var stream = typeof(StorySettings).Assembly.GetManifestResourceStream(Resource)
            ?? throw new InvalidOperationException($"{Resource} is not embedded.");
        using var reader = new StreamReader(stream);

        return reader.ReadToEnd();
    }
}
