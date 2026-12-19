using D47.Core.Storage;
using Microsoft.Extensions.Logging;

namespace D47.Core.Speech;

/// <summary>Deletes the files earlier versions downloaded to speak Japanese.</summary>
public static class RetiredJapaneseSpeech
{
    private static readonly string[] Folders = ["chatterbox-multilingual", "ipadic"];

    private static readonly string[] KokoroVoices = ["jf_alpha", "jf_gongitsune", "jf_nezumi", "jf_tebukuro", "jm_kumo"];

    /// <summary>Deletes what is there under <paramref name="models"/>. A failure is logged and the rest still goes.</summary>
    public static void Delete(IFileSystem files, string models, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(files);

        foreach (var name in Folders)
        {
            var folder = Path.Combine(models, name);
            Remove(folder, () => files.FolderWritten(folder) is not null, () => files.DeleteFolder(folder), logger);
        }

        foreach (var voice in KokoroVoices)
        {
            var file = Path.Combine(models, "kokoro", "voices", voice + ".bin");
            Remove(file, () => files.Stat(file) is not null, () => files.Delete(file), logger);
        }
    }

    private static void Remove(string path, Func<bool> there, Action delete, ILogger logger)
    {
        try
        {
            if (there())
            {
                delete();
                logger.LogInformation("Japanese speech was withdrawn; {Path} has been deleted", path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not delete the retired {Path}", path);
        }
    }
}
