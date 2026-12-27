using System.IO;
using System.Text;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MaxLib.WebServer.Test
{
    [TestClass]
    public class TestMultipartRanges
    {
        [TestMethod]
        public async Task TestSingleRangeIncludesTheFinalRequestedByte()
        {
            // To is inclusive: "bytes=0-4" must deliver 5 bytes, so the count is To - From + 1
            var request = new HttpRequestHeader();
            request.HeaderParameter["Range"] = "bytes=0-4";
            var response = new HttpResponseHeader();
            using var baseStream = new MemoryStream(Encoding.UTF8.GetBytes("0123456789"));
            using var ranges = new MultipartRanges(baseStream, request, response, null);

            using var destination = new MemoryStream();
            await ranges.WriteStream(destination).ConfigureAwait(false);

            Assert.AreEqual(HttpStateCode.PartialContent, response.StatusCode);
            Assert.AreEqual("bytes 0-4/10", response.HeaderParameter["Content-Range"]);
            Assert.AreEqual("01234", Encoding.UTF8.GetString(destination.ToArray()));
        }

        [TestMethod]
        public async Task TestOutOfOrderRangesStillMergeWithoutDroppingBytes()
        {
            // FormatRanges sorts by From before merging; this dataset fails with a wrong comparator
            // (List.Sort with an invalid comparator is unspecified, so smaller inputs may not catch it)
            var originalJoinGap = MultipartRanges.JoinGap;
            try
            {
                MultipartRanges.JoinGap = 0;
                var request = new HttpRequestHeader();
                // ranges 90-125, 125-151, 147-192 and 173-211 all mutually overlap/touch and
                // must merge into one 90-211 span regardless of the order they were requested in
                request.HeaderParameter["Range"] = "bytes=44-79,90-125,147-192,125-151,173-211";
                var response = new HttpResponseHeader();
                var sourceBytes = new byte[250];
                for (var i = 0; i < sourceBytes.Length; ++i)
                    sourceBytes[i] = (byte)i;
                using var baseStream = new MemoryStream(sourceBytes);
                using var ranges = new MultipartRanges(baseStream, request, response, null);

                using var destination = new MemoryStream();
                await ranges.WriteStream(destination).ConfigureAwait(false);

                // bytes 152-172 sit inside the merged 90-211 span and must appear as one
                // uninterrupted run in the output, wherever the multipart formatting places it
                var expectedRun = sourceBytes[152..173];
                Assert.IsTrue(ContainsSubsequence(destination.ToArray(), expectedRun),
                    "bytes 152-172 are missing from the response - the out-of-order ranges failed to merge correctly");
            }
            finally
            {
                MultipartRanges.JoinGap = originalJoinGap;
            }
        }

        [TestMethod]
        public void TestReversedRangeIsRejectedAsNotSatisfiable()
        {
            // both bounds of "bytes=5-2" are in range but From > To; it must be rejected
            // instead of the negative byte count throwing
            var request = new HttpRequestHeader();
            request.HeaderParameter["Range"] = "bytes=5-2";
            var response = new HttpResponseHeader();
            using var baseStream = new MemoryStream(Encoding.UTF8.GetBytes("0123456789"));

            using var ranges = new MultipartRanges(baseStream, request, response, null);

            Assert.AreEqual(HttpStateCode.RangeNotSatisfiable, response.StatusCode);
        }

        [TestMethod]
        public async Task TestMultipartFramingUsesCrLfOnEveryPlatform()
        {
            // RFC 2046 requires CRLF; Environment.NewLine is a bare LF on Linux/macOS
            var originalJoinGap = MultipartRanges.JoinGap;
            try
            {
                MultipartRanges.JoinGap = 0;
                var request = new HttpRequestHeader();
                request.HeaderParameter["Range"] = "bytes=0-1,5-6";
                var response = new HttpResponseHeader();
                using var baseStream = new MemoryStream(Encoding.UTF8.GetBytes("0123456789"));
                using var ranges = new MultipartRanges(baseStream, request, response, null);

                using var destination = new MemoryStream();
                await ranges.WriteStream(destination).ConfigureAwait(false);

                var text = Encoding.UTF8.GetString(destination.ToArray());
                StringAssert.Contains(text, "\r\n");
                for (var i = 0; i < text.Length; ++i)
                    if (text[i] == '\n')
                        Assert.IsTrue(i > 0 && text[i - 1] == '\r',
                            $"bare LF at offset {i} in: {text}");
            }
            finally
            {
                MultipartRanges.JoinGap = originalJoinGap;
            }
        }

        [TestMethod]
        public async Task TestMultipartBodyIsAWellFormedByterangesDocument()
        {
            // RFC 2046: the CRLF before each delimiter belongs to the delimiter, so the part
            // data must be followed by CRLF before the next "--boundary". RFC 9110 14.6: each
            // part's Content-Type is the type of the selected representation, not multipart.
            var originalJoinGap = MultipartRanges.JoinGap;
            try
            {
                MultipartRanges.JoinGap = 0;
                var request = new HttpRequestHeader();
                request.HeaderParameter["Range"] = "bytes=0-1,5-6";
                var response = new HttpResponseHeader();
                using var baseStream = new MemoryStream(Encoding.UTF8.GetBytes("0123456789"));
                using var ranges = new MultipartRanges(baseStream, request, response, MimeType.TextPlain);

                using var destination = new MemoryStream();
                await ranges.WriteStream(destination).ConfigureAwait(false);

                const string prefix = MimeType.MultipartByteranges + "; boundary=";
                StringAssert.StartsWith(ranges.MimeType, prefix);
                var boundary = ranges.MimeType[prefix.Length..];
                Assert.AreEqual(
                    $"--{boundary}\r\n" +
                    "Content-Type: text/plain\r\n" +
                    "Content-Range: bytes 0-1/10\r\n" +
                    "\r\n" +
                    "01" +
                    $"\r\n--{boundary}\r\n" +
                    "Content-Type: text/plain\r\n" +
                    "Content-Range: bytes 5-6/10\r\n" +
                    "\r\n" +
                    "56" +
                    $"\r\n--{boundary}--",
                    Encoding.UTF8.GetString(destination.ToArray()));
                Assert.AreEqual(destination.Length, ranges.Length());
            }
            finally
            {
                MultipartRanges.JoinGap = originalJoinGap;
            }
        }

        [TestMethod]
        [DataRow("bytes=-4", "bytes 6-9/10", "6789")]
        [DataRow("bytes=-1", "bytes 9-9/10", "9")]
        [DataRow("bytes=-10", "bytes 0-9/10", "0123456789")]
        [DataRow("bytes=-500", "bytes 0-9/10", "0123456789")]
        public async Task TestSuffixRangeDeliversTheLastBytes(string range, string contentRange, string expected)
        {
            // RFC 9110 14.1.2: "bytes=-N" is the last N bytes; a suffix longer than the
            // resource selects the whole resource
            var request = new HttpRequestHeader();
            request.HeaderParameter["Range"] = range;
            var response = new HttpResponseHeader();
            using var baseStream = new MemoryStream(Encoding.UTF8.GetBytes("0123456789"));
            using var ranges = new MultipartRanges(baseStream, request, response, null);

            using var destination = new MemoryStream();
            await ranges.WriteStream(destination).ConfigureAwait(false);

            Assert.AreEqual(HttpStateCode.PartialContent, response.StatusCode);
            Assert.AreEqual(contentRange, response.HeaderParameter["Content-Range"]);
            Assert.AreEqual(expected, Encoding.UTF8.GetString(destination.ToArray()));
        }

        [TestMethod]
        [DataRow("bytes=-0", "0123456789")]
        [DataRow("bytes=-", "0123456789")]
        [DataRow("bytes=--5", "0123456789")]
        [DataRow("bytes=-abc", "0123456789")]
        [DataRow("bytes=-5", "")]
        public void TestUnsatisfiableOrMalformedSuffixRangeIsRejected(string range, string content)
        {
            // a zero length suffix selects nothing, and nothing can be selected from an empty
            // resource; neither may throw
            var request = new HttpRequestHeader();
            request.HeaderParameter["Range"] = range;
            var response = new HttpResponseHeader();
            using var baseStream = new MemoryStream(Encoding.UTF8.GetBytes(content));

            using var ranges = new MultipartRanges(baseStream, request, response, null);

            Assert.AreEqual(HttpStateCode.RangeNotSatisfiable, response.StatusCode);
        }

        [TestMethod]
        public async Task TestSuffixRangeInAMultiRangeRequestKeepsTheOtherRanges()
        {
            var originalJoinGap = MultipartRanges.JoinGap;
            try
            {
                MultipartRanges.JoinGap = 0;
                var request = new HttpRequestHeader();
                request.HeaderParameter["Range"] = "bytes=0-1,-2";
                var response = new HttpResponseHeader();
                using var baseStream = new MemoryStream(Encoding.UTF8.GetBytes("0123456789"));
                using var ranges = new MultipartRanges(baseStream, request, response, null);

                using var destination = new MemoryStream();
                await ranges.WriteStream(destination).ConfigureAwait(false);

                Assert.AreEqual(HttpStateCode.PartialContent, response.StatusCode);
                var text = Encoding.UTF8.GetString(destination.ToArray());
                StringAssert.Contains(text, "Content-Range: bytes 0-1/10\r\n\r\n01\r\n");
                StringAssert.Contains(text, "Content-Range: bytes 8-9/10\r\n\r\n89\r\n");
            }
            finally
            {
                MultipartRanges.JoinGap = originalJoinGap;
            }
        }

        [TestMethod]
        public async Task TestMalformedPartIsSkippedWithoutDiscardingTheOtherRanges()
        {
            // one part that is no byte range must not discard the valid parts around it
            var originalJoinGap = MultipartRanges.JoinGap;
            try
            {
                MultipartRanges.JoinGap = 0;
                var request = new HttpRequestHeader();
                request.HeaderParameter["Range"] = "bytes=0-1,abc,1-2-3,8-9";
                var response = new HttpResponseHeader();
                using var baseStream = new MemoryStream(Encoding.UTF8.GetBytes("0123456789"));
                using var ranges = new MultipartRanges(baseStream, request, response, null);

                using var destination = new MemoryStream();
                await ranges.WriteStream(destination).ConfigureAwait(false);

                Assert.AreEqual(HttpStateCode.PartialContent, response.StatusCode);
                var text = Encoding.UTF8.GetString(destination.ToArray());
                StringAssert.Contains(text, "Content-Range: bytes 0-1/10\r\n\r\n01\r\n");
                StringAssert.Contains(text, "Content-Range: bytes 8-9/10\r\n\r\n89\r\n");
            }
            finally
            {
                MultipartRanges.JoinGap = originalJoinGap;
            }
        }

        [TestMethod]
        public void TestRangeHeaderWithOnlyMalformedPartsIsRejected()
        {
            var request = new HttpRequestHeader();
            request.HeaderParameter["Range"] = "bytes=abc,1-2-3";
            var response = new HttpResponseHeader();
            using var baseStream = new MemoryStream(Encoding.UTF8.GetBytes("0123456789"));

            using var ranges = new MultipartRanges(baseStream, request, response, null);

            Assert.AreEqual(HttpStateCode.RangeNotSatisfiable, response.StatusCode);
        }

        private static bool ContainsSubsequence(byte[] haystack, byte[] needle)
        {
            for (var i = 0; i <= haystack.Length - needle.Length; ++i)
            {
                var match = true;
                for (var j = 0; j < needle.Length; ++j)
                    if (haystack[i + j] != needle[j]) { match = false; break; }
                if (match)
                    return true;
            }
            return false;
        }
    }
}
