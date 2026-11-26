/*
 * Loader entry point for the extracted Experience service.
 *
 * The service itself is the upstream-compatible ExperienceService implementation
 * compiled into this plugin assembly. It is instantiated by RobustLoader and
 * exposed through the same /experience stream handler, backed by the host's
 * configured IExperienceData provider. No core file is changed.
 */

using log4net;
using Nini.Config;
using OpenSim.Framework.ServiceAuth;
using OpenSim.Framework.Servers.HttpServer;
using OpenSim.Services.Interfaces;
using TasiaAddons.RobustLoader;

namespace TasiaAddons.ExperienceService
{
    public sealed class ExperienceServiceFeature : ITasiaRobustFeature
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(ExperienceServiceFeature));
        private IExperienceService _service;

        public string Name => "TasiaExperienceService";

        public void Initialize(IConfigSource config, IHttpServer server, string configName)
        {
            IConfig section = config?.Configs?["TasiaExperienceService"];
            if (section == null || !section.GetBoolean("Enabled", false))
            {
                Log.Info("[TASIA EXPERIENCE SERVICE]: Disabled. Add [TasiaExperienceService] Enabled=true.");
                return;
            }

            if (config.Configs["ExperienceService"] == null)
                throw new System.InvalidOperationException("Missing [ExperienceService] section required by the Experience service.");

            _service = new ExperienceService(config);
            IServiceAuth auth = ServiceAuth.Create(config, "ExperienceService");
            server.AddStreamHandler(new ExperienceServerPostHandler(_service, auth));

            Log.Info("[TASIA EXPERIENCE SERVICE]: /experience registered through RobustLoader.");
        }

        public void Stop()
        {
            // IServiceConnector has no unload contract in this host generation.
            // Removing the feature DLL plus a Robust restart removes the handler.
            _service = null;
        }
    }
}
