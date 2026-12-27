using MaxLib.WebServer.Sessions;
using MaxLib.WebServer.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Linq;
using System.Net.Security;
using System.Threading.Tasks;

namespace MaxLib.WebServer.Test.Sessions
{
    class TestableSessionService : MemorySessionService
    {
        public ValueTask<string> ExposedGenerateSessionKey()
            => GenerateSessionKey();

        public ValueTask<Session> ExposedGet(string key)
            => Get(key);
    }

    [TestClass]
    public class TestSessionServiceBase
    {
        [TestMethod]
        public async Task TestGenerateSessionKeyHas128BitsOfEntropy()
        {
            var service = new TestableSessionService();
            var key = await service.ExposedGenerateSessionKey().ConfigureAwait(false);
            var bytes = Convert.FromBase64String(key);
            Assert.AreEqual(16, bytes.Length);
        }

        [TestMethod]
        public async Task TestGenerateSessionKeyIsNotPredictableAcrossCalls()
        {
            var service = new TestableSessionService();
            var keys = new string[1000];
            for (var i = 0; i < keys.Length; ++i)
                keys[i] = await service.ExposedGenerateSessionKey().ConfigureAwait(false);
            Assert.AreEqual(keys.Length, keys.Distinct().Count());
        }

        [TestMethod]
        public async Task TestGenerateSessionKeyIsThreadSafe()
        {
            var service = new TestableSessionService();
            var tasks = Enumerable.Range(0, 64)
                .Select(_ => Task.Run(async () => await service.ExposedGenerateSessionKey().ConfigureAwait(false)))
                .ToArray();
            var keys = await Task.WhenAll(tasks).ConfigureAwait(false);
            Assert.AreEqual(keys.Length, keys.Distinct().Count());
        }

        [TestMethod]
        public async Task TestProgressTaskIssuesASessionCookieWithA128BitKey()
        {
            var server = new TestWebServer();
            var service = new MemorySessionService();
            server.AddWebService(service);
            var test = new TestTask(server)
            {
                CurrentStage = ServerStage.ParseRequest,
                TerminationStage = ServerStage.ParseRequest,
            };

            await service.ProgressTask(test.Task).ConfigureAwait(false);

            var added = test.GetAddedCookies().ToArray();
            Assert.AreEqual(1, added.Length);
            Assert.AreEqual("Session", added[0].Item1);
            var bytes = Convert.FromBase64String(added[0].Item2.ValueString);
            Assert.AreEqual(16, bytes.Length);
        }

        [TestMethod]
        public async Task TestProgressTaskIgnoresAnUnknownClientSuppliedSessionId()
        {
            var server = new TestWebServer();
            var service = new MemorySessionService();
            server.AddWebService(service);
            var test = new TestTask(server)
            {
                CurrentStage = ServerStage.ParseRequest,
                TerminationStage = ServerStage.ParseRequest,
            };
            const string attackerChosenId = "FIXEDVALUE";
            test.Request.HeaderParameter.Add("Cookie", $"Session={attackerChosenId}");

            await service.ProgressTask(test.Task).ConfigureAwait(false);

            // the attacker-chosen id must never end up in the store, or the attacker could
            // fix a victim's session id in advance
            Assert.IsFalse(service.Sessions.ContainsKey(attackerChosenId));
            var added = test.GetAddedCookies().Single();
            Assert.AreEqual("Session", added.Item1);
            Assert.AreNotEqual(attackerChosenId, added.Item2.ValueString);
        }

        [TestMethod]
        public async Task TestProgressTaskRejectsAnExpiredButNotYetSweptClientSuppliedSessionId()
        {
            // an expired but unswept session entry must not count as "already issued"
            var server = new TestWebServer();
            var service = new MemorySessionService { MaxAge = TimeSpan.FromMinutes(1) };
            server.AddWebService(service);
            const string attackerChosenId = "EXPIRED-BUT-NOT-SWEPT";
            service.Sessions[attackerChosenId] = new Session
            {
                Key = attackerChosenId,
                LastUsed = DateTime.UtcNow - TimeSpan.FromMinutes(5),
            };
            var test = new TestTask(server)
            {
                CurrentStage = ServerStage.ParseRequest,
                TerminationStage = ServerStage.ParseRequest,
            };
            test.Request.HeaderParameter.Add("Cookie", $"Session={attackerChosenId}");

            await service.ProgressTask(test.Task).ConfigureAwait(false);

            var added = test.GetAddedCookies().Single();
            Assert.AreEqual("Session", added.Item1);
            Assert.AreNotEqual(attackerChosenId, added.Item2.ValueString,
                "an expired-but-unswept key must be rejected the same way an unknown key is");
            Assert.AreNotEqual(attackerChosenId, test.Task.Session!.Key);
        }

        [TestMethod]
        public async Task TestProgressTaskReusesAnExistingSessionId()
        {
            var server = new TestWebServer();
            var service = new MemorySessionService();
            server.AddWebService(service);

            var first = new TestTask(server)
            {
                CurrentStage = ServerStage.ParseRequest,
                TerminationStage = ServerStage.ParseRequest,
            };
            await service.ProgressTask(first.Task).ConfigureAwait(false);
            var issuedKey = first.GetAddedCookies().Single().Item2.ValueString;
            first.Task.Session!["marker"] = "hello";

            var second = new TestTask(server)
            {
                CurrentStage = ServerStage.ParseRequest,
                TerminationStage = ServerStage.ParseRequest,
            };
            second.Request.HeaderParameter.Add("Cookie", $"Session={WebServerUtils.EncodeUri(issuedKey)}");

            await service.ProgressTask(second.Task).ConfigureAwait(false);

            Assert.AreEqual(0, second.GetAddedCookies().Count());
            Assert.AreEqual("hello", second.Task.Session!["marker"]);
        }

        [TestMethod]
        public async Task TestProgressTaskIgnoresASessionIdHiddenInAnotherCookieValue()
        {
            var server = new TestWebServer();
            var service = new MemorySessionService();
            server.AddWebService(service);
            var now = DateTime.UtcNow;
            service.Sessions["ATTACKER"] = new Session { Key = "ATTACKER", LastUsed = now };
            service.Sessions["VICTIM"] = new Session { Key = "VICTIM", LastUsed = now };
            var test = new TestTask(server)
            {
                CurrentStage = ServerStage.ParseRequest,
                TerminationStage = ServerStage.ParseRequest,
            };
            test.Request.HeaderParameter.Add("Cookie", "pref=x&Session=ATTACKER; Session=VICTIM");

            await service.ProgressTask(test.Task).ConfigureAwait(false);

            // both ids were issued by this server, so only the cookie parsing keeps the value of
            // another cookie from moving the client into the attacker's session
            Assert.AreEqual("VICTIM", test.Task.Session!.Key);
            Assert.AreEqual(0, test.GetAddedCookies().Count());
        }

        [TestMethod]
        public async Task TestProgressTaskReusesAnExistingSessionIdWithAMaxAgeOfTimeSpanMaxValue()
        {
            // the expiry check on a returning client's session must not compute LastUsed + MaxAge,
            // which overflows DateTime for a huge MaxAge
            var server = new TestWebServer();
            var service = new MemorySessionService { MaxAge = TimeSpan.MaxValue };
            server.AddWebService(service);

            var first = new TestTask(server)
            {
                CurrentStage = ServerStage.ParseRequest,
                TerminationStage = ServerStage.ParseRequest,
            };
            await service.ProgressTask(first.Task).ConfigureAwait(false);
            var issuedKey = first.GetAddedCookies().Single().Item2.ValueString;
            first.Task.Session!["marker"] = "hello";

            var second = new TestTask(server)
            {
                CurrentStage = ServerStage.ParseRequest,
                TerminationStage = ServerStage.ParseRequest,
            };
            second.Request.HeaderParameter.Add("Cookie", $"Session={WebServerUtils.EncodeUri(issuedKey)}");

            await service.ProgressTask(second.Task).ConfigureAwait(false);

            Assert.AreEqual(0, second.GetAddedCookies().Count());
            Assert.AreEqual("hello", second.Task.Session!["marker"]);
        }

        [TestMethod]
        public async Task TestRotateSessionKeyMigratesDataAndChangesTheCookie()
        {
            var server = new TestWebServer();
            var service = new MemorySessionService();
            server.AddWebService(service);
            var test = new TestTask(server)
            {
                CurrentStage = ServerStage.ParseRequest,
                TerminationStage = ServerStage.ParseRequest,
            };
            await service.ProgressTask(test.Task).ConfigureAwait(false);
            var oldKey = test.GetAddedCookies().Single().Item2.ValueString;
            test.Task.Session!["marker"] = "hello";

            var rotated = await service.RotateSessionKey(test.Task).ConfigureAwait(false);

            var newKey = test.GetAddedCookies().Single().Item2.ValueString;
            Assert.AreNotEqual(oldKey, newKey);
            Assert.AreSame(rotated, test.Task.Session);
            Assert.AreEqual("hello", rotated["marker"]);
            Assert.IsTrue(service.Sessions.ContainsKey(newKey));
        }

        [TestMethod]
        public async Task TestRotateSessionKeyRemovesTheOldSessionFromStorage()
        {
            // after rotation the old id must be gone, so a session id planted by an attacker stops working
            var server = new TestWebServer();
            var service = new MemorySessionService();
            server.AddWebService(service);
            var test = new TestTask(server)
            {
                CurrentStage = ServerStage.ParseRequest,
                TerminationStage = ServerStage.ParseRequest,
            };
            await service.ProgressTask(test.Task).ConfigureAwait(false);
            var oldKey = test.GetAddedCookies().Single().Item2.ValueString;

            await service.RotateSessionKey(test.Task).ConfigureAwait(false);

            Assert.IsFalse(service.Sessions.ContainsKey(oldKey),
                "the old session id must be removed once rotation completes");
        }

        [TestMethod]
        public async Task TestGetAssignsTheSessionsOwnKey()
        {
            var service = new TestableSessionService();

            var session = await service.ExposedGet("some-key").ConfigureAwait(false);

            Assert.AreEqual("some-key", session.Key);
        }

        [TestMethod]
        public async Task TestSessionCookieDefaultsToLaxRulesOverPlainConnection()
        {
            var server = new TestWebServer();
            var service = new MemorySessionService();
            server.AddWebService(service);
            var test = new TestTask(server)
            {
                CurrentStage = ServerStage.ParseRequest,
                TerminationStage = ServerStage.ParseRequest,
            };
            // WebServerTaskCreator already sets a plain MemoryStream - not an SslStream

            await service.ProgressTask(test.Task).ConfigureAwait(false);

            var cookie = test.GetAddedCookies().Single().Item2;
            Assert.IsTrue(cookie.HttpOnly);
            Assert.IsFalse(cookie.Secure);
            Assert.AreEqual(HttpCookie.SameSiteMode.Lax, cookie.SameSite);
        }

        [TestMethod]
        public async Task TestSessionCookieDefaultsToStrictRulesOverAnEncryptedConnection()
        {
            var server = new TestWebServer();
            var service = new MemorySessionService();
            server.AddWebService(service);
            var test = new TestTask(server)
            {
                CurrentStage = ServerStage.ParseRequest,
                TerminationStage = ServerStage.ParseRequest,
            };
            test.Task.NetworkStream = new SslStream(new MemoryStream());

            await service.ProgressTask(test.Task).ConfigureAwait(false);

            var cookie = test.GetAddedCookies().Single().Item2;
            Assert.IsTrue(cookie.HttpOnly);
            Assert.IsTrue(cookie.Secure);
            Assert.AreEqual(HttpCookie.SameSiteMode.Strict, cookie.SameSite);
        }

        [TestMethod]
        public async Task TestCookieSecurityStrictAppliesEvenOverAPlainConnection()
        {
            // e.g. behind a reverse proxy that terminates TLS - this server only ever sees
            // plain HTTP, so auto-detection alone could never produce a Secure cookie
            var server = new TestWebServer();
            var service = new MemorySessionService
            {
                CookieSecurity = CookieSecurityMode.Strict,
            };
            server.AddWebService(service);
            var test = new TestTask(server)
            {
                CurrentStage = ServerStage.ParseRequest,
                TerminationStage = ServerStage.ParseRequest,
            };

            await service.ProgressTask(test.Task).ConfigureAwait(false);

            var cookie = test.GetAddedCookies().Single().Item2;
            Assert.IsTrue(cookie.Secure);
            Assert.AreEqual(HttpCookie.SameSiteMode.Strict, cookie.SameSite);
        }

        [TestMethod]
        public async Task TestCookieSecurityLaxAppliesEvenOverAnEncryptedConnection()
        {
            var server = new TestWebServer();
            var service = new MemorySessionService
            {
                CookieSecurity = CookieSecurityMode.Lax,
            };
            server.AddWebService(service);
            var test = new TestTask(server)
            {
                CurrentStage = ServerStage.ParseRequest,
                TerminationStage = ServerStage.ParseRequest,
            };
            test.Task.NetworkStream = new SslStream(new MemoryStream());

            await service.ProgressTask(test.Task).ConfigureAwait(false);

            var cookie = test.GetAddedCookies().Single().Item2;
            Assert.IsFalse(cookie.Secure);
            Assert.AreEqual(HttpCookie.SameSiteMode.Lax, cookie.SameSite);
        }

        [TestMethod]
        public async Task TestSessionCookieMaxAgeIsClampedForAMaxAgeBeyondInt32Seconds()
        {
            // ~100 years exceeds int.MaxValue seconds; an unchecked cast would wrap to a negative
            // Max-Age and make the browser drop the session cookie immediately
            var server = new TestWebServer();
            var service = new MemorySessionService { MaxAge = TimeSpan.FromDays(365 * 100) };
            server.AddWebService(service);
            var test = new TestTask(server)
            {
                CurrentStage = ServerStage.ParseRequest,
                TerminationStage = ServerStage.ParseRequest,
            };

            await service.ProgressTask(test.Task).ConfigureAwait(false);

            var cookie = test.GetAddedCookies().Single().Item2;
            Assert.AreEqual(int.MaxValue, cookie.MaxAge);
            Assert.IsTrue(cookie.Expires > DateTime.UtcNow.AddDays(365 * 99));
        }

        [TestMethod]
        public async Task TestSessionCookieExpiresIsClampedForAMaxAgeBeyondDateTimeMaxValue()
        {
            var server = new TestWebServer();
            var service = new MemorySessionService { MaxAge = TimeSpan.MaxValue };
            server.AddWebService(service);
            var test = new TestTask(server)
            {
                CurrentStage = ServerStage.ParseRequest,
                TerminationStage = ServerStage.ParseRequest,
            };

            await service.ProgressTask(test.Task).ConfigureAwait(false);

            var cookie = test.GetAddedCookies().Single().Item2;
            Assert.AreEqual(int.MaxValue, cookie.MaxAge);
            Assert.AreEqual(DateTime.MaxValue, cookie.Expires);
            StringAssert.Contains(cookie.ToString(), "Max-Age=2147483647");
        }
    }
}
