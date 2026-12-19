using Avalonia.Media.Imaging;
using Avalonia.Headless.XUnit;
using D47.Core.Interface;
using Xunit;

namespace D47.App.Tests;

/// <summary>The portraits of the Narrator and of the Commander who speaks in stories are shipped, and decode at 512 by 512.</summary>
[Trait("Category", "Integration")]
public sealed class TheStorysSharedSpeakersShipAPortraitTests
{
    [AvaloniaTheory]
    [InlineData(SpeakerPictures.Narrator)]
    [InlineData(SpeakerPictures.StoryCommander)]
    public void ThePortraitDecodesAt512By512(string name)
    {
        var path = Path.Combine(AppSource.RepositoryRoot(), "assets", "portraits", name + ".jpg");

        Assert.True(File.Exists(path), $"assets/portraits/{name}.jpg is missing");

        using var stream = File.OpenRead(path);
        using var bitmap = new Bitmap(stream);

        Assert.Equal(512, bitmap.PixelSize.Width);
        Assert.Equal(512, bitmap.PixelSize.Height);
    }
}
