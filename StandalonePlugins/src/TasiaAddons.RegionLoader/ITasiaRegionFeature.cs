using Nini.Config;
using OpenSim.Region.Framework.Scenes;

namespace TasiaAddons.RegionLoader
{
    /// <summary>
    /// Contract implemented by region feature DLLs discovered by
    /// <see cref="RegionLoaderModule"/>. Features are loaded from the loader's
    /// private features folder; they are never copied into or patched into core.
    /// </summary>
    public interface ITasiaRegionFeature
    {
        string Name { get; }

        void Initialise(IConfigSource config);

        void AddRegion(Scene scene);

        void RegionLoaded(Scene scene);

        void RemoveRegion(Scene scene);

        void Close();
    }
}
