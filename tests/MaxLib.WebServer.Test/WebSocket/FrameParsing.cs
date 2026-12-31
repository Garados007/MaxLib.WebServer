using MaxLib.WebServer.WebSocket;
using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

#nullable enable

namespace MaxLib.WebServer.Test.WebSocket
{
    [TestClass]
    public class FrameParsing
    {
        private sealed class FailingReadStream(Exception exception) : MemoryStream
        {
            public override ValueTask<int> ReadAsync(Memory<byte> buffer,
                CancellationToken cancellationToken = default)
                => ValueTask.FromException<int>(exception);
        }

        private sealed class RecordingLogger : ILogger
        {
            public List<(LogLevel Level, EventId Event, Exception? Error, string Message)> Entries { get; } = new();

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter)
                => Entries.Add((logLevel, eventId, exception, formatter(state, exception)));
        }

        [TestMethod]
        [DataRow(false, DisplayName = "Wrapped socket exception")]
        [DataRow(true, DisplayName = "Direct socket exception")]
        public async Task ReadFrameLogsADisconnectAtDebugWithoutAnException(bool direct)
        {
            var reset = new SocketException((int)SocketError.ConnectionReset);
            using var stream = new FailingReadStream(direct ? reset : new IOException("Connection reset", reset));
            var logger = new RecordingLogger();

            Assert.IsNull(await Frame.TryRead(stream, logger).ConfigureAwait(false));

            Assert.AreEqual(1, logger.Entries.Count);
            var entry = logger.Entries[0];
            Assert.AreEqual(LogLevel.Debug, entry.Level);
            Assert.AreEqual("WebSocket", entry.Event.Name);
            Assert.IsNull(entry.Error);
        }

        [TestMethod]
        public async Task ReadFrameStillLogsUnexpectedExceptionsAtInformation()
        {
            var error = new InvalidOperationException("Unexpected read failure");
            using var stream = new FailingReadStream(error);
            var logger = new RecordingLogger();

            Assert.IsNull(await Frame.TryRead(stream, logger).ConfigureAwait(false));

            Assert.AreEqual(1, logger.Entries.Count);
            var entry = logger.Entries[0];
            Assert.AreEqual(LogLevel.Information, entry.Level);
            Assert.AreEqual("WebSocket", entry.Event.Name);
            Assert.AreEqual("Cannot read frame", entry.Message);
            Assert.AreSame(error, entry.Error);
        }

        [TestMethod]
        public async Task ReadFrameLogsEndOfStreamAtDebugWithoutAnException()
        {
            using var stream = new MemoryStream();
            var logger = new RecordingLogger();

            Assert.IsNull(await Frame.TryRead(stream, logger).ConfigureAwait(false));

            Assert.AreEqual(1, logger.Entries.Count);
            Assert.AreEqual(LogLevel.Debug, logger.Entries[0].Level);
            Assert.IsNull(logger.Entries[0].Error);
        }

        // Stream.ReadAsync may return fewer bytes than requested; deliver one byte at a time to make sure
        // Frame.TryRead doesn't mistake slow arrival for a closed connection.
        private sealed class OneByteAtATimeStream(byte[] data) : MemoryStream(data)
        {
            public override ValueTask<int> ReadAsync(Memory<byte> buffer,
                CancellationToken cancellationToken = default)
                => base.ReadAsync(buffer.Length > 1 ? buffer[..1] : buffer, cancellationToken);
        }

        [TestMethod]
        public async Task ReadFrameWhoseHeaderAndPayloadArriveOneByteAtATime()
        {
            var bytes = new byte[] { 0x82, 0x05, 1, 2, 3, 4, 5 };
            using var stream = new OneByteAtATimeStream(bytes);

            var frame = await Frame.TryRead(stream).ConfigureAwait(false);

            Assert.IsNotNull(frame);
            Assert.IsTrue(frame!.FinalFrame);
            Assert.AreEqual(OpCode.Binary, frame.OpCode);
            Assert.IsFalse(frame.HasMaskingKey);
            CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4, 5 }, frame.Payload.ToArray());
        }

        [TestMethod]
        public async Task ReadLargeMaskedFrameWhoseBytesArriveOneByteAtATime()
        {
            // large enough for the 16-bit extended-length header field
            var payload = new byte[200];
            for (var i = 0; i < payload.Length; ++i)
                payload[i] = (byte)i;
            var expected = (byte[])payload.Clone();
            // ApplyMask masks Frame.Payload in place, so capture the expected plaintext first
            var frame = new Frame { OpCode = OpCode.Binary, Payload = payload };
            frame.ApplyMask();
            using var written = new MemoryStream();
            await frame.Write(written).ConfigureAwait(false);

            using var stream = new OneByteAtATimeStream(written.ToArray());
            var readBack = await Frame.TryRead(stream).ConfigureAwait(false);

            Assert.IsNotNull(readBack);
            Assert.IsTrue(readBack!.HasMaskingKey);
            readBack.UnapplyMask();
            CollectionAssert.AreEqual(expected, readBack.Payload.ToArray());
        }

        [TestMethod]
        public void ApplyMaskGeneratesANonZeroMaskingKey()
        {
            // the masking key must not stay at its all-zero default (RFC 6455 §5.3)
            var frame = new Frame { OpCode = OpCode.Text, Payload = Encoding.UTF8.GetBytes("Hello") };

            frame.ApplyMask();

            Assert.IsTrue(frame.HasMaskingKey);
            CollectionAssert.AreNotEqual(new byte[] { 0, 0, 0, 0 }, frame.MaskingKey.ToArray());
        }

        [TestMethod]
        public void ApplyMaskGeneratesADifferentKeyOnEachCall()
        {
            var first = new Frame { OpCode = OpCode.Text, Payload = Encoding.UTF8.GetBytes("Hello") };
            first.ApplyMask();
            var second = new Frame { OpCode = OpCode.Text, Payload = Encoding.UTF8.GetBytes("Hello") };
            second.ApplyMask();

            CollectionAssert.AreNotEqual(first.MaskingKey.ToArray(), second.MaskingKey.ToArray());
        }

        [TestMethod]
        public async Task ReadSingleFrameUnmaskedTextMessage()
        {
            var m = new MemoryStream(new byte[] { 0x81, 0x05, 0x48, 0x65, 0x6c, 0x6c, 0x6f });
            var frame = await Frame.TryRead(m).ConfigureAwait(false);
            Assert.IsNotNull(frame);
            Assert.IsTrue(frame!.FinalFrame);
            Assert.AreEqual(OpCode.Text, frame.OpCode);
            Assert.IsFalse(frame.HasMaskingKey);
            Assert.AreEqual("Hello", frame.TextPayload);
        }

        [TestMethod]
        public async Task ReadSingleFrameMaskedTextMessage()
        {
            var m = new MemoryStream(new byte[] { 0x81, 0x85, 0x37, 0xfa, 0x21, 0x3d, 0x7f, 0x9f, 0x4d, 0x51, 0x58 });
            var frame = await Frame.TryRead(m).ConfigureAwait(false);
            Assert.IsNotNull(frame);
            Assert.IsTrue(frame!.FinalFrame);
            Assert.AreEqual(OpCode.Text, frame.OpCode);
            Assert.IsTrue(frame.HasMaskingKey);
            frame.UnapplyMask();
            Assert.IsFalse(frame.HasMaskingKey);
            Assert.AreEqual("Hello", frame.TextPayload);
        }

        [TestMethod]
        public async Task ReadFragmentedUnmaskedTextMessage()
        {
            var m = new MemoryStream(new byte[] { 0x01, 0x03, 0x48, 0x65, 0x6c });
            var frame = await Frame.TryRead(m).ConfigureAwait(false);
            Assert.IsNotNull(frame);
            Assert.IsFalse(frame!.FinalFrame);
            Assert.AreEqual(OpCode.Text, frame.OpCode);
            Assert.IsFalse(frame.HasMaskingKey);
            Assert.AreEqual("Hel", frame.TextPayload);

            m = new MemoryStream(new byte[] { 0x80, 0x02, 0x6c, 0x6f });
            frame = await Frame.TryRead(m).ConfigureAwait(false);
            Assert.IsNotNull(frame);
            Assert.IsTrue(frame!.FinalFrame);
            Assert.AreEqual(OpCode.Continuation, frame.OpCode);
            Assert.IsFalse(frame.HasMaskingKey);
            Assert.AreEqual("lo", frame.TextPayload);
        }


        [TestMethod]
        public async Task ReadUnmaskedPingAndMaskedPongMessage()
        {
            var m = new MemoryStream(new byte[] { 0x89, 0x05, 0x48, 0x65, 0x6c, 0x6c, 0x6f });
            var frame = await Frame.TryRead(m).ConfigureAwait(false);
            Assert.IsNotNull(frame);
            Assert.IsTrue(frame!.FinalFrame);
            Assert.AreEqual(OpCode.Ping, frame.OpCode);
            Assert.IsFalse(frame.HasMaskingKey);
            Assert.AreEqual("Hello", frame.TextPayload);

            m = new MemoryStream(new byte[] { 0x8a, 0x85, 0x37, 0xfa, 0x21, 0x3d, 0x7f, 0x9f, 0x4d, 0x51, 0x58 });
            frame = await Frame.TryRead(m).ConfigureAwait(false);
            Assert.IsNotNull(frame);
            Assert.IsTrue(frame!.FinalFrame);
            Assert.AreEqual(OpCode.Pong, frame.OpCode);
            Assert.IsTrue(frame.HasMaskingKey);
            frame.UnapplyMask();
            Assert.IsFalse(frame.HasMaskingKey);
            Assert.AreEqual("Hello", frame.TextPayload);
        }

        [TestMethod]
        public async Task Read256ByteUnmaskedMessage()
        {
            Memory<byte> data = new byte[4 + 256];
            (new byte[] { 0x82, 0x7E, 0x01, 0x00 }).CopyTo(data[..4]);
            var m = new MemoryStream(data.ToArray());
            var frame = await Frame.TryRead(m).ConfigureAwait(false);
            Assert.IsNotNull(frame);
            Assert.IsTrue(frame!.FinalFrame);
            Assert.AreEqual(OpCode.Binary, frame.OpCode);
            Assert.IsFalse(frame.HasMaskingKey);
            Assert.AreEqual(256, frame.Payload.Length);
        }

        [TestMethod]
        public async Task Read64KiByteUnmaskedMessage()
        {
            Memory<byte> data = new byte[10 + 65536];
            (new byte[] { 0x82, 0x7F, 0x00, 0x00, 0x00, 0x00, 0x00, 0x01, 0x00, 0x00 }).CopyTo(data[..10]);
            var m = new MemoryStream(data.ToArray());
            var frame = await Frame.TryRead(m).ConfigureAwait(false);
            Assert.IsNotNull(frame);
            Assert.IsTrue(frame!.FinalFrame);
            Assert.AreEqual(OpCode.Binary, frame.OpCode);
            Assert.IsFalse(frame.HasMaskingKey);
            Assert.AreEqual(65536, frame.Payload.Length);
        }

        [TestMethod]
        public async Task WriteThenReadRoundTripsAMaskedFrame()
        {
            // Frame.Write used to write the mask key bytes for a masked frame but never set the
            // "payload is masked" bit in the length byte itself, so a frame written after
            // ApplyMask() didn't actually come back as masked when read back.
            var frame = new Frame { OpCode = OpCode.Text, Payload = Encoding.UTF8.GetBytes("Hello") };
            frame.ApplyMask();

            using var stream = new MemoryStream();
            await frame.Write(stream).ConfigureAwait(false);
            stream.Position = 0;
            var readBack = await Frame.TryRead(stream).ConfigureAwait(false);

            Assert.IsNotNull(readBack);
            Assert.IsTrue(readBack!.HasMaskingKey);
            readBack.UnapplyMask();
            Assert.AreEqual("Hello", readBack.TextPayload);
        }

        [TestMethod]
        public async Task WriteThenReadRoundTripsAnUnmaskedFrame()
        {
            var frame = new Frame { OpCode = OpCode.Text, Payload = Encoding.UTF8.GetBytes("Hello") };

            using var stream = new MemoryStream();
            await frame.Write(stream).ConfigureAwait(false);
            stream.Position = 0;
            var readBack = await Frame.TryRead(stream).ConfigureAwait(false);

            Assert.IsNotNull(readBack);
            Assert.IsFalse(readBack!.HasMaskingKey);
            Assert.AreEqual("Hello", readBack.TextPayload);
        }
    }
}
