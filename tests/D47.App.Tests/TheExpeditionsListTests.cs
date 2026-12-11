using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Panel;
using D47.Core.Interface;
using D47.Core.Knowledge;
using Xunit;

namespace D47.App.Tests;

/// <summary>Astrometrics › Expeditions lists the Commander's expeditions and makes, renames and deletes them (#2824).</summary>
public sealed class TheExpeditionsListTests
{
    [AvaloniaFact]
    public void ExpeditionsIsARootAfterBookmarks()
    {
        var surface = ExpeditionPanel.Open(ExpeditionPanel.NewBook());

        var roots = surface.Panel.Nav.Roots(PanelTab.Astrometrics).Select(root => root.Key).ToList();

        Assert.Contains(ExpeditionPages.RootKey, roots);
        Assert.True(roots.IndexOf(ExpeditionPages.RootKey) > roots.IndexOf(RoutingPages.GalaxyMapRoot));
        surface.Window.Close();
    }

    [AvaloniaFact]
    public void EachRowGivesItsProgressAndNextStopAndOnlyTheActiveOneIsMarked()
    {
        var book = ExpeditionPanel.NewBook();
        var first = ExpeditionPanel.Written(
            book, "Guardian sites loop", new ExpeditionStop("Synuefe XR-H d11-102"), new ExpeditionStop("HD 63154"));
        ExpeditionPanel.Written(book, "Colonia run", new ExpeditionStop("Sol"), new ExpeditionStop("Maia"));
        ExpeditionPanel.Written(book, "Empty one");
        book.Activate(first.Id, ExpeditionPanel.Now, null, ExpeditionPanel.Fid);

        var surface = ExpeditionPanel.Open(book);

        Assert.True(surface.Shows("0 of 2 stops"));
        Assert.True(surface.Shows("no stops"));
        Assert.True(surface.Shows("started 11 Dec 2026"));
        Assert.True(surface.Shows("Synuefe XR-H d11-102"));
        Assert.True(surface.Shows("No stops yet. Open it to add some."));
        Assert.Single(surface.Texts(), text => text == "ACTIVE");
        Assert.Equal(2, surface.Buttons("MAKE ACTIVE").Count);
        surface.Window.Close();
    }

    [AvaloniaFact]
    public void ANewExpeditionIsAFieldInTheRowThatCannotBeCreatedEmptyOrUnderATakenName()
    {
        var book = ExpeditionPanel.NewBook();
        ExpeditionPanel.Written(book, "Colonia run");
        var surface = ExpeditionPanel.Open(book);

        surface.Press("NEW EXPEDITION");

        var box = surface.Panel.GetVisualDescendants().OfType<TextBox>().Single(field => field.PlaceholderText == ExpeditionsPage.NamePlaceholder);
        var create = surface.Buttons("CREATE")[0];
        Assert.False(create.IsEnabled);

        box.Text = "colonia RUN";
        Dispatcher.UIThread.RunJobs();
        Assert.False(create.IsEnabled);

        box.Text = "Formidine Rift survey";
        Dispatcher.UIThread.RunJobs();
        ExpeditionPanel.Click(create);

        Assert.Contains(book.For(ExpeditionPanel.Fid), expedition => expedition.Name == "Formidine Rift survey");
        Assert.Empty(surface.Buttons("CREATE"));
        surface.Window.Close();
    }

    [AvaloniaFact]
    public void RenameTurnsTheRowIntoItsNameField()
    {
        var book = ExpeditionPanel.NewBook();
        var expedition = ExpeditionPanel.Written(book, "Colonia run");
        var surface = ExpeditionPanel.Open(book);

        surface.Press("RENAME");

        var box = surface.Panel.GetVisualDescendants().OfType<TextBox>().Single(field => field.Text == "Colonia run");
        box.Text = "Colonia, the long way";
        surface.Press("SAVE");

        Assert.Equal("Colonia, the long way", book.Get(expedition.Id, ExpeditionPanel.Fid)!.Name);
        surface.Window.Close();
    }

    [AvaloniaFact]
    public void DeleteAsksInTheRowBeforeDeleting()
    {
        var book = ExpeditionPanel.NewBook();
        ExpeditionPanel.Written(book, "Colonia run", new ExpeditionStop("Sol"), new ExpeditionStop("Maia"));
        var surface = ExpeditionPanel.Open(book);

        surface.Press("DELETE");

        Assert.True(surface.Shows("Delete this expedition and its 2 stops?"));
        Assert.Single(book.For(ExpeditionPanel.Fid));

        surface.Press("KEEP");
        Assert.Single(book.For(ExpeditionPanel.Fid));

        surface.Press("DELETE");
        surface.Press("DELETE");

        Assert.Empty(book.For(ExpeditionPanel.Fid));
        Assert.True(surface.Shows(ExpeditionsPage.NoneYet));
        surface.Window.Close();
    }

    [AvaloniaFact]
    public void AnArrivalTickedOffTheUiThreadRedrawsTheList()
    {
        var book = ExpeditionPanel.NewBook();
        var expedition = ExpeditionPanel.Written(book, "Colonia run", new ExpeditionStop("Sol"), new ExpeditionStop("Maia"));
        var surface = ExpeditionPanel.Open(book);

        Task.Run(() => book.SetSkipped(expedition.Id, 0, true, ExpeditionPanel.Fid)).Wait();
        Dispatcher.UIThread.RunJobs();

        Assert.True(surface.Shows("Maia"));
        Assert.DoesNotContain("Sol", surface.Texts());
        surface.Window.Close();
    }

    [AvaloniaFact]
    public void OpenDrillsIntoTheExpeditionNamedInTheBreadcrumb()
    {
        var book = ExpeditionPanel.NewBook();
        ExpeditionPanel.Written(book, "Colonia run", new ExpeditionStop("Sol"));
        var surface = ExpeditionPanel.Open(book);

        surface.Press("OPEN");

        Assert.Equal("Colonia run", surface.Panel.Nav.TrailOf(PanelTab.Astrometrics)[^1].Word);
        Assert.NotNull(surface.Panel.GetVisualDescendants().OfType<ExpeditionPage>().FirstOrDefault());
        surface.Window.Close();
    }
}
