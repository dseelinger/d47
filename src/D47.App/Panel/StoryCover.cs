using System.Collections.Concurrent;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using D47.Core.Interface;
using D47.Core.Storage;

namespace D47.App.Panel;

/// <summary>A story's cover, drawn whole at a fixed size.</summary>
internal static class StoryCover
{
    public const double CardWidth = 160;

    public const double CardHeight = 240;

    public const double PageWidth = 288;

    public const double PageHeight = 432;

    private const int MostKept = 64;

    private static readonly ConcurrentDictionary<(IFileSystem Files, string Path, DateTime Written, int Width), Bitmap> Cache = new();

    /// <summary>The cover named <paramref name="cover"/> at <paramref name="width"/> by <paramref name="height"/>, or null when it is not on disk.</summary>
    public static Border? For(SpeakerPictures? pictures, string? cover, string title, double width, double height)
    {
        if (pictures is null || pictures.Find(cover) is not { } file || Decode(pictures.Files, file, (int)(width * 2)) is not { } bitmap)
        {
            return null;
        }

        var image = new Image
        {
            Source = bitmap,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };

        AutomationProperties.SetName(image, $"Cover of {title}");

        return new Border
        {
            Width = width,
            Height = height,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Child = image,
        };
    }

    private static Bitmap? Decode(IFileSystem files, string file, int width)
    {
        try
        {
            if (files.Stat(file) is not { } state)
            {
                return null;
            }

            var key = (files, file, state.Written, width);

            if (Cache.TryGetValue(key, out var cached))
            {
                return cached;
            }

            using var stream = files.OpenRead(file);

            if (stream is null)
            {
                return null;
            }

            foreach (var old in Cache.Keys.Where(old => old.Files == files && old.Path == file && old.Width == width).ToList())
            {
                Cache.TryRemove(old, out _);
            }

            if (Cache.Count >= MostKept)
            {
                Cache.Clear();
            }

            return Cache[key] = Bitmap.DecodeToWidth(stream, width);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }
}

/// <summary>
/// The text beside a story's cover: name, meta line, tagline, body, and the rating at the bottom. A body that is a
/// <see cref="D47.App.Controls.ClampedText"/> is cut at four lines, or three when the name or meta line wraps.
/// </summary>
internal sealed class StoryCardText : Grid
{
    private const double Gap = 6;

    private readonly TextBlock _name;
    private readonly TextBlock _meta;
    private readonly Control? _body;

    public StoryCardText(TextBlock name, TextBlock meta, Control? tagline, Control? body, Control? rating)
    {
        _name = name;
        _meta = meta;
        _body = body;
        Margin = new Thickness(16, 10, 16, 12);
        RowDefinitions = new RowDefinitions("Auto,Auto,Auto,Auto,*,Auto");

        Place(name, 0, 0);
        Place(meta, 1, Gap);
        Place(tagline, 2, Gap);
        Place(body, 3, Gap);
        Place(rating, 5, Gap);

        if (rating is not null)
        {
            rating.VerticalAlignment = VerticalAlignment.Bottom;
        }
    }

    private void Place(Control? child, int row, double top)
    {
        if (child is null)
        {
            return;
        }

        child.Margin = new Thickness(0, top, 0, 0);
        SetRow(child, row);
        Children.Add(child);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (_body is D47.App.Controls.ClampedText clamped && !double.IsInfinity(availableSize.Width))
        {
            clamped.Lines = Wraps(_name, availableSize.Width) || Wraps(_meta, availableSize.Width) ? 3 : 4;
        }

        return base.MeasureOverride(availableSize);
    }

    private static bool Wraps(TextBlock text, double width)
    {
        text.Measure(new Size(width, double.PositiveInfinity));
        var wrapped = text.DesiredSize.Height;
        text.Measure(Size.Infinity);
        return wrapped > text.DesiredSize.Height + 1;
    }
}
