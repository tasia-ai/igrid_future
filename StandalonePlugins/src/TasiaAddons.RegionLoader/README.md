# TasiaAddons.RegionLoader

Region-side loader host. Install this once, then install any region feature ZIP
without touching core OpenSim files.

## What it does

- Registers itself as a normal Mono.Addins region module.
- Reads `[TasiaRegionLoader]` from `OpenSim.ini`.
- Scans its private `features/` folder for DLLs implementing
  `ITasiaRegionFeature`.
- Calls `Initialise`, `AddRegion`, `RegionLoaded`, `RemoveRegion` and `Close`
  on each discovered feature.
- Replaces any compiled-in module interface (`IRestartModule`,
  `IDisplayNameModule`, `IExperienceModule`, etc.) with the loader-driven
  feature through the scene's public `RegisterModuleInterface` API, so existing
  core console commands and scene call sites reach the extracted feature.
- Isolates feature errors so one broken feature cannot stop the loader.

Default layout after install:

```text
<server-bin>/addins/TasiaAddons.RegionLoader/
  TasiaAddons.RegionLoader.dll
  config-snippet.ini
  README.md
  features/
    TasiaAddons.RestartModule/TasiaAddons.RestartModule.dll
    TasiaAddons.DisplayNameCaps/TasiaAddons.DisplayNameCaps.dll
    TasiaAddons.ExperienceModule/TasiaAddons.ExperienceModule.dll
```

## Install

```bash
python3 tools/plugin_tool.py install \
  --package packages/TasiaAddons.RegionLoader.zip \
  --server-bin /path/to/server/bin \
  --config /path/to/server/bin/OpenSim.ini
```

No config is required: the loader is enabled by default and uses the private
`features/` folder. The installer adds only the managed
`[TasiaRegionLoader]` block when `--config` is supplied.

## Console

```text
tasia region loader status
```

## Uninstall

Uninstall features first, then:

```bash
python3 tools/plugin_tool.py uninstall \
  --package packages/TasiaAddons.RegionLoader.zip \
  --server-bin /path/to/server/bin \
  --config /path/to/server/bin/OpenSim.ini
```

Only loader-owned files and its marked INI block are removed. No core source,
assembly, or database is changed.

## Compatibility

- Built with .NET SDK 8.x, `net8.0`.
- Windows and Linux.
- No upstream DLL is included in the package.
