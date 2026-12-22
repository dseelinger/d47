using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using D47.Core.Stories;
using Xunit;

namespace D47.App.Tests.Stories;

/// <summary>
/// A picture on disk is fetched again when the list's card carries a <c>pictureSha256</c> that its file does not match,
/// and only then (#2998).
/// </summary>
[Trait("Category", "Integration")]
public sealed class ARepublishedPictureReplacesTheOneOnDiskTests
{
    /// <summary>A member who is not primary, so no card lists this picture in <c>castPictures</c>.</summary>
    private const string Picture = "the-test-story.ren";

    private const string PictureFile = Picture + ".jpg";

    private static readonly byte[] Old = [1, 1, 1];

    private static readonly byte[] New = [2, 2, 2];

    [Fact]
    public async Task APictureWhoseHashDiffersIsReplacedBeforeTheRedraw()
    {
        using var release = Holding(Old, Hash(New));
        var drawn = Array.Empty<byte>();
        var downloader = release.Downloader();
        downloader.Landed += () => drawn = OnDisk(release);

        await downloader.AskForList();

        Assert.Equal(New, drawn);
        Assert.Equal(1, release.Asked.Count(file => file == PictureFile));
    }

    [Fact]
    public async Task APictureThatMatchesIsNotFetched()
    {
        using var release = Holding(Old, Hash(Old));

        await release.Downloader().AskForList();

        Assert.DoesNotContain(PictureFile, release.Asked);
        Assert.Equal(Old, OnDisk(release));
    }

    [Fact]
    public async Task AFailedFetchLeavesThePictureAndTheNextOneIsStillReplaced()
    {
        const string Other = "the-test-story.yui";
        using var release = Holding(Old, Hash(New), (Other, Hash(New)));
        release.Fail(PictureFile);
        release.Serve(Other + ".jpg", New);
        File.WriteAllBytes(Path.Combine(release.Folder, Other + ".jpg"), Old);

        await release.Downloader().AskForList();

        Assert.Contains(PictureFile, release.Asked);
        Assert.Equal(Old, OnDisk(release));
        Assert.Equal(New, File.ReadAllBytes(Path.Combine(release.Folder, Other + ".jpg")));
        Assert.Empty(Directory.GetFiles(release.Folder, "*.part"));
    }

    [Fact]
    public async Task ADownloadThatDoesNotMatchTheCardLeavesThePicture()
    {
        using var release = Holding(Old, Hash([3, 3, 3]));

        await release.Downloader().AskForList();

        Assert.Contains(PictureFile, release.Asked);
        Assert.Equal(Old, OnDisk(release));
        Assert.Empty(Directory.GetFiles(release.Folder, "*.part"));
    }

    [Fact]
    public async Task APictureNotOnDiskIsNotFetchedWithTheList()
    {
        using var release = Holding(null, Hash(New));

        await release.Downloader().AskForList();

        Assert.DoesNotContain(PictureFile, release.Asked);
    }

    [Fact]
    public async Task ACardWithNoPictureHashesLeavesThePicture()
    {
        using var release = Holding(Old, null);

        await release.Downloader().AskForList();

        Assert.DoesNotContain(PictureFile, release.Asked);
        Assert.Equal(Old, OnDisk(release));
    }

    [Fact]
    public async Task ANameThatIsNotAFileNameIsNotAskedFor()
    {
        using var release = Holding(Old, Hash(Old), ("../escape", Hash(New)));

        await release.Downloader().AskForList();

        Assert.DoesNotContain(release.Asked, file => file.Contains("escape", StringComparison.Ordinal));
    }

    /// <summary>A release serving the new picture under a card with <paramref name="hash"/>, and an install holding <paramref name="onDisk"/>.</summary>
    private static StoryRelease Holding(byte[]? onDisk, string? hash, params (string Picture, string Hash)[] others)
    {
        var release = new StoryRelease();
        ServeIndex(release, hash is null ? null : [(Picture, hash), .. others]);
        release.Serve(PictureFile, New);

        if (onDisk is not null)
        {
            File.WriteAllBytes(Path.Combine(release.Folder, PictureFile), onDisk);
        }

        return release;
    }

    internal static void ServeIndex(StoryRelease release, IReadOnlyList<(string Picture, string Hash)>? hashes)
    {
        var card = JsonSerializer.SerializeToNode(StoryFixture.Story, JsonSerializerOptions.Web)!.AsObject();

        if (hashes is not null)
        {
            card["pictureSha256"] = new JsonObject(hashes.Select(pair => KeyValuePair.Create(pair.Picture, (JsonNode?)pair.Hash)));
        }

        release.Serve(StoryCatalog.IndexFile, JsonSerializer.SerializeToUtf8Bytes(new JsonArray(card)));
    }

    internal static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static byte[] OnDisk(StoryRelease release) => File.ReadAllBytes(Path.Combine(release.Folder, PictureFile));
}
