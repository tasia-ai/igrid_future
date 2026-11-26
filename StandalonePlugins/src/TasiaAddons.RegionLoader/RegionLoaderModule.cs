/*
 * TasiaAddons.RegionLoader
 *
 * A small Mono.Addins region module whose job is to load other feature DLLs.
 * It never patches core. Features are discovered from a private folder and
 * driven through ITasiaRegionFeature, so each feature remains independently
 * installable and removable.
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using log4net;
using Mono.Addins;
using Nini.Config;
using OpenSim.Framework;
using OpenSim.Framework.Console;
using OpenSim.Region.Framework.Interfaces;
using OpenSim.Region.Framework.Scenes;

[assembly: Addin("TasiaAddons.RegionLoader", "1.0.0")]
[assembly: AddinDescription("Loader for independently removable Tasia region features")]
[assembly: AddinDependency("OpenSim.Region.Framework", OpenSim.VersionInfo.VersionNumber)]

namespace TasiaAddons.RegionLoader
{
    [Extension(Path = "/OpenSim/RegionModules", NodeName = "RegionModule", Id = "TasiaRegionLoader")]
    public sealed class RegionLoaderModule : INonSharedRegionModule
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(RegionLoaderModule));
        private static readonly object Sync = new();
        private static List<Type> s_featureTypes;
        private static string s_featureRoot;
        private static bool s_resolverRegistered;
        private static bool s_commandRegistered;

        private static readonly MethodInfo RequestInterfaceMethod =
            FindSceneMethod("RequestModuleInterface", 0);
        private static readonly MethodInfo RegisterInterfaceMethod =
            FindSceneMethod("RegisterModuleInterface", 1);
        private static readonly MethodInfo UnregisterInterfaceMethod =
            FindSceneMethod("UnregisterModuleInterface", 1);

        private readonly List<ITasiaRegionFeature> _features = new();
        private bool _enabled;

        public string Name => "TasiaRegionLoader";
        public Type ReplaceableInterface => null;

        static RegionLoaderModule()
        {
            AssemblyLoadContext.Default.Resolving += ResolveFeatureDependency;
            s_resolverRegistered = true;
        }

        public void Initialise(IConfigSource config)
        {
            string loaderDir = Path.GetDirectoryName(typeof(RegionLoaderModule).Assembly.Location)
                               ?? AppContext.BaseDirectory;

            IConfig section = config?.Configs?["TasiaRegionLoader"];
            _enabled = section?.GetBoolean("Enabled", true) ?? true;
            if (!_enabled)
            {
                Log.Info("[TASIA REGION LOADER]: Disabled by [TasiaRegionLoader] Enabled=false.");
                return;
            }

            string configuredPath = section?.GetString("FeaturePath", string.Empty) ?? string.Empty;
            s_featureRoot = string.IsNullOrWhiteSpace(configuredPath)
                ? Path.Combine(loaderDir, "features")
                : Path.IsPathRooted(configuredPath)
                    ? configuredPath
                    : Path.Combine(loaderDir, configuredPath);

            RegisterStatusCommand();

            foreach (Type type in GetFeatureTypes(s_featureRoot))
            {
                try
                {
                    var feature = (ITasiaRegionFeature)Activator.CreateInstance(type);
                    feature.Initialise(config);
                    _features.Add(feature);
                    Log.InfoFormat("[TASIA REGION LOADER]: Loaded region feature {0} from {1}",
                        feature.Name, type.Assembly.GetName().Name);
                }
                catch (Exception ex)
                {
                    Log.ErrorFormat("[TASIA REGION LOADER]: Failed to initialize {0}: {1}",
                        type.FullName, ex);
                }
            }

            Log.InfoFormat("[TASIA REGION LOADER]: {0} feature(s) ready from {1}",
                _features.Count, s_featureRoot);
        }

        public void AddRegion(Scene scene)
        {
            foreach (ITasiaRegionFeature feature in _features)
            {
                Invoke(feature.Name, "ReplaceModuleInterfaces", () => PrepareInterfaces(scene, feature));
                Invoke(feature.Name, "AddRegion", () => feature.AddRegion(scene));
                Invoke(feature.Name, "EnsureModuleInterfaces", () => EnsureInterfaces(scene, feature));
            }
        }

        public void RegionLoaded(Scene scene)
        {
            foreach (ITasiaRegionFeature feature in _features)
                Invoke(feature.Name, "RegionLoaded", () => feature.RegionLoaded(scene));
        }

        public void RemoveRegion(Scene scene)
        {
            foreach (ITasiaRegionFeature feature in _features.AsEnumerable().Reverse())
            {
                Invoke(feature.Name, "RemoveRegion", () => feature.RemoveRegion(scene));
                Invoke(feature.Name, "UnregisterModuleInterfaces", () => UnregisterInterfaces(scene, feature));
            }
        }

        public void Close()
        {
            foreach (ITasiaRegionFeature feature in _features.AsEnumerable().Reverse())
                Invoke(feature.Name, "Close", feature.Close);
            _features.Clear();
        }

        private static void Invoke(string feature, string stage, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Log.ErrorFormat("[TASIA REGION LOADER]: {0}.{1} failed: {2}", feature, stage, ex);
            }
        }

        private static IReadOnlyList<Type> GetFeatureTypes(string root)
        {
            lock (Sync)
            {
                if (s_featureTypes != null)
                    return s_featureTypes;

                s_featureTypes = new List<Type>();
                if (!Directory.Exists(root))
                {
                    Log.WarnFormat("[TASIA REGION LOADER]: Feature folder does not exist: {0}", root);
                    return s_featureTypes;
                }

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                string loaderAssembly = typeof(RegionLoaderModule).Assembly.GetName().Name + ".dll";

                foreach (string dll in Directory.GetFiles(root, "*.dll", SearchOption.AllDirectories)
                             .OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
                {
                    if (string.Equals(Path.GetFileName(dll), loaderAssembly, StringComparison.OrdinalIgnoreCase))
                        continue;

                    try
                    {
                        Assembly assembly = Assembly.LoadFrom(dll);
                        foreach (Type type in SafeGetTypes(assembly))
                        {
                            if (type.IsAbstract || type.IsInterface ||
                                !typeof(ITasiaRegionFeature).IsAssignableFrom(type))
                                continue;
                            if (type.GetConstructor(Type.EmptyTypes) == null)
                            {
                                Log.WarnFormat("[TASIA REGION LOADER]: {0} has no parameterless constructor", type.FullName);
                                continue;
                            }

                            string key = assembly.GetName().Name + ":" + type.FullName;
                            if (seen.Add(key))
                                s_featureTypes.Add(type);
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.ErrorFormat("[TASIA REGION LOADER]: Failed to scan {0}: {1}", dll, ex.Message);
                    }
                }

                return s_featureTypes;
            }
        }

        private static IEnumerable<Type> SafeGetTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                return ex.Types.Where(type => type != null);
            }
        }

        private static Assembly ResolveFeatureDependency(AssemblyLoadContext context, AssemblyName name)
        {
            if (!s_resolverRegistered || string.IsNullOrEmpty(s_featureRoot) || string.IsNullOrEmpty(name.Name))
                return null;

            string candidate = Path.Combine(s_featureRoot, name.Name + ".dll");
            if (File.Exists(candidate))
                return context.LoadFromAssemblyPath(candidate);

            try
            {
                foreach (string dll in Directory.GetFiles(s_featureRoot, name.Name + ".dll", SearchOption.AllDirectories))
                    return context.LoadFromAssemblyPath(dll);
            }
            catch (Exception)
            {
                // Missing optional dependency; leave resolution to the host.
            }

            return null;
        }

        /// <summary>
        /// Features are not in the core RegionModulesController registry, so a
        /// compiled-in module may already own the same interface. Remove that
        /// registration before the feature registers itself. Modules loaded
        /// later cannot replace ours because SceneBase keeps the first entry.
        /// </summary>
        private static void PrepareInterfaces(Scene scene, ITasiaRegionFeature feature)
        {
            foreach (Type iface in GetExposedInterfaces(feature))
            {
                object current = RequestInterface(scene, iface);
                if (current == null || ReferenceEquals(current, feature))
                    continue;

                UnregisterInterface(scene, iface, current);
                Log.InfoFormat("[TASIA REGION LOADER]: {0} replaced core module for {1}",
                    feature.Name, iface.Name);
            }
        }

        private static void EnsureInterfaces(Scene scene, ITasiaRegionFeature feature)
        {
            foreach (Type iface in GetExposedInterfaces(feature))
            {
                if (RequestInterface(scene, iface) != null)
                    continue;

                RegisterInterface(scene, iface, feature);
                Log.InfoFormat("[TASIA REGION LOADER]: {0} registered {1}",
                    feature.Name, iface.Name);
            }
        }

        private static void UnregisterInterfaces(Scene scene, ITasiaRegionFeature feature)
        {
            foreach (Type iface in GetExposedInterfaces(feature))
            {
                if (ReferenceEquals(RequestInterface(scene, iface), feature))
                    UnregisterInterface(scene, iface, feature);
            }
        }

        private static IEnumerable<Type> GetExposedInterfaces(ITasiaRegionFeature feature)
        {
            return feature.GetType().GetInterfaces().Where(iface =>
                iface != typeof(ITasiaRegionFeature) &&
                !typeof(IRegionModuleBase).IsAssignableFrom(iface) &&
                iface.Namespace != null &&
                iface.Namespace.StartsWith("OpenSim.", StringComparison.Ordinal));
        }

        private static MethodInfo FindSceneMethod(string name, int parameterCount)
        {
            return typeof(SceneBase)
                .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .First(method =>
                    method.Name == name &&
                    method.IsGenericMethodDefinition &&
                    method.GetParameters().Length == parameterCount);
        }

        private static object RequestInterface(Scene scene, Type iface)
        {
            return RequestInterfaceMethod.MakeGenericMethod(iface).Invoke(scene, null);
        }

        private static void RegisterInterface(Scene scene, Type iface, ITasiaRegionFeature feature)
        {
            RegisterInterfaceMethod.MakeGenericMethod(iface).Invoke(scene, new object[] { feature });
        }

        private static void UnregisterInterface(Scene scene, Type iface, object instance)
        {
            UnregisterInterfaceMethod.MakeGenericMethod(iface).Invoke(scene, new object[] { instance });
        }

        private static void RegisterStatusCommand()
        {
            lock (Sync)
            {
                if (s_commandRegistered || MainConsole.Instance == null)
                    return;

                MainConsole.Instance.Commands.AddCommand(
                    "Tasia",
                    false,
                    "tasia region loader status",
                    "tasia region loader status",
                    "Lists region features loaded through the Tasia region loader.",
                    HandleStatusCommand);
                s_commandRegistered = true;
            }
        }

        private static void HandleStatusCommand(string module, string[] args)
        {
            string[] names = GetFeatureTypes(s_featureRoot ?? string.Empty)
                .Select(type => type.FullName)
                .ToArray();
            MainConsole.Instance?.Output(string.Format(
                "Tasia region loader: {0} feature(s), path={1}",
                names.Length,
                s_featureRoot ?? "(not configured)"));
            foreach (string name in names)
                MainConsole.Instance?.Output("  " + name);
        }
    }
}
