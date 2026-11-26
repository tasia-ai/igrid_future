using Nini.Config;
using OpenSim.Framework.Servers.HttpServer;
using Tasia.Extensions.SDK;
using TasiaAddons.JoinApi;

namespace TasiaAddons.JoinApi.RobustExtension
{
    /// <summary>
    /// Optional adapter for grids that already run the generic Tasia Robust
    /// extension host (the "PluginLoader.dll:Tasia" style service connector).
    ///
    /// The direct JoinApi.zip route is still preferred: it registers the
    /// IServiceConnector itself via [ServiceList] and has no SDK dependency.
    /// This wrapper only exists for hosts that already scan bin/extensions/*/plugin.json.
    /// </summary>
    public sealed class JoinApiRobustExtension : IGridExtension
    {
        private IExtensionContext _context;
        private JoinApiConnector _connector;

        public string Name => "TasiaAddons.JoinApi.RobustExtension";
        public string Version => "1.0.0";

        public void Initialize(IExtensionContext context)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
        }

        public void PostInitialise()
        {
        }

        public void Start()
        {
            if (_connector != null || _context == null)
                return;

            IConfigSource config = _context.GetService<IConfigSource>();
            IHttpServer server = _context.GetService<IHttpServer>();

            if (config == null || server == null)
            {
                _context.Logger.Error(
                    "[JOINAPI]: Robust extension context does not expose IConfigSource and IHttpServer. " +
                    "The connector was not registered.");
                return;
            }

            _connector = new JoinApiConnector(config, server, "JoinApi");
            _context.Logger.Info("[JOINAPI]: Registered /1-join through the Robust extension host.");
        }

        public void Stop()
        {
            // IServiceConnector has no unload contract in this host generation.
            // Robust restart is required to remove the HTTP handler.
            _connector = null;
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
