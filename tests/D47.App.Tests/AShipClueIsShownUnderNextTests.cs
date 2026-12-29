using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Panel;
using D47.App.Theming;
using D47.Core.Adventures;
using D47.Core.Interface;
using D47.Core.Stories;
using Xunit;
using static D47.App.Tests.NotForMeGroupFixture;

namespace D47.App.Tests;

/// <summary>What ship a later objective needs is a muted line under NEXT, after the character's name, in the window and in the headset.</summary>
[Trait("Category", "Integration")]
public sealed class AShipClueIsShownUnderNextTests
{
    private const string Clue = "Bring a ship that can fight: you need it after IC 2391 Sector MX-T b3-6.";

    private static readonly StoryCatalog WithMara = new([StoryFixture.Story], () =>
    [
        StoryFixture.Secret with { Cast = [new StorySpeaker { Id = "mara", Name = "Mara", Who = "A salvager.", Provider = StorySpeaker.Kokoro, Voice = "af_heart" }] },
    ]);

    private static AdventureSurface Surfaced(Ships? ships = null, bool introduced = true)
    {
        var surface = Build(TriggerKind.Arrive, ships, catalog: WithMara);
        var chapter = surface.Book.Store.Find("F1", ChapterKey)!;

        Assert.Null(surface.Book.Write("F1", chapter with
        {
            Beats =
            [
                chapter.Beats[0],
                new AdventureBeat { Title = "The Ambush", Trigger = new AdventureTrigger { Kind = TriggerKind.Bounty, Count = 5 }, Line = "They came." },
            ],
        }));

        if (introduced)
        {
            surface.Stories!.Introduced("F1", StoryFixture.Story.Id, "mara");
        }

        return surface;
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheClueIsOnTheStoriesTabAndTheChaptersPage(bool introduced)
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var surface = Surfaced(introduced: introduced);
        var panel = new PanelView { DataContext = new PanelViewModel(), Mode = PanelMode.Full };
        panel.EnableAdventures(surface);

        var window = new Window { Content = panel, Width = 1280, Height = 860 };
        window.Show();
        panel.Tab = PanelTab.Stories;
        panel.Nav.SelectRoot(StoriesView.RootKey);
        Dispatcher.UIThread.RunJobs();

        var line = introduced ? $"Mara: {Clue}" : Clue;

        Assert.Equal(line, Starting(panel, line)?.Text);

        ReadChapter(new Surface(window, panel, surface));

        Assert.Equal(line, Starting(panel, line)?.Text);
        Save(window, introduced ? "ship-clue-window.png" : "ship-clue-window-no-name.png");
        window.Close();
    }

    [AvaloniaFact]
    public void TheClueIsInTheHeadset()
    {
        using var look = AppLook.Put(ThemeCatalog.Elite, null);

        var ships = Fleet("d47-ship-clue-headset");
        using var vr = NotForMeGroupFixture.Headset(ships, Surfaced(ships));

        vr.Nav.Select(PanelTab.Stories);
        vr.Nav.SelectRoot(StoriesView.RootKey);
        Dispatcher.UIThread.RunJobs();
        vr.Board.Render();
        Dispatcher.UIThread.RunJobs();

        Assert.Contains(vr.Board.View.GetVisualDescendants().OfType<TextBlock>(), block => block.Text == $"Mara: {Clue}");
        vr.Board.Render().SaveCapture("ship-clue-headset.png");
    }
}
