using System;
using MaxLib.WebServer.Builder;
using MaxLib.WebServer.Builder.Converter;
using MaxLib.WebServer.Builder.Tools;
using Microsoft.VisualStudio.TestTools.UnitTesting;

#nullable enable

namespace MaxLib.WebServer.Test.Builder
{
    [TestClass]
    public class TestSystemConverter
    {
        private enum Color { Red, Green, Blue }

        [Flags]
        private enum Perm : byte { None = 0, Read = 1, Write = 2, Execute = 4 }

        public class PageService
        {
            [Path("/items")]
            public HttpDataSource Items([Get] int? page) => new HttpStringDataSource($"page={page}");
        }

        [TestMethod]
        public void TestRouteWithNullableQueryParameter()
        {
            using var method = Generator.GenerateMethod(typeof(PageService).GetMethod(nameof(PageService.Items))!);
            Assert.IsNotNull(method);

            var task = new WebProgressTask();
            task.Request.Url = "/items?page=42";
            Assert.IsTrue(method.CanWorkWith(task, out var data));
            Assert.AreEqual(42, data![0]);

            task.Request.Url = "/items?page=";
            Assert.IsTrue(method.CanWorkWith(task, out data));
            Assert.IsNull(data![0]);
        }

        [TestMethod]
        public void TestNullableConversionPreservesEnumValidation()
        {
            var converter = new SystemConverter().GetConverter(typeof(string), typeof(Color?));

            Assert.IsNotNull(converter);
            Assert.IsNull(converter(null));
            Assert.IsNull(converter(""));
            Assert.AreEqual(Color.Green, converter("green"));
            Assert.ThrowsExactly<ArgumentException>(() => converter("99"));
        }

        [TestMethod]
        public void TestNullableTargetStillRequiresAnUnderlyingConverter()
        {
            Assert.IsNull(new SystemConverter().GetConverter(typeof(object), typeof(int?)));
        }

        [TestMethod]
        public void TestConvertsAStringToAnEnumByMemberName()
        {
            // Convert.ChangeType throws InvalidCastException for enums; they must be parsed by name instead
            var converter = new SystemConverter().GetConverter(typeof(string), typeof(Color));

            Assert.IsNotNull(converter);
            Assert.AreEqual(Color.Green, converter!("Green"));
        }

        [TestMethod]
        public void TestConvertsAStringToAnEnumCaseInsensitively()
        {
            var converter = new SystemConverter().GetConverter(typeof(string), typeof(Color));

            Assert.IsNotNull(converter);
            Assert.AreEqual(Color.Blue, converter!("blue"));
        }

        [TestMethod]
        public void TestInvalidEnumMemberNameThrows()
        {
            var converter = new SystemConverter().GetConverter(typeof(string), typeof(Color));

            Assert.IsNotNull(converter);
            Assert.ThrowsExactly<ArgumentException>(() => converter!("Purple"));
        }

        [TestMethod]
        public void TestOutOfRangeNumericStringIsRejectedNotSilentlyBound()
        {
            // Enum.Parse accepts any numeric string, so a value like "99" must not bind an undefined member
            var converter = new SystemConverter().GetConverter(typeof(string), typeof(Color));

            Assert.IsNotNull(converter);
            Assert.ThrowsExactly<ArgumentException>(() => converter!("99"));
        }

        [TestMethod]
        public void TestInRangeNumericStringMatchingADefinedMemberStillConverts()
        {
            var converter = new SystemConverter().GetConverter(typeof(string), typeof(Color));

            Assert.IsNotNull(converter);
            Assert.AreEqual(Color.Green, converter!("1"));
        }

        [TestMethod]
        public void TestFlagsEnumCombinationNotSeparatelyNamedStillConverts()
        {
            // the comma-separated flags syntax ("Read,Write") is valid for a [Flags] enum
            // even when the combination is not a named member
            var converter = new SystemConverter().GetConverter(typeof(string), typeof(Perm));

            Assert.IsNotNull(converter);
            Assert.AreEqual(Perm.Read | Perm.Write, converter!("Read,Write"));
        }

        [TestMethod]
        public void TestFlagsEnumOutOfRangeCombinationStillRejected()
        {
            // a bit outside the union of all named flags must still be rejected
            var converter = new SystemConverter().GetConverter(typeof(string), typeof(Perm));

            Assert.IsNotNull(converter);
            Assert.ThrowsExactly<ArgumentException>(() => converter!("99"));
        }

        [TestMethod]
        public void TestNonFlagsEnumCommaSeparatedCombinationStillRejected()
        {
            // Enum.Parse accepts the comma-separated syntax for any enum; the flags carve-out
            // must only apply to [Flags] enums
            var converter = new SystemConverter().GetConverter(typeof(string), typeof(Color));

            Assert.IsNotNull(converter);
            Assert.ThrowsExactly<ArgumentException>(() => converter!("Green,Blue"));
        }
    }
}
