namespace D47.Core.Modules;

/// <summary>The sentence a module's audio is speaking, from its <c>notifications/d47/caption</c>.</summary>
public sealed record ModuleCaption
{
    public const int MaxText = 2000;

    /// <param name="sequence">Higher for each later caption from any module.</param>
    public ModuleCaption(string moduleId, long sequence, string text)
    {
        ModuleId = moduleId;
        Sequence = sequence;
        Text = Cut(text);
    }

    public string ModuleId { get; }

    public long Sequence { get; }

    public string Text { get; }

    /// <summary>Whether the module has since said that nothing is being spoken, or that it is not playing.</summary>
    public bool Ended { get; init; }

    public static string Cut(string text) => text.Length > MaxText ? text[..MaxText] : text;
}
