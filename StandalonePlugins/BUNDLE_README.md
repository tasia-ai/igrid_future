# Tasia standalone plugins — all-in-one net8 bundle

This bundle contains every current standalone plugin package, the cross-platform
install/uninstall/verify tool, SHA-256 checksums, and these instructions.

It is built for **OpenSimulator .NET 8** hosts on **Windows and Linux**.

## Hard safety contract

- No core OpenSim source file, DLL, or shipped binary is modified.
- The tools copy plugin-owned files only.
- The only existing file the tools may edit is the INI file you explicitly pass
  with `--config`. They add a clearly marked block and uninstall removes exactly
  that block.
- If you omit `--config`, no existing file is touched. Apply the matching
  `config-snippet.ini` from the package manually instead.
- No plugin creates, migrates, or modifies an upstream database table. None of
  these plugins needs its own MySQL database. If future plugin-owned storage is
  added, it must be configured in that plugin's own INI as a separate database.

## Contents

```text
README.md                                  this file
SHA256SUMS.txt                             checksums for packages and tools
packages/
  TasiaAddons.RegionLoader.zip              region loader host
  TasiaAddons.RestartModule.zip             region feature
  TasiaAddons.DisplayNameCaps.zip           region feature
  TasiaAddons.ExperienceModule.zip          region feature
  TasiaAddons.RobustLoader.zip              Robust loader host
  TasiaAddons.JoinApi.zip                   Robust feature
  TasiaAddons.ExperienceService.zip         Robust feature
tools/
  plugin_tool.py                           install / uninstall / hash / verify
  install.sh, uninstall.sh, verify-binaries.sh
  install.ps1, uninstall.ps1, verify-binaries.ps1
```

Install a loader once, then install any number of its features. The feature DLLs
are private to the loader and are not copied into core add-in folders.

## Before install

Take a SHA-256 baseline of the original server binaries:

```bash
python3 tools/plugin_tool.py hash \
  --server-bin /path/to/server/bin \
  --output baseline.json
```

On Windows PowerShell:

```powershell
python tools\plugin_tool.py hash `
  --server-bin C:\path\to\server\bin `
  --output baseline.json
```

## Install order — region server

```bash
# 1. Loader
python3 tools/plugin_tool.py install --package packages/TasiaAddons.RegionLoader.zip --server-bin /path/to/server/bin --config /path/to/server/bin/OpenSim.ini

# 2. Region features
python3 tools/plugin_tool.py install --package packages/TasiaAddons.RestartModule.zip --server-bin /path/to/server/bin --config /path/to/server/bin/OpenSim.ini
python3 tools/plugin_tool.py install --package packages/TasiaAddons.DisplayNameCaps.zip --server-bin /path/to/server/bin --config /path/to/server/bin/OpenSim.ini
python3 tools/plugin_tool.py install --package packages/TasiaAddons.ExperienceModule.zip --server-bin /path/to/server/bin --config /path/to/server/bin/OpenSim.ini
```

The loader replaces the compiled-in `IRestartModule`, `IDisplayNameModule` and
`IExperienceModule` registrations through the scene's public interface registry.
Keep the core console commands; they will call the extracted feature.

## Install order — Robust / grid server

```bash
# 1. Loader
python3 tools/plugin_tool.py install --package packages/TasiaAddons.RobustLoader.zip --server-bin /path/to/robust/bin --config /path/to/robust/bin/Robust.ini

# 2. Robust features
python3 tools/plugin_tool.py install --package packages/TasiaAddons.JoinApi.zip --server-bin /path/to/robust/bin --config /path/to/robust/bin/Robust.ini
python3 tools/plugin_tool.py install --package packages/TasiaAddons.ExperienceService.zip --server-bin /path/to/robust/bin --config /path/to/robust/bin/Robust.ini
```

Replace `/path/to/server/bin` and `/path/to/robust/bin` with your real program
home directories. On Windows use `python` and backslash paths.

Then restart the affected server(s).

## Verify after install

```bash
python3 tools/plugin_tool.py verify \
  --server-bin /path/to/server/bin \
  --baseline baseline.json
```

A passing result looks like:

```text
VERIFIED  200 original binaries unchanged
```

The exact count depends on your server tree. Any missing or changed original
`.dll` or `.exe` fails the check.

## Uninstall

Uninstall features first, then the loader. Use the same commands with
`uninstall`, then restart the server:

```bash
# Region features
python3 tools/plugin_tool.py uninstall --package packages/TasiaAddons.RestartModule.zip --server-bin /path/to/server/bin --config /path/to/server/bin/OpenSim.ini
python3 tools/plugin_tool.py uninstall --package packages/TasiaAddons.DisplayNameCaps.zip --server-bin /path/to/server/bin --config /path/to/server/bin/OpenSim.ini
python3 tools/plugin_tool.py uninstall --package packages/TasiaAddons.ExperienceModule.zip --server-bin /path/to/server/bin --config /path/to/server/bin/OpenSim.ini

# Region loader
python3 tools/plugin_tool.py uninstall --package packages/TasiaAddons.RegionLoader.zip --server-bin /path/to/server/bin --config /path/to/server/bin/OpenSim.ini

# Robust features
python3 tools/plugin_tool.py uninstall --package packages/TasiaAddons.JoinApi.zip --server-bin /path/to/robust/bin --config /path/to/robust/bin/Robust.ini
python3 tools/plugin_tool.py uninstall --package packages/TasiaAddons.ExperienceService.zip --server-bin /path/to/robust/bin --config /path/to/robust/bin/Robust.ini

# Robust loader
python3 tools/plugin_tool.py uninstall --package packages/TasiaAddons.RobustLoader.zip --server-bin /path/to/robust/bin --config /path/to/robust/bin/Robust.ini
```

Run `verify` again after uninstall. The upstream module/service becomes active
again when its managed INI block is removed, and no plugin-owned files remain.

## Notes per package

- `RegionLoader`: self-registers through Mono.Addins. Optional `[TasiaRegionLoader]`
  block controls `Enabled` and `FeaturePath`.
- `RestartModule`: replaces `IRestartModule` through RegionLoader. Optional local
  marker file only. Core `region restart ...` console commands keep working.
- `DisplayNameCaps`: set `[ClientStack.LindenCaps] Cap_SetDisplayName = ""` and
  `[TasiaDisplayNames] Enabled = true`. The read-side `GetDisplayNames` CAPS
  handler remains core-owned.
- `ExperienceModule`: set `[Experience] Enabled = false` and
  `[TasiaExperience] Enabled = true`. Provides the full Experience CAPS set and
  the Acquire policy.
- `RobustLoader`: registers once through `[ServiceList]`. Uses the short class
  name `RobustLoaderConnector`.
- `JoinApi`: `POST /1-join`. Set a strong `ApiKey` in `[JoinApi]`.
- `ExperienceService`: set `[TasiaExperienceService] Enabled = true`. Keep the
  existing `[ExperienceService]` / `[DatabaseService]` settings unchanged. No
  database is created or migrated.

Each package contains its own `README.md` and `config-snippet.ini` with exact
settings and removal steps.
