using MaxLib.WebServer.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MaxLib.WebServer.Test
{
    [TestClass]
    public class TestHttpStateCode
    {
        [TestMethod]
        [DataRow(HttpStateCode.MultipleChoices, 300)]
        [DataRow(HttpStateCode.ServiceUnavailable, 503)]
        public void TestCorrectlySpelledMembersHaveTheirStatusCodes(HttpStateCode code, int expected)
        {
            Assert.AreEqual(expected, (int)code);
        }

        [TestMethod]
        public void TestMisspelledMembersStayCompatibleAliases()
        {
            // existing 5.0 callers keep compiling and get the same value and reason phrase
            var sender = new HttpSender();
#pragma warning disable CS0618
            var aliases = new (HttpStateCode Old, HttpStateCode New)[]
            {
                (HttpStateCode.MultipleChoises, HttpStateCode.MultipleChoices),
                (HttpStateCode.ServiceUnavaible, HttpStateCode.ServiceUnavailable),
            };
#pragma warning restore CS0618
            foreach (var (oldName, newName) in aliases)
            {
                Assert.AreEqual(newName, oldName);
                Assert.AreEqual(sender.StatusCodeText(newName), sender.StatusCodeText(oldName));
            }
        }
    }
}
