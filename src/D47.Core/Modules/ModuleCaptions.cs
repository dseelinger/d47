using D47.Core.Vr;

namespace D47.Core.Modules;

/// <summary>Shows each module's latest caption in the band. Used on the thread that uses <paramref name="layer"/>.</summary>
/// <param name="latest">The latest caption of each module that is on; must not block.</param>
/// <param name="muted">Whether the module with this id is muted.</param>
/// <param name="speaking">Whether d47 is speaking, during which a new caption is ignored.</param>
public sealed class ModuleCaptions(
    CaptionLayer layer,
    Func<IReadOnlyList<ModuleCaption>> latest,
    Func<string, bool> muted,
    Func<bool> speaking)
{
    /// <summary>The sequence of the last caption shown or ignored, by module id.</summary>
    private readonly Dictionary<string, long> _taken = new(StringComparer.Ordinal);

    public void Serve(DateTimeOffset now)
    {
        var captions = latest();

        foreach (var caption in captions.OrderBy(caption => caption.Sequence))
        {
            var id = caption.ModuleId;
            var isNew = !_taken.TryGetValue(id, out var taken) || taken != caption.Sequence;

            _taken[id] = caption.Sequence;

            if (muted(id))
            {
                layer.Remove(id, now);
                continue;
            }

            if (isNew && !speaking())
            {
                layer.Say(caption.Text, now, id);
            }

            if (caption.Ended)
            {
                layer.Quiet(now, id);
            }
        }

        if (layer.Module is { } shown && captions.All(caption => caption.ModuleId != shown))
        {
            layer.Quiet(now, shown);
        }
    }
}
