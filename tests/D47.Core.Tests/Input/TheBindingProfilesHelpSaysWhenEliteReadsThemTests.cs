using D47.Core.Capabilities.Builtin;
using Xunit;

namespace D47.Core.Tests.Input;

public sealed class TheBindingProfilesHelpSaysWhenEliteReadsThemTests
{
    private static string Help => Assert.Single(
        BindingProfilesCapability.Create().Settings,
        row => row.Key == BindingProfilesCapability.ListKey).Help!;

    [Fact]
    public void TheHelpDoesNotSayEliteMustBeClosed() =>
        Assert.DoesNotContain("closed", Help, StringComparison.OrdinalIgnoreCase);

    [Fact]
    public void TheHelpSaysWhenEliteReadsALoadedProfile() =>
        Assert.Contains(
            "Elite reads a loaded profile when it next starts, or when you open Options, Controls and press Cancel.",
            Help,
            StringComparison.Ordinal);
}
