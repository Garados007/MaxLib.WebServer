using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MaxLib.WebServer.IO;

namespace MaxLib.WebServer.Test.IO
{
    [TestClass]
    public class TestSpanStream
    {
        [TestMethod]
        [DataRow(-2L, 1L, 20)]
        [DataRow(-4L, 0L, 10)]
        [DataRow(0L, 3L, -1)]
        [DataRow(1L, 3L, -1)]
        [DataRow(long.MinValue, 0L, 10)]
        [DataRow(long.MaxValue, 3L, -1)]
        public void SeekFromEndClampsToStreamBounds(long offset, long expected, int nextByte)
        {
            using var stream = new SpanStream(new byte[] { 10, 20, 30 });

            Assert.AreEqual(expected, stream.Seek(offset, SeekOrigin.End));
            Assert.AreEqual(expected, stream.Position);
            Assert.AreEqual(nextByte, stream.ReadByte());
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(3)]
        public void PositionAllowsEndButRejectsOutOfRangeValues(int length)
        {
            using var stream = new SpanStream(new byte[length]);

            stream.Position = stream.Length;

            Assert.AreEqual(stream.Length, stream.Position);
            Assert.AreEqual(-1, stream.ReadByte());
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => stream.Position = -1);
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => stream.Position = stream.Length + 1);
        }
    }
}
