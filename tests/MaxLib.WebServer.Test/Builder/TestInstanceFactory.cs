using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MaxLib.WebServer.Builder;
using MaxLib.WebServer.Builder.Debugger;
using MaxLib.WebServer.Builder.Runtime;
using Microsoft.VisualStudio.TestTools.UnitTesting;

#nullable enable

namespace MaxLib.WebServer.Test.Builder
{
    [TestClass]
    public class TestInstanceFactory
    {
        public class GreetingService(string greeting) : Service
        {
            public int DisposeCount;

            [Path("/first")]
            public HttpDataSource First() => new HttpStringDataSource(greeting);

            [Path("/second")]
            public HttpDataSource Second() => new HttpStringDataSource(greeting);

            [MaxLib.WebServer.Builder.Ignore]
            public override void Dispose()
            {
                DisposeCount++;
                base.Dispose();
            }
        }

        public class OuterService : Service
        {
            public void Outer() { }

            public class InnerService(string value) : Service
            {
                public HttpDataSource Inner() => new HttpStringDataSource(value);
            }
        }

        public class EmptyService : Service
        {
            [MaxLib.WebServer.Builder.Ignore]
            public void Unused() { }
        }

        public class DefaultService : Service
        {
            public int DisposeCount;

            public void A() { }
            public void B() { }

            [MaxLib.WebServer.Builder.Ignore]
            public override void Dispose()
            {
                DisposeCount++;
                base.Dispose();
            }
        }

        [TestMethod]
        public async Task FactoryProvidesOneCallerOwnedInstanceForBothRoutes()
        {
            using var instance = new GreetingService("injected");
            var calls = new List<Type>();
            using (var group = (ServiceGroup?)Service.Build<GreetingService>(type =>
            {
                calls.Add(type);
                return instance;
            }, out var report))
            {
                Assert.IsNotNull(group);
                Assert.AreEqual(typeof(GreetingService), calls.Single());
                Assert.AreEqual(2, group.Count);
                Assert.AreEqual(BuildReportStatus.Accepted, report.Roots.Single().Status);
                foreach (var method in group.Cast<MethodService>())
                {
                    Assert.AreSame(instance, method.MethodClass);
                    var task = new WebProgressTask();
                    task.Request.Url = "/" + method.Method.Name.ToLowerInvariant();
                    Assert.IsTrue(method.CanWorkWith(task, out var data));
                    await method.ProgressTask(task, data);
                    Assert.AreEqual("injected", ((HttpStringDataSource)task.Document.DataSources.Single()).Data);
                }
            }
            Assert.AreEqual(0, instance.DisposeCount);
        }

        [TestMethod]
        public void TypeOverloadResolvesNestedServicesIndependently()
        {
            using var outer = new OuterService();
            using var inner = new OuterService.InnerService("nested");
            var calls = new List<Type>();
            using var group = (ServiceGroup?)Service.Build(typeof(OuterService), type =>
            {
                calls.Add(type);
                return type == typeof(OuterService) ? outer : inner;
            });
            Assert.IsNotNull(group);
            CollectionAssert.AreEqual(new[] { typeof(OuterService), typeof(OuterService.InnerService) }, calls);
            Assert.AreSame(outer, group.OfType<MethodService>().Single().MethodClass);
            var nested = group.OfType<ServiceGroup>().Single();
            Assert.AreSame(inner, nested.Cast<MethodService>().Single().MethodClass);
        }

        [TestMethod]
        public void FailedNestedServiceDoesNotDiscardTheParentRoute()
        {
            using var outer = new OuterService();
            using var group = (ServiceGroup?)Service.Build<OuterService>(type =>
                type == typeof(OuterService) ? outer : throw new InvalidOperationException("not registered"),
                out var report);

            Assert.IsNotNull(group);
            Assert.AreSame(outer, group.OfType<MethodService>().Single().MethodClass);
            Assert.AreEqual(1, report.CountByStatus(BuildReportStatus.Failed));
            var nested = report.Roots.Single().NestedTypes.Single();
            var failed = nested.Methods.Single(m => m.Status == BuildReportStatus.Failed);
            Assert.AreEqual(BuildReasonCode.MethodFactoryFailed, failed.Reason);
        }

        [TestMethod]
        public void NullFactoryIsRejectedBeforeScanning()
        {
            Assert.ThrowsExactly<ArgumentNullException>(() => Service.Build<DefaultService>(null!));
            Assert.ThrowsExactly<ArgumentNullException>(() => Service.Build<DefaultService>(null!, out _));
        }

        [TestMethod]
        public void SeparateBuildsDoNotShareTheFactoryOrItsResult()
        {
            using var first = new GreetingService("first");
            using var second = new GreetingService("second");
            using var left = (ServiceGroup?)Service.Build<GreetingService>(_ => first);
            using var right = (ServiceGroup?)Service.Build<GreetingService>(_ => second);
            Assert.IsNotNull(left);
            Assert.IsNotNull(right);
            Assert.AreSame(first, left.Cast<MethodService>().First().MethodClass);
            Assert.AreSame(second, right.Cast<MethodService>().First().MethodClass);
        }

        [TestMethod]
        public void FactoryFailureIsReportedOnEachAffectedRouteWithoutRetrying()
        {
            var failure = new InvalidOperationException("missing dependency");
            int calls = 0;
            using var group = (ServiceGroup?)Service.Build(typeof(GreetingService), _ =>
            {
                calls++;
                throw failure;
            }, out var report);
            Assert.IsNotNull(group);
            Assert.AreEqual(0, group.Count);
            Assert.AreEqual(1, calls);
            var methods = report.Roots.Single().Methods.Where(m => m.Status == BuildReportStatus.Failed).ToList();
            Assert.AreEqual(2, methods.Count);
            foreach (var method in methods)
            {
                Assert.AreSame(failure, method.Exception);
                Assert.AreEqual(BuildReasonCode.MethodFactoryFailed, method.Reason);
                StringAssert.Contains(method.Message, "factory");
                Assert.AreEqual("missing dependency", method.ExceptionMessage);
            }
        }

        [TestMethod]
        public void WrongTypeAndNullDoNotFallBackToTheDefaultConstructor()
        {
            foreach (var value in new object?[] { null, new object() })
            {
                using var group = (ServiceGroup?)Service.Build<DefaultService>(_ => value!, out var report);
                Assert.IsNotNull(group);
                Assert.AreEqual(0, group.Count);
                var method = report.Roots.Single().Methods.Single(m => m.Name == nameof(DefaultService.A));
                Assert.AreEqual(BuildReportStatus.Failed, method.Status);
                Assert.AreEqual(BuildReasonCode.MethodFactoryFailed, method.Reason);
                StringAssert.Contains(method.Message, nameof(DefaultService));
            }
        }

        [TestMethod]
        public void RejectedOrEmptyTypesDoNotInvokeTheFactory()
        {
            int calls = 0;
            object Create(Type type)
            {
                calls++;
                throw new InvalidOperationException(type.Name);
            }
            Assert.IsNull(Service.Build(typeof(string), Create, out var report));
            Assert.AreEqual(BuildReasonCode.TypeNotService, report.Roots.Single().Reason);
            Assert.IsNull(Service.Build(typeof(Service), Create));
            using var group = (ServiceGroup?)Service.Build<EmptyService>(Create);
            Assert.IsNotNull(group);
            Assert.AreEqual(0, group.Count);
            Assert.AreEqual(0, calls);
        }

        [TestMethod]
        public void ExistingOverloadsKeepPerMethodConstructionAndConstructorChecks()
        {
            List<DefaultService> instances;
            using (var group = (ServiceGroup?)Service.Build<DefaultService>())
            {
                Assert.IsNotNull(group);
                instances = group.Cast<MethodService>().Select(m => (DefaultService)m.MethodClass).ToList();
                Assert.AreEqual(2, instances.Count);
                Assert.AreNotSame(instances[0], instances[1]);
            }
            Assert.IsTrue(instances.All(instance => instance.DisposeCount == 1));
            Assert.IsNull(Service.Build(typeof(GreetingService), out var report));
            Assert.AreEqual(BuildReasonCode.TypeNoConstructor, report.Roots.Single().Reason);
            StringAssert.Contains(report.Roots.Single().Message, "factory");
        }
    }
}
