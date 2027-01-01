using System.Globalization;
using System.Text;
using D47.Core.Knowledge;
using D47.Core.Utilities;

namespace D47.Core.Capabilities.Builtin;

/// <summary>Reads and searches the GalNet articles the archive keeps.</summary>
public static class GalNetCapability
{
    public const string Id = "galnet";

    private const int FullTextCount = 3;

    private const int TitleOnlyCount = 7;

    private const int RangeTitleCount = 10;

    private const int MinimumWordLength = 3;

    /// <summary>A year from here on is an in-game year; an earlier one is a real year.</summary>
    private const int FirstInGameYear = 3000;

    private const int TitleWeight = 3;

    private static readonly char[] Separators =
        [' ', '\t', '\r', '\n', ',', '.', ';', ':', '!', '?', '"', '(', ')', '-', '–', '—'];

    public static CapabilityDescriptor Create(Func<GalNetArchive?> archive) => new()
    {
        Id = Id,
        Group = "Knowledge",
        Name = "GalNet",
        Display = new CapabilityDisplay { PanelTitle = "GalNet", Order = 47, ShowOnPanel = false },
        Summary = "Search the GalNet articles kept on this PC and read one aloud.",
        Examples = ["what's on galnet", "read the latest galnet article"],
        Tools =
        [
            new ToolDefinition
            {
                Name = "search_galnet",
                Exercise =
                    "Say \"what's on galnet\". The reply names the three newest articles kept on this PC. Ask "
                    + "D47 to search galnet for a word to hear the best matches in full, or ask what was on galnet in "
                    + "a month to hear the titles from it.",
                Description =
                    "Search the GalNet articles kept on this PC. With no query, names the three newest. "
                    + "With a query, gives the full text of the three best matches and the titles of up to seven more. "
                    + "With dates and no query, names up to ten articles in the range, newest first. With dates and "
                    + "a query, searches only the articles in the range.",
                Parameters =
                [
                    ToolParameter.Text("query", "Words to look for in the article titles and text."),
                    ToolParameter.Text(
                        "from",
                        "First date of the range: YYYY, YYYY-MM or YYYY-MM-DD, in-game or real year. Without to, the "
                        + "range runs to the newest article. For one day, month or year, give the same value in from and to."),
                    ToolParameter.Text(
                        "to",
                        "Last date of the range, in the same forms; a month or year is included to its end. Without "
                        + "from, the range starts at the oldest article."),
                ],
                Commands =
                [
                    new ToolCommandPhrase("what's on galnet"),
                    new ToolCommandPhrase("galnet headlines"),
                    new ToolCommandPhrase("any galnet news"),
                ],
                Handler = (arguments, _) =>
                {
                    arguments.TryGetString("query", out var query);
                    arguments.TryGetString("from", out var from);
                    arguments.TryGetString("to", out var to);
                    return Task.FromResult(Search(archive(), query, from, to));
                },
            },
            new ToolDefinition
            {
                Name = "get_galnet_article",
                Exercise =
                    "Say \"read the latest galnet article\". The reply gives its title, in-game date and full "
                    + "text.",
                Description =
                    "Give the title, in-game date and full text of one kept GalNet article: the newest, "
                    + "or the one whose title best matches the title given.",
                Parameters =
                [
                    ToolParameter.Text("title", "All or part of the article's title."),
                ],
                Commands =
                [
                    new ToolCommandPhrase("read galnet"),
                    new ToolCommandPhrase("read the galnet article"),
                    new ToolCommandPhrase("read the latest galnet article"),
                ],
                Handler = (arguments, _) =>
                {
                    arguments.TryGetString("title", out var title);
                    return Task.FromResult(Read(archive(), title));
                },
            },
        ],
    };

    private static ToolResult Search(GalNetArchive? archive, string? query, string? from, string? to)
    {
        var all = archive?.All() ?? [];

        if (all.Count == 0)
        {
            return Empty;
        }

        var words = Words(query);
        var dated = !string.IsNullOrWhiteSpace(from) || !string.IsNullOrWhiteSpace(to);

        if (dated)
        {
            var first = DateOnly.MinValue;
            var last = DateOnly.MaxValue;

            if (!string.IsNullOrWhiteSpace(from) && !TryReadDate(from, out first, out _))
            {
                return Unreadable(from);
            }

            if (!string.IsNullOrWhiteSpace(to) && !TryReadDate(to, out _, out last))
            {
                return Unreadable(to);
            }

            if (last < first)
            {
                return ToolResult.Error("That date range ends before it starts.");
            }

            var inRange = all.Where(article => Day(article) is var day && day >= first && day <= last).ToList();

            if (inRange.Count == 0)
            {
                return ToolResult.Ok(
                    "No kept GalNet article falls in that date range. The oldest kept is dated "
                    + $"{all.MinBy(Day)!.GameDate} and the newest {all.MaxBy(Day)!.GameDate}.");
            }

            if (words.Count == 0)
            {
                return Titles(inRange);
            }

            all = inRange;
        }

        if (words.Count == 0)
        {
            var latest = all.Take(FullTextCount).Select(article => $"{article.Title}, {article.GameDate}").ToList();
            return ToolResult.Ok($"The latest on GalNet: {JoinList(latest)}.");
        }

        var ranked = all
            .Select(article => (Article: article, Score: Score(article, words)))
            .Where(pair => pair.Score > 0)
            .OrderByDescending(pair => pair.Score)
            .ThenByDescending(pair => pair.Article.Published)
            .Select(pair => pair.Article)
            .ToList();

        if (ranked.Count == 0)
        {
            return ToolResult.Ok(dated
                ? $"No kept GalNet article in that date range matches \"{query!.Trim()}\"."
                : $"No kept GalNet article matches \"{query!.Trim()}\".");
        }

        var said = new StringBuilder();

        foreach (var article in ranked.Take(FullTextCount))
        {
            said.AppendLine(Full(article));
            said.AppendLine();
        }

        var others = ranked.Skip(FullTextCount).Take(TitleOnlyCount).ToList();

        if (others.Count > 0)
        {
            said.Append("Also: ").Append(string.Join("; ", others.Select(a => $"{a.Title}, {a.GameDate}"))).Append('.');
        }

        return ToolResult.Ok(said.ToString().TrimEnd());
    }

    private static ToolResult Titles(List<GalNetArticle> articles)
    {
        var named = JoinList([.. articles.Take(RangeTitleCount).Select(article => $"{article.Title}, {article.GameDate}")]);

        return ToolResult.Ok(articles.Count > RangeTitleCount
            ? $"GalNet has {articles.Count} articles in that date range. The {RangeTitleCount} newest: {named}."
            : $"On GalNet in that date range: {named}.");
    }

    private static ToolResult Unreadable(string date) => ToolResult.Error(
        $"I can't read \"{date.Trim()}\" as a date. Give a year, a month as YYYY-MM or a day as YYYY-MM-DD.");

    /// <summary>The first and last real-calendar day that a YYYY, YYYY-MM or YYYY-MM-DD date covers.</summary>
    private static bool TryReadDate(string text, out DateOnly first, out DateOnly last)
    {
        first = last = default;
        var parts = text.Trim().Split('-');
        var numbers = new[] { 0, 1, 1 };

        if (parts.Length > numbers.Length || parts[0].Length != 4)
        {
            return false;
        }

        for (var i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]))
            {
                return false;
            }
        }

        if (RealDay(numbers[0], numbers[1], numbers[2]) is not { } day)
        {
            return false;
        }

        first = day;
        last = parts.Length switch
        {
            1 => new DateOnly(day.Year, 12, 31),
            2 => new DateOnly(day.Year, day.Month, DateTime.DaysInMonth(day.Year, day.Month)),
            _ => day,
        };
        return true;
    }

    /// <summary>The article's in-game date on the real calendar, or the day it was published when that cannot be read.</summary>
    private static DateOnly Day(GalNetArticle article)
    {
        var parts = article.GameDate.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        return parts.Length == 3
            && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var day)
            && DateTime.TryParseExact(parts[1], "MMM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var month)
            && int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var year)
            && RealDay(year, month.Month, day) is { } real
                ? real
                : DateOnly.FromDateTime(article.Published.UtcDateTime);
    }

    /// <summary>The real day for a date in either reckoning, or null when there is none. Leap years follow the real year.</summary>
    private static DateOnly? RealDay(int year, int month, int day)
    {
        var real = year >= FirstInGameYear ? year - GalacticTime.YearsAhead : year;

        return real is >= 1 and <= 9999 && month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(real, month)
            ? new DateOnly(real, month, day)
            : null;
    }

    private static ToolResult Read(GalNetArchive? archive, string? title)
    {
        var all = archive?.All() ?? [];

        if (all.Count == 0)
        {
            return Empty;
        }

        if (string.IsNullOrWhiteSpace(title))
        {
            return ToolResult.Ok(Full(all[0]));
        }

        var asked = title.Trim();
        var words = Words(asked);

        var best = all
            .Select(article => (Article: article, Score: TitleScore(article, asked, words)))
            .Where(pair => pair.Score > 0)
            .OrderByDescending(pair => pair.Score)
            .ThenByDescending(pair => pair.Article.Published)
            .Select(pair => pair.Article)
            .FirstOrDefault();

        return best is null
            ? ToolResult.Ok($"No kept GalNet article has a title like \"{asked}\".")
            : ToolResult.Ok(Full(best));
    }

    private static ToolResult Empty => ToolResult.Ok("No GalNet articles are kept yet.");

    private static string Full(GalNetArticle article) =>
        string.Join(Environment.NewLine, [$"{article.Title}, {article.GameDate}", .. article.Body]);

    private static int Score(GalNetArticle article, List<string> words)
    {
        var title = Split(article.Title).ToList();
        var body = article.Body.SelectMany(Split).ToList();

        return words.Sum(word =>
            (title.Any(t => t.StartsWith(word, StringComparison.OrdinalIgnoreCase)) ? TitleWeight : 0)
            + (body.Any(b => b.StartsWith(word, StringComparison.OrdinalIgnoreCase)) ? 1 : 0));
    }

    private static int TitleScore(GalNetArticle article, string asked, List<string> words)
    {
        if (string.Equals(article.Title, asked, StringComparison.OrdinalIgnoreCase))
        {
            return int.MaxValue;
        }

        if (article.Title.Contains(asked, StringComparison.OrdinalIgnoreCase))
        {
            return int.MaxValue - 1;
        }

        var title = Split(article.Title).ToList();
        return words.Count(word => title.Any(t => t.StartsWith(word, StringComparison.OrdinalIgnoreCase)));
    }

    private static List<string> Words(string? query) =>
        [.. Split(query ?? string.Empty).Where(word => word.Length >= MinimumWordLength)];

    private static IEnumerable<string> Split(string text) =>
        text.Split(Separators, StringSplitOptions.RemoveEmptyEntries);

    private static string JoinList(List<string> items) => items.Count switch
    {
        1 => items[0],
        2 => $"{items[0]}; and {items[1]}",
        _ => string.Join("; ", items.Take(items.Count - 1)) + "; and " + items[^1],
    };
}
