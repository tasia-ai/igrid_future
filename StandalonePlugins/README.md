# Standalone removable plugins

## Status

Implemented and built with .NET SDK 8.x. Four feature ZIP packages plus one
optional Robust-loader adapter are produced in `packages/`:

| Package | Host role | Scope |
|---|---|---|
| `TasiaAddons.RestartModule.zip` | Region add-in (`bin/addins/`) | Restart scheduling, countdown, alerts/dialogs and optional HTTP control API |
| `TasiaAddons.DisplayNameCaps.zip` | Region add-in (`bin/addins/`) | `SetDisplayName` CAPS handler, authorization, cooldown and viewer notifications |
| `TasiaAddons.JoinApi.zip` | Grid service connector (`bin/`) | `POST /1-join` JSON account registration, direct `[ServiceList]` route |
| `TasiaAddons.ExperienceBridge.zip` | Region add-in (`bin/addins/`) | Read-only Experience capability probe and console status command |
| `TasiaAddons.JoinApi.RobustExtension.zip` | Optional Robust extension (`bin/extensions/`) | Same JoinAPI through an existing generic Tasia Robust loader |

For a single download, `packages/TasiaAddons.Bundle.net8.zip` contains all of
the above packages, the install/uninstall/verify tools, checksums, and
step-by-step instructions in `BUNDLE_README.md`.

The DLLs are `net8.0` managed assemblies compiled against a clean server's
binaries with `Private=false`. No upstream DLL is included in any ZIP and no
upstream source file was modified.

## Compatibility contract

- Use only existing extension interfaces and supported service loaders.
- No upstream source changes, no replacement of upstream binaries and no runtime patching.
- Installers copy plugin-owned files only. They never edit core OpenSim source or assemblies.
- The only existing file an installer may edit is the INI passed with `--config`:
  it adds a clearly marked block and uninstall removes exactly that block.
- Each plugin owns only its files under `bin/addins/<name>/`, `bin/extensions/<name>/`,
  or the direct JoinApi DLL in `bin/`.
- Installing or uninstalling one plugin never touches another plugin.
- If a loader requires explicit configuration, the exact settings and removal steps are in the plugin README.
- No plugin creates, migrates or destructively modifies an upstream database table.

### Data and MySQL

By default none of these plugins needs its own database:

- Restart uses an optional local marker file.
- JoinAPI writes only through the host-configured account/authentication/inventory/grid services.
- DisplayNames uses the existing user-account data and `IUserManagement`.
- ExperienceBridge is read-only.

If a future plugin needs persistent plugin-owned data, it must use a separate
database configured in that plugin's own INI section (for example
`ConnectionString` under `[TasiaDisplayNames]`). It must not write to upstream
tables and must not run destructive migrations on them.

### Loader generations

These packages are built for the .NET 8 / Mono.Addins host family: region and
startup plugins self-register through Mono.Addins assembly metadata. JoinAPI is
loaded by the supported `[ServiceList]` connector loader; the class after the
colon must be the short class name (`JoinApiConnector`), because `ServerUtils`
appends the assembly namespace itself.

A grid that already runs the generic Tasia Robust extension host
(`pluginloader.dll:Tasia` / `bin/extensions/*/plugin.json`) can instead install
`TasiaAddons.JoinApi.RobustExtension.zip`. That connector reads
`[TasiaExtensions]`, scans `bin/extensions/*/plugin.json`, filters
`ExtensionTarget.Robust`, loads `<name>.dll` with `deps/`, and drives the
`IGridExtension` lifecycle. Use either that route or the direct `[ServiceList]`
route, never both. A host generation with a different plugin registry needs an
equivalent registration shim built for that host; this contract does not allow
binary patching.

Full Experience extraction is not possible with these hooks because the CAPS
handlers, service contract, scene events and LSL APIs are compiled into core.
`TasiaAddons.ExperienceBridge` reports that gap instead of pretending to replace it.

## Build

Set `OPENSIM_BIN` to a clean .NET 8 OpenSimulator server `bin` directory, then
run the SDK 8 build and packer:

```bash
cd StandalonePlugins
export OPENSIM_BIN=/path/to/clean/server/bin
export DOTNET=/usr/local/share/dotnet/dotnet   # optional if dotnet is on PATH
./package.sh
```

On Windows PowerShell:

```powershell
cd StandalonePlugins
$env:OPENSIM_BIN = 'C:\path\to\clean\server\bin'
.\package.ps1
```

`StandalonePlugins/global.json` pins SDK 8.0.420 so the repository root's .NET 10
pin does not affect these packages.

## Install and uninstall

Linux/macOS:

```bash
./install.sh --package packages/TasiaAddons.RestartModule.zip --server-bin /path/to/server/bin --config /path/to/server/bin/OpenSim.ini
./uninstall.sh --package packages/TasiaAddons.RestartModule.zip --server-bin /path/to/server/bin --config /path/to/server/bin/OpenSim.ini
```

Windows:

```powershell
.\install.ps1 -Package packages\TasiaAddons.RestartModule.zip -ServerBin C:\path\to\server\bin -Config C:\path\to\server\bin\OpenSim.ini
.\uninstall.ps1 -Package packages\TasiaAddons.RestartModule.zip -ServerBin C:\path\to\server\bin -Config C:\path\to\server\bin\OpenSim.ini
```

`--config` is optional. When supplied, the tool adds or removes a clearly
marked managed INI block. Without it, apply the matching `config-snippet.ini`
manually as described in the plugin README.

## SHA-256 verification

```bash
./verify-binaries.sh hash --server-bin /path/to/server/bin --output /tmp/baseline.json
# install, exercise, uninstall
./verify-binaries.sh verify --server-bin /path/to/server/bin --baseline /tmp/baseline.json
```

The baseline covers every original `.dll` and `.exe` in the server tree. Plugin
files are ignored, and any changed or missing original binary fails the check.

## Validation performed here

- `dotnet build Tasia.Plugins.sln -c Release` with SDK 8.0.420: 0 warnings, 0 errors.
- Each ZIP contains only plugin-owned files; no OpenSim DLL is packaged.
- Full runtime install/behavior/removal testing is intentionally left to the
  target device as requested.

Detailed per-plugin notes are in `src/<plugin>/README.md`.
