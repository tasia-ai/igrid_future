# TasiaAddons.RobustLoader

Robust-side loader host. Install this once, then install any Robust feature ZIP
without touching core OpenSim files.

## What it does

- Registers itself through the supported `[ServiceList]` mechanism as an
  `IServiceConnector`.
- Reads `[TasiaRobustLoader]` from `Robust.ini`.
- Scans `<bin>/tasia/robust/features/` for DLLs implementing
  `ITasiaRobustFeature`.
- Passes the live `IConfigSource` and `IHttpServer` to each feature.
- Isolates feature errors so one broken feature cannot stop the loader.

Default layout after install:

```text
<server-bin>/
  TasiaAddons.RobustLoader.dll
  tasia/robust/features/
    TasiaAddons.JoinApi/TasiaAddons.JoinApi.dll
    TasiaAddons.ExperienceService/TasiaAddons.ExperienceService.dll
```

The JoinAPI feature registers `POST /1-join` through this loader and keeps its
config in `[JoinApi]`. The ExperienceService feature registers `/experience` and
uses the existing `[ExperienceService]` / `[DatabaseService]` settings.

## Install

```bash
python3 tools/plugin_tool.py install \
  --package packages/TasiaAddons.RobustLoader.zip \
  --server-bin /path/to/robust/bin \
  --config /path/to/robust/bin/Robust.ini
```

The registration line uses the short class name:

```ini
[ServiceList]
TasiaRobustLoader = "${Const|PrivatePort}/TasiaAddons.RobustLoader.dll:RobustLoaderConnector"
```

`ServerUtils.LoadPlugin` appends the assembly namespace itself, so a fully
qualified class name would not resolve.

## Console

```text
tasia robust loader status
```

## Uninstall

Uninstall Robust features first, then:

```bash
python3 tools/plugin_tool.py uninstall \
  --package packages/TasiaAddons.RobustLoader.zip \
  --server-bin /path/to/robust/bin \
  --config /path/to/robust/bin/Robust.ini
```

Only loader-owned files and its marked INI block are removed. No core source,
assembly, or database is changed.

## Compatibility

- Built with .NET SDK 8.x, `net8.0`.
- Windows and Linux.
- No upstream DLL is included in the package.
