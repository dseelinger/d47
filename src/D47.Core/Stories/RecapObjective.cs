namespace D47.Core.Stories;

/// <summary>One line said at an objective that has fired, and who said it; null for narration.</summary>
public sealed record RecapLine(string? Speaker, string Text);

/// <summary>An objective that has fired: its title and the lines said when it did.</summary>
public sealed record RecapObjective(string Title, IReadOnlyList<RecapLine> Lines);
