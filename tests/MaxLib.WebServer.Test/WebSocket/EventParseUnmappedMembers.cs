using MaxLib.WebServer.WebSocket;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

#nullable enable

namespace MaxLib.WebServer.Test.WebSocket
{
    [TestClass]
    public class EventParseUnmappedMembers
    {
        class PingEvent : EventBase
        {
            public int Sequence { get; set; }
        }

        class DataEvent : EventBase
        {
            public JsonElement Data { get; set; }
        }

        static Frame FrameFromJson(string json)
            => new()
            {
                OpCode = OpCode.Text,
                Payload = Encoding.UTF8.GetBytes(json),
            };

        static EventFactory StrictFactory()
        {
            var factory = new EventFactory(new JsonSerializerOptions
            {
                UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            });
            factory.Add<PingEvent>();
            return factory;
        }

        [TestMethod]
        public void ParseRoundTripsWithUnmappedMemberHandlingDisallow()
        {
            var factory = StrictFactory();
            var frame = factory.ToFrame(new PingEvent { Sequence = 7 });
            Assert.IsNotNull(frame);

            var parsed = factory.Parse(frame!);
            var ping = Assert.IsInstanceOfType<PingEvent>(parsed);
            Assert.AreEqual(7, ping.Sequence);
        }

        [TestMethod]
        public void ParseAcceptsDiscriminatorAfterEventData()
        {
            var factory = StrictFactory();
            var frame = FrameFromJson("{\"Sequence\":5,\"$type\":\"PingEvent\"}");

            var ping = Assert.IsInstanceOfType<PingEvent>(factory.Parse(frame));
            Assert.AreEqual(5, ping.Sequence);
        }

        [TestMethod]
        public void ParsePreservesNestedTypePropertiesAndSeedOptions()
        {
            var factory = new EventFactory(new JsonSerializerOptions
            {
                UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                AllowTrailingCommas = true,
            });
            factory.Add<DataEvent>("data");
            var frame = FrameFromJson("{\"data\":{\"$type\":\"nested\"},\"$type\":\"data\",}");

            var result = Assert.IsInstanceOfType<DataEvent>(factory.Parse(frame));
            Assert.AreEqual("nested", result.Data.GetProperty("$type").GetString());
        }

        [TestMethod]
        public void ParseStillRejectsUnmappedMembersAfterTheDiscriminator()
        {
            var factory = StrictFactory();
            var frame = FrameFromJson("{\"Sequence\":5,\"$type\":\"PingEvent\",\"Extra\":true}");

            var e = Assert.ThrowsExactly<InvalidEventPayloadException>(() => factory.Parse(frame));
            Assert.AreEqual("PingEvent", e.EventTypeName);
            Assert.AreEqual("$.Extra", Assert.IsInstanceOfType<JsonException>(e.InnerException).Path);
            Assert.IsFalse(factory.TryParse(frame, out var result));
            Assert.IsNull(result);
        }
    }
}
