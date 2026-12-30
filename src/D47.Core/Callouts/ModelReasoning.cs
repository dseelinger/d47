using System.Text.RegularExpressions;
using D47.Core.Audio;

namespace D47.Core.Callouts;

/// <summary>Whether a model's reply carries its reasoning, a restatement of its brief or a quotation of the line it was given.</summary>
public static partial class ModelReasoning
{
    private const int RunLength = 3;

    private const int MostFillerInARun = 1;

    private static readonly HashSet<string> Filler = new(StringComparer.Ordinal)
    {
        "a", "an", "and", "as", "at", "be", "but", "by", "do", "for", "from", "i", "if", "in", "is", "it",
        "its", "my", "no", "not", "of", "on", "or", "so", "that", "the", "this", "to", "you", "your", "with",
    };

    /// <summary>
    /// True when the reply puts commentary ahead of a delivery tag, opens with a delivery word in lower
    /// case or is wrapped in asterisks. With a prompt, also true when it opens with a direction in asterisks
    /// or parentheses, follows a quoted sentence with commentary, describes itself, quotes text that is in
    /// the prompt, repeats a run of the prompt's own instruction words, or introduces a quotation with a colon.
    /// </summary>
    /// <param name="prompt">Everything the model was told, or null when the caller has only the reply.</param>
    public static bool Shows(string reply, string? prompt)
    {
        ArgumentNullException.ThrowIfNull(reply);

        var untagged = AudioTags.Strip(reply).Trim();

        if (CommentaryBeforeATag(reply) || DeliveryWordFirst().IsMatch(untagged) || InAsterisks().IsMatch(untagged))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(prompt))
        {
            return false;
        }

        if (MarkedDirectionFirst().IsMatch(untagged)
            || CommentaryAfterAQuotation().IsMatch(untagged)
            || DescribesItself().IsMatch(untagged))
        {
            return true;
        }

        if (ColonBeforeAQuotation().IsMatch(reply))
        {
            return true;
        }

        if (Quoted(reply).Any(said => prompt.Contains(said, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        var instruction = Words(QuotedSpan().Replace(prompt, " "));
        var asked = new HashSet<string>(Runs(instruction), StringComparer.Ordinal);

        return Runs(Words(reply)).Any(asked.Contains);
    }

    private static bool CommentaryBeforeATag(string reply)
    {
        var tag = DeliveryTag().Match(reply);

        return tag.Success && reply[..tag.Index].Contains(':', StringComparison.Ordinal);
    }

    private static IEnumerable<string> Quoted(string text) =>
        QuotedSpan().Matches(text).Select(match => match.Groups[1].Value.Trim().TrimEnd('.', ',', '!', '?'))
            .Where(said => said.Length >= 3);

    private static List<string> Words(string text) =>
        [.. WordPattern().Matches(text).Select(match => match.Value.ToLowerInvariant())];

    private static IEnumerable<string> Runs(List<string> words)
    {
        for (var start = 0; start + RunLength <= words.Count; start++)
        {
            var run = words.GetRange(start, RunLength);

            if (run.Count(Filler.Contains) <= MostFillerInARun)
            {
                yield return string.Join(' ', run);
            }
        }
    }

    [GeneratedRegex("[\"“]([^\"“”]+)[\"”]")]
    private static partial Regex QuotedSpan();

    [GeneratedRegex(@":\s*[""“]")]
    private static partial Regex ColonBeforeAQuotation();

    [GeneratedRegex(
        @"^(?:sighs?|sighing|chuckl(?:es?|ing)|laugh(?:s|ing)|giggl(?:es|ing)|groan(?:s|ing)|grunt(?:s|ing)|whisper(?:s|ing)|"
        + @"mutter(?:s|ing)|murmur(?:s|ing)|snort(?:s|ing)|gasp(?:s|ing)|paus(?:es|ing)|exhal(?:es|ing)|quietly|softly|dryly|flatly|"
        + @"clear(?:s|ing)\s+(?:(?:his|her|their|its|my)\s+)?throat)\b")]
    private static partial Regex DeliveryWordFirst();

    [GeneratedRegex(@"^\*.*\*$", RegexOptions.Singleline)]
    private static partial Regex InAsterisks();

    [GeneratedRegex(@"^(?:\*[^*]+\*|\([^)]+\))")]
    private static partial Regex MarkedDirectionFirst();

    /// <summary>
    /// A quotation that ends as a sentence, or is followed by a new one, with words after it. A name in
    /// quotation marks that opens a sentence is neither.
    /// </summary>
    [GeneratedRegex(@"^[""“](?:[^""“”]*[.!?…][""”]|[^""“”]+[""”](?:\s*[.!?…]|(?=\s+\p{Lu}))).*\p{L}", RegexOptions.Singleline)]
    private static partial Regex CommentaryAfterAQuotation();

    /// <summary>Wordings a model uses to describe the line it was asked for.</summary>
    [GeneratedRegex(
        @"\b(?:freshly|newly)\s+(?:re)?worded\b"
        + @"|\bin\s+my\s+own\s+words\b"
        + @"|\b(?:notice|statement|remark|acknowledge?ment|greeting)\s+only\b"
        + @"|\bno\s+(?:instructions?|orders?|commands?|questions?|threats?)\s+(?:(?:was|were)\s+)?(?:given|added|issued|asked)\b"
        + @"|\bno\s+instructions?\s*(?:[.!]|$)"
        + @"|\bidle\s+(?:remark|comment|observation)\b"
        + @"|^fill(?:s|ing)\s+(?:in\s+)?(?:the|a|this)\s+(?:\w+\s+)?(?:silence|quiet|lull|pause|moment)\b"
        + @"|^(?:says|offers|makes|gives|delivers|offering|making|giving|delivering)\s[^.!?]*\b(?:remark|comment|observation|notice|greeting)\b"
        + @"|\bnothing\s+(?:(?:was|is|has\s+been)\s+)?(?:(?:said|asked|given)\s+)?to\s+(?:answer|respond\s+to|reply\s+to)\b(?!\s+for\b)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DescribesItself();

    [GeneratedRegex(@"\[[A-Za-z][A-Za-z ,'-]{1,30}\]")]
    private static partial Regex DeliveryTag();

    [GeneratedRegex(@"[\p{L}\p{N}']+")]
    private static partial Regex WordPattern();
}
