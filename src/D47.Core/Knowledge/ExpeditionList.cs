using System.Text;

namespace D47.Core.Knowledge;

/// <summary>One line of a pasted list: a system name as written and an optional note.</summary>
public sealed record ListedStop(string System, string? Note);

/// <summary>The stops read from a text, or the sentence saying why the whole text was refused.</summary>
public sealed record ExpeditionListParse(IReadOnlyList<ListedStop> Stops, string? Refusal = null);

/// <summary>Stops ready to add, and the names left without a position.</summary>
public sealed record ResolvedExpeditionList(IReadOnlyList<ExpeditionStop> Stops, IReadOnlyList<string> Unplaced);

/// <summary>Turns text into expedition stops and an expedition into text. Resolving is awaitable; never call it from a tick.</summary>
public static class ExpeditionList
{
    public const int MostStops = 500;

    public const string Header = "System Name,Note";

    private static readonly string[] SystemHeaders = ["System Name", "System", "Name"];

    private static readonly string[] NoteHeaders = ["Note", "Notes"];

    /// <summary>One stop per line; a system listed twice is two stops. More than <see cref="MostStops"/> refuses the whole text.</summary>
    public static ExpeditionListParse Parse(string? text)
    {
        var lines = (text ?? string.Empty)
            .TrimStart('﻿')
            .Split(["\r\n", "\n", "\r"], StringSplitOptions.None)
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .ToList();

        var systemColumn = 0;
        var noteColumn = 1;

        if (lines.Count > 0 && Cells(lines[0]) is { } first)
        {
            var system = IndexOfHeader(first, SystemHeaders);

            if (system >= 0)
            {
                systemColumn = system;
                noteColumn = IndexOfHeader(first, NoteHeaders);
                lines.RemoveAt(0);
            }
        }

        var stops = new List<ListedStop>();

        foreach (var line in lines)
        {
            var cells = Cells(line);
            var name = cells is null ? line.Trim() : At(cells, systemColumn);

            if (name is null)
            {
                continue;
            }

            stops.Add(new ListedStop(name, cells is null ? null : At(cells, noteColumn)));
        }

        return stops.Count > MostStops
            ? new ExpeditionListParse([], $"A list holds at most {MostStops} stops and this one has {stops.Count}, so nothing was read.")
            : new ExpeditionListParse(stops);
    }

    /// <summary>
    /// Looks each distinct name up once, in order. An exact match in any case takes the galaxy's spelling, address and
    /// position; any other name is kept as written with no position. Returns null when cancelled.
    /// </summary>
    public static async Task<ResolvedExpeditionList?> ResolveAsync(
        IReadOnlyList<ListedStop> listed,
        IStarSystemService? service,
        CancellationToken cancellationToken)
    {
        var found = new Dictionary<string, SystemNameMatch?>(StringComparer.OrdinalIgnoreCase);

        try
        {
            foreach (var stop in listed)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (found.ContainsKey(stop.System))
                {
                    continue;
                }

                found[stop.System] = service is null
                    ? null
                    : await Lookup(service, stop.System, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            return null;
        }

        var stops = new List<ExpeditionStop>();
        var unplaced = new List<string>();

        foreach (var stop in listed)
        {
            if (found[stop.System] is { } match)
            {
                stops.Add(new ExpeditionStop(match.Name)
                {
                    SystemAddress = match.SystemAddress,
                    Position = match.Position,
                    Note = stop.Note,
                });
            }
            else
            {
                stops.Add(new ExpeditionStop(stop.System) { Note = stop.Note });

                if (!unplaced.Contains(stop.System, StringComparer.OrdinalIgnoreCase))
                {
                    unplaced.Add(stop.System);
                }
            }
        }

        return new ResolvedExpeditionList(stops, unplaced);
    }

    /// <summary>The expedition as text: <see cref="Header"/>, then one line per stop in order.</summary>
    public static string Format(Expedition expedition)
    {
        var text = new StringBuilder(Header);

        foreach (var stop in expedition.Stops)
        {
            text.Append('\n').Append(Cell(stop.System)).Append(',').Append(Cell(stop.Note));
        }

        return text.ToString();
    }

    private static async Task<SystemNameMatch?> Lookup(IStarSystemService service, string name, CancellationToken cancellationToken)
    {
        try
        {
            var matches = await service.MatchNamesAsync(name, cancellationToken).ConfigureAwait(false);

            return matches.FirstOrDefault(match => string.Equals(match.Name, name, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }

    private static string? At(List<string> cells, int column) =>
        column >= 0 && column < cells.Count && cells[column].Length > 0 ? cells[column] : null;

    private static int IndexOfHeader(List<string> cells, string[] names) =>
        cells.FindIndex(cell => names.Contains(cell, StringComparer.OrdinalIgnoreCase));

    private static string Cell(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        value = value.Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ');

        return value.AsSpan().IndexOfAny(",\"\t") >= 0 ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }

    /// <summary>The trimmed cells of a delimited line, or null when it has no comma or tab outside quotes.</summary>
    private static List<string>? Cells(string line)
    {
        var delimiter = '\0';
        var inQuotes = false;

        foreach (var c in line)
        {
            if (c == '"')
            {
                inQuotes = !inQuotes;
            }
            else if (!inQuotes && c == '\t')
            {
                delimiter = '\t';
                break;
            }
            else if (!inQuotes && c == ',')
            {
                delimiter = ',';
            }
        }

        if (delimiter == '\0')
        {
            return null;
        }

        var cells = new List<string>();
        var cell = new StringBuilder();
        inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];

            if (inQuotes)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"')
                {
                    cell.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    inQuotes = false;
                }
                else
                {
                    cell.Append(c);
                }
            }
            else if (c == '"')
            {
                inQuotes = true;
            }
            else if (c == delimiter)
            {
                cells.Add(cell.ToString().Trim());
                cell.Clear();
            }
            else
            {
                cell.Append(c);
            }
        }

        cells.Add(cell.ToString().Trim());

        return cells;
    }
}
