# TasiaAddons.JoinApi

Standalone `POST /1-join` JSON account registration feature for Robust/GridServer,
loaded by `TasiaAddons.RobustLoader`. It preserves API-key authentication,
localhost-by-default access, per-IP rate limiting, input validation,
duplicate-account rejection and password/inventory/home-region creation through
the host's existing services.

## Install

1. Install `TasiaAddons.RobustLoader.zip` on Robust.
2. Install this package with the installer, or copy
   `TasiaAddons.JoinApi.dll` into:

   ```text
   <robust-bin>/tasia/robust/features/TasiaAddons.JoinApi/
   ```

3. Add the settings from `config-snippet.ini` to `Robust.ini` (or the active grid
   server INI). Replace `change-me` with a strong API key.
4. Restart the grid server.

Do **not** add a direct `[ServiceList]` entry for `JoinApiConnector`. The
`RobustLoader` host owns the single connector registration and creates the
feature. Registering both routes would create two `/1-join` handlers.

The loader registration line uses the short class name:

```ini
[ServiceList]
TasiaRobustLoader = "${Const|PrivatePort}/TasiaAddons.RobustLoader.dll:RobustLoaderConnector"
```

## Uninstall

1. Uninstall this feature ZIP, removing its private feature folder.
2. Remove the managed `[JoinApi]` block if it was added by the installer.
3. Restart the grid server.

Accounts created while the plugin was installed remain in the normal user
account service; no plugin-owned records are left behind.

## Data

No database is created, migrated or modified. All writes go through the
host-configured account, authentication, inventory and grid services.
