namespace D47.Core.Conversation;

/// <summary>Reads the JSON object out of a model's reply.</summary>
internal static class ModelReply
{
    /// <summary>The text from the first <c>{</c> to the last <c>}</c>, without any markdown fence around it; null when there is none.</summary>
    public static string? Unfence(string reply)
    {
        var start = reply.IndexOf('{');
        var end = reply.LastIndexOf('}');

        return start >= 0 && end > start ? reply[start..(end + 1)] : null;
    }
}
