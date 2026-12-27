using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;

#nullable enable

namespace MaxLib.WebServer
{
    [Serializable]
    public class MultipartRanges : HttpDataSource
    {
        static long joinGap = 0x40; //1kB
        /// <summary>
        /// If two ranges has a gap smaller then <see cref="JoinGap"/> than this two ranges
        /// are merged and transferred in one block. A maximum amount of <see cref="JoinGap"/>
        /// bytes need to send extra.
        /// </summary>
        public static long JoinGap
        {
            get => joinGap;
            set
            {
                ArgumentOutOfRangeException.ThrowIfNegative(value, nameof(JoinGap));
                joinGap = value;
            }
        }

        [Serializable]
        struct Range
        {
            public long From, To;

            public string ToString(long total)
            {
                var sb = new StringBuilder();
                sb.Append("bytes ");
                sb.Append(From);
                sb.Append('-');
                sb.Append(To);
                sb.Append('/');
                sb.Append(total);
                return sb.ToString();
            }
        }

        readonly List<HttpDataSource> streams = new List<HttpDataSource>();
        readonly Stream baseStream;
        // readonly HttpDocument document;
        readonly HttpResponseHeader response;
        List<Range> ranges = new List<Range>();

        /// <summary>
        /// Creates a new <see cref="MultipartRanges"/> data source that can deliver parts
        /// of the given stream.
        /// </summary>
        /// <param name="stream">the stream with the full data. This streams needs to be seekable.</param>
        /// <param name="task">the progress task to work on</param>
        /// <param name="mime">the optional mime type of this data source</param>
        /// <exception cref="ArgumentNullException" />
        public MultipartRanges(Stream stream, WebProgressTask task, string? mime)
            : this(
                stream,
                task?.Request ?? throw new ArgumentNullException(nameof(task)),
                task?.Response ?? throw new ArgumentNullException(nameof(task)),
                mime
            )
        {

        }

        /// <summary>
        /// Creates a new <see cref="MultipartRanges"/> data source that can deliver parts
        /// of the given stream.
        /// </summary>
        /// <param name="stream">the stream with the full data. This streams needs to be seekable.</param>
        /// <param name="request">the request header</param>
        /// <param name="response">the response header</param>
        /// <param name="mime">the optional mime type of this data source</param>
        /// <exception cref="ArgumentNullException" />
        public MultipartRanges(Stream stream, HttpRequestHeader request, 
            HttpResponseHeader response, string? mime)
        {
            _ = request ?? throw new ArgumentNullException(nameof(request));
            this.response = response ?? throw new ArgumentNullException(nameof(response));
            baseStream = stream ?? throw new ArgumentNullException(nameof(stream));
            MimeType = string.IsNullOrWhiteSpace(mime) ? WebServer.MimeType.TextHtml : mime;

            response.HeaderParameter["Accept-Ranges"] = "bytes";
            if (request.HeaderParameter.ContainsKey("Range"))
            {
                ParseRanges(request.HeaderParameter["Range"]);
                var valid = ranges.Count > 0;
                foreach (var r in ranges)
                    if (r.From < 0 || r.From >= baseStream.Length || r.To < 0 || r.To >= baseStream.Length ||
                        r.From > r.To)
                        valid = false;
                if (!valid)
                {
                    response.StatusCode = HttpStateCode.RangeNotSatisfiable;
                    return;
                }
                FormatRanges();
                if (ranges.Count == 1)
                    SinglePart();
                else MultiPart();
            }
            else
            {
                streams.Add(new HttpStreamDataSource(stream));
            }
        }

        void ParseRanges(string code)
        {
            code = code.Trim();
            if (!code.StartsWith("bytes", StringComparison.Ordinal)) return;
            code = code[5..].TrimStart();
            if (!code.StartsWith('=')) return;
            code = code[1..].TrimStart();
            foreach (var part in code.Split(','))
            {
                var t = part.Split('-');
                // a part that is no byte range is skipped, so it does not discard the other parts
                if (t.Length != 2)
                    continue;
                var start = t[0].Trim();
                if (start.Length == 0)
                {
                    // suffix range "-N" selects the last N bytes (RFC 9110, section 14.1.2). A
                    // suffix longer than the resource selects all of it, a suffix of 0 selects nothing.
                    if (long.TryParse(t[1].Trim(), out long suffixLength) && suffixLength > 0)
                        ranges.Add(new Range
                        {
                            From = Math.Max(0, baseStream.Length - suffixLength),
                            To = baseStream.Length - 1
                        });
                }
                else if (long.TryParse(start, out long from))
                {
                    if (long.TryParse(t[1].Trim(), out long to))
                        ranges.Add(new Range { From = from, To = to });
                    else ranges.Add(new Range { From = from, To = baseStream.Length - 1 });
                }
            }
        }

        void FormatRanges()
        {
            if (ranges.Count < 2) return;
            ranges.Sort((r1, r2) => r1.From.CompareTo(r2.From));
            var nr = new List<Range>(ranges.Count);
            Range? last = null;
            for (int i = 0; i < ranges.Count; ++i)
                if (last != null)
                {
                    if (last.Value.To < ranges[i].From - 1 - JoinGap)
                    {
                        nr.Add(last.Value);
                        last = ranges[i];
                    }
                    else last = new Range
                    {
                        From = last.Value.From,
                        To = Math.Max(last.Value.To, ranges[i].To)
                    };
                }
                else last = ranges[i];
            if (last != null) nr.Add(last.Value);
            ranges = nr;
        }

        void SinglePart()
        {
            response.StatusCode = HttpStateCode.PartialContent;
            var h = response.HeaderParameter;
            h["Content-Range"] = ranges[0].ToString(baseStream.Length);
            streams.Add(new HttpPartialSource(
                new HttpStreamDataSource(baseStream),
                ranges[0].From,
                ranges[0].To - ranges[0].From + 1
            ));
        }

        void MultiPart()
        {
            var b = new byte[8];
            new Random().NextBytes(b);
            var boundary = BitConverter.ToString(b).Replace("-", "", StringComparison.Ordinal);
            // each part carries the resource's own type, so read it before it is replaced
            var partMimeType = MimeType;
            base.MimeType = WebServer.MimeType.MultipartByteranges + "; boundary=" + boundary;
            response.StatusCode = HttpStateCode.PartialContent;
            var sb = new StringBuilder();
            var first = true;
            foreach (var r in ranges)
            {
                // multipart framing requires CRLF (RFC 2046), not the platform newline. The CRLF
                // before a delimiter belongs to the delimiter, so every part but the first needs one.
                if (!first)
                    sb.Append("\r\n");
                first = false;
                sb.Append("--");
                sb.Append(boundary).Append("\r\n");
                if (partMimeType != null)
                {
                    sb.Append("Content-Type: ");
                    sb.Append(partMimeType).Append("\r\n");
                }
                sb.Append("Content-Range: ");
                sb.Append(r.ToString(baseStream.Length)).Append("\r\n");
                sb.Append("\r\n");
                streams.Add(new HttpStringDataSource(sb.ToString()));
#pragma warning disable CA2000 // ownership transfers to the streams list, disposed by MultipartRanges.Dispose()
                streams.Add(new HttpPartialSource(
                    new HttpStreamDataSource(baseStream),
                    r.From,
                    r.To - r.From + 1
                ));
#pragma warning restore CA2000
                sb.Clear();
            }
            sb.Append("\r\n--");
            sb.Append(boundary);
            sb.Append("--");
            streams.Add(new HttpStringDataSource(sb.ToString()));
        }

        public override long? Length()
        {
            long sum = 0;
            foreach (var stream in streams)
            {
                var length = stream.Length();
                if (length == null)
                    return null;
                sum += length.Value;
            }
            return sum;
        }

        public override void Dispose()
        {
            baseStream.Dispose();
            foreach (var s in streams) s.Dispose();
            GC.SuppressFinalize(this);
        }

        protected override async Task<long> WriteStreamInternal(Stream stream)
        {
            long total = 0;
            foreach (var s in streams)
            {
                total += await s.WriteStream(stream).ConfigureAwait(false);
            }
            return total;
        }
    }
}
