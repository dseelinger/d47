using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using D47.Core.Conversation;
using Xunit;

namespace D47.App.Tests;

/// <summary>
/// Runs GGUF models through a CrispASR executable over a comparison corpus and scores the transcripts as
/// <see cref="SttComparison"/> scores Whisper's. English clips only.
/// </summary>
[Trait("Category", "Integration")]
internal static partial class CrispAsrComparison
{
    [GeneratedRegex(@"transcribed [0-9.]+s audio in (?<elapsed>[0-9.]+)s", RegexOptions.CultureInvariant)]
    private static partial Regex Transcribed();

    /// <summary>The seconds each clip took, in the order the executable reported them.</summary>
    internal static IReadOnlyList<double> Elapsed(string log) =>
    [
        .. Transcribed().Matches(log)
            .Select(match => double.Parse(match.Groups["elapsed"].Value, CultureInfo.InvariantCulture)),
    ];

    /// <summary>The text of a CrispASR <c>-oj</c> file.</summary>
    internal static string Transcript(string json)
    {
        using var parsed = JsonDocument.Parse(json);

        return string.Join(
                ' ',
                parsed.RootElement.GetProperty("transcription").EnumerateArray()
                    .Select(segment => segment.GetProperty("text").GetString()?.Trim()))
            .Trim();
    }

    public static async Task<IReadOnlyList<SttResult>> RunAsync(
        string corpus,
        string executable,
        string backend,
        string models,
        IReadOnlyList<string> ids,
        int cpuSample,
        int threads,
        string output,
        CancellationToken cancellationToken,
        IReadOnlyList<string>? devices = null,
        double? hotwordsBoost = null)
    {
        var clips = SttComparison.Clips(corpus).Where(clip => clip.Language == "en").ToList();
        var router = new KeywordRouter(TestSurface.CreateFull().Registry);
        var onCpu = SttComparison.CpuSample(clips, cpuSample);

        Directory.CreateDirectory(output);

        // Hotwords have no prompt budget, so every clip is offered the whole pool.
        var hotwords = Path.Combine(output, "hotwords.txt");
        File.WriteAllLines(hotwords, [.. SttComparison.ShipAi, .. SttComparison.NamePool(corpus)]);

        var results = new List<SttResult>();

        foreach (var id in ids)
        {
            var model = Path.Combine(models, $"{id}.gguf");
            var size = new FileInfo(model).Length;

            foreach (var device in devices ?? ["gpu", "cpu"])
            {
                foreach (var names in new[] { false, true })
                {
                    var batch = clips
                        .Where(clip => device == "gpu" || onCpu.Contains(clip))
                        .Where(clip => !names || clip.Routable)
                        .ToList();

                    if (batch.Count == 0)
                    {
                        continue;
                    }

                    var arguments = new List<string>
                    {
                        "--backend", backend, "-m", model, "-l", "en",
                        "-t", threads.ToString(CultureInfo.InvariantCulture), "-oj",
                    };

                    if (device != "gpu")
                    {
                        arguments.Add("-ng");
                    }

                    if (names)
                    {
                        arguments.AddRange(["--hotwords-file", hotwords]);

                        if (hotwordsBoost is { } boost)
                        {
                            arguments.AddRange(["--hotwords-boost", boost.ToString(CultureInfo.InvariantCulture)]);
                        }
                    }

                    var elapsed = await TranscribeAsync(executable, corpus, arguments, batch, cancellationToken)
                        .ConfigureAwait(false);

                    for (var i = 0; i < batch.Count; i++)
                    {
                        var clip = batch[i];
                        var written = Path.Combine(corpus, Path.ChangeExtension(clip.Clip, ".json"));
                        var transcript = Transcript(File.ReadAllText(written));
                        File.Delete(written);

                        var seconds = (double)SttComparison.ReadWav(Path.Combine(corpus, clip.Clip)).Length
                            / SttComparison.SampleRate;

                        results.Add(SttComparison.Score(
                            router, clip, id, "forced", device, names, transcript, null, elapsed[i], seconds, size));
                    }
                }
            }
        }

        SttComparison.Write(output, results, "CrispASR comparison");

        return results;
    }

    /// <summary>One process over every clip, so the model loads once and each clip's time excludes the load.</summary>
    private static async Task<IReadOnlyList<double>> TranscribeAsync(
        string executable,
        string corpus,
        IReadOnlyList<string> arguments,
        IReadOnlyList<SttClip> clips,
        CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(executable)
        {
            WorkingDirectory = corpus,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        foreach (var clip in clips)
        {
            start.ArgumentList.Add("-f");
            start.ArgumentList.Add(clip.Clip);
        }

        using var process = Process.Start(start)
            ?? throw new InvalidOperationException($"{executable} did not start.");

        var standardOutput = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var log = await process.StandardError.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        await standardOutput.ConfigureAwait(false);
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);

        var elapsed = Elapsed(log);

        if (process.ExitCode != 0 || elapsed.Count != clips.Count)
        {
            var tail = string.Join('\n', log.Split('\n').TakeLast(12));

            throw new InvalidOperationException(
                $"{Path.GetFileName(executable)} exited with {process.ExitCode} and timed {elapsed.Count} of "
                + $"{clips.Count} clips:\n{tail}");
        }

        return elapsed;
    }
}
