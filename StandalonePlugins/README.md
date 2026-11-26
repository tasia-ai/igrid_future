# Standalone removable plugins

## Status

Implemented and built with .NET SDK 8.x. Eight feature/host ZIP packages are
produced in `packages/` and included in the all-in-one bundle:

| Package | Host role | Scope |
|---|---|---|
| `TasiaAddons.RegionLoader.zip` | Region add-in (`bin/addins/`) | Mono.Addins host that loads region features and swaps their module interfaces |
| `TasiaAddons.RestartModule.zip` | Region feature (`.../RegionLoader/features/`) | Restart scheduling, countdown, alerts/dialogs and optional HTTP control API |
| `TasiaAddons.DisplayNameCaps.zip` | Region feature (`.../RegionLoader/features/`) | `SetDisplayName` / `GetDisplayNames` CAPS backed by the plugin-owned Robust table |
| `TasiaAddons.ExperienceModule.zip` | Region feature (`.../RegionLoader/features/`) | Full Experience CAPS set, `IExperienceModule`, permissions and Acquire policy |
| `TasiaAddons.RobustLoader.zip` | Robust connector (`bin/`) | `IServiceConnector` host that loads Robust features |
| `TasiaAddons.DisplayNameService.zip` | Robust feature (`bin/tasia/robust/features/`) | Plugin-owned display name table and `/tasia-display-names` API |
| `TasiaAddons.JoinApi.zip` | Robust feature (`bin/tasia/robust/features/`) | `POST /1-join` JSON account registration |
| `TasiaAddons.ExperienceService.zip` | Robust feature (`bin/tasia/robust/features/`) | `/experience` service using the host's existing data provider |

Two legacy packages are still built for reference but are excluded from the
bundle: `TasiaAddons.JoinApi.RobustExtension.zip` and
`TasiaAddons.ExperienceBridge.zip`.

For a single download, `packages/TasiaAddons.Bundle.net8.zip` contains all
eight bundled packages, the install/uninstall/verify tools, checksums, and
step-by-step instructions in `README.md` (copied from `BUNDLE_README.md`).

The DLLs are `net8.0` managed assemblies compiled against a clean server's
binaries with `Private=false`. No upstream DLL is included in any ZIP and no
upstream source file was modified.

## Loader architecture

Core OpenSim files stay untouched. Two small hosts are installed once:

- **RegionLoader** is a normal Mono.Addins region module. It scans its private
  `features/` folder for DLLs implementing `ITasiaRegionFeature` and drives
  their `Initialise`, `AddRegion`, `RegionLoaded`, `RemoveRegion` and `Close`
  lifecycle. It also uses the scene's public `RegisterModuleInterface` API to
  replace compiled-in module registrations such as `IRestartModule`,
  `IDisplayNameModule` and `IExperienceModule`.
- **RobustLoader** is a normal `[ServiceList]` `IServiceConnector`. It scans
  `<bin>/tasia/robust/features/` for DLLs implementing `ITasiaRobustFeature`
  and passes them the live `IConfigSource` and `IHttpServer`.

Feature DLLs are private to their loader. Installing or uninstalling one feature
never touches another feature or any core assembly.

The Robust registration line must use the short class name:

```ini
[ServiceList]
TasiaRobustLoader = "${Const|PrivatePort}/TasiaAddons.RobustLoader.dll:RobustLoaderConnector"
```

`ServerUtils.LoadPlugin` appends the assembly namespace itself, so a fully
qualified class name would not resolve.

## Compatibility contract

- Use only existing extension interfaces and supported service loaders.
- No upstream source changes, no replacement of upstream binaries and no runtime patching.
- Installers copy plugin-owned files only. They never edit core OpenSim source or assemblies.
- The only existing file an installer may edit is the INI passed with `--config`:
  it adds a clearly marked block and uninstall removes exactly that block.
- Each plugin owns only its files under `bin/addins/`, the loader-private feature
  folders, or the single Robust loader DLL in `bin/`.
- Installing or uninstalling one plugin never touches another plugin.
- If a loader requires explicit configuration, the exact settings and removal steps are in the plugin README.
- No plugin creates, migrates or destructively modifies an upstream database table.
- A plugin may create its own dedicated table when its own INI section enables it.

### Data and MySQL

Only the display-name feature pair uses plugin-owned persistence:

- Restart uses an optional local marker file.
- JoinAPI writes only through the host-configured account/authentication/inventory/grid services.
- DisplayNames writes only to `TasiaDisplayNames`, owned by
  `TasiaAddons.DisplayNameService` on Robust. The table contains the user UUID,
  display name, last-change time and expiry time. No upstream `UserAccounts`
  row is written.
- Experience service uses the host's existing `IExperienceData` provider configured in
  `[ExperienceService]` or `[DatabaseService]`.

The display-name table uses the connection string in `[TasiaDisplayNameService]`,
or `[DatabaseService] ConnectionString` as a fallback target. Enabling that
feature is explicit. Any future plugin-owned data must stay in that plugin's own
INI section and table, never in an upstream table.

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

Install loaders before features; uninstall features before loaders. Install
`TasiaAddons.DisplayNameService.zip` on Robust before enabling
`TasiaAddons.DisplayNameCaps.zip` on region servers.

Linux/macOS:

```bash
./install.sh --package packages/TasiaAddons.RegionLoader.zip --server-bin /path/to/server/bin --config /path/to/server/bin/OpenSim.ini
./install.sh --package packages/TasiaAddons.RestartModule.zip --server-bin /path/to/server/bin --config /path/to/server/bin/OpenSim.ini
./uninstall.sh --package packages/TasiaAddons.RestartModule.zip --server-bin /path/to/server/bin --config /path/to/server/bin/OpenSim.ini
```

Windows:

```powershell
.\install.ps1 -Package packages\TasiaAddons.RegionLoader.zip -ServerBin C:\path\to\server\bin -Config C:\path\to\server\bin\OpenSim.ini
.\uninstall.ps1 -Package packages\TasiaAddons.RegionLoader.zip -ServerBin C:\path\to\server\bin -Config C:\path\to\server\bin\OpenSim.ini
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
