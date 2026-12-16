using HandySerialization.Wrappers;

namespace HandySerialization.Extensions.Bits;

public static class RiceCodingExtensions
{
    /// <summary>
    /// Write out a number using rice coding. Suitable for small numbers.
    /// </summary>
    /// <typeparam name="TBytes"></typeparam>
    /// <param name="writer">The bit writer to append bits to</param>
    /// <param name="bytes">The underlying byte writer that flushed bits are written to</param>
    /// <param name="value">The value to encode; must satisfy value &gt;&gt; k &lt;= 255 so the quotient fits the unary encoding</param>
    /// <param name="k">The rice coding parameter (divisor = 2^k, must be &lt; 32); the value is split into a quotient, written in unary, and a remainder of k bits.
    /// Choose k near log2 of the mean value so most values fit in the k bit remainder; too large wastes bits on the remainder, too small pays unary overhead per bit of the quotient.</param>
    public static void WriteRiceCode32<TBytes>(ref this BitWriter writer, ref TBytes bytes, uint value, byte k)
        where TBytes : struct, IByteWriter
    {
        // k >= 32 would make the shifts below wrap around (shift counts are masked to 5 bits)
        if (k >= 32)
            throw new ArgumentOutOfRangeException(nameof(k));

        var mask = (1u << k) - 1u;

        var q = value >> k;
        var r = value & mask;

        // the unary writer takes a byte, so a larger quotient would silently truncate
        if (q > byte.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(value), "Quotient too large - value >> k must be <= 255");

        writer.WriteUnaryInt(ref bytes, (byte)q);
        writer.WriteSmallUInt(ref bytes, r, k);
    }

    public static uint ReadRiceCode32<TBytes>(ref this BitReader reader, ref TBytes bytes, byte k)
        where TBytes : struct, IByteReader
    {
        // k >= 32 would make the shifts below wrap around (shift counts are masked to 5 bits)
        if (k >= 32)
            throw new ArgumentOutOfRangeException(nameof(k));

        var q = (uint)reader.ReadUnaryInt(ref bytes);
        var r = (uint)reader.ReadSmallUInt(ref bytes, k);

        return (q << k) | r;
    }
}