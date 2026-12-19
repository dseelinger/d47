using D47.Core.Stories;
using Xunit;

namespace D47.Core.Tests.Stories;

/// <summary>A story's media file holds one MP3 for each line id and one JPEG for each picture id (#2940, named in #2950).</summary>
public sealed class AStorysMediaFileIsReadByNameTests
{
    private static DownloadedStoryFolder Folder()
    {
        var folder = new DownloadedStoryFolder();
        folder.WriteMedia("sample-title", ("abc.mp3", [1, 2]), ("door.jpg", [3]), ("notes.txt", [4]), ("sub/inner.jpg", [5]), ("..jpg", [6]));
        return folder;
    }

    [Fact]
    public void ARecordingIsFoundByItsLineId()
    {
        var folder = Folder();

        Assert.Equal([1, 2], StoryMedia.Read(folder.Files, folder.Path, new StoryRecording("sample-title", "abc")));
    }

    [Theory]
    [InlineData("sample-title", "missing")]
    [InlineData("sample-title", "")]
    [InlineData("other-story", "abc")]
    public void ALineWithNoRecordingHasNone(string story, string line)
    {
        var folder = Folder();

        Assert.Null(StoryMedia.Read(folder.Files, folder.Path, new StoryRecording(story, line)));
    }

    [Fact]
    public void OnlyPicturesNamedAsPictureIdsAreRead()
    {
        var folder = Folder();
        using var stream = folder.Files.OpenRead(Path.Combine(folder.Path, "sample-title" + StoryMedia.Extension))!;

        var (picture, bytes) = Assert.Single(StoryMedia.Pictures(stream, "sample-title"));

        Assert.Equal("sample-title.door", picture);
        Assert.Equal([3], bytes);
    }
}
