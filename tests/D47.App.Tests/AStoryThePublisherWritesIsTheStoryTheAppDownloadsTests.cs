using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using D47.App.Panel;
using D47.Core.Storage;
using D47.Core.Stories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>
/// Publishes a scratch story through the story site to a fake <c>gh</c>, then has the app's downloader and catalog read what
/// was published: the list, every hash, the sealed text and the media file.
/// </summary>
[Trait("Category", "Integration")]
public sealed class AStoryThePublisherWritesIsTheStoryTheAppDownloadsTests
{
    private const string Id = "sample-title";

    private const string Document =
        """
        # Sample Title

        id: sample-title
        tagline: One sample sentence.
        genre: Whydunit

        ## Genre

        ### Whydunit

        ## Blurb

        The sample blurb.

        ## Cast

        ### narrator

        ### core

        which: kex

        ### pat

        name: Pat Sample
        role: sample mechanic
        who: A sample person.

        ## Beat: B1

        starts:

        pat: B1 starts

        ### Chapter: C1

        starts:

        core: C1 starts

        #### Objective: O1

        do: bounty
        count: 3
        why: O1 why

        ends:

        narrator: O1 ends
        say: oh one ends
        image: a sample door
        """;

    [Fact]
    public async Task TheAppDownloadsAndReadsEverythingTheSitePublishes()
    {
        var temp = Directory.CreateTempSubdirectory("d47-publish-").FullName;

        try
        {
            var document = StoryDocument.Parse(Document.ReplaceLineEndings("\n"));
            Assert.Empty(document.Faults);

            var stories = Path.Combine(temp, "stories");
            var folder = Path.Combine(stories, Id);
            var built = Path.Combine(folder, "build");
            Directory.CreateDirectory(built);
            await File.WriteAllTextAsync(Path.Combine(folder, "story.md"), Document, TestContext.Current.CancellationToken);

            foreach (var (name, text) in new[]
                     {
                         ("card.json", StoryDocument.CardJson(document.Story)),
                         ("story.json", StoryDocument.StoryJson(document.Story)),
                         ("lines.json", StoryDocument.LinesJson(document.Story)),
                         ("assets.json", StoryDocument.AssetsJson(document.Story)),
                         ("report.json", document.ToReportJson()),
                     })
            {
                await File.WriteAllTextAsync(Path.Combine(built, name), text, TestContext.Current.CancellationToken);
            }

            var published = Path.Combine(temp, "published");
            var made = JsonDocument.Parse(await RunSiteAsync(stories, published)).RootElement;

            Assert.Equal("false", made.GetProperty("release").GetProperty("make_latest").GetString());
            Assert.Equal(1, made.GetProperty("number").GetInt32());

            var downloads = Path.Combine(temp, "downloads");
            var downloader = new StoryDownloader(downloads, NullLogger.Instance, new Release(published));

            await downloader.AskForList();

            Assert.True(await downloader.FetchStory(Id), "The downloader did not accept the story's files.");

            var files = new DiskFileSystem();
            var catalog = StoryCatalog.Load(files, downloads);
            var card = Assert.Single(catalog.Cards);

            Assert.Equal((Id, 1, StoryCard.WrittenFormat, "Sample Title", "Whydunit"), (card.Id, card.Number, card.Format, card.Title, card.Genre));
            Assert.Equal("kex", card.Core);
            Assert.Equal("One sample sentence.", card.Tagline);
            Assert.Equal([new StoryCardMember("pat", "Pat Sample", "sample mechanic")], card.Cast);
            Assert.Equal("sample-title.cover", card.Cover);
            Assert.Equal(["sample-title.pat"], card.CastPictures);
            Assert.Equal(Hash(Path.Combine(published, Id + ".sealed")), card.SealedSha256);
            Assert.Equal(Hash(Path.Combine(published, Id + ".media.zip")), card.MediaSha256);
            Assert.Equal(["sample-title.cover", "sample-title.pat"], card.PictureSha256!.Keys.Order());

            foreach (var (picture, sha) in card.PictureSha256)
            {
                Assert.Equal(sha, Hash(Path.Combine(downloads, picture + ".jpg")));
            }

            var story = catalog.Written(Id);

            Assert.NotNull(story);
            Assert.Equal(document.Story.Chapters.Count, story.Chapters.Count);

            foreach (var line in StoryDocument.LinesOf(document.Story).DistinctBy(line => line.Id))
            {
                var mp3 = StoryMedia.Read(files, downloads, new StoryRecording(Id, line.Id));

                Assert.NotNull(mp3);
                Assert.StartsWith("ID3 mp3 of ", System.Text.Encoding.ASCII.GetString(mp3, 0, 11), StringComparison.Ordinal);
            }

            var picture1 = Assert.Single(StoryDocument.LinesOf(document.Story), line => line.Picture is not null).Picture!;

            Assert.True(File.Exists(Path.Combine(downloads, StoryMedia.PictureName(Id, picture1) + ".jpg")));
            Assert.Equal(["index.json", "sample-title.cover.jpg", "sample-title.media.zip", "sample-title.pat.jpg", "sample-title.sealed"],
                Directory.GetFiles(published).Select(Path.GetFileName).Order());
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    private static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));

    private static async Task<string> RunSiteAsync(string stories, string output)
    {
        var script = Path.Combine(AppSource.RepositoryRoot(), "tools", "story-site", "tests", "scratch_publish.py");
        var start = new ProcessStartInfo("python")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        foreach (var argument in new[] { "-B", script, stories, Id, output })
        {
            start.ArgumentList.Add(argument);
        }

        using var python = Process.Start(start)!;
        var text = python.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var error = await python.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);

        await python.WaitForExitAsync(TestContext.Current.CancellationToken);
        Assert.True(python.ExitCode == 0, error);

        return await text;
    }

    /// <summary>Answers a request for a file of the release with the file of that name in a folder.</summary>
    private sealed class Release(string folder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.AbsoluteUri;

            Assert.StartsWith(StoryDownloader.Source, url, StringComparison.Ordinal);

            var path = Path.Combine(folder, Uri.UnescapeDataString(url[StoryDownloader.Source.Length..]));

            return Task.FromResult(File.Exists(path)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(File.ReadAllBytes(path)) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }
}
