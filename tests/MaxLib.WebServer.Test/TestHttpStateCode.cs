using MaxLib.WebServer.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MaxLib.WebServer.Test
{
    [TestClass]
    public class TestHttpStateCode
    {
        [TestMethod]
        [DataRow(HttpStateCode.MultipleChoices, 300)]
        [DataRow(HttpStateCode.ContentTooLarge, 413)]
        [DataRow(HttpStateCode.UriTooLong, 414)]
        [DataRow(HttpStateCode.RangeNotSatisfiable, 416)]
        [DataRow(HttpStateCode.MisdirectedRequest, 421)]
        [DataRow(HttpStateCode.UnprocessableContent, 422)]
        [DataRow(HttpStateCode.TooEarly, 425)]
        [DataRow(HttpStateCode.ServiceUnavailable, 503)]
        public void TestCorrectlyNamedMembersHaveTheirStatusCodes(HttpStateCode code, int expected)
        {
            Assert.AreEqual(expected, (int)code);
        }

        [TestMethod]
        public void TestFormerMemberNamesStayCompatibleAliases()
        {
            // existing 5.0 callers keep compiling and get the same value and reason phrase
            var sender = new HttpSender();
#pragma warning disable CS0618
            var aliases = new (HttpStateCode Old, HttpStateCode New)[]
            {
                (HttpStateCode.MultipleChoises, HttpStateCode.MultipleChoices),
                (HttpStateCode.RequestEntityTooLarge, HttpStateCode.ContentTooLarge),
                (HttpStateCode.RequestUrlTooLong, HttpStateCode.UriTooLong),
                (HttpStateCode.RequestedRangeNotSatisfiable, HttpStateCode.RangeNotSatisfiable),
                (HttpStateCode.ThereAreTooManyConnectionsFromYourInternetAddress, HttpStateCode.MisdirectedRequest),
                (HttpStateCode.UnprocessableEntity, HttpStateCode.UnprocessableContent),
                (HttpStateCode.UnorderedCollection, HttpStateCode.TooEarly),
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
