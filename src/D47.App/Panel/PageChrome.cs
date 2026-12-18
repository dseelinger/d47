using Avalonia.Controls;
using D47.App.Settings;

namespace D47.App.Panel;

/// <summary>What a furnished page marks so a surface nothing can be pressed on does not draw it (#202).</summary>
public static class PageChrome
{
    /// <summary>The class a container of pressable things carries.</summary>
    public const string Class = "page-chrome";

    /// <summary>
    /// Marks a container as chrome and hands it back, so it can be written inline where the container
    /// is built rather than as a second statement somewhere below it.
    /// </summary>
    public static T AsChrome<T>(this T control)
        where T : Control
    {
        control.Classes.Add(Class);
        return control;
    }

    /// <summary>The tile that opens a settings strip, for the page to hand to the title line; null without a strip.</summary>
    public static Control? ToolOf(Control? strip) => (strip as IPageChrome)?.BarTool;

    /// <summary>Docks a settings strip above the page's list; it takes the height its rows need and scrolls only past the page.</summary>
    public static void DockStripAtTop(this DockPanel root, Control strip)
    {
        DockPanel.SetDock(strip, Dock.Top);
        root.Children.Add(strip);
    }

    /// <summary>
    /// Puts the settings strip above <paramref name="content"/> for the page's own scroller to hold, so the strip's
    /// rows scroll with the page. Without a strip, the content as it is.
    /// </summary>
    public static Control WithStripAbove(this Control content, Control? strip)
    {
        if (strip is null)
        {
            return content;
        }

        if (strip is SettingsView view)
        {
            view.ScrollWithPage();
        }

        return new StackPanel { Children = { strip, content } };
    }
}
