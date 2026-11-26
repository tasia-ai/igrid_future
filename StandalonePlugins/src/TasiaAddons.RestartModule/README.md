# TasiaAddons.RestartModule

Standalone region restart scheduling, countdown alerts, viewer dialogs, marker
file and optional HTTP control endpoint. Loaded by `TasiaAddons.RegionLoader`.

## Install

1. Install `TasiaAddons.RegionLoader.zip` on the region server.
2. Install this package with the installer, or copy
   `TasiaAddons.RestartModule.dll` into:

   ```text
   <server-bin>/addins/TasiaAddons.RegionLoader/features/TasiaAddons.RestartModule/
   ```

3. Add the settings from `config-snippet.ini` to your region server INI.
4. Restart the region server.

The loader replaces the compiled-in `IRestartModule` registration with this
implementation through the scene's public `RegisterModuleInterface` API. The
core `region restart bluebox|notice|abort` console commands remain registered
and call this feature, so no duplicate command delegates are added.

## Uninstall

1. Remove `<server-bin>/addins/TasiaAddons.RegionLoader/features/TasiaAddons.RestartModule/`.
2. Remove the managed config block if it was added by the installer.
3. Restart the region server. The upstream restart module becomes active again.

## Data

No database is created, migrated or modified. Restart state is a local marker
file configured by `[RestartModule] MarkerPath`. If you set a marker path, keep
it inside your server data directory.

## Compatibility

- Built with .NET SDK 8.x, `net8.0`.
- No upstream DLLs are shipped. The package contains only the plugin DLL, config
  snippet and this README.
- Same DLL works on Windows and Linux because it is managed code with no native
  dependencies.
