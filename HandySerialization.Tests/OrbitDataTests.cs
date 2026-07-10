using HandySerialization.Extensions;
using HandySerialization.Extensions.Bits;
using HandySerialization.Wrappers;
using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;

namespace HandySerialization.Tests;

[TestClass]
public class OrbitDataTests
{
    private class OrbitDataPage
    {
        public List<double3> Positions;
        public List<double3> Velocities;
        public List<double> Timestamps;

        public ulong ID;
        public long ByteSize;

        public OrbitDataPage(List<double3> positions, List<double3> velocities, List<double> timestamps, ulong id, long size)
        {
            Positions = positions;
            Velocities = velocities;
            Timestamps = timestamps;
            ID = id;
            ByteSize = size;
        }

        public static OrbitDataPage Read(FileStream stream)
        {
            var start = stream.Position;
            using var reader = new BinaryReader(stream);

            var count = reader.ReadInt32();
            var id = reader.ReadUInt64();

            var p = new List<double3>();
            var v = new List<double3>();
            var t = new List<double>();

            for (var i = 0; i < count; i++)
                p.Add(new double3(reader.ReadDouble(), reader.ReadDouble(), reader.ReadDouble()));
            for (var i = 0; i < count; i++)
                v.Add(new double3(reader.ReadDouble(), reader.ReadDouble(), reader.ReadDouble()));
            for (var i = 0; i < count; i++)
                t.Add(reader.ReadDouble());

            return new OrbitDataPage(p, v, t, id, stream.Position - start);
        }

        public void Write(Stream dest)
        {
            using var writer = new BinaryWriter(dest);

            writer.Write(Positions.Count);
            writer.Write(ID);

            for (var i = 0; i < Positions.Count; i++)
            {
                writer.Write(Positions[i].X);
                writer.Write(Positions[i].Y);
                writer.Write(Positions[i].Z);
            }

            for (var i = 0; i < Velocities.Count; i++)
            {
                writer.Write(Velocities[i].X);
                writer.Write(Velocities[i].Y);
                writer.Write(Velocities[i].Z);
            }

            for (var i = 0; i < Timestamps.Count; i++)
            {
                writer.Write(Timestamps[i]);
            }
        }
    }

    private record struct double3(double X, double Y, double Z)
    {
        public static double3 operator+(double3 a, double3 b) => new double3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static double3 operator-(double3 a, double3 b) => new double3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static double3 operator/(double3 a, double b) => new double3(a.X / b, a.Y / b, a.Z / b);
    }

    private record struct RunResult(
        long TotalBytesSaved, double SizePercentage,
        double AvgBytesPerDatapoint,
        double AvgBytesPerDouble
    );

    private RunResult TestRun(Action<OrbitDataPage, Stream> writer)
    {
        var better = new List<long>();
        var worse = new List<long>();

        var timer = new Stopwatch();
        timer.Start();

        var totalDatapoints = 0;
        var totalBaseline = 0L;
        var totalActual = 0L;
        foreach (var dat in Directory.EnumerateFiles("OrbitData", "*.dat"))
        {
            using var file = File.Open(dat, FileMode.Open);
            var page = OrbitDataPage.Read(file);
            totalBaseline += page.ByteSize;
            totalDatapoints += page.Velocities.Count;

            var result = new MemoryStream();
            writer(page, result);

            totalActual += result.Length;

            if (result.Position > page.ByteSize)
                worse.Add(result.Position - page.ByteSize);
            else
                better.Add(result.Position - page.ByteSize);
        }

        if (worse.Count > 0)
            throw new NotImplementedException("That made it worse");

        var totalSaved = worse.Sum() + better.Sum();
        return new RunResult(
            totalSaved,
            totalActual / (double)totalBaseline,
            totalActual / (double)totalDatapoints,
            totalActual / (double)totalDatapoints / 7
        );
    }

    [TestMethod]
    public void DoubleInt()
    {
        const double value = (1.496e+11) * 1;

        // Translate the double into sign, exponent and mantissa.
        var bits = BitConverter.DoubleToInt64Bits(value);

        // Note that the shift is sign-extended, hence the test against -1 not 1
        var negative = (bits & (1L << 63)) != 0;
        var exponent = (int)((bits >> 52) & 0b11111111111);
        var mantissa = bits & 0xfffffffffffff;

        Console.WriteLine(negative);
        Console.WriteLine(exponent.ToString());
        Console.WriteLine(mantissa.ToString());

        
    }

    [TestMethod]
    public void Options()
    {
        //// AvgBytesPerDatapoint = 47.9
        //var gzip = TestRun((page, stream) => page.Write(new GZipStream(stream, CompressionLevel.Optimal, true)));
        //Console.WriteLine("GZIP (Optimal):" + gzip);
        //Console.WriteLine();
        
        //// AvgBytesPerDatapoint = 46.3
        //var brotli = TestRun((page, stream) => page.Write(new BrotliStream(stream, CompressionLevel.Optimal, true)));
        //Console.WriteLine("Brotli (Optimal):" + brotli);
        //Console.WriteLine();
        
        //// AvgBytesPerDatapoint = 47.8
        //var deflateOpt = TestRun((page, stream) => page.Write(new DeflateStream(stream, CompressionLevel.Optimal, true)));
        //Console.WriteLine("DEFLATE (Optimal):" + deflateOpt);
        //Console.WriteLine();
        
        //// AvgBytesPerDatapoint = 42.2
        //var custom1 = TestRun(CustomWrite1);
        //Console.WriteLine("CUSTOM1:" + custom1);
        //Console.WriteLine();
        
        //// AvgBytesPerDatapoint = 41.0
        //var custom2 = TestRun(CustomWrite2);
        //Console.WriteLine("CUSTOM2:" + custom2);
        //Console.WriteLine();

        // AvgBytesPerDatapoint = 19.1
        var custom3 = TestRun(CustomWrite3);
        Console.WriteLine("CUSTOM3:" + custom3);
        Console.WriteLine();

        // AvgBytesPerDatapoint = 11.9
        var custom3d = TestRun(CustomWrite3WithDeflate);
        Console.WriteLine("CUSTOM3+DEFLATE:" + custom3d);
        Console.WriteLine();
    }

    private static void CustomWrite1(OrbitDataPage page, Stream stream)
    {
        using var deflate = new DeflateStream(stream, CompressionLevel.Fastest, true);

        var writer = new StreamByteWriter(deflate);

        writer.Write((ushort)page.Positions.Count);
        writer.Write(page.ID);

        // Pos
        writer.WriteCompressedSequenceFloat64(page.Positions.Select(a => a.X).ToArray());
        writer.WriteCompressedSequenceFloat64(page.Positions.Select(a => a.Y).ToArray());
        writer.WriteCompressedSequenceFloat64(page.Positions.Select(a => a.Z).ToArray());

        // Vel
        writer.WriteCompressedSequenceFloat64(page.Velocities.Select(a => a.X).ToArray());
        writer.WriteCompressedSequenceFloat64(page.Velocities.Select(a => a.Y).ToArray());
        writer.WriteCompressedSequenceFloat64(page.Velocities.Select(a => a.Z).ToArray());

        // Times
        writer.WriteCompressedSequenceFloat64(page.Timestamps.ToArray());
    }

    private static void CustomWrite2(OrbitDataPage page, Stream stream)
    {
        using var deflate = new DeflateStream(stream, CompressionLevel.Fastest, true);

        var writer = new StreamByteWriter(deflate);

        writer.Write((ushort)page.Positions.Count);
        writer.Write(page.ID);

        // Times
        writer.WriteCompressedSequenceFloat64(page.Timestamps.ToArray());

        // Pos
        writer.WriteCompressedSequenceFloat64(page.Positions.Select(a => a.X).ToArray());
        writer.WriteCompressedSequenceFloat64(page.Positions.Select(a => a.Y).ToArray());
        writer.WriteCompressedSequenceFloat64(page.Positions.Select(a => a.Z).ToArray());

        // For each position, determine it from arithmetic on the position (except the first one)
        var velErrsX = new double[page.Velocities.Count - 1];
        var velErrsY = new double[page.Velocities.Count - 1];
        var velErrsZ = new double[page.Velocities.Count - 1];
        for (var i = 1; i < page.Velocities.Count; i++)
        {
            var start = page.Positions[i - 1];
            var end = page.Positions[i];

            var vel = page.Velocities[i];

            var dt = page.Timestamps[i] - page.Timestamps[i - 1];
            var est = (end - start) / dt;

            var err = vel - est;
            velErrsX[i - 1] = err.X;
            velErrsY[i - 1] = err.Y;
            velErrsZ[i - 1] = err.Z;
        }

        // Write error streams
        writer.WriteCompressedSequenceFloat64(velErrsX);
        writer.WriteCompressedSequenceFloat64(velErrsY);
        writer.WriteCompressedSequenceFloat64(velErrsZ);

        // Write the first velocity
        writer.Write(page.Velocities[0].X);
        writer.Write(page.Velocities[0].Y);
        writer.Write(page.Velocities[0].Z);
    }

    private static void CustomWrite3(OrbitDataPage page, Stream stream)
    {
        var writer = new StreamByteWriter(stream);

        writer.Write((ushort)page.Positions.Count);
        writer.Write(page.ID);

        const byte pOrder = 4;
        const byte vOrder = 4;

        writer.WriteDeltaCompressedSequence(vOrder, MemoryMarshal.Cast<double3, double>(page.Velocities.ToArray()), 0, 3);
        writer.WriteDeltaCompressedSequence(vOrder, MemoryMarshal.Cast<double3, double>(page.Velocities.ToArray()), 1, 3);
        writer.WriteDeltaCompressedSequence(vOrder, MemoryMarshal.Cast<double3, double>(page.Velocities.ToArray()), 2, 3);

        writer.WriteDeltaCompressedSequence(1, MemoryMarshal.Cast<double,  double>(page.Timestamps.ToArray()));

        writer.WriteDeltaCompressedSequence(pOrder, MemoryMarshal.Cast<double3, double>(page.Positions.ToArray()), 0, 3);
        writer.WriteDeltaCompressedSequence(pOrder, MemoryMarshal.Cast<double3, double>(page.Positions.ToArray()), 1, 3);
        writer.WriteDeltaCompressedSequence(pOrder, MemoryMarshal.Cast<double3, double>(page.Positions.ToArray()), 2, 3);
    }

    private static void CustomWrite3WithDeflate(OrbitDataPage page, Stream stream)
    {
        using var deflate = new DeflateStream(stream, CompressionLevel.Fastest, true);
        CustomWrite3(page, deflate);
    }
}