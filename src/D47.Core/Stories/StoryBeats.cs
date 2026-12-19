namespace D47.Core.Stories;

/// <summary>The fifteen Save the Cat beats a chapter may be labelled with.</summary>
public static class StoryBeats
{
    /// <summary>A beat's name as the Story bench shows it, by its key; the key itself when unknown.</summary>
    public static string NameOf(string key) => key switch
    {
        "openingImage" => "Opening Image",
        "themeStated" => "Theme Stated",
        "setUp" => "Set-Up",
        "catalyst" => "Catalyst",
        "debate" => "Debate",
        "breakIntoTwo" => "Break into Two",
        "bStory" => "B Story",
        "funAndGames" => "Fun and Games",
        "midpoint" => "Midpoint",
        "badGuysCloseIn" => "Bad Guys Close In",
        "allIsLost" => "All Is Lost",
        "darkNightOfTheSoul" => "Dark Night of the Soul",
        "breakIntoThree" => "Break into Three",
        "finale" => "Finale",
        "finalImage" => "Final Image",
        _ => key,
    };
}
