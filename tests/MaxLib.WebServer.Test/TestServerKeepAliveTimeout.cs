using System;
using MaxLib.WebServer.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

#nullable enable

namespace MaxLib.WebServer.Test
{
    [TestClass]
    public class TestServerKeepAliveTimeout
    {
        private sealed class TickTestableWebServer : Server
        {
            public TickTestableWebServer(int connectionTimeout)
                : base(new WebServerSettings(80, connectionTimeout)
                {
                    Debug_LogConnections = false,
                    Debug_WriteRequests = false,
                })
            {
            }

            public void RunProcessKeepAliveConnections()
                => ProcessKeepAliveConnections();

            public void RunProcessKeepAliveConnections(int currentTickCount)
                => ProcessKeepAliveConnections(currentTickCount);
        }

        private static HttpConnection RegisterIdleConnection(Server server, int lastWorkTime)
        {
            var connection = new HttpConnection
            {
                LastWorkTime = lastWorkTime,
            };
            server.AllConnections.Add(connection);
            server.KeepAliveConnections.Add(connection);
            return connection;
        }

        [TestMethod]
        public void TestKeepAliveConnectionNearIntMaxValueIsNotEvictedPrematurelyBeforeWrap()
        {
            using var server = new TickTestableWebServer(connectionTimeout: 5_000);
            var connection = RegisterIdleConnection(server, lastWorkTime: int.MaxValue - 200);

            // Only 100 ms have elapsed, even though lastWorkTime + 5000 overflows int.MaxValue.
            server.RunProcessKeepAliveConnections(currentTickCount: int.MaxValue - 100);

            Assert.IsTrue(server.KeepAliveConnections.Contains(connection));
            Assert.IsTrue(server.AllConnections.Contains(connection));
        }

        [TestMethod]
        public void TestKeepAliveConnectionAcrossTickCountWrapIsKeptWithinTimeoutAndEvictedPastTimeout()
        {
            using var server = new TickTestableWebServer(connectionTimeout: 5_000);
            var lastWorkTime = int.MaxValue - 3_000;
            var connection = RegisterIdleConnection(server, lastWorkTime);

            // Exactly 5000 ms elapsed across the int.MaxValue -> int.MinValue boundary: still within timeout.
            server.RunProcessKeepAliveConnections(currentTickCount: unchecked(lastWorkTime + 5_000));
            Assert.IsTrue(server.KeepAliveConnections.Contains(connection));
            Assert.IsTrue(server.AllConnections.Contains(connection));

            // 5001 ms elapsed across the wrap boundary: must now be evicted.
            server.RunProcessKeepAliveConnections(currentTickCount: unchecked(lastWorkTime + 5_001));
            Assert.IsFalse(server.KeepAliveConnections.Contains(connection));
            Assert.IsFalse(server.AllConnections.Contains(connection));
        }

        [TestMethod]
        public void TestKeepAliveConnectionWhoseDeadlineDidNotOverflowStillEvictsAfterTickCountWraps()
        {
            using var server = new TickTestableWebServer(connectionTimeout: 5_000);
            // Here lastWorkTime + 5000 == int.MaxValue - 1000 (positive), while currentTickCount wrapped to negative.
            var connection = RegisterIdleConnection(server, lastWorkTime: int.MaxValue - 6_000);

            server.RunProcessKeepAliveConnections(currentTickCount: int.MinValue + 100);

            Assert.IsFalse(server.KeepAliveConnections.Contains(connection));
            Assert.IsFalse(server.AllConnections.Contains(connection));
        }

        [TestMethod]
        public void TestInFlightKeepAliveConnectionWithMinusOneSentinelIsNeverTimedOutAcrossWrap()
        {
            using var server = new TickTestableWebServer(connectionTimeout: 5_000);
            var connection = RegisterIdleConnection(server, lastWorkTime: -1);

            server.RunProcessKeepAliveConnections(currentTickCount: int.MinValue + 10_000);
            server.RunProcessKeepAliveConnections(currentTickCount: int.MaxValue);

            Assert.IsTrue(server.KeepAliveConnections.Contains(connection));
            Assert.IsTrue(server.AllConnections.Contains(connection));
        }

        [TestMethod]
        public void TestParameterlessProcessKeepAliveConnectionsUsesEnvironmentTickCount()
        {
            using var server = new TickTestableWebServer(connectionTimeout: 5_000);
            var now = Environment.TickCount;
            var fresh = RegisterIdleConnection(server, lastWorkTime: now);
            var expired = RegisterIdleConnection(server, lastWorkTime: unchecked(now - 10_000));

            server.RunProcessKeepAliveConnections();

            Assert.IsTrue(server.KeepAliveConnections.Contains(fresh));
            Assert.IsFalse(server.KeepAliveConnections.Contains(expired));
        }
    }
}
