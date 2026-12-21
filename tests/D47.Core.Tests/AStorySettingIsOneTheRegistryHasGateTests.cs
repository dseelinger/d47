using System.Globalization;
using System.Text;
using D47.Core.Capabilities;
using D47.Core.Configuration;
using D47.Core.Persona;
using D47.TestSupport;
using Xunit;

namespace D47.Core.Tests;

public partial class DocumentationGateTests
{
    private const string StorySettingsTable = "src/D47.Core/Knowledge/StorySettings.tsv";

    /// <summary>With <c>D47_WRITE_STORY_SETTINGS=1</c> it writes the table instead of comparing it.</summary>
    [Trait("Category", "Gate")]
    [Fact]
    public void EveryStorySettingIsOneTheRegistryHas()
    {
        var path = Path.Combine(RepositoryFolder.Root(), StorySettingsTable);
        var surface = TestSurface.For(new MemoryInstall(), everyOptionalSurface: true);
        var table = new StringBuilder()
            .Append("# Written from the setting rows by the test EveryStorySettingIsOneTheRegistryHas. Do not edit by hand; run it with D47_WRITE_STORY_SETTINGS=1.\n")
            .Append("# key\tkind\tminimum\tmaximum\tnames a system\tchoices, empty when they differ from one PC to another\n");

        foreach (var row in surface.Settings.Sections.SelectMany(section => section.Rows).OrderBy(row => row.Key, StringComparer.Ordinal))
        {
            table.AppendJoin(
                '\t',
                row.Key,
                row.Kind,
                (row.Minimum ?? Limit(row, -1_000_000_000))?.ToString(CultureInfo.InvariantCulture),
                (row.Maximum ?? Limit(row, 1_000_000_000))?.ToString(CultureInfo.InvariantCulture),
                row.NamesASystem ? "yes" : "",
                string.Join('|', ChoicesOf(row))).Append('\n');
        }

        if (Environment.GetEnvironmentVariable("D47_WRITE_STORY_SETTINGS") == "1")
        {
            File.WriteAllText(path, table.ToString());
        }

        Assert.True(
            table.ToString() == File.ReadAllText(path).ReplaceLineEndings("\n"),
            $"{StorySettingsTable} does not match the setting rows. Run this test with D47_WRITE_STORY_SETTINGS=1 and commit the file.");
    }

    /// <summary>The furthest number a row stores as given, of <paramref name="furthest"/> steps from its default; null when it stores every one.</summary>
    private static double? Limit(SettingRow row, long furthest)
    {
        if (row is not { Kind: SettingKind.Number, Binding: { Write: { } write } binding }
            || !double.TryParse(binding.Read(D47Settings.Defaults), NumberStyles.Float, CultureInfo.InvariantCulture, out var start))
        {
            return null;
        }

        string At(long steps) => (start + (steps * row.Step)).ToString(row.NumberFormat, CultureInfo.InvariantCulture);
        bool Keeps(long steps) => binding.Read(write(D47Settings.Defaults, At(steps))) == At(steps);

        if (Keeps(furthest))
        {
            return null;
        }

        var (kept, refused) = (0L, furthest);

        while (Math.Abs(refused - kept) > 1)
        {
            var middle = (kept + refused) / 2;
            (kept, refused) = Keeps(middle) ? (middle, refused) : (kept, middle);
        }

        return double.Parse(At(kept), CultureInfo.InvariantCulture);
    }

    /// <summary>The choices a row has on every PC. The cores' rows also offer the Commander's own, which are left out.</summary>
    private static IReadOnlyList<string> ChoicesOf(SettingRow row) => row switch
    {
        { Kind: not SettingKind.Choice } or { AllowsFreeText: true } => [],
        { Key: "persona.id" } => Cores,
        { Key: "persona.shipCore" } => ["nobody", .. Cores],
        { ChoiceSource: null } => row.Choices,
        _ => [],
    };

    private static IReadOnlyList<string> Cores => [.. PersonaCatalog.Stocked.Select(core => core.Id)];
}
