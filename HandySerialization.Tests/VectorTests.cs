using HandySerialization.Extensions;
using System.Numerics;
using HandySerialization.Extensions.Lossy;

namespace HandySerialization.Tests
{
    [TestClass]
    public class VectorTests
    {
        [TestMethod]
        public void NormalizedVector3RoundTrip()
        {
            var rng = new Random(3572456);

            var worst = 100f;

            for (var i = 0; i < 10000; i++)
            {
                var serializer = new TestWriterReader();

                var vin = Vector3.Normalize(new Vector3(rng.NextSingle() * 2 - 1, rng.NextSingle() * 2 - 1, rng.NextSingle() * 2 - 1));
                serializer.WriteNormalizedVector3(vin.X, vin.Y, vin.Z);
                serializer.ReadNormalizedVector3(out var ox, out var oy, out var oz);
                var vout = new Vector3(ox, oy, oz);

                var dot = Vector3.Dot(vin, vout);
                worst = Math.Min(worst, dot);

                if (float.IsNaN(dot))
                    Assert.Fail();
            }

            var angle = float.RadiansToDegrees(MathF.Acos(worst));
            Console.WriteLine($"Worst case = {worst} ({angle} degrees)");

            Assert.IsTrue(angle < 0.05f);
        }

        [TestMethod]
        public void NormalizedVector2RoundTrip()
        {
            var rng = new Random(3572456);

            var worst = 100f;

            for (var i = 0; i < 10000; i++)
            {
                var serializer = new TestWriterReader();

                var vin = Vector2.Normalize(new Vector2(rng.NextSingle() * 2 - 1, rng.NextSingle() * 2 - 1));
                serializer.WriteNormalizedVector2(vin.X, vin.Y);
                serializer.ReadNormalizedVector2(out var ox, out var oy);
                var vout = new Vector2(ox, oy);

                var dot = Vector2.Dot(vin, vout);
                worst = Math.Min(worst, dot);

                if (float.IsNaN(dot))
                    Assert.Fail();

                if (dot < 0.95)
                    Assert.Fail();
            }

            var angle = float.RadiansToDegrees(MathF.Acos(worst));
            Console.WriteLine($"Worst case = {worst} ({angle} degrees)");

            Assert.IsTrue(angle < 0.03f);
        }

        [TestMethod]
        public void CompressedQuaternionRoundTripIdentity()
        {
            // Check that the identity quaternion is perfectly round tripped.

            var qin = Quaternion.Identity;
            var serializer = new TestWriterReader();
            serializer.WriteCompressedQuaternion(qin);
            var qout = serializer.ReadCompressedQuaternion();

            Assert.AreEqual(qin, qout);
        }

        [TestMethod]
        public void CompressedQuaternionRoundTripZeroElements()
        {
            // Check that the identity quaternion is perfectly round tripped.

            var qin = Quaternion.Identity;
            var serializer = new TestWriterReader();
            serializer.WriteCompressedQuaternion(qin);
            var qout = serializer.ReadCompressedQuaternion();

            Assert.AreEqual(qin, qout);
        }

        [TestMethod]
        public void CompressedQuaternionRoundTrip()
        {
            var rng = new Random(3572456);

            var count = 1_000_000;
            var worst = 100f;
            var accumulator = 0.0;
            for (var i = 0; i < count; i++)
            {
                var serializer = new TestWriterReader();

                var axis = Vector3.Normalize(new Vector3(rng.NextSingle() * 2 - 1, rng.NextSingle() * 2 - 1, rng.NextSingle() * 2 - 1));
                var angle = rng.NextSingle() * (float)Math.PI * 2;
                var qin = Quaternion.CreateFromAxisAngle(axis, angle);

                serializer.WriteCompressedQuaternion(qin);
                var qout = serializer.ReadCompressedQuaternion();
                Assert.AreEqual(0, serializer.UnreadBytes);

                var dot = Quaternion.Dot(qin, qout);
                worst = Math.Min(worst, dot);
                accumulator += Math.Abs(dot);

                if (float.IsNaN(dot))
                    Assert.Fail();
            }

            var errAngle = float.RadiansToDegrees(MathF.Acos(worst));
            Console.WriteLine($"Worst case = {worst} ({errAngle} degrees)");

            var avgDot = Math.Clamp(accumulator / count, 0, 1);
            var avgAngle = double.RadiansToDegrees(Math.Acos(avgDot));
            Console.WriteLine($"Average case case = {avgAngle} degrees");

            Assert.IsTrue(errAngle < 0.05f);
        }

        [TestMethod]
        public void CompressedQuaternionRoundTripTwoComponentsTied()
        {
            // Regression test: a 90 degree rotation about X has W == X (both sqrt(0.5)),
            // so two components tie for max magnitude. The writer used to skip BOTH tied
            // components (emitting only 2 float16s) while the reader always reads 3,
            // desyncing the stream by 2 bytes.

            var h = MathF.Sqrt(0.5f);
            var qin = new Quaternion(h, 0, 0, h); // 90 degrees about X, W and X tied at max magnitude

            var serializer = new TestWriterReader();
            serializer.WriteCompressedQuaternion(qin);
            Assert.AreEqual(7, serializer.UnreadBytes, "A non-identity compressed quaternion is 1 flags byte + 3 float16s");

            serializer.Write(new byte[] { 0xDE, 0xAD, 0xBE, 0xEF });
            var qout = serializer.ReadCompressedQuaternion();
            Assert.AreEqual(4, serializer.UnreadBytes, "Reading one quaternion must consume exactly the bytes written for it");

            var dot = Quaternion.Dot(qin, qout);
            Assert.IsFalse(float.IsNaN(dot));
            Assert.IsTrue(dot > 0.99f, $"Round tripped quaternion is too far off, dot = {dot}");
        }

        [TestMethod]
        public void CompressedQuaternionRoundTripXandYTied()
        {
            // Regression test: a 180 degree rotation about (1,1,0) has X == Y == sqrt(0.5),
            // so the two largest components are tied in the middle of the sequence. The
            // writer used to skip BOTH tied components (emitting only 2 float16s) while the
            // reader always reads 3, desyncing the stream by 2 bytes.

            var h = MathF.Sqrt(0.5f);
            var qin = new Quaternion(h, h, 0, 0); // 180 degrees about (1,1,0), X and Y tied at max magnitude

            var serializer = new TestWriterReader();
            serializer.WriteCompressedQuaternion(qin);
            Assert.AreEqual(7, serializer.UnreadBytes, "A non-identity compressed quaternion is 1 flags byte + 3 float16s");

            serializer.Write(new byte[] { 0xDE, 0xAD, 0xBE, 0xEF });
            var qout = serializer.ReadCompressedQuaternion();
            Assert.AreEqual(4, serializer.UnreadBytes, "Reading one quaternion must consume exactly the bytes written for it");

            var dot = Quaternion.Dot(qin, qout);
            Assert.IsFalse(float.IsNaN(dot));
            Assert.IsTrue(dot > 0.99f, $"Round tripped quaternion is too far off, dot = {dot}");
        }

        [TestMethod]
        public void CompressedQuaternionRoundTripAllComponentsTied()
        {
            // Regression test: (0.5, 0.5, 0.5, 0.5) is a 120 degree rotation about (1,1,1)
            // where all four components tie for max magnitude. The writer used to skip ALL
            // FOUR components (emitting only the flags byte) while the reader always reads
            // 3 float16s, desyncing the stream by 6 bytes.

            var qin = new Quaternion(0.5f, 0.5f, 0.5f, 0.5f);

            var serializer = new TestWriterReader();
            serializer.WriteCompressedQuaternion(qin);
            Assert.AreEqual(7, serializer.UnreadBytes, "A non-identity compressed quaternion is 1 flags byte + 3 float16s");

            serializer.Write(new byte[] { 0xDE, 0xAD, 0xBE, 0xEF });
            var qout = serializer.ReadCompressedQuaternion();
            Assert.AreEqual(4, serializer.UnreadBytes, "Reading one quaternion must consume exactly the bytes written for it");

            var dot = Quaternion.Dot(qin, qout);
            Assert.IsFalse(float.IsNaN(dot));
            Assert.IsTrue(dot > 0.99f, $"Round tripped quaternion is too far off, dot = {dot}");
        }

        [TestMethod]
        public void CompressedQuaternionRejectsNaN()
        {
            // NaN is rejected fail-fast by the range limited float writers,
            // so writing a quaternion with a NaN component throws.

            var serializer = new TestWriterReader();

            Assert.Throws<ArgumentOutOfRangeException>(() => serializer.WriteCompressedQuaternion(new Quaternion(0, 0, 0, float.NaN)));
            Assert.Throws<ArgumentOutOfRangeException>(() => serializer.WriteCompressedQuaternion(new Quaternion(float.NaN, 0, 0, 0)));
        }

        [TestMethod]
        public void QuaternionRoundTrip()
        {
            var rng = new Random(3572456);

            const int count = 1_000_000;
            for (var i = 0; i < count; i++)
            {
                var serializer = new TestWriterReader();

                var axis = Vector3.Normalize(new Vector3(rng.NextSingle() * 2 - 1, rng.NextSingle() * 2 - 1, rng.NextSingle() * 2 - 1));
                var angle = rng.NextSingle() * (float)Math.PI * 2;
                var qin = Quaternion.CreateFromAxisAngle(axis, angle);

                serializer.Write(qin);
                Console.WriteLine(serializer.UnreadBytes);
                var qout = serializer.ReadQuaternion();
                Assert.AreEqual(0, serializer.UnreadBytes);

                Assert.AreEqual(qin, qout);
            }
        }

        [TestMethod]
        public void Matrix4x4RoundTrip()
        {
            var rng = new Random(5683456);

            const int count = 100_000;
            for (var i = 0; i < count; i++)
            {
                var serializer = new TestWriterReader();

                var axis = Vector3.Normalize(new Vector3(rng.NextSingle() * 2 - 1, rng.NextSingle() * 2 - 1, rng.NextSingle() * 2 - 1));
                var angle = rng.NextSingle() * (float)Math.PI * 2;
                var min = Matrix4x4.CreateFromQuaternion(Quaternion.CreateFromAxisAngle(axis, angle))
                    * Matrix4x4.CreateTranslation(rng.NextSingle() * 1, rng.NextSingle() * 1, rng.NextSingle() * 1);

                serializer.Write(min);
                Console.WriteLine(serializer.UnreadBytes);
                var mout = serializer.ReadMatrix4x4();
                Assert.AreEqual(0, serializer.UnreadBytes);

                Assert.AreEqual(min, mout);
            }
        }

        [TestMethod]
        public void Matrix3x2RoundTrip()
        {
            var rng = new Random(567567);

            const int count = 100_000;
            for (var i = 0; i < count; i++)
            {
                var serializer = new TestWriterReader();

                var mat = new Matrix3x2(
                    rng.NextSingle(), rng.NextSingle(), rng.NextSingle(),
                    rng.NextSingle(), rng.NextSingle(), rng.NextSingle()
                );

                serializer.Write(mat);
                Console.WriteLine(serializer.UnreadBytes);
                var mout = serializer.ReadMatrix3x2();
                Assert.AreEqual(0, serializer.UnreadBytes);

                Assert.AreEqual(mat, mout);
            }
        }

        [TestMethod]
        public void Vector2RoundTrip()
        {
            var rng = new Random(3572456);

            const int count = 1_000_000;
            for (var i = 0; i < count; i++)
            {
                var serializer = new TestWriterReader();

                var vin = new Vector2(rng.NextSingle() * rng.Next(), rng.NextSingle() * rng.Next());
                serializer.Write(vin);

                Console.WriteLine(serializer.UnreadBytes);
                var vout = serializer.ReadVector2();
                Assert.AreEqual(0, serializer.UnreadBytes);

                Assert.AreEqual(vin, vout);
            }
        }

        [TestMethod]
        public void Vector3RoundTrip()
        {
            var rng = new Random(3572456);

            const int count = 1_000_000;
            for (var i = 0; i < count; i++)
            {
                var serializer = new TestWriterReader();

                var vin = new Vector3(rng.NextSingle() * rng.Next(), rng.NextSingle() * rng.Next(), rng.NextSingle() * rng.Next());
                serializer.Write(vin);

                Console.WriteLine(serializer.UnreadBytes);
                var vout = serializer.ReadVector3();
                Assert.AreEqual(0, serializer.UnreadBytes);

                Assert.AreEqual(vin, vout);
            }
        }

        [TestMethod]
        public void Vector4RoundTrip()
        {
            var rng = new Random(3572456);

            const int count = 1_000_000;
            for (var i = 0; i < count; i++)
            {
                var serializer = new TestWriterReader();

                var vin = new Vector4(rng.NextSingle() * rng.Next(), rng.NextSingle() * rng.Next(), rng.NextSingle() * rng.Next(), rng.NextSingle() * rng.Next());
                serializer.Write(vin);

                Console.WriteLine(serializer.UnreadBytes);
                var vout = serializer.ReadVector4();
                Assert.AreEqual(0, serializer.UnreadBytes);

                Assert.AreEqual(vin, vout);
            }
        }

        [TestMethod]
        public void ComplexRoundTrip()
        {
            var rng = new Random(3572456);

            const int count = 1_000_000;
            for (var i = 0; i < count; i++)
            {
                var serializer = new TestWriterReader();

                var cin = new Complex(rng.NextDouble() * rng.Next(), rng.NextDouble() * rng.Next());
                serializer.Write(cin);

                Console.WriteLine(serializer.UnreadBytes);
                var cout = serializer.ReadComplex();
                Assert.AreEqual(0, serializer.UnreadBytes);

                Assert.AreEqual(cin, cout);
            }
        }

        [TestMethod]
        public void PlaneRoundTrip()
        {
            var rng = new Random(3572456);

            const int count = 1_000_000;
            for (var i = 0; i < count; i++)
            {
                var serializer = new TestWriterReader();

                var normal = Vector3.Normalize(new Vector3(rng.NextSingle() * 2 - 1, rng.NextSingle() * 2 - 1, rng.NextSingle() * 2 - 1));
                var pin = new Plane(normal, rng.NextSingle() * rng.Next());
                serializer.Write(pin);

                Console.WriteLine(serializer.UnreadBytes);
                var pout = serializer.ReadPlane();
                Assert.AreEqual(0, serializer.UnreadBytes);

                Assert.AreEqual(pin, pout);
            }
        }

        [TestMethod]
        public void BigIntegerRoundTrip()
        {
            var rng = new Random(3572456);

            const int count = 1_000_000;
            for (var i = 0; i < count; i++)
            {
                var serializer = new TestWriterReader();

                var vin = new BigInteger(rng.NextDouble());
                serializer.Write(vin);

                Console.WriteLine(serializer.UnreadBytes);
                var vout = serializer.ReadBigInteger();
                Assert.AreEqual(0, serializer.UnreadBytes);

                Assert.AreEqual(vin, vout);
            }
        }
    }
}