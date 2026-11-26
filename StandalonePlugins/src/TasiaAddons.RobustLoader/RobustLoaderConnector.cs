/*
 * TasiaAddons.RobustLoader
 *
 * Robust-side loader host. Registered once through [ServiceList]; it discovers
 * and starts feature DLLs from a private folder. No core file is edited or
 * replaced.
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using log4net;
using Nini.Config;
using OpenSim.Framework;
using OpenSim.Framework.Console;
using OpenSim.Framework.Servers.HttpServer;
using OpenSim.Server.Handlers.Base;

namespace TasiaAddons.RobustLoader
{
    public sealed class RobustLoaderConnector : ServiceConnector
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(RobustLoaderConnector));
        private static readonly object Sync = new();
        private static List<Type> s_featureTypes;
        private static string s_featureRoot;
        private static bool s_resolverRegistered;
        private static bool s_commandRegistered;

        private readonly List<ITasiaRobustFeature> _features = new();

        static RobustLoaderConnector()
        {
            AssemblyLoadContext.Default.Resolving += ResolveFeatureDependency;
            s_resolverRegistered = true;
        }

        public RobustLoaderConnector(IConfigSource configSource, IHttpServer httpServer, string configName)
            : base(configSource, httpServer, configName)
        {
            Start(configSource, httpServer, configName);
        }

        public RobustLoaderConnector(IConfigSource configSource, IHttpServer httpServer)
            : base(configSource, httpServer, "TasiaRobustLoader")
        {
            Start(configSource, httpServer, "TasiaRobustLoader");
        }

        private void Start(IConfigSource config, IHttpServer server, string configName)
        {
            string loaderDir = Path.GetDirectoryName(typeof(RobustLoaderConnector).Assembly.Location)
                               ?? AppContext.BaseDirectory;
            IConfig section = config?.Configs?["TasiaRobustLoader"];
            bool enabled = section?.GetBoolean("Enabled", true) ?? true;
            if (!enabled)
            {
                Log.Info("[TASIA ROBUST LOADER]: Disabled by [TasiaRobustLoader] Enabled=false.");
                return;
            }

            string configuredPath = section?.GetString("FeaturePath", string.Empty) ?? string.Empty;
            s_featureRoot = string.IsNullOrWhiteSpace(configuredPath)
                ? Path.Combine(loaderDir, "tasia", "robust", "features")
                : Path.IsPathRooted(configuredPath)
                    ? configuredPath
                    : Path.Combine(loaderDir, configuredPath);

            RegisterStatusCommand();

            foreach (Type type in GetFeatureTypes(s_featureRoot))
            {
                try
                {
                    var feature = (ITasiaRobustFeature)Activator.CreateInstance(type);
                    feature.Initialize(config, server, configName);
                    _features.Add(feature);
                    Log.InfoFormat("[TASIA ROBUST LOADER]: Loaded Robust feature {0} from {1}",
                        feature.Name, type.Assembly.GetName().Name);
                }
                catch (Exception ex)
                {
                    Log.ErrorFormat("[TASIA ROBUST LOADER]: Failed to initialize {0}: {1}",
                        type.FullName, ex);
                }
            }

            Log.InfoFormat("[TASIA ROBUST LOADER]: {0} feature(s) ready from {1}",
                _features.Count, s_featureRoot);
        }

        /// <summary>
        /// IServiceConnector has no unload contract in this host generation.
        /// This method exists for explicit console shutdown and future hosts.
        /// </summary>
        public void Stop()
        {
            foreach (ITasiaRobustFeature feature in _features.AsEnumerable().Reverse())
            {
                try { feature.Stop(); }
                catch (Exception ex)
                {
                    Log.ErrorFormat("[TASIA ROBUST LOADER]: {0}.Stop failed: {1}", feature.Name, ex);
                }
            }
            _features.Clear();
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
                    Log.WarnFormat("[TASIA ROBUST LOADER]: Feature folder does not exist: {0}", root);
                    return s_featureTypes;
                }

                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                string loaderAssembly = typeof(RobustLoaderConnector).Assembly.GetName().Name + ".dll";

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
                                !typeof(ITasiaRobustFeature).IsAssignableFrom(type))
                                continue;
                            if (type.GetConstructor(Type.EmptyTypes) == null)
                            {
                                Log.WarnFormat("[TASIA ROBUST LOADER]: {0} has no parameterless constructor", type.FullName);
                                continue;
                            }

                            string key = assembly.GetName().Name + ":" + type.FullName;
                            if (seen.Add(key))
                                s_featureTypes.Add(type);
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.ErrorFormat("[TASIA ROBUST LOADER]: Failed to scan {0}: {1}", dll, ex.Message);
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

        private static void RegisterStatusCommand()
        {
            lock (Sync)
            {
                if (s_commandRegistered || MainConsole.Instance == null)
                    return;

                MainConsole.Instance.Commands.AddCommand(
                    "Tasia",
                    false,
                    "tasia robust loader status",
                    "tasia robust loader status",
                    "Lists Robust features loaded through the Tasia Robust loader.",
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
                "Tasia Robust loader: {0} feature(s), path={1}",
                names.Length,
                s_featureRoot ?? "(not configured)"));
            foreach (string name in names)
                MainConsole.Instance?.Output("  " + name);
        }
    }
}
