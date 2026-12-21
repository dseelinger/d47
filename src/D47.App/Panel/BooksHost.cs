using D47.App.Voice;
using D47.Core.Audio;
using D47.Core.Books;
using D47.Core.Configuration;

namespace D47.App.Panel;

/// <summary>What Media › Books reads and does, shared by the window and the headset.</summary>
public sealed class BooksHost(
    BookShelf shelf,
    BookPlayer player,
    Func<BookSettings> settings,
    Action<Func<BookSettings, BookSettings>> change,
    Func<string, bool> installed,
    Func<string, CancellationToken, Task<VoiceCatalogue>> voices,
    BookFolder? folder = null,
    GutenbergCatalogueStore? catalogue = null,
    GutenbergBookFetch? downloads = null,
    Func<string, string, CancellationToken, Task>? audition = null)
{
    /// <summary>The providers a book is read with, in the order the page lists them.</summary>
    public static IReadOnlyList<string> Providers { get; } = [TtsProviderCatalog.KokoroId, TtsProviderCatalog.ChatterboxId, TtsProviderCatalog.EdgeId];

    private readonly Dictionary<string, VoiceCatalogue> _listed = new(StringComparer.OrdinalIgnoreCase);

    public BookShelf Shelf { get; } = shelf;

    public BookPlayer Player { get; } = player;

    /// <summary>The books folder; null where the surface has none.</summary>
    public BookFolder? Folder { get; } = folder;

    /// <summary>The Project Gutenberg catalogue; null where the surface has none.</summary>
    public GutenbergCatalogueStore? Catalogue { get; } = catalogue;

    /// <summary>Whether Add a book offers Project Gutenberg.</summary>
    public bool OffersGutenberg => Catalogue is not null && downloads is not null;

    /// <summary>Whether a voice can be played in the picker; false where the surface has no speaker.</summary>
    public bool CanAudition => audition is not null;

    /// <summary>Speaks the Narrator audition line in <paramref name="voiceId"/> of <paramref name="providerId"/>, at the speed a book is read.</summary>
    public Task Audition(string providerId, string voiceId, CancellationToken cancellationToken) =>
        audition?.Invoke(providerId, voiceId, cancellationToken) ?? Task.CompletedTask;

    public BookSettings Settings => settings() ?? new BookSettings();

    /// <summary>Raised, on the calling thread, after a book was taken off the shelf.</summary>
    public event Action? Changed;

    /// <summary>Raised, on the calling thread, after the Commander's pause stopped the book being read.</summary>
    public event Action? CommanderPaused;

    /// <summary>Raised, on the calling thread, after a book that was not on the shelf was put on it.</summary>
    public event Action<ShelfBook>? BookAdded;

    /// <summary>Raised, on the calling thread, after <see cref="TakeOff"/> took a book off the shelf.</summary>
    public event Action<ShelfBook>? BookRemoved;

    /// <summary>The Commander's pause of the book being read, from the page, a phrase or a media key.</summary>
    public void Pause()
    {
        if (Player.Now is not { Pause: not StoryRunPause.Commander })
        {
            return;
        }

        Player.Pause(StoryRunPause.Commander);

        if (Player.Now is { Pause: StoryRunPause.Commander })
        {
            CommanderPaused?.Invoke();
        }
    }

    /// <summary>Raised, on any thread, when a file was added to or removed from the books folder.</summary>
    public event Action? FilesChanged;

    public void NotifyFilesChanged() => FilesChanged?.Invoke();

    /// <summary>
    /// Puts the file on the shelf and reads it from its start. False when it cannot be put on the shelf; <paramref name="reading"/>
    /// is false when it is on the shelf but a story is playing, so the book is not read.
    /// </summary>
    public bool AddAndRead(BookFile file, out bool reading)
    {
        reading = false;

        var isNew = Shelf.Find(file.Source) is null;

        if (Folder?.AddToShelf(file) is not { } added)
        {
            return false;
        }

        if (isNew)
        {
            BookAdded?.Invoke(added);
        }

        Changed?.Invoke();
        FilesChanged?.Invoke();
        reading = ReadFrom(file.Source, 0);

        return true;
    }

    /// <summary>
    /// Puts a Project Gutenberg book on the shelf once its first lines arrive and reads it from its start. Null when it
    /// could not be fetched, with nothing added; false when it is on the shelf but a story is playing, so it is not read.
    /// </summary>
    public async Task<bool?> AddAndReadAsync(GutenbergBook book, CancellationToken cancellationToken = default)
    {
        var isNew = Shelf.Find(BookSource.FromGutenberg(book.Id)) is null;

        if (downloads is null || await downloads.AddAsync(book, cancellationToken).ConfigureAwait(true) is not { } added)
        {
            return null;
        }

        if (isNew)
        {
            BookAdded?.Invoke(added);
        }

        Changed?.Invoke();

        return ReadFrom(added.Source, 0);
    }

    /// <summary>Whether the provider can read: Edge always, a local voice once its model is on this computer.</summary>
    public bool Installed(string providerId) => installed(providerId);

    public void Choose(string providerId) =>
        change(current => string.Equals(current.Provider, providerId, StringComparison.OrdinalIgnoreCase)
            ? current
            : current with { Provider = providerId, Voice = null });

    public void ChooseVoice(string? voiceId) => change(current => current with { Voice = voiceId });

    /// <summary>Lists the provider's voices off the calling thread and remembers them for <see cref="VoiceName"/>.</summary>
    public async Task<VoiceCatalogue> Voices(string providerId, CancellationToken cancellationToken = default)
    {
        VoiceCatalogue listed;

        try
        {
            listed = await Task.Run(() => voices(providerId, cancellationToken), cancellationToken).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is TtsException or HttpRequestException or IOException)
        {
            listed = VoiceCatalogue.Unreachable(ex.Message);
        }

        _listed[providerId] = listed;
        return listed;
    }

    /// <summary>The name of the voice books are read with, from the last listing; its id until one is made.</summary>
    public string VoiceName(BookSettings now)
    {
        if (string.IsNullOrWhiteSpace(now.Voice))
        {
            return "Default voice";
        }

        return _listed.TryGetValue(now.Provider, out var listed)
               && listed.Voices.FirstOrDefault(voice => string.Equals(voice.Id, now.Voice, StringComparison.OrdinalIgnoreCase)) is { } found
            ? found.Name
            : now.Voice;
    }

    /// <summary>Reads from the start of <paramref name="chapter"/>.</summary>
    public bool ReadFrom(BookSource source, int chapter, int paragraph = 0)
    {
        if (Player.StoryPlaying || Shelf.MoveTo(source, new BookPlace(chapter, paragraph), finished: false) is null)
        {
            return false;
        }

        return Player.Play(source);
    }

    /// <summary>Reads from where the book was left, or from its start once finished.</summary>
    public bool ReadOn(BookSource source) => Player.Play(source);

    /// <summary>Reads the book being read again from the start of the paragraph before the one it is in.</summary>
    public bool BackAParagraph()
    {
        if (Player.Now is not { } now)
        {
            return false;
        }

        var chapter = now.Place.Chapter;
        var paragraph = now.Place.Paragraph - 1;

        while (paragraph < 0 && chapter > 0)
        {
            chapter--;
            paragraph = now.Book.Chapters[chapter].Paragraphs.Count - 1;
        }

        return ReadFrom(now.Book.Source, chapter, Math.Max(0, paragraph));
    }

    /// <summary>Whether the book being read has a chapter after the one it is in.</summary>
    public bool HasNextChapter => Current() is { } now && now.Place.Chapter + 1 < now.Book.Chapters.Count;

    public bool NextChapter() =>
        Current() is { } now && now.Place.Chapter + 1 < now.Book.Chapters.Count && ReadFrom(now.Book.Source, now.Place.Chapter + 1);

    private BookPlayback? Current()
    {
        Player.RefreshText();
        return Player.Now;
    }

    /// <summary>Stops the book if it is the one being read, then takes it and its text off the shelf.</summary>
    public bool TakeOff(BookSource source)
    {
        if (Player.Now is { } now && now.Book.Source == source)
        {
            Player.Stop();
        }

        var entry = Shelf.Find(source);
        var removed = Shelf.TakeOff(source);

        if (removed && entry is not null)
        {
            BookRemoved?.Invoke(entry);
        }

        Changed?.Invoke();

        return removed;
    }
}
