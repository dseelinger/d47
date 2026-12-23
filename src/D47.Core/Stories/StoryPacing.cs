using System.Globalization;
using static D47.Core.Stories.StoryStage;

namespace D47.Core.Stories;

/// <summary>
/// How a story is paced, identified by its number of clues: how many finale chapters it has, the stage after each number of clues given,
/// whether the chapter writer gets the full fifteen-beat sheet or the short one, and whether the beacon scan is narrated
/// at the pick in a story that has a beacon.
/// </summary>
public sealed record StoryPacing
{
    public static readonly StoryPacing ThreeDays = new("3-days", 1, 1, false, true, [(BreakIntoTwo, 1), (Midpoint, 1)]);

    public static readonly StoryPacing OneWeek = new("1-week", 2, 2, false, true, [(BreakIntoTwo, 1), (Midpoint, 1), (AllIsLost, 1)]);

    public static readonly StoryPacing TwoWeeks = new(
        "2-weeks", 4, 2, false, true, [(BreakIntoTwo, 1), (FunAndGames, 1), (Midpoint, 1), (AllIsLost, 2)]);

    public static readonly StoryPacing OneMonth = new(
        "1-month", 5, 3, false, false, [(BreakIntoTwo, 1), (FunAndGames, 2), (Midpoint, 1), (AllIsLost, 2)]);

    public static readonly StoryPacing ThreeMonths = new(
        "3-months", 7, 3, true, false,
        [(BreakIntoTwo, 1), (FunAndGames, 3), (Midpoint, 1), (BadGuysCloseIn, 1), (AllIsLost, 1), (DarkNightOfTheSoul, 1)]);

    public static readonly StoryPacing SixMonths = new(
        "6-months", 8, 4, true, false,
        [(BreakIntoTwo, 1), (FunAndGames, 4), (Midpoint, 1), (BadGuysCloseIn, 1), (AllIsLost, 1), (DarkNightOfTheSoul, 1)]);

    public static readonly StoryPacing OneYear = new(
        "1-year", 14, 4, true, false,
        [(BreakIntoTwo, 1), (FunAndGames, 8), (Midpoint, 1), (BadGuysCloseIn, 3), (AllIsLost, 1), (DarkNightOfTheSoul, 1)]);

    /// <summary>Every pacing, fewest clues first; no two have the same number of clues.</summary>
    public static readonly IReadOnlyList<StoryPacing> All = [ThreeDays, OneWeek, TwoWeeks, OneMonth, ThreeMonths, SixMonths, OneYear];

    private StoryPacing(
        string key, int clues, int finaleChapters, bool fullSheet, bool narratedScan,
        IReadOnlyList<(StoryStage Stage, int Clues)> stages)
    {
        Key = key;
        Clues = clues;
        FinaleChapters = finaleChapters;
        FullSheet = fullSheet;
        NarratedScan = narratedScan;
        Stages = [.. stages.SelectMany(run => Enumerable.Repeat(run.Stage, run.Clues))];
    }

    /// <summary>The key a run saved by v1.93.3 holds as its <c>length</c>.</summary>
    public string Key { get; }

    /// <summary>The chapters in words, as the chapter writer is told them.</summary>
    public string Name => $"{Chapters.ToString(CultureInfo.InvariantCulture)} chapters";

    /// <summary>The chapters before a noun, as in "a 3-chapter story".</summary>
    public string Adjective => $"{Chapters.ToString(CultureInfo.InvariantCulture)}-chapter";

    /// <summary>The chapters of an uninterrupted run: the one that ends act one, one for each clue, and the finale's.</summary>
    public int Chapters => 1 + Clues + FinaleChapters;

    /// <summary>The clues before the finale.</summary>
    public int Clues { get; }

    /// <summary>Finale chapters, each with one finale line.</summary>
    public int FinaleChapters { get; }

    /// <summary>Whether the chapter writer gets all fifteen beats; otherwise only the beats of the stages reached.</summary>
    public bool FullSheet { get; }

    /// <summary>Whether the beacon scan of a story that has one happens before the story opens, narrated at the pick, rather than at a real beacon.</summary>
    public bool NarratedScan { get; }

    /// <summary>The stage after act one, indexed by the clues given, 0 to <see cref="Clues"/>.</summary>
    public IReadOnlyList<StoryStage> Stages { get; }

    /// <summary>Every clue and finale line.</summary>
    public int Lines => Clues + FinaleChapters;

    /// <summary>The pacing of a story with this many clues before the finale, or null when none has that many.</summary>
    public static StoryPacing? ForClues(int clues) => All.FirstOrDefault(pacing => pacing.Clues == clues);

    /// <summary>The pacing with this key, or null.</summary>
    public static StoryPacing? Find(string? key) => All.FirstOrDefault(pacing => string.Equals(pacing.Key, key, StringComparison.Ordinal));

    /// <summary>The beat keys a hidden entry with this pacing has, exactly.</summary>
    public IReadOnlyList<string> BeatKeys =>
    [
        .. new[] { StoryClues.BeatKeys(this, ActOne, true, null), StoryClues.BeatKeys(this, Finale, true, FinaleChapters) }
            .Concat(Stages.Distinct().Select(stage => StoryClues.BeatKeys(this, stage, true, null)))
            .SelectMany(keys => keys)
            .Distinct(StringComparer.Ordinal),
    ];
}
