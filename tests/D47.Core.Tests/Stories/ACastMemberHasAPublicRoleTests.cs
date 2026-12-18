using D47.Core.Stories;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>A cast member's role reaches the member the Commander meets.</summary>
public sealed class ACastMemberHasAPublicRoleTests
{
    private const string Role = "the dock hand who knows the old address";

    private static readonly StorySecret WithRole = Secret with
    {
        Cast = [.. Secret.Cast.Select(member => member with { Role = Role })],
    };

    [Fact]
    public void TheRoleReachesTheMemberTheCommanderMeets()
    {
        var member = WithRole.Cast.Single();

        Assert.Equal(Role, member.Role);
        Assert.Equal("Ren", member.Shown(WithRole.Id, null).Name);
    }
}
