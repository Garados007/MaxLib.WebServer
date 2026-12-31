using System;
using System.Collections.Generic;
using System.Reflection;
using MaxLib.WebServer.Builder.Debugger;

namespace MaxLib.WebServer.Builder
{
    /// <summary>
    /// This is the base class that needs all Builder Services to be found by <see
    /// cref="Build(Type)"/>.
    /// </summary>
    /// <remarks>
    /// Every public, non-generic instance method of a <see cref="Service" /> subclass becomes a
    /// route; a method without rule attributes matches every request that reaches its group, so
    /// mark helper methods with <see cref="IgnoreAttribute" /> or make them non-public.
    /// By default each route method gets a separate instance at build time. A supplied factory
    /// shares one instance across the routes of each service type. Both modes reuse instances
    /// across concurrent requests, so do not keep per-request state in instance fields.
    /// </remarks>
    /// <example>
    /// A Builder Service
    /// <code>
    /// using MaxLib.WebServer;
    /// using MaxLib.WebServer.Builder;
    /// using System.Threading.Tasks;
    /// 
    /// [Path("/foo")]
    /// public class MyService : Service
    /// {
    ///     [Path("/foo/{id}")]
    ///     public async Task&lt;HttpDataSource&gt; Foo([Var] int id)
    ///     {
    ///         var result = await Job(id);
    ///         return new HttpStringDataSource(result);
    ///     }
    /// }
    /// </code>
    /// </example>
    /// <example>
    /// How to import the builder service
    /// <code>
    /// var service = Service.Build&lt;MyService&gt;();
    /// webServer.AddWebService(service);
    /// </code>
    /// </example>
    public abstract class Service : IDisposable
    {
        /// <summary>
        /// The flags that specify the errors the generator will report to the log output.
        /// </summary>
        public static Tools.GeneratorLogFlag LogBuildWarnings
        {
            get => Tools.Generator.LogBuildWarnings;
            set => Tools.Generator.LogBuildWarnings = value;
        }

        /// <summary>
        /// Override this method if you want to include special dispose logic if you shutdown your
        /// server.
        /// </summary>
        public virtual void Dispose()
        {
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Builds a <see cref="WebService"> from the specified <see cref="Service" /> type. <br/>
        /// This call will return null if <typeparamref name="T"/> has the <see
        /// cref="IgnoreAttribute" /> set, is abstract, is generic, is not public or has no
        /// parameterless constructor.
        /// </summary>
        /// <typeparam name="T">The type of the <see cref="Service" /> to build.</typeparam>
        /// <returns>the <see cref"WebService" /> if succeed; otherwise null</returns>
        public static WebService? Build<T>()
            where T : Service, new()
        {
            return Build(typeof(T));
        }

        /// <summary>
        /// Builds a <see cref="WebService"> from the specified <see cref="Service" /> type. <br/>
        /// This call will return null if <paramref name="type"/> is not a <see cref="Service" />,
        /// has the <see cref="IgnoreAttribute" /> set, is abstract, is generic, is not public or
        /// has no parameterless constructor.
        /// </summary>
        /// <param name="type">The <see cref="Service" /> that should be created</param>
        /// <returns>the <see cref"WebService" /> if succeed; otherwise null</returns>
        public static WebService? Build(Type type)
        {
            if (!typeof(Service).IsAssignableFrom(type))
                return null;
            return Tools.Generator.GenerateClass(type);
        }

        /// <summary>
        /// Builds the routes of <typeparamref name="T"/> with a caller-owned service instance.
        /// </summary>
        /// <inheritdoc cref="Build(Type, Func{Type, object})"/>
        public static WebService? Build<T>(Func<Type, object> instanceFactory)
            where T : Service
            => Build(typeof(T), instanceFactory);

        /// <summary>
        /// Builds routes with a caller-owned instance for each service type, including nested services.
        /// </summary>
        /// <param name="type">The service type to build.</param>
        /// <param name="instanceFactory">
        /// Called once per service type with a usable route during this build. The returned object
        /// must be assignable to that type. Its owner must keep it alive until requests have
        /// completed and dispose it afterwards. The generated routes never dispose it.
        /// </param>
        /// <returns>The generated service group, or null when the type is rejected.</returns>
        /// <remarks>
        /// A factory exception, null result or incompatible object fails the affected routes.
        /// The group can therefore be empty. Use the overload returning a build report to inspect
        /// <see cref="BuildReasonCode.MethodFactoryFailed"/> on each affected method.
        /// </remarks>
        public static WebService? Build(Type type, Func<Type, object> instanceFactory)
        {
            ArgumentNullException.ThrowIfNull(type);
            ArgumentNullException.ThrowIfNull(instanceFactory);
            return typeof(Service).IsAssignableFrom(type)
                ? Tools.Generator.GenerateClassCore(type, null, instanceFactory)
                : null;
        }

        /// <summary>
        /// Builds <typeparamref name="T"/> with a caller-owned instance and reports the result.
        /// </summary>
        /// <inheritdoc cref="Build(Type, Func{Type, object}, out BuildReport)"/>
        public static WebService? Build<T>(Func<Type, object> instanceFactory, out BuildReport report)
            where T : Service
            => Build(typeof(T), instanceFactory, out report);

        /// <summary>
        /// Like <see cref="Build(Type, Func{Type, object})"/>, with a structured build report.
        /// </summary>
        /// <param name="type">The service type to build.</param>
        /// <param name="instanceFactory">The factory supplying caller-owned service instances.</param>
        /// <param name="report">The build report, including any factory failures.</param>
        /// <returns>The generated service group, or null when the type is rejected.</returns>
        public static WebService? Build(Type type, Func<Type, object> instanceFactory, out BuildReport report)
        {
            ArgumentNullException.ThrowIfNull(instanceFactory);
            return BuildWithReport(type, instanceFactory, out report);
        }

        /// <summary>
        /// Search in <paramref name="assembly"/> for all suitable <see cref="Service" /> and create
        /// their services. This call will return null if no suitable <see cref="Service" /> was
        /// found.
        /// </summary>
        /// <param name="assembly">The assembly to search in.</param>
        /// <returns>
        /// the web service that contains all <see cref="WebService" /> for the <see cref="Service"
        /// /> or null if no suitable <see cref="Service" /> was found.
        /// </returns>
        public static WebService? Build(Assembly assembly)
        {
            ArgumentNullException.ThrowIfNull(assembly);
            var group = new Runtime.ServiceGroup(new List<Tools.RuleAttributeBase>());
            foreach (var type in assembly.GetExportedTypes())
            {
                var service = Build(type);
                if (service != null)
                    group.Add(service);
            }
            return group.Count == 0 ? null : group;
        }

        /// <summary>
        /// Search in <paramref name="appDomain"/> for all suitable <see cref="Service" /> and
        /// create their services. This call will return null if no suitable <see cref="Service" />
        /// was found.
        /// </summary>
        /// <param name="appDomain">
        /// The <see cref="AppDomain" /> where each loaded <see cref="Assembly" /> should be
        /// searched for suitable <see cref="Service" />.
        /// </param>
        /// <returns>
        /// the web service that contains all <see cref="WebService" /> for the <see cref="Service"
        /// /> or null if no suitable <see cref="Service" /> was found.
        /// </returns>
        public static WebService? Build(AppDomain appDomain)
        {
            ArgumentNullException.ThrowIfNull(appDomain);
            var group = new Runtime.ServiceGroup(new List<Tools.RuleAttributeBase>());
            foreach (var assembly in appDomain.GetAssemblies())
            {
                var service = Build(assembly);
                if (service != null)
                    group.Add(service);
            }
            return group.Count == 0 ? null : group;
        }

        /// <summary>
        /// Search in the current <see cref="AppDomain" /> for all suitable <see cref="Service" />
        /// and create their services. This call will return null if no suitable <see cref="Service"
        /// /> was found.
        /// </summary>
        /// <returns>
        /// the web service that contains all <see cref="WebService" /> for the <see cref="Service"
        /// /> or null if no suitable <see cref="Service" /> was found.
        /// </returns>
        public static WebService? Build()
        {
            return Build(AppDomain.CurrentDomain);
        }

        /// <summary>
        /// Builds a <see cref="WebService"> from the specified <see cref="Service" /> type just
        /// like <see cref="Build{T}()" />, but additionally returns a structured
        /// <paramref name="report" /> describing what was scanned and why anything was skipped or
        /// failed.
        /// </summary>
        /// <typeparam name="T">The type of the <see cref="Service" /> to build.</typeparam>
        /// <param name="report">The build report for <typeparamref name="T" />.</param>
        /// <returns>the <see cref"WebService" /> if succeed; otherwise null</returns>
        public static WebService? Build<T>(out BuildReport report)
            where T : Service, new()
        {
            return Build(typeof(T), out report);
        }

        /// <summary>
        /// Builds a <see cref="WebService"> from the specified <see cref="Service" /> type just
        /// like <see cref="Build(Type)" />, but additionally returns a structured
        /// <paramref name="report" /> describing what was scanned and why anything was skipped or
        /// failed.
        /// </summary>
        /// <param name="type">The <see cref="Service" /> that should be created</param>
        /// <param name="report">The build report for <paramref name="type" />.</param>
        /// <returns>the <see cref"WebService" /> if succeed; otherwise null</returns>
        public static WebService? Build(Type type, out BuildReport report)
            => BuildWithReport(type, null, out report);

        private static WebService? BuildWithReport(Type type, Func<Type, object>? instanceFactory, out BuildReport report)
        {
            ArgumentNullException.ThrowIfNull(type);
            WebService? result;
            var node = new TypeReportNode { Name = type.Name, TypeFullName = type.FullName ?? type.Name };
            if (!typeof(Service).IsAssignableFrom(type))
            {
                Tools.Generator.LogTypeNotService(type, node);
                result = null;
            }
            else
            {
                result = Tools.Generator.GenerateClassCore(type, node, instanceFactory);
            }
            report = new BuildReport { Source = type.FullName ?? type.Name };
            report.Roots.Add(node);
            return result;
        }

        /// <summary>
        /// Search in <paramref name="assembly"/> for all suitable <see cref="Service" /> and
        /// create their services just like <see cref="Build(Assembly)" />, but additionally
        /// returns a structured <paramref name="report" /> describing what was scanned and why
        /// anything was skipped or failed. Exported types that don't inherit from
        /// <see cref="Service" /> are only counted in
        /// <see cref="BuildReport.SkippedNonServiceTypeCount" />, not attached individually, to
        /// avoid flooding the report with unrelated classes.
        /// </summary>
        /// <param name="assembly">The assembly to search in.</param>
        /// <param name="report">The build report for <paramref name="assembly" />.</param>
        /// <returns>
        /// the web service that contains all <see cref="WebService" /> for the <see cref="Service"
        /// /> or null if no suitable <see cref="Service" /> was found.
        /// </returns>
        public static WebService? Build(Assembly assembly, out BuildReport report)
        {
            ArgumentNullException.ThrowIfNull(assembly);
            report = new BuildReport { Source = assembly.GetName().Name ?? assembly.FullName ?? "" };
            var group = new Runtime.ServiceGroup(new List<Tools.RuleAttributeBase>());
            foreach (var type in assembly.GetExportedTypes())
            {
                if (!typeof(Service).IsAssignableFrom(type))
                {
                    report.SkippedNonServiceTypeCount++;
                    continue;
                }
                var service = Tools.Generator.GenerateClass(type, out var node);
                report.Roots.Add(node);
                if (service != null)
                    group.Add(service);
            }
            return group.Count == 0 ? null : group;
        }

        /// <summary>
        /// Search in <paramref name="appDomain"/> for all suitable <see cref="Service" /> and
        /// create their services just like <see cref="Build(AppDomain)" />, but additionally
        /// returns a structured <paramref name="report" /> describing what was scanned and why
        /// anything was skipped or failed.
        /// </summary>
        /// <param name="appDomain">
        /// The <see cref="AppDomain" /> where each loaded <see cref="Assembly" /> should be
        /// searched for suitable <see cref="Service" />.
        /// </param>
        /// <param name="report">The merged build report for every assembly in <paramref name="appDomain" />.</param>
        /// <returns>
        /// the web service that contains all <see cref="WebService" /> for the <see cref="Service"
        /// /> or null if no suitable <see cref="Service" /> was found.
        /// </returns>
        public static WebService? Build(AppDomain appDomain, out BuildReport report)
        {
            ArgumentNullException.ThrowIfNull(appDomain);
            report = new BuildReport { Source = $"AppDomain: {appDomain.FriendlyName}" };
            var group = new Runtime.ServiceGroup(new List<Tools.RuleAttributeBase>());
            foreach (var assembly in appDomain.GetAssemblies())
            {
                var service = Build(assembly, out var assemblyReport);
                report.Roots.AddRange(assemblyReport.Roots);
                report.SkippedNonServiceTypeCount += assemblyReport.SkippedNonServiceTypeCount;
                if (service != null)
                    group.Add(service);
            }
            return group.Count == 0 ? null : group;
        }

        /// <summary>
        /// Search in the current <see cref="AppDomain" /> for all suitable <see cref="Service" />
        /// and create their services just like <see cref="Build()" />, but additionally returns a
        /// structured <paramref name="report" /> describing what was scanned and why anything was
        /// skipped or failed.
        /// </summary>
        /// <param name="report">The merged build report for the current <see cref="AppDomain" />.</param>
        /// <returns>
        /// the web service that contains all <see cref="WebService" /> for the <see cref="Service"
        /// /> or null if no suitable <see cref="Service" /> was found.
        /// </returns>
        public static WebService? Build(out BuildReport report)
        {
            return Build(AppDomain.CurrentDomain, out report);
        }
    }
}
