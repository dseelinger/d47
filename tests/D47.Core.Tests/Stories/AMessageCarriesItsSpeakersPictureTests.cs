using D47.Core.Configuration;
using D47.Core.Messages;
using D47.Core.Stories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;
using D47.Core.Interface;

namespace D47.Core.Tests.Stories;

/// <summary>
/// A line from a primary cast member carries its picture; another member's carries one when its picture is on disk; a line
/// from no cast member carries none. The message keeps the picture name across a reload.
/// </summary>
public sealed class AMessageCarriesItsSpeakersPictureTests
{
    private readonly MemoryInstall _install = new();

    private readonly SpeakerPictures _pictures;

    public AMessageCarriesItsSpeakersPictureTests() => _pictures = new SpeakerPictures(_install.Files, _install.Paths);

    private static StorySpeakerShown Ren => StorySpeakerShown.Of(Id, Written.Member(DockHand)!);

    [Fact]
    public void APrimaryMembersLineCarriesItsPicture() =>
        Assert.Equal($"{Id}.dock-hand", _pictures.For(Ren with { Primary = true }));

    [Fact]
    public void AnotherMembersLineCarriesAPictureOnDisk()
    {
        Assert.Null(_pictures.For(Ren));

        _install.Files.WriteBytes(_pictures.Default($"{Id}.dock-hand"), [1]);

        Assert.Equal($"{Id}.dock-hand", _pictures.For(Ren));
    }

    [Fact]
    public void ASpeakerWithNoCastMemberCarriesNone() => Assert.Null(_pictures.For(null));

    [Fact]
    public void TheMessageKeepsItsPictureAcrossAReload()
    {
        var path = Path.Combine(_install.Root, "messages.json");
        var files = _install.Files;
        new MessageStore(path, files, NullLogger<MessageStore>.Instance)
            .Post("Ren", "Ride Along", "Mind the hatch.", Now, picture: $"{Id}.dock-hand");

        Assert.Equal($"{Id}.dock-hand", Assert.Single(new MessageStore(path, files, NullLogger<MessageStore>.Instance).All).Picture);
    }

    [Theory]
    [InlineData("../secrets")]
    [InlineData("a\\b")]
    [InlineData("")]
    public void APathIsNotAPictureName(string picture)
    {
        Assert.False(SpeakerPictures.IsName(picture));
        Assert.Null(_pictures.Find(picture));
    }

    [Fact]
    public void ThePicturesYouChoseAreDisclosedAsKeptHere()
    {
        Assert.Contains(EgressDisclosure.ChosenPictures, EgressDisclosure.Ids);
        Assert.False(EgressDisclosure.Entry(EgressDisclosure.ChosenPictures, new D47Settings(), llmKeyPresent: false).Active);
    }
}
