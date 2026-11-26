# TasiaAddons.DisplayNameCaps

Standalone `SetDisplayName` and `GetDisplayNames` CAPS handlers, loaded by
`TasiaAddons.RegionLoader`. Display names are stored only in the plugin-owned
table owned by `TasiaAddons.DisplayNameService` on Robust. This module never
calls the core `SetDisplayName` service and never writes the upstream
`UserAccounts` table.

## Install

1. Install `TasiaAddons.RobustLoader.zip` and `TasiaAddons.DisplayNameService.zip`
   on Robust, with the same `ApiKey` used below.
2. Install `TasiaAddons.RegionLoader.zip` on the region server.
3. Install this package with the installer, or copy
   `TasiaAddons.DisplayNameCaps.dll` into:

   ```text
   <server-bin>/addins/TasiaAddons.RegionLoader/features/TasiaAddons.DisplayNameCaps/
   ```

4. Apply `config-snippet.ini`:
   - set upstream `[ClientStack.LindenCaps] Cap_SetDisplayName = ""` to disable
     the core write handler;
   - set `[TasiaDisplayNames] Enabled = true`;
   - set `ServiceURI` to the Robust `/tasia-display-names` endpoint;
   - set `ApiKey` to the same value as the Robust service.
5. Restart Robust, then the region server.

The loader replaces `IDisplayNameModule`. This module also overrides the core
`GetDisplayNames` CAPS handler so viewer lookups use the plugin-owned table.
Enable the feature only when the Robust service is reachable; otherwise it stays
disabled rather than falling back to core storage.

## Expiry

`ExpireDays` controls how long a custom name remains visible. On each set, the
region sends a UTC `expires_at` to Robust. The service ignores expired rows on
reads but keeps them for cooldown history. When a name expires, viewers see the
legacy first/last name again.

`CooldownDays` is enforced from `UpdatedAt` in the plugin table, so it survives
server restarts.

## Uninstall

1. Remove `<server-bin>/addins/TasiaAddons.RegionLoader/features/TasiaAddons.DisplayNameCaps/`.
2. Remove the managed config block.
3. Restore upstream `[ClientStack.LindenCaps] Cap_SetDisplayName = localhost`.
4. Restart the region server. Existing rows in the plugin-owned table are
   untouched.

## Data and limitations

- No upstream table is created, migrated, modified or written.
- The plugin-owned table lives in the database configured for
  `TasiaAddons.DisplayNameService`.
- LSL `llGetDisplayName` uses this module through `IDisplayNameModule`.
- Avatar picker/search paths that read `IUserManagement` directly remain
  core-owned; they show the legacy name unless the host is separately configured
  to consult the plugin service.
- Future plugin-owned storage must stay in the plugin's own INI section and
  table, never in an upstream table.
