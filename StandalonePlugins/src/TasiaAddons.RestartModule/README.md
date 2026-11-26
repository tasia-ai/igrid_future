# TasiaAddons.RestartModule

Standalone region restart scheduling, countdown alerts, viewer dialogs, marker
file and optional HTTP control endpoint.

## Install

1. Extract `TasiaAddons.RestartModule.zip`.
2. Copy `TasiaAddons.RestartModule.dll` into
   `<server-bin>/addins/TasiaAddons.RestartModule/`.
3. Add the settings from `config-snippet.ini` to your region server INI.
4. Restart the region server.

The plugin registers `RestartModule` with `ReplaceableInterface =
typeof(IRestartModule)`. Mono.Addins loads external add-ins after core modules,
so this implementation overrides the upstream restart module without editing or
replacing any core source or DLL.

## Uninstall

1. Remove `<server-bin>/addins/TasiaAddons.RestartModule/`.
2. Remove the managed config block if it was added by the installer.
3. Restart the region server. The upstream restart module becomes active again.

## Data

No database is created, migrated or modified. Restart state is a local marker
file configured by `[RestartModule] MarkerPath`. If you set a marker path, keep
it inside your server data directory.

## Compatibility

- Built with .NET SDK 8.x, `net8.0`.
- No upstream DLLs are shipped. The DLL carries its own Mono.Addins metadata;
  the package contains only the plugin DLL, config snippet and this README.
- Same DLL works on Windows and Linux because it is managed code with no native
  dependencies.
