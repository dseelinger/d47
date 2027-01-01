using D47.Core.Input;

namespace D47.Core.Capabilities.Builtin;

/// <summary>Named copies of Elite's control bindings, saved and loaded by voice (#80).</summary>
public static class BindingProfilesCapability
{
    public const string Id = "binding-profiles";

    public const string ListKey = "binding-profiles.list";

    public const string SaveTool = "save_binding_profile";

    public const string LoadTool = "load_binding_profile";

    /// <param name="profiles">The saved profiles, or null under the designer and in tests that are not about them.</param>
    public static CapabilityDescriptor Create(BindingProfiles? profiles = null) => new()
    {
        Id = Id,
        Group = "Acting on the game",
        Name = "Binding profiles",
        Summary = "Save Elite's control bindings under a name and put them back when the hardware changes.",
        Examples = ["save these bindings as sim pit", "load the sim pit bindings", "list my binding profiles"],
        Keywords = ["list my binding profiles", "what binding profiles do i have"],
        Display = new CapabilityDisplay { PanelTitle = "Binding profiles", Order = 67 },
        Settings = [ListRow(profiles)],
        Tools =
        [
            // Argument-free and first, so the keywords above reach it with no model in the path.
            new ToolDefinition
            {
                Name = "list_binding_profiles",
                Exercise =
                    "Say \"list my binding profiles\". The reply names each saved profile, or says there are "
                    + "none, then the automatic copies.",
                Description = "Report the names of the Commander's saved binding profiles and the automatic copies.",
                Handler = (_, _) => Task.FromResult(ToolResult.Ok(Summarise(profiles))),
            },

            new ToolDefinition
            {
                Name = SaveTool,
                Exercise =
                    "Say \"save these bindings as test\". The reply confirms the profile \"test\".",
                Description =
                    "Save Elite's current control bindings under a name, replacing a profile of that name.",
                Parameters =
                [
                    ToolParameter.Text(
                        "name",
                        "What to call the profile: letters, digits, spaces, hyphens and underscores.",
                        required: true),
                ],
                Handler = (arguments, _) => Task.FromResult(Run(profiles, arguments, (store, name) => store.Save(name))),
            },

            new ToolDefinition
            {
                Name = LoadTool,
                Exercise =
                    "With a profile \"test\" saved, say \"load the test bindings\". The reply confirms, and "
                    + "the set it replaced is kept as the before-last-load profile. With Elite running, the "
                    + "reply says to open Options, Controls in Elite and press Cancel.",
                Description =
                    "Copy a saved binding profile back into Elite's bindings folder, keeping the set it "
                    + "replaces as \"" + BindingProfiles.BeforeLastLoad + "\". Elite reads them when it "
                    + "next starts, or when the Commander opens Options, Controls and presses Cancel.",
                Parameters =
                [
                    ToolParameter.Text("name", "Which saved profile.", required: true),
                ],
                Handler = (arguments, _) => Task.FromResult(Run(profiles, arguments, (store, name) => store.Load(name))),
            },
        ],
    };

    /// <summary>The arguments the save and load tools take.</summary>
    public static ToolArguments ArgumentsFor(string name) =>
        new(new Dictionary<string, string>(StringComparer.Ordinal) { ["name"] = name });

    private static SettingRow ListRow(BindingProfiles? profiles) => new()
    {
        Key = ListKey,
        Label = "Saved binding profiles",
        Help = "Named copies of Elite's bindings. Save and Load here, or say \"save these bindings as\" and a "
               + "name, or \"load the\" name \"bindings\". Elite reads a loaded profile when it "
               + "next starts, or when you open Options, Controls and press Cancel. "
               + "D47 also copies the bindings by itself when they change, and keeps the last five copies.",
        Kind = SettingKind.Info,
        DocsAnchor = "saving-loading-and-deleting",
        Binding = new SettingBinding { Read = _ => Summarise(profiles) },
    };

    private static ToolResult Run(
        BindingProfiles? profiles,
        ToolArguments arguments,
        Func<BindingProfiles, string, BindingProfileOutcome> act)
    {
        if (profiles is null)
        {
            return ToolResult.Error("Binding profiles are not available here.");
        }

        if (!arguments.TryGetString("name", out var name) || string.IsNullOrWhiteSpace(name))
        {
            return ToolResult.Error("A binding profile needs a name.");
        }

        var outcome = act(profiles, name);

        return outcome.Done ? ToolResult.Ok(outcome.Reply) : ToolResult.Error(outcome.Reply);
    }

    private static string Summarise(BindingProfiles? profiles)
    {
        var names = (profiles?.Names ?? []).ToLookup(BindingProfiles.IsAutomatic);
        var own = names[false].ToArray();
        var automatic = names[true].ToArray();

        var saved = own.Length > 0
            ? $"{own.Length} saved: {string.Join(", ", own)}."
            : "No binding profiles saved yet.";

        return automatic.Length switch
        {
            0 => saved,
            1 => $"{saved} 1 automatic copy: {automatic[0]}.",
            _ => $"{saved} {automatic.Length} automatic copies: {string.Join(", ", automatic)}.",
        };
    }
}
