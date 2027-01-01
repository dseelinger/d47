using D47.Core.Callouts;
using D47.Core.Configuration;
using D47.Core.Input;
using D47.Core.Journal;
using Xunit;

namespace D47.Core.Tests.Callouts;

/// <summary>The two lines that tell a Commander not to rebind, each said once (#3077).</summary>
public class LostBindingsAreWarnedOfOnceTests
{
    private const string Missing =
        "Elite could not find a controller your bindings use. Do not rebind: close Elite, connect it and start again.";

    private static readonly string Bindings = Path.GetFullPath("bindings");

    private static readonly DateTimeOffset Now = new(3311, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static CalloutContext Tick(bool priming = false) =>
        new(Now, priming, null, GameStatus.Unknown, NavRoute.None, []);

    private static List<string> Said(BindingLossCallout callout, bool priming = false) =>
        [.. callout.Examine(Tick(priming)).Select(announcement => announcement.Text)];

    private static ActivePreset Preset(string name, params string[] folders) =>
        new(name, Path.Combine([.. folders, name + ".binds"]));

    [Fact]
    public void AMissingControllerIsSaidOnceForEachRunOfElite()
    {
        var missing = new MissingControllers(Now, ["4098BD65"]);
        var callout = new BindingLossCallout(() => missing, () => null);

        Assert.Empty(Said(callout, priming: true));
        Assert.Equal([Missing], Said(callout));
        Assert.Empty(Said(callout));

        missing = new MissingControllers(Now, ["4098BD65"]);
        Assert.Empty(Said(callout));

        missing = new MissingControllers(Now.AddHours(1), ["4098BD65"]);
        Assert.Equal([Missing], Said(callout));
    }

    [Fact]
    public void ARestartOfD47DoesNotRepeatTheLineForTheSameRun()
    {
        string? remembered = null;

        BindingLossCallout Start() => new(() => new MissingControllers(Now, []), () => null)
        {
            LastSaidRun = () => remembered,
            RememberSaidRun = run => remembered = run,
        };

        Assert.Equal([Missing], Said(Start()));
        Assert.Empty(Said(Start()));
    }

    [Fact]
    public void AFallbackIsSaidOnceForEachChange()
    {
        var fallback = new PresetFallback("Custom", ["sim pit", "travel"]);
        var callout = new BindingLossCallout(() => null, () => fallback);

        Assert.Equal(
            ["Elite has switched from your Custom bindings to a default set. Do not rebind. Your saved profiles are sim pit and travel."],
            Said(callout));
        Assert.Empty(Said(callout));

        fallback = new PresetFallback("Custom", ["sim pit", "travel"]);
        Assert.Single(Said(callout));
    }

    [Fact]
    public void WithNoSavedProfilesTheSentenceIsLeftOut() =>
        Assert.Equal(
            "Elite has switched from your Custom bindings to a default set. Do not rebind.",
            BindingLossCallout.FallbackLine(new PresetFallback("Custom", [])));

    [Fact]
    public void OneSavedProfileIsInTheSingular() =>
        Assert.EndsWith(
            "Do not rebind. Your saved profile is sim pit.",
            BindingLossCallout.FallbackLine(new PresetFallback("Custom", ["sim pit"])),
            StringComparison.Ordinal);

    [Theory]
    [InlineData(1, "I kept a copy: say \"list my binding profiles\".")]
    [InlineData(2, "I kept copies: say \"list my binding profiles\".")]
    public void WithOnlyAutomaticCopiesItSaysHowToFindThem(int copies, string expected) =>
        Assert.Equal(
            "Elite has switched from your Custom bindings to a default set. Do not rebind. " + expected,
            BindingLossCallout.FallbackLine(new PresetFallback("Custom", [], copies)));

    [Theory]
    [InlineData("Your saved profile is sim pit.", "sim pit")]
    [InlineData("Your saved profiles are sim pit and travel.", "sim pit", "travel")]
    public void WithSavedProfilesTheCopiesAreNotMentioned(string expected, params string[] profiles) =>
        Assert.Equal(
            "Elite has switched from your Custom bindings to a default set. Do not rebind. " + expected,
            BindingLossCallout.FallbackLine(new PresetFallback("Custom", profiles, 3)));

    [Fact]
    public void OnlyAutomaticCopiesAreCounted()
    {
        string[] names =
            [BindingProfiles.BeforeLastLoad, "sim pit", "automatic 2026-12-04 1831", "automatic 2026-12-04 1830"];

        Assert.Equal(2, PresetFallback.CopiesBefore(names, _ => false));
        Assert.Equal(0, PresetFallback.CopiesBefore([BindingProfiles.BeforeLastLoad], _ => false));
    }

    [Fact]
    public void ACopyMadeBecauseOfTheSwitchIsNotCounted()
    {
        const string Newest = "automatic 2026-12-04 1831";

        Assert.Equal(1, PresetFallback.CopiesBefore([Newest, "automatic 2026-12-04 1830"], name => name == Newest));
        Assert.Equal(0, PresetFallback.CopiesBefore([Newest], name => name == Newest));
    }

    [Fact]
    public void TheSetKeptBeforeTheLastLoadIsNotNamed() =>
        Assert.Equal(["sim pit"], PresetFallback.Named([BindingProfiles.BeforeLastLoad, "sim pit"]));

    [Fact]
    public void OnlyACustomPresetGivingWayToAShippedOneIsAFallback()
    {
        var custom = Preset("Custom.4.2", Bindings);
        var other = Preset("Travel.4.2", Bindings);
        var shipped = Preset("KeyboardMouseOnly", Path.GetFullPath("game"), "ControlSchemes");
        var sibling = Preset("Custom", Bindings + "-old");

        Assert.True(PresetFallback.IsFallback(custom, shipped, Bindings));
        Assert.True(PresetFallback.IsFallback(custom, shipped, Bindings + Path.DirectorySeparatorChar));
        Assert.True(PresetFallback.IsFallback(custom, sibling, Bindings));
        Assert.False(PresetFallback.IsFallback(custom, other, Bindings));
        Assert.False(PresetFallback.IsFallback(shipped, custom, Bindings));
        Assert.False(PresetFallback.IsFallback(shipped, shipped, Bindings));
        Assert.False(PresetFallback.IsFallback(custom with { SourceFile = null }, shipped, Bindings));
        Assert.False(PresetFallback.IsFallback(custom, shipped with { SourceFile = null }, Bindings));
    }

    [Fact]
    public void TheSwitchIsOnByDefaultAndSilencesBoth()
    {
        Assert.True(new CalloutSettings().BindingLoss);

        var (engine, settings) = ShippedCatalogue.Build(
            missingControllers: () => new MissingControllers(Now, []),
            presetFallback: () => new PresetFallback("Custom", []));

        settings.Replace("test", current => current with { Callouts = current.Callouts with { BindingLoss = false } });
        ShippedCallouts.Apply(engine, settings, Now);
        engine.Tick(Tick());
        Assert.DoesNotContain(engine.Drain(), IsOurs);

        settings.Replace("test", current => current with { Callouts = current.Callouts with { BindingLoss = true } });
        ShippedCallouts.Apply(engine, settings, Now);
        engine.Tick(Tick());
        Assert.Equal(2, engine.Drain().Count(IsOurs));

        static bool IsOurs(Announcement announcement) =>
            announcement.Key is BindingLossCallout.MissingKey or BindingLossCallout.FallbackKey;
    }
}
