/*
 * TasiaAddons.ExperienceBridge
 *
 * Read-only, independently removable Experience capability probe.
 *
 * This plugin does not copy, replace, patch, or migrate any upstream Experience
 * implementation. Full Experience extraction is not possible through supported
 * OpenSimulator extension points because the CAPS handlers, service contract,
 * scene events and LSL APIs are compiled into core assemblies. This plugin only
 * reports what the clean host actually provides, using public interfaces.
 */

using System.Reflection;
using log4net;
using Mono.Addins;
using Nini.Config;
using OpenSim;
using OpenSim.Framework;
using OpenSim.Framework.Console;
using OpenSim.Region.Framework.Interfaces;
using OpenSim.Region.Framework.Scenes;

[assembly: Addin("TasiaAddons.ExperienceBridge", "1.0.0")]
[assembly: AddinDescription("Standalone read-only Experience capability probe for OpenSimulator")]
[assembly: AddinDependency("OpenSim.Region.Framework", OpenSim.VersionInfo.VersionNumber)]

namespace TasiaAddons.ExperienceBridge
{
    [Extension(Path = "/OpenSim/Startup", NodeName = "Plugin", Id = "TasiaExperienceBridge")]
    public sealed class ExperienceBridgePlugin : IApplicationPlugin
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(ExperienceBridgePlugin));
        private bool m_enabled;

        public string Name => "TasiaExperienceBridge";
        public string Version => "1.0.0";

        public void Initialise()
        {
        }

        public void Initialise(OpenSimBase openSim)
        {
            IConfig config = openSim?.ConfigSource?.Source?.Configs?["TasiaExperience"];
            if (config == null || !config.GetBoolean("Enabled", false))
            {
                Log.Info("[TASIA EXPERIENCE]: Disabled. Add [TasiaExperience] Enabled=true to enable the status probe.");
                return;
            }

            ICommandConsole console = MainConsole.Instance;
            if (console == null)
            {
                Log.Warn("[TASIA EXPERIENCE]: No console available; status command was not registered.");
                return;
            }

            console.Commands.AddCommand(
                "Tasia Experience",
                false,
                "tasia experience status",
                "tasia experience status",
                "Reports native Experience module and LSL API availability.",
                HandleStatusCommand);

            m_enabled = true;
            Log.Info("[TASIA EXPERIENCE]: Status command registered as 'tasia experience status'.");
        }

        public void PostInitialise()
        {
        }

        public void Dispose()
        {
        }

        private void HandleStatusCommand(string module, string[] args)
        {
            if (!m_enabled)
            {
                Output("Tasia Experience probe is disabled.");
                return;
            }

            var scenes = SceneManager.Instance?.Scenes ?? new List<Scene>();
            int withModule = scenes.Count(scene => scene.RequestModuleInterface<IExperienceModule>() != null);
            bool nativeApi = HasNativeExperienceLslApi();

            Output($"Tasia Experience status: regions={scenes.Count}, experienceModules={withModule}, nativeLslApi={nativeApi}");
            foreach (Scene scene in scenes)
            {
                bool present = scene.RequestModuleInterface<IExperienceModule>() != null;
                Output($"  {scene.RegionInfo?.RegionName ?? scene.RegionInfo?.RegionID.ToString() ?? "unknown"}: IExperienceModule={present}");
            }

            if (!nativeApi)
                Output("  NOTE: full Experience extraction requires upstream LSL/CAPS/service hooks and is not provided by this plugin.");
        }

        private static bool HasNativeExperienceLslApi()
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(t => t != null).ToArray()!; }
                catch { continue; }

                foreach (Type type in types)
                {
                    if (!type.Name.Contains("LSL", StringComparison.OrdinalIgnoreCase) &&
                        !type.Name.Contains("Experience", StringComparison.OrdinalIgnoreCase))
                        continue;

                    MethodInfo[] methods;
                    try
                    {
                        methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
                    }
                    catch { continue; }

                    if (methods.Any(m => m.Name.IndexOf("Experience", StringComparison.OrdinalIgnoreCase) >= 0))
                        return true;
                }
            }

            return false;
        }

        private static void Output(string message)
        {
            ICommandConsole console = MainConsole.Instance;
            if (console != null)
                console.Output(message);
            else
                Log.Info(message);
        }
    }
}
