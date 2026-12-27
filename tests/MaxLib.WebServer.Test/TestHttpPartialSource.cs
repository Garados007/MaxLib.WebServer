using System.IO;
using System.Text;
using System.Threading.Tasks;
using MaxLib.WebServer.Chunked;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MaxLib.WebServer.Test
{
    [TestClass]
    public class TestHttpPartialSource
    {
        [TestMethod]
        [DataRow(10L, null)]
        [DataRow(100L, null)]
        [DataRow(100L, 3L)]
        public void TestLengthIsZeroAtOrPastEndOfSource(long start, long? count)
        {
            using var source = new HttpStringDataSource("0123456789");
            using var partial = new HttpPartialSource(source, start, count);

            Assert.AreEqual(0L, partial.Length());
        }

        [TestMethod]
        [DataRow(5L, null)]
        [DataRow(6L, null)]
        [DataRow(6L, 3L)]
        [DataRow(100L, null)]
        public async Task TestNestedSourceAtOrPastInnerLimitIsEmpty(long start, long? count)
        {
            using var source = new HttpStringDataSource("0123456789");
            using var inner = new HttpPartialSource(source, 2, 5);
            using var outer = new HttpPartialSource(inner, start, count);

            Assert.AreEqual(0L, outer.Count);
            Assert.AreEqual(0L, outer.Length());
            using var destination = new MemoryStream();
            await outer.WriteStream(destination).ConfigureAwait(false);
            Assert.AreEqual(0L, destination.Length);
        }

        [TestMethod]
        public void TestNestedOffsetsCannotWrapBackIntoTheSource()
        {
            using var source = new HttpStringDataSource("0123456789");
            using var inner = new HttpPartialSource(source, long.MaxValue, null);
            using var outer = new HttpPartialSource(inner, long.MaxValue, null);

            Assert.AreEqual(0L, outer.Length());
        }

        [TestMethod]
        public void TestUnknownLengthPreservesExplicitAndOpenEndedCounts()
        {
            using var source = new HttpChunkedStream(Stream.Null);
            using var inner = new HttpPartialSource(source, 2, null);
            using var outer = new HttpPartialSource(inner, 3, 4);

            Assert.IsNull(inner.Length());
            Assert.AreEqual(4L, outer.Length());
        }

        [TestMethod]
        public async Task TestWritesRequestedRangeOnly()
        {
            using var source = new HttpStringDataSource("0123456789");
            using var partial = new HttpPartialSource(source, 2, 5);

            using var destination = new MemoryStream();
            await partial.WriteStream(destination).ConfigureAwait(false);

            Assert.AreEqual("23456", Encoding.UTF8.GetString(destination.ToArray()));
        }

        [TestMethod]
        public async Task TestDestinationStreamStaysOpenAfterWrite()
        {
            // WriteStreamInternal wraps the destination in a private StreamWindow that is
            // disposed once writing finishes (fixes CA2000) - that must not close/dispose
            // the caller-owned destination stream itself.
            using var source = new HttpStringDataSource("hello world");
            using var partial = new HttpPartialSource(source, 0, null);

            using var destination = new MemoryStream();
            await partial.WriteStream(destination).ConfigureAwait(false);

            Assert.IsTrue(destination.CanWrite);
            destination.WriteByte((byte)'!');
            Assert.AreEqual("hello world!", Encoding.UTF8.GetString(destination.ToArray()));
        }

        [TestMethod]
        public async Task TestWritesRequestedRangeOnlyWithSeekableBaseSource()
        {
            // BaseSource being an HttpStreamDataSource takes the other WriteStreamInternal
            // branch, which wraps the destination in its own separately-fixed StreamWindow.
            using var baseStream = new MemoryStream(Encoding.UTF8.GetBytes("0123456789"));
            using var source = new HttpStreamDataSource(baseStream);
            using var partial = new HttpPartialSource(source, 2, 5);

            using var destination = new MemoryStream();
            await partial.WriteStream(destination).ConfigureAwait(false);

            Assert.AreEqual("23456", Encoding.UTF8.GetString(destination.ToArray()));
        }

        [TestMethod]
        public async Task TestWritesRemainderWhenCountIsNull()
        {
            using var source = new HttpStringDataSource("0123456789");
            using var partial = new HttpPartialSource(source, 7, null);

            Assert.AreEqual(3L, partial.Length());
            using var destination = new MemoryStream();
            await partial.WriteStream(destination).ConfigureAwait(false);

            Assert.AreEqual("789", Encoding.UTF8.GetString(destination.ToArray()));
        }

        [TestMethod]
        public async Task TestNestedPartialSourceWithCountUsesTheRelativeStartToComputeCount()
        {
            // the merged Count must be computed from the relative `start`, not the already-updated absolute Start
            using var source = new HttpStringDataSource("0123456789");
            using var inner = new HttpPartialSource(source, 2, 5); // covers "23456"
            using var outer = new HttpPartialSource(inner, 1, null); // relative offset 1 into inner -> "3456"

            Assert.AreEqual(4L, outer.Length());
            using var destination = new MemoryStream();
            await outer.WriteStream(destination).ConfigureAwait(false);

            Assert.AreEqual("3456", Encoding.UTF8.GetString(destination.ToArray()));
        }

        [TestMethod]
        public async Task TestNestedPartialSourceWithBothCountsUsesTheRelativeStartToComputeCount()
        {
            using var source = new HttpStringDataSource("0123456789");
            using var inner = new HttpPartialSource(source, 2, 5); // covers "23456"
            using var outer = new HttpPartialSource(inner, 1, 10); // relative offset 1 into inner, capped by inner's own remaining length

            Assert.AreEqual(4L, outer.Length());
            using var destination = new MemoryStream();
            await outer.WriteStream(destination).ConfigureAwait(false);

            Assert.AreEqual("3456", Encoding.UTF8.GetString(destination.ToArray()));
        }
    }
}
