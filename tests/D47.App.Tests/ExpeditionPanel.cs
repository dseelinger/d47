using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Panel;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>A panel with Astrometrics › Expeditions furnished, for the Expeditions page tests.</summary>
internal sealed class ExpeditionPanel
{
    public const string Fid = "F7";

    public static readonly DateTimeOffset Now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    public static readonly StarPosition Sol = new(0, 0, 0);

    public static readonly StarPosition Maia = new(-81.78, -149.44, -343.38);

    public static readonly StarPosition Colonia = new(-9530.5, -910.28, 19808.1);

    private ExpeditionPanel(Window window, PanelView panel, ExpeditionBook book)
    {
        Window = window;
        Panel = panel;
        Book = book;
    }

    public Window Window { get; }

    public PanelView Panel { get; }

    public ExpeditionBook Book { get; }

    public static ExpeditionBook NewBook() =>
        new("expeditions.json", new MemoryFileSystem(), NullLogger<ExpeditionBook>.Instance, () => Fid);

    /// <summary>Opens Astrometrics › Expeditions on a panel, on the headset's big panel when asked.</summary>
    public static ExpeditionPanel Open(
        ExpeditionBook book,
        bool headset = false,
        IStarSystemService? systems = null,
        IClipboard? clipboard = null,
        string? here = "Sol",
        TravelLog? travel = null,
        D47.Core.Conversation.BookmarkStore? bookmarks = null)
    {
        var gameState = new GameStateStore();
        Apply(gameState, "{\"timestamp\":\"2026-12-01T09:00:00Z\",\"event\":\"Commander\",\"FID\":\"" + Fid + "\",\"Name\":\"Kestrel Vane\"}");

        if (here is not null)
        {
            Apply(gameState, "{\"timestamp\":\"2026-12-01T09:01:00Z\",\"event\":\"Location\",\"StarSystem\":\"" + here
                + "\",\"SystemAddress\":10477373803,\"StarPos\":[0,0,0],\"Docked\":false}");
        }

        var registry = CapabilityRegistry.Build([ExpeditionCapability.Create(book, () => Fid, () => gameState.Active, () => Now)]);
        var panel = new PanelView { DataContext = new PanelViewModel() };

        if (headset)
        {
            panel.Classes.Add("headset");
        }

        panel.EnableRouting(
            new RoutingSurface(() => new NavRoute(), () => here, registry, Bookmarks: bookmarks, Commander: () => gameState.Active, Clipboard: clipboard)
            {
                Expeditions = book,
                StarSystems = systems,
                PrefixNames = systems is null ? null : systems.PrefixNamesAsync,
                SuggestionPause = TimeSpan.Zero,
                Now = () => Now,
                Travel = travel is null ? null : () => travel,
            });

        var window = new Window { Content = panel, Width = 1280, Height = 1000 };
        window.Show();

        panel.Tab = PanelTab.Astrometrics;
        panel.Nav.SelectRoot(ExpeditionPages.RootKey);
        Dispatcher.UIThread.RunJobs();

        return new ExpeditionPanel(window, panel, book);
    }

    /// <summary>An expedition with these stops, not active unless it is the newest.</summary>
    public static Expedition Written(ExpeditionBook book, string name, params ExpeditionStop[] stops)
    {
        var expedition = book.Create(name, Now, Fid);

        foreach (var stop in stops)
        {
            expedition = book.AddStop(expedition.Id, stop, Now, null, null, Fid)!;
        }

        return expedition;
    }

    public IReadOnlyList<string> Texts() =>
        [.. Panel.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text ?? string.Empty).Where(text => text.Length > 0)];

    public bool Shows(string text) => Texts().Any(shown => shown.Contains(text, StringComparison.Ordinal));

    public IReadOnlyList<Button> Buttons(string content) =>
        [.. Panel.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible && (button.Content as string) == content)];

    public Button Named(string name) =>
        Panel.GetVisualDescendants().OfType<Button>().First(button =>
            button.IsEffectivelyVisible && Avalonia.Automation.AutomationProperties.GetName(button) == name);

    public T Page<T>()
        where T : Control =>
        Panel.GetVisualDescendants().OfType<T>().First();

    public static void Click(Button button)
    {
        Assert.True(button.IsEffectivelyEnabled, $"{button.Content} is disabled");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    public void Press(string content) => Click(Buttons(content)[0]);

    public static void Until(Func<bool> done)
    {
        var stop = DateTime.UtcNow.AddSeconds(10);

        while (!done() && DateTime.UtcNow < stop)
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(5);
        }

        Dispatcher.UIThread.RunJobs();
        Assert.True(done());
    }

    private static void Apply(GameStateStore gameState, string line)
    {
        Assert.True(JournalEvent.TryParse(line, NullLogger.Instance, out var parsed));
        gameState.Apply(parsed!);
    }
}
