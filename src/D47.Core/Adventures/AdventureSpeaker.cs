namespace D47.Core.Adventures;

/// <summary>A story's cast member as the core's prompts are told it: the id a line names, the name, and who they are.</summary>
public sealed record AdventureSpeaker(string Id, string Name, string Who)
{
    /// <summary>Who the member is to the Commander, public; null when the story has none.</summary>
    public string? Role { get; init; }

    /// <summary>The Commander's notes on the member, which add to <see cref="Who"/>; null for none.</summary>
    public string? Notes { get; init; }
}
