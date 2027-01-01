using D47.Core.Journal;

namespace D47.Core.Knowledge;

/// <summary>
/// The box a system address puts its system in: a mass code from 0 (<c>a</c>) to 7 (<c>h</c>) and the box's place
/// on the galaxy's grid, counted in boxes of that size.
/// </summary>
public readonly record struct Boxel(int MassCode, int X, int Y, int Z)
{
    private const int MassCodeBits = 3;

    private static readonly StarPosition GridOrigin = new(-49985, -40985, -24105);

    private int XBits => 14 - MassCode;

    private int YBits => 13 - MassCode;

    private int ZBits => 14 - MassCode;

    private int NumberShift => MassCodeBits + ZBits + YBits + XBits;

    private int NumberBits => 11 + (3 * MassCode);

    /// <summary>The mass code as a system name writes it, <c>a</c> to <c>h</c>.</summary>
    public char Letter => (char)('a' + MassCode);

    /// <summary>The side of the box, in light years.</summary>
    public int Side => 10 << MassCode;

    /// <summary>The corner with the lowest coordinates.</summary>
    public StarPosition Corner => new(
        GridOrigin.X + (X * Side),
        GridOrigin.Y + (Y * Side),
        GridOrigin.Z + (Z * Side));

    /// <summary>The box a system address names.</summary>
    public static Boxel Of(long systemAddress)
    {
        var sized = new Boxel((int)Bits(systemAddress, 0, MassCodeBits), 0, 0, 0);

        return sized with
        {
            X = (int)Bits(systemAddress, MassCodeBits + sized.ZBits + sized.YBits, sized.XBits),
            Y = (int)Bits(systemAddress, MassCodeBits + sized.ZBits, sized.YBits),
            Z = (int)Bits(systemAddress, MassCodeBits, sized.ZBits),
        };
    }

    /// <summary>A system's number in its box, which a procedural name ends with.</summary>
    public static int NumberOf(long systemAddress)
    {
        var boxel = Of(systemAddress);

        return (int)Bits(systemAddress, boxel.NumberShift, boxel.NumberBits);
    }

    /// <summary>The address of the system with this number in the box.</summary>
    public long Address(int number) =>
        (long)MassCode
        | ((long)Z << MassCodeBits)
        | ((long)Y << (MassCodeBits + ZBits))
        | ((long)X << (MassCodeBits + ZBits + YBits))
        | ((long)number << NumberShift);

    /// <summary>Light years from a point to the farthest corner, which no system in the box is beyond.</summary>
    public double FarthestFrom(StarPosition point)
    {
        var (corner, side) = (Corner, Side);

        return point.DistanceTo(new StarPosition(
            Farther(point.X, corner.X, side),
            Farther(point.Y, corner.Y, side),
            Farther(point.Z, corner.Z, side)));
    }

    private static double Farther(double at, double low, int side) =>
        at < low + (side / 2.0) ? low + side : low;

    private static long Bits(long value, int shift, int count) => (value >> shift) & ((1L << count) - 1);
}
