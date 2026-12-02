using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.App.Panel;

/// <summary>How the Galaxy map draws its density pictures in a view.</summary>
public enum DensityDrawing
{
    None,
    Flat,
    ThreeD,
}

/// <summary>Which way a set of upright slices runs: each slice at one x, or at one z.</summary>
public enum SliceAxis
{
    AcrossX,
    AcrossZ,
}

/// <summary>A range of voxels in x and in z, the upper bounds excluded.</summary>
public readonly record struct VoxelBox(int Ix0, int Ix1, int Iz0, int Iz1)
{
    public bool IsEmpty => Ix1 <= Ix0 || Iz1 <= Iz0;

    public bool Covers(VoxelBox other) => Ix0 <= other.Ix0 && Ix1 >= other.Ix1 && Iz0 <= other.Iz0 && Iz1 >= other.Iz1;

    public VoxelBox Union(VoxelBox other) =>
        new(Math.Min(Ix0, other.Ix0), Math.Max(Ix1, other.Ix1), Math.Min(Iz0, other.Iz0), Math.Max(Iz1, other.Iz1));
}

/// <summary>
/// One density grid drawn in 3D in one map: upright slices of its voxels, built on the thread pool for both slice
/// directions and swapped in on the UI thread. Until a set that covers the view is ready, the last set is drawn.
/// </summary>
public sealed class GalaxyMapSlab(DensityGrid grid)
{
    /// <summary>The narrowest view drawn in 3D.</summary>
    public const double NearestAcross = 1_600;

    /// <summary>The widest view drawn in 3D.</summary>
    public const double WidestAcross = 6_400;

    /// <summary>The lowest tilt drawn in 3D, where the slices stand upright.</summary>
    public const double LowestTilt = 45;

    private const double HeadingMargin = 30;
    private const double TiltMargin = 15;
    private const double PanMargin = 0.25;

    /// <summary>The Estimated stars alpha of a voxel at each level, in 255ths; level 0 is clear.</summary>
    public static readonly IReadOnlyList<int> StarDensityAlphas = [0, 1, 1, 1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 5, 5];

    /// <summary>The Reported systems alpha of a voxel at each level, in 255ths; level 0 is clear.</summary>
    public static readonly IReadOnlyList<int> ReportedSystemsAlphas = [0, 2, 2, 2, 2, 2, 2, 3, 3, 3, 4, 4, 5, 5, 6, 7];

    private readonly SliceSet?[] _sets = new SliceSet?[2];
    private readonly bool[] _building = new bool[2];
    private int _generation;

    /// <summary>
    /// 3D in the window at <see cref="NearestAcross"/> to <see cref="WidestAcross"/> across and a tilt of
    /// <see cref="LowestTilt"/> or more; otherwise flat, and nothing edge-on.
    /// </summary>
    public static DensityDrawing For(double lightYearsAcross, double tilt, bool bigPanel)
    {
        if (!bigPanel && lightYearsAcross >= NearestAcross && lightYearsAcross <= WidestAcross && tilt >= LowestTilt)
        {
            return DensityDrawing.ThreeD;
        }

        return Math.Cos(tilt * Math.PI / 180) < 1e-6 ? DensityDrawing.None : DensityDrawing.Flat;
    }

    /// <summary>The alpha of a voxel at each level of <paramref name="grid"/>.</summary>
    public static IReadOnlyList<int> Alphas(DensityGrid grid) =>
        grid == DensityGrid.EstimatedStars ? StarDensityAlphas : ReportedSystemsAlphas;

    /// <summary>Across x where the heading faces x more than z, else across z.</summary>
    public static SliceAxis AxisFor(double heading)
    {
        var h = heading * Math.PI / 180;

        return Math.Abs(Math.Sin(h)) > Math.Abs(Math.Cos(h)) ? SliceAxis.AcrossX : SliceAxis.AcrossZ;
    }

    /// <summary>
    /// The voxels whose slab projects onto the screen: each screen corner taken back to the slab's bottom and top, no
    /// further than half the view's width in front of and behind the centre, clamped to the grid.
    /// </summary>
    public static VoxelBox BoxFor(StarDensityVolume volume, GalaxyViewport viewport, Size size)
    {
        var scale = Math.Min(size.Width, size.Height) / viewport.LightYearsAcross;
        var h = viewport.Heading * Math.PI / 180;
        var t = viewport.Tilt * Math.PI / 180;
        var (centreAcross, centreUp) = viewport.Face(new StarPosition(viewport.CentreX, viewport.CentreY, viewport.CentreZ));
        var yLow = volume.Y0;
        var yHigh = volume.Y0 + (volume.Layers * volume.VoxelLy);
        var centreDeep = (viewport.CentreX * Math.Sin(h)) + (viewport.CentreZ * Math.Cos(h));
        var window = viewport.LightYearsAcross / 2;

        double minX = double.MaxValue, maxX = double.MinValue, minZ = double.MaxValue, maxZ = double.MinValue;

        foreach (var (sx, sy) in new[] { (0.0, 0.0), (size.Width, 0.0), (0.0, size.Height), (size.Width, size.Height) })
        {
            var across = centreAcross + ((sx - (size.Width / 2)) / scale);
            var up = centreUp - ((sy - (size.Height / 2)) / scale);

            foreach (var y in new[] { yLow, yHigh })
            {
                double[] deeps = Math.Cos(t) < 1e-3 ? [double.MinValue, double.MaxValue] : [(up - (y * Math.Sin(t))) / Math.Cos(t)];

                foreach (var unclamped in deeps)
                {
                    var deep = Math.Clamp(unclamped, centreDeep - window, centreDeep + window);
                    var x = (across * Math.Cos(h)) + (deep * Math.Sin(h));
                    var z = (-across * Math.Sin(h)) + (deep * Math.Cos(h));

                    minX = Math.Min(minX, x);
                    maxX = Math.Max(maxX, x);
                    minZ = Math.Min(minZ, z);
                    maxZ = Math.Max(maxZ, z);
                }
            }
        }

        var v = volume.VoxelLy;

        return new(
            Math.Clamp((int)Math.Floor((minX - volume.X0) / v), 0, volume.Columns),
            Math.Clamp((int)Math.Ceiling((maxX - volume.X0) / v), 0, volume.Columns),
            Math.Clamp((int)Math.Floor((minZ - volume.Z0) / v), 0, volume.Rows),
            Math.Clamp((int)Math.Ceiling((maxZ - volume.Z0) / v), 0, volume.Rows));
    }

    /// <summary>
    /// The box built for a view: <see cref="BoxFor"/> over heading ±30° and tilt ±15° (no lower than 45°), widened by a
    /// quarter of the view each side for panning.
    /// </summary>
    public static VoxelBox MarginBoxFor(StarDensityVolume volume, GalaxyViewport viewport, Size size)
    {
        var box = BoxFor(volume, viewport, size);

        foreach (var dh in new[] { -HeadingMargin, 0, HeadingMargin })
        {
            foreach (var dt in new[] { -TiltMargin, 0, TiltMargin })
            {
                var tilt = Math.Clamp(viewport.Tilt + dt, LowestTilt, 90);

                box = box.Union(BoxFor(volume, viewport with { Heading = viewport.Heading + dh, Tilt = tilt }, size));
            }
        }

        var pad = (int)Math.Ceiling(viewport.LightYearsAcross * PanMargin / volume.VoxelLy);

        return new(
            Math.Max(0, box.Ix0 - pad),
            Math.Min(volume.Columns, box.Ix1 + pad),
            Math.Max(0, box.Iz0 - pad),
            Math.Min(volume.Rows, box.Iz1 + pad));
    }

    /// <summary>Draws the grid's slices in <paramref name="colour"/>, starting builds as the view needs them; <paramref name="redraw"/> is called on the UI thread when one is swapped in.</summary>
    public void Draw(DrawingContext context, GalaxyViewport viewport, Size size, Color colour, Func<StarPosition, Point> screen, Action redraw)
    {
        var volume = StarDensityVolume.Of(grid);

        if (volume.Columns == 0)
        {
            return;
        }

        var box = BoxFor(volume, viewport, size);

        if (box.IsEmpty)
        {
            return;
        }

        foreach (var axis in new[] { SliceAxis.AcrossX, SliceAxis.AcrossZ })
        {
            if (_sets[(int)axis] is not { } set || set.Colour != colour || !set.Box.Covers(box))
            {
                Start(volume, axis, MarginBoxFor(volume, viewport, size), colour, redraw);
            }
        }

        var facing = AxisFor(viewport.Heading);
        var drawn = _sets[(int)facing] ?? _sets[1 - (int)facing];

        drawn?.Draw(context, viewport, box, screen);
    }

    /// <summary>Drops every set; a build still running is dropped when it finishes.</summary>
    public void Drop()
    {
        _generation++;

        for (var i = 0; i < _sets.Length; i++)
        {
            _sets[i]?.Dispose();
            _sets[i] = null;
            _building[i] = false;
        }
    }

    private void Start(StarDensityVolume volume, SliceAxis axis, VoxelBox box, Color colour, Action redraw)
    {
        var slot = (int)axis;

        if (_building[slot])
        {
            return;
        }

        _building[slot] = true;

        var generation = _generation;
        var alphas = Alphas(grid);

        _ = Task.Run(() => SliceSet.Build(volume, axis, box, colour, alphas)).ContinueWith(
            done => Dispatcher.UIThread.Post(() => Swap(slot, generation, done, redraw)),
            TaskScheduler.Default);
    }

    private void Swap(int slot, int generation, Task<SliceSet> done, Action redraw)
    {
        if (done.Exception is not null)
        {
            return;
        }

        if (generation != _generation)
        {
            done.Result.Dispose();
            return;
        }

        _building[slot] = false;
        _sets[slot]?.Dispose();
        _sets[slot] = done.Result;
        redraw();
    }

    /// <summary>The slices of one grid across one axis for one box, as bitmaps.</summary>
    private sealed class SliceSet(SliceAxis axis, VoxelBox box, Color colour, WriteableBitmap[] slices, StarDensityVolume volume) : IDisposable
    {
        public VoxelBox Box => box;

        public Color Colour => colour;

        /// <summary>Builds the slices; safe off the UI thread.</summary>
        public static SliceSet Build(StarDensityVolume volume, SliceAxis axis, VoxelBox box, Color colour, IReadOnlyList<int> alphas)
        {
            var inks = new int[alphas.Count];

            for (var level = 1; level < alphas.Count; level++)
            {
                var k = alphas[level];
                inks[level] = (k << 24)
                    | ((((colour.R * k) + 127) / 255) << 16)
                    | ((((colour.G * k) + 127) / 255) << 8)
                    | (((colour.B * k) + 127) / 255);
            }

            var (ix0, ix1, iz0, iz1) = box;
            var layers = volume.Layers;
            var b = volume.Brick;
            var (count, width) = axis == SliceAxis.AcrossX ? (ix1 - ix0, iz1 - iz0) : (iz1 - iz0, ix1 - ix0);
            var pixels = new int[count][];

            for (var i = 0; i < count; i++)
            {
                pixels[i] = new int[width * layers];
            }

            for (var bz = iz0 / b; bz * b < iz1; bz++)
            {
                for (var bx = ix0 / b; bx * b < ix1; bx++)
                {
                    var brick = volume.BrickLevels(bx, bz).Span;

                    if (brick.IsEmpty)
                    {
                        continue;
                    }

                    var xFrom = Math.Max(ix0, bx * b);
                    var xTo = Math.Min(ix1, (bx + 1) * b);
                    var zFrom = Math.Max(iz0, bz * b);
                    var zTo = Math.Min(iz1, (bz + 1) * b);

                    for (var y = 0; y < layers; y++)
                    {
                        var row = (layers - 1 - y) * width;

                        for (var z = zFrom; z < zTo; z++)
                        {
                            var at = ((y * b) + (z - (bz * b))) * b;

                            for (var x = xFrom; x < xTo; x++)
                            {
                                var level = brick[at + (x - (bx * b))];

                                if (level == 0)
                                {
                                    continue;
                                }

                                var ink = inks[Math.Min((int)level, inks.Length - 1)];

                                if (axis == SliceAxis.AcrossX)
                                {
                                    pixels[x - ix0][row + (z - iz0)] = ink;
                                }
                                else
                                {
                                    pixels[z - iz0][row + (x - ix0)] = ink;
                                }
                            }
                        }
                    }
                }
            }

            var slices = new WriteableBitmap[count];

            for (var i = 0; i < count; i++)
            {
                slices[i] = new WriteableBitmap(new PixelSize(width, layers), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);

                using var frame = slices[i].Lock();

                for (var row = 0; row < layers; row++)
                {
                    Marshal.Copy(pixels[i], row * width, frame.Address + (row * frame.RowBytes), width);
                }
            }

            return new SliceSet(axis, box, colour, slices, volume);
        }

        /// <summary>Draws the slices inside <paramref name="shown"/> back to front through <paramref name="screen"/>.</summary>
        public void Draw(DrawingContext context, GalaxyViewport viewport, VoxelBox shown, Func<StarPosition, Point> screen)
        {
            var across = axis == SliceAxis.AcrossX;
            var first = across ? box.Ix0 : box.Iz0;
            var (from, to) = across ? (Math.Max(shown.Ix0, box.Ix0), Math.Min(shown.Ix1, box.Ix1)) : (Math.Max(shown.Iz0, box.Iz0), Math.Min(shown.Iz1, box.Iz1));
            var (columnFrom, columnTo) = across
                ? (Math.Max(shown.Iz0, box.Iz0) - box.Iz0, Math.Min(shown.Iz1, box.Iz1) - box.Iz0)
                : (Math.Max(shown.Ix0, box.Ix0) - box.Ix0, Math.Min(shown.Ix1, box.Ix1) - box.Ix0);

            if (from >= to || columnFrom >= columnTo)
            {
                return;
            }

            var v = volume.VoxelLy;
            var x0 = volume.X0 + (box.Ix0 * v);
            var z0 = volume.Z0 + (box.Iz0 * v);
            var yTop = volume.Y0 + (volume.Layers * v);
            var h = viewport.Heading * Math.PI / 180;
            var t = viewport.Tilt * Math.PI / 180;
            var deeper = across ? Math.Sin(h) * Math.Sin(t) : Math.Cos(h) * Math.Sin(t);
            var source = new Rect(columnFrom, 0, columnTo - columnFrom, volume.Layers);

            using var options = context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.LowQuality });

            for (var n = 0; n < to - from; n++)
            {
                var index = deeper > 0 ? to - 1 - n : from + n;
                Point origin;
                Vector step;

                if (across)
                {
                    var x = volume.X0 + ((index + 0.5) * v);
                    origin = screen(new StarPosition(x, yTop, z0));
                    step = screen(new StarPosition(x, yTop, z0 + v)) - origin;
                }
                else
                {
                    var z = volume.Z0 + ((index + 0.5) * v);
                    origin = screen(new StarPosition(x0, yTop, z));
                    step = screen(new StarPosition(x0 + v, yTop, z)) - origin;
                }

                var down = screen(new StarPosition(0, yTop - v, 0)) - screen(new StarPosition(0, yTop, 0));

                if (Math.Abs((step.X * down.Y) - (step.Y * down.X)) < 1e-9)
                {
                    continue;
                }

                using (context.PushTransform(new Matrix(step.X, step.Y, down.X, down.Y, origin.X, origin.Y)))
                {
                    context.DrawImage(slices[index - first], source, source);
                }
            }
        }

        public void Dispose()
        {
            foreach (var slice in slices)
            {
                slice.Dispose();
            }
        }
    }
}
