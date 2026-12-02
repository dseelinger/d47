using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using SkiaSharp;

namespace D47.App.Panel;

/// <summary>
/// The Galaxy map's ground and density pictures, drawn with the matrices and sampling a <see cref="DrawingContext"/> uses.
/// On a CPU canvas at full opacity, <see cref="Start"/> draws them into a buffer in horizontal bands on the thread pool
/// and <see cref="Finish"/> waits for the bands and copies the buffer onto the canvas, so the caller can work between
/// the two; the pixels are the same as drawing the pictures one after another. Elsewhere <see cref="Start"/> draws them
/// one after another and <see cref="Finish"/> does nothing.
/// </summary>
/// <remarks>
/// Only for a canvas that draws immediately. Both steps are drawn at the same transform and clip, with nothing drawn
/// between them.
/// </remarks>
internal sealed class GalaxyMapPictures(Rect bounds, Color background, IReadOnlyList<GalaxyMapPictures.Picture> pictures, GalaxyMapPictures.Buffer buffer)
{
    /// <summary>One picture: <see cref="Source"/> of the image drawn into <see cref="Dest"/> through <see cref="Transform"/>, where there is one.</summary>
    internal sealed record Picture(WriteableBitmap Image, Rect Source, Rect Dest, Matrix? Transform, BitmapInterpolationMode Interpolation);

    /// <summary>The device pixels the bands are drawn into, kept from one draw of a map to the next.</summary>
    internal sealed class Buffer
    {
        private SKBitmap? _bitmap;

        /// <summary>The bands being drawn into the bitmap, if any.</summary>
        public Task? Drawing { get; set; }

        public SKBitmap For(SKImageInfo info)
        {
            Drawing?.Wait();
            Drawing = null;

            if (_bitmap is null || _bitmap.Info != info)
            {
                _bitmap?.Dispose();
                _bitmap = new SKBitmap(info);
            }

            return _bitmap;
        }
    }

    private const int FewestBandRows = 16;

    private static readonly ConditionalWeakTable<WriteableBitmap, SKImage> Rasters = [];

    private SKBitmap? _drawn;
    private SKRectI _area;

    public ICustomDrawOperation Start => new Step(bounds, StartOn);

    public ICustomDrawOperation Finish => new Step(bounds, FinishOn);

    private void StartOn(ImmediateDrawingContext context)
    {
        if (pictures.Count == 0 || context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature)
        {
            return;
        }

        var matrices = new SKMatrix44[pictures.Count];

        for (var i = 0; i < pictures.Count; i++)
        {
            matrices[i] = Placed(context, feature, pictures[i].Transform);
        }

        var images = pictures.Select(picture => Raster(picture.Image)).ToArray();

        using var lease = feature.Lease();
        var canvas = lease.SkCanvas;

        if (lease.GrContext is null && lease.CurrentOpacity == 1)
        {
            StartBands(canvas.DeviceClipBounds, matrices, images);
            return;
        }

        canvas.Save();

        for (var i = 0; i < pictures.Count; i++)
        {
            canvas.SetMatrix(matrices[i]);
            Draw(canvas, images[i], pictures[i], lease.CurrentOpacity);
        }

        canvas.Restore();
    }

    private void FinishOn(ImmediateDrawingContext context)
    {
        if (_drawn is not { } drawn || buffer.Drawing is not { } drawing || context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature)
        {
            return;
        }

        drawing.Wait();
        buffer.Drawing = null;
        _drawn = null;

        using var image = SKImage.FromPixels(drawn.Info, drawn.GetPixels(), drawn.RowBytes);
        var area = new SKRect(_area.Left, _area.Top, _area.Right, _area.Bottom);

        using var lease = feature.Lease();
        var canvas = lease.SkCanvas;

        canvas.Save();
        canvas.ResetMatrix();
        canvas.DrawImage(image, area, area);
        canvas.Restore();
    }

    /// <summary>The canvas matrix the drawing context sets for <paramref name="transform"/> pushed on its current one.</summary>
    private static SKMatrix44 Placed(ImmediateDrawingContext context, ISkiaSharpApiLeaseFeature feature, Matrix? transform)
    {
        if (transform is not { } pushed)
        {
            using var lease = feature.Lease();

            return lease.SkCanvas.TotalMatrix44;
        }

        using (context.PushSetTransform(pushed))
        {
            using var lease = feature.Lease();

            return lease.SkCanvas.TotalMatrix44;
        }
    }

    /// <summary>Starts drawing the pictures inside <paramref name="clip"/> into the buffer, a band of rows to each worker, over the background.</summary>
    private void StartBands(SKRectI clip, SKMatrix44[] matrices, SKImage[] images)
    {
        if (clip.Width <= 0 || clip.Height <= 0)
        {
            return;
        }

        var bitmap = buffer.For(new SKImageInfo(clip.Right, clip.Bottom, SKImageInfo.PlatformColorType, SKAlphaType.Premul));
        var info = bitmap.Info;
        var pixels = bitmap.GetPixels();
        var rowBytes = bitmap.RowBytes;
        var fill = new SKColor(background.R, background.G, background.B, background.A);
        var bands = Math.Clamp(clip.Height / FewestBandRows, 1, 2 * Environment.ProcessorCount);
        var rows = (clip.Height + bands - 1) / bands;

        _drawn = bitmap;
        _area = clip;
        buffer.Drawing = Task.Run(() => Parallel.For(0, bands, band =>
        {
            var top = clip.Top + (band * rows);
            var bottom = Math.Min(clip.Bottom, top + rows);

            if (top >= bottom)
            {
                return;
            }

            using var surface = SKSurface.Create(info, pixels, rowBytes);
            var drawing = surface.Canvas;

            drawing.ClipRect(new SKRect(clip.Left, top, clip.Right, bottom));
            drawing.Clear(fill);

            for (var i = 0; i < matrices.Length; i++)
            {
                drawing.SetMatrix(matrices[i]);
                Draw(drawing, images[i], pictures[i], 1);
            }
        }));
    }

    /// <summary>Draws as Avalonia's Skia drawing context draws a bitmap.</summary>
    private static void Draw(SKCanvas canvas, SKImage image, Picture picture, double opacity)
    {
        var source = picture.Source.ToSKRect();
        var dest = picture.Dest.ToSKRect();
        var upscaling = dest.Width > source.Width || dest.Height > source.Height;

        using var paint = new SKPaint
        {
            Color = new SKColor(255, 255, 255, (byte)(255.0 * opacity)),
            BlendMode = SKBlendMode.SrcOver,
            IsAntialias = true,
        };

        canvas.DrawImage(image, source, dest, Sampling(picture.Interpolation, upscaling), paint);
    }

    /// <summary>The sampling Avalonia's Skia backend uses for <paramref name="mode"/>.</summary>
    private static SKSamplingOptions Sampling(BitmapInterpolationMode mode, bool upscaling) => mode switch
    {
        BitmapInterpolationMode.None => new SKSamplingOptions(SKFilterMode.Nearest, SKMipmapMode.None),
        BitmapInterpolationMode.MediumQuality => new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear),
        BitmapInterpolationMode.HighQuality => upscaling
            ? new SKSamplingOptions(SKCubicResampler.Mitchell)
            : new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear),
        _ => new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None),
    };

    /// <summary>A copy of the picture's pixels that every band can read at once; kept while the picture is.</summary>
    private static SKImage Raster(WriteableBitmap image) =>
        Rasters.GetValue(image, picture =>
        {
            using var locked = picture.Lock();

            return SKImage.FromPixelCopy(
                new SKImageInfo(locked.Size.Width, locked.Size.Height, SKColorType.Bgra8888, SKAlphaType.Premul),
                locked.Address,
                locked.RowBytes);
        });

    /// <summary>One step drawn immediately where the map is drawing.</summary>
    private sealed class Step(Rect bounds, Action<ImmediateDrawingContext> draw) : ICustomDrawOperation
    {
        public Rect Bounds => bounds;

        public bool HitTest(Point p) => false;

        public bool Equals(ICustomDrawOperation? other) => false;

        public void Render(ImmediateDrawingContext context) => draw(context);

        public void Dispose()
        {
        }
    }
}
