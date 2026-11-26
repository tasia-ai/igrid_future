using Nini.Config;
using OpenSim.Framework.Servers.HttpServer;

namespace TasiaAddons.RobustLoader
{
    /// <summary>
    /// Contract implemented by Robust feature DLLs discovered by
    /// <see cref="RobustLoaderConnector"/>. Features receive the live config
    /// source and HTTP server, so they can register handlers or load services
    /// without any core edit.
    /// </summary>
    public interface ITasiaRobustFeature
    {
        string Name { get; }

        void Initialize(IConfigSource config, IHttpServer server, string configName);

        void Stop();
    }
}
