# TasiaAddons.JoinApi

Standalone `POST /1-join` JSON account registration connector for
Robust/GridServer. It preserves API-key authentication, localhost-by-default
access, per-IP rate limiting, input validation, duplicate-account rejection and
password/inventory/home-region creation through the host's existing services.

## Install

1. Extract `TasiaAddons.JoinApi.zip`.
2. Copy `TasiaAddons.JoinApi.dll` into the server program home (the same
   directory as `OpenSim.Server.dll` / `Robust.dll`).
3. Add the settings from `config-snippet.ini` to `Robust.ini` (or the active grid
   server INI). Replace `change-me` with a strong API key.
4. Restart the grid server.

The connector is loaded by the supported `[ServiceList]` mechanism. The DLL
prefix must be the numeric private port; URL prefixes are not supported by the
OpenSim connector loader. The class after the colon is the **short** class name:
`ServerUtils.LoadPlugin<IServiceConnector>` compares
`namespace + "." + className`, so use `JoinApiConnector`, not the fully
qualified `TasiaAddons.JoinApi.JoinApiConnector`.

If your grid already runs the generic Tasia Robust extension host
(`pluginloader.dll:Tasia` / `bin/extensions/*/plugin.json`), use the separate
`TasiaAddons.JoinApi.RobustExtension.zip` instead. Do not register both routes;
that would create two `/1-join` handlers.

## Uninstall

1. Remove the `JoinApi` line from `[ServiceList]`.
2. Remove the `[JoinApi]` section.
3. Delete `TasiaAddons.JoinApi.dll`.
4. Restart the grid server.

Accounts created while the plugin was installed remain in the normal user
account service; no plugin-owned records are left behind.

## Data

No plugin database, table or migration is created. The connector uses only the
host-configured `IUserAccountService`, `IAuthenticationService`,
`IInventoryService`, `IGridUserService` and `IGridService`. If you later add
plugin-owned storage, point it at a separate database configured in this
plugin's own INI; never write to upstream tables directly.

## Compatibility

- Built with .NET SDK 8.x, `net8.0`.
- No upstream DLLs are shipped.
- Managed DLL only: works on Windows and Linux.
