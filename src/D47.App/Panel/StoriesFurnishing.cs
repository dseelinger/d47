using Avalonia.Controls;
using D47.Core.Interface;

namespace D47.App.Panel;

/// <summary>The Stories tab and its mini-size story.</summary>
internal sealed class StoriesFurnishing(IPanelTabHost host)
{
    public AdventureMini? Mini { get; private set; }

    /// <summary>The next objective, drawn under the title rule of every tab of the full panel.</summary>
    public ObjectiveStrip? Strip { get; private set; }

    /// <summary>Redraws the strip when the system changes.</summary>
    public bool Tick() => Strip?.Refresh() ?? false;

    public void EnableAdventures(
        AdventureSurface surface, Func<Control?>? settingsStrip = null, D47.Core.Capabilities.Builtin.AdventureCapability.AdventureDesk? desk = null,
        NextBarMemory? nextBar = null, Func<D47.Core.Campaigns.CampaignNextAction?>? nextAction = null)
    {
        AdventuresPage? page = null;

        AdventuresPage Page() => page ??= new AdventuresPage(surface, host.Nav, host.Prompts, settingsStrip?.Invoke(), () => host.Copy, host.Portraits, host.Headset);

        if (desk is not null)
        {
            static string? OnUi(Func<string?> act) =>
                Avalonia.Threading.Dispatcher.UIThread.CheckAccess() ? act() : Avalonia.Threading.Dispatcher.UIThread.Invoke(act);

            desk.PlayRun = title => OnUi(() => Page().PlayRunByVoice(title));
        }

        var help = D47.Core.Capabilities.Builtin.AdventureCapability.Id;
        List<NavCrumb> roots = [new NavCrumb(AdventuresPage.RootKey, AdventuresPage.RootName) { Help = help }];

        if (surface.Stories is not null)
        {
            roots.Add(StoriesView.Crumb with { Help = help });
            roots.Add(StoryBenchPage.Crumb with { Help = help });
        }

        host.Furnish(
            PanelTab.Stories,
            crumb => crumb.Key == AdventuresPage.RootKey
                ? Page()
                : Page().Build(crumb) ?? new TextBlock { Text = "Nothing here." },
            [.. roots]);

        if (surface.Switched is { } switched)
        {
            switched.Changed += () => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                host.Nav.ToRootIfAny(PanelTab.Stories, crumb => AdventuresPage.BelongsToACommander(crumb.Key));
                host.Forget(PanelTab.Stories, AdventuresPage.BelongsToACommander);
            });
        }

        Mini = new AdventureMini(surface, () => host.Portraits, () => host.Copy);
        Strip = new ObjectiveStrip(surface, () => host.Copy, nextBar, nextAction);
    }
}
