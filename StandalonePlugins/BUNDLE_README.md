# Tasia standalone plugins — all-in-one net8 bundle

This bundle contains every standalone plugin package, the cross-platform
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
  TasiaAddons.RestartModule.zip            region add-in
  TasiaAddons.DisplayNameCaps.zip          region add-in
  TasiaAddons.ExperienceBridge.zip         region add-in
  TasiaAddons.JoinApi.zip                  Robust service connector (direct route)
  TasiaAddons.JoinApi.RobustExtension.zip  optional Robust extension-loader route
tools/
  plugin_tool.py                           install / uninstall / hash / verify
  install.sh, uninstall.sh, verify-binaries.sh
  install.ps1, uninstall.ps1, verify-binaries.ps1
```

Use **one** JoinAPI route only: the direct `TasiaAddons.JoinApi.zip`, or the
optional `TasiaAddons.JoinApi.RobustExtension.zip` if your grid already runs the
generic Tasia Robust loader (`pluginloader.dll:Tasia` style). Installing both
registers `/1-join` twice.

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

## Install

Region server packages — copy into the region server `bin` directory:

```bash
python3 tools/plugin_tool.py install --package packages/TasiaAddons.RestartModule.zip --server-bin /path/to/server/bin --config /path/to/server/bin/OpenSim.ini
python3 tools/plugin_tool.py install --package packages/TasiaAddons.DisplayNameCaps.zip --server-bin /path/to/server/bin --config /path/to/server/bin/OpenSim.ini
python3 tools/plugin_tool.py install --package packages/TasiaAddons.ExperienceBridge.zip --server-bin /path/to/server/bin --config /path/to/server/bin/OpenSim.ini
```

Robust, direct JoinAPI route:

```bash
python3 tools/plugin_tool.py install --package packages/TasiaAddons.JoinApi.zip --server-bin /path/to/robust/bin --config /path/to/robust/bin/Robust.ini
```

Robust, generic Tasia loader route — use **instead of** the line above:

```bash
python3 tools/plugin_tool.py install --package packages/TasiaAddons.JoinApi.RobustExtension.zip --server-bin /path/to/robust/bin --config /path/to/robust/bin/Robust.ini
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

Use the same commands with `uninstall`, then restart the server:

```bash
python3 tools/plugin_tool.py uninstall --package packages/TasiaAddons.RestartModule.zip --server-bin /path/to/server/bin --config /path/to/server/bin/OpenSim.ini
python3 tools/plugin_tool.py uninstall --package packages/TasiaAddons.DisplayNameCaps.zip --server-bin /path/to/server/bin --config /path/to/server/bin/OpenSim.ini
python3 tools/plugin_tool.py uninstall --package packages/TasiaAddons.ExperienceBridge.zip --server-bin /path/to/server/bin --config /path/to/server/bin/OpenSim.ini
python3 tools/plugin_tool.py uninstall --package packages/TasiaAddons.JoinApi.zip --server-bin /path/to/robust/bin --config /path/to/robust/bin/Robust.ini
```

For the optional wrapper, uninstall
`packages/TasiaAddons.JoinApi.RobustExtension.zip` instead of the direct JoinAPI
package.

Run `verify` again after uninstall. The upstream module/service becomes active
again and no plugin-owned files remain.

## Notes per package

- `RestartModule`: replaces the upstream restart module through the supported
  `IRestartModule` interface. Optional local marker file only.
- `DisplayNameCaps`: set `[ClientStack.LindenCaps] Cap_SetDisplayName = ""` and
  `[TasiaDisplayNames] Enabled = true`. The read-side `GetDisplayNames` CAPS
  handler remains core-owned.
- `ExperienceBridge`: read-only probe with console command
  `tasia experience status`. Full Experience extraction is not possible without
  upstream changes; see its package README.
- `JoinApi`: `POST /1-join`. Set a strong `ApiKey` in `[JoinApi]`.
- `JoinApi.RobustExtension`: same endpoint through an existing generic Tasia
  Robust extension host. Requires `Tasia.Extensions.SDK.dll` in the Robust
  program home.

Each package contains its own `README.md` and `config-snippet.ini` with exact
settings and removal steps.
