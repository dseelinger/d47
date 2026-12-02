using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

/// <summary>A small volume in the generator's 3D layout, built in memory.</summary>
public class AStarDensityVolumeReadsItsBricksTests
{
    private const int Columns = 5;
    private const int Layers = 3;
    private const int Rows = 7;
    private const int Brick = 4;

    /// <summary>Every voxel's level, except in brick (1, 0), which is left empty.</summary>
    private static byte Expected(int x, int y, int z) =>
        x >= Brick && z < Brick ? (byte)0 : (byte)(((x * 7) + (y * 5) + (z * 3) + 1) % 16);

    /// <summary>Writes the layout <c>tools/gen-star-density.py</c> writes; an all-zero brick gets offset and length 0.</summary>
    private static MemoryStream Written(Func<int, int, int, byte> level, string date = "2026-12-02")
    {
        var bricksX = (Columns + Brick - 1) / Brick;
        var bricksZ = (Rows + Brick - 1) / Brick;
        var header = new byte[10 + 16 + 32 + 8];

        Encoding.ASCII.GetBytes(date).CopyTo(header, 0);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(10), Columns);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(14), Layers);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(18), Rows);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(22), Brick);
        BinaryPrimitives.WriteDoubleLittleEndian(header.AsSpan(26), 160);
        BinaryPrimitives.WriteDoubleLittleEndian(header.AsSpan(34), -49985);
        BinaryPrimitives.WriteDoubleLittleEndian(header.AsSpan(42), -2585);
        BinaryPrimitives.WriteDoubleLittleEndian(header.AsSpan(50), -24105);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(58), bricksX);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(62), bricksZ);

        var table = new byte[bricksX * bricksZ * 12];
        var bodies = new MemoryStream();
        long offset = header.Length + table.Length;

        for (var bz = 0; bz < bricksZ; bz++)
        {
            for (var bx = 0; bx < bricksX; bx++)
            {
                var levels = new byte[Layers * Brick * Brick];

                for (var y = 0; y < Layers; y++)
                {
                    for (var z = 0; z < Brick; z++)
                    {
                        for (var x = 0; x < Brick; x++)
                        {
                            var (gx, gz) = ((bx * Brick) + x, (bz * Brick) + z);
                            levels[(((y * Brick) + z) * Brick) + x] = gx < Columns && gz < Rows ? level(gx, y, gz) : (byte)0;
                        }
                    }
                }

                if (levels.All(value => value == 0))
                {
                    continue;
                }

                var packed = new byte[levels.Length / 2];

                for (var i = 0; i < packed.Length; i++)
                {
                    packed[i] = (byte)(levels[2 * i] | (levels[(2 * i) + 1] << 4));
                }

                var body = new MemoryStream();

                using (var deflate = new ZLibStream(body, CompressionLevel.SmallestSize, leaveOpen: true))
                {
                    deflate.Write(packed);
                }

                var entry = table.AsSpan(((bz * bricksX) + bx) * 12);
                BinaryPrimitives.WriteInt64LittleEndian(entry, offset);
                BinaryPrimitives.WriteInt32LittleEndian(entry[8..], (int)body.Length);
                bodies.Write(body.ToArray());
                offset += body.Length;
            }
        }

        var file = new MemoryStream();
        file.Write(header);
        file.Write(table);
        file.Write(bodies.ToArray());
        file.Position = 0;
        return file;
    }

    private static StarDensityVolume Volume() => StarDensityVolume.Read(Written(Expected));

    [Fact]
    public void TheHeaderGivesTheSizeTheVoxelAndTheOrigin()
    {
        var volume = Volume();

        Assert.Equal(new DateOnly(2026, 12, 2), volume.DumpDate);
        Assert.Equal((Columns, Layers, Rows, Brick), (volume.Columns, volume.Layers, volume.Rows, volume.Brick));
        Assert.Equal((2, 2), (volume.BricksX, volume.BricksZ));
        Assert.Equal((160.0, -49985.0, -2585.0, -24105.0), (volume.VoxelLy, volume.X0, volume.Y0, volume.Z0));
    }

    [Fact]
    public void EveryVoxelReadsBackThroughTheBrickTable()
    {
        var volume = Volume();

        for (var z = 0; z < Rows; z++)
        {
            for (var y = 0; y < Layers; y++)
            {
                for (var x = 0; x < Columns; x++)
                {
                    Assert.Equal(Expected(x, y, z), volume.Level(x, y, z));
                }
            }
        }
    }

    [Fact]
    public void TheLowNibbleIsTheVoxelBeforeTheHighOne()
    {
        var volume = StarDensityVolume.Read(Written((x, y, z) => (x, y, z) switch
        {
            (0, 0, 0) => 1,
            (1, 0, 0) => 15,
            _ => 0,
        }));

        Assert.Equal(1, volume.Level(0, 0, 0));
        Assert.Equal(15, volume.Level(1, 0, 0));

        var levels = volume.BrickLevels(0, 0).Span;

        Assert.Equal(Layers * Brick * Brick, levels.Length);
        Assert.Equal(1, levels[0]);
        Assert.Equal(15, levels[1]);
    }

    [Fact]
    public void ABrickIsInYThenZThenXOrderAndPaddedWithZero()
    {
        var volume = Volume();
        var levels = volume.BrickLevels(1, 1).Span;

        Assert.Equal(Expected(Brick, 2, Brick + 1), levels[(((2 * Brick) + 1) * Brick) + 0]);
        Assert.Equal(0, levels[(((2 * Brick) + 1) * Brick) + (Columns - Brick)]);
        Assert.Equal(0, levels[(((2 * Brick) + (Rows - Brick)) * Brick) + 0]);
    }

    [Fact]
    public void AnEmptyBrickReadsAsZero()
    {
        var volume = Volume();

        Assert.True(volume.BrickLevels(1, 0).IsEmpty);
        Assert.Equal(0, volume.Level(Brick, 1, 2));
        Assert.Equal(0, volume.Level(Columns - 1, Layers - 1, Brick - 1));
        Assert.False(volume.BrickLevels(0, 0).IsEmpty);
    }

    [Fact]
    public void AVoxelOutsideTheGridReadsAsZero()
    {
        var volume = StarDensityVolume.Read(Written((_, _, _) => 9));

        Assert.Equal(9, volume.Level(0, 0, 0));
        Assert.Equal(0, volume.Level(-1, 0, 0));
        Assert.Equal(0, volume.Level(Columns, 0, 0));
        Assert.Equal(0, volume.Level(0, -1, 0));
        Assert.Equal(0, volume.Level(0, Layers, 0));
        Assert.Equal(0, volume.Level(0, 0, Rows));
        Assert.Equal(0, volume.Level(int.MinValue, int.MaxValue, 0));
        Assert.True(volume.BrickLevels(2, 0).IsEmpty);
        Assert.True(volume.BrickLevels(0, -1).IsEmpty);
    }

    [Fact]
    public void BricksUnpackedOnManyThreadsAtOnceAgree()
    {
        var volume = Volume();

        Parallel.For(0, 64, i =>
        {
            var (x, y, z) = (i % Columns, i % Layers, i % Rows);
            Assert.Equal(Expected(x, y, z), volume.Level(x, y, z));
        });
    }

    [Fact]
    public void ABrickPastTheEndOfTheFileIsRefused()
    {
        var bytes = Written(Expected).ToArray();
        BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(66), bytes.Length);

        Assert.Throws<InvalidDataException>(() => StarDensityVolume.Read(new MemoryStream(bytes)));
    }
}
