# TasiaAddons.DisplayNameCaps

Standalone `SetDisplayName` CAPS handler, loaded by `TasiaAddons.RegionLoader`.
It preserves local-grid-user authorization, cooldown enforcement, viewer
`DisplayNameUpdate` / `SetDisplayNameReply` events, reset support and persistence
through the existing `IUserManagement` / user-account services.

## Install

1. Install `TasiaAddons.RegionLoader.zip` on the region server.
2. Install this package with the installer, or copy
   `TasiaAddons.DisplayNameCaps.dll` into:

   ```text
   <server-bin>/addins/TasiaAddons.RegionLoader/features/TasiaAddons.DisplayNameCaps/
   ```

3. Apply `config-snippet.ini`:
   - set upstream `[ClientStack.LindenCaps] Cap_SetDisplayName = ""` to disable
     the core handler;
   - set `[TasiaDisplayNames] Enabled = true` to enable this plugin.
4. Restart the region server.

The loader replaces the `IDisplayNameModule` registration with this feature.
Both handlers must never be active at the same time, or the viewer CAPS table
can receive two `SetDisplayName` registrations. The plugin is inert unless its
own section explicitly enables it.

## Uninstall

1. Remove `<server-bin>/addins/TasiaAddons.RegionLoader/features/TasiaAddons.DisplayNameCaps/`.
2. Remove the managed config block.
3. Restore upstream `[ClientStack.LindenCaps] Cap_SetDisplayName = localhost`.
4. Restart the region server. Existing display names are untouched.

## Data and limitations

- No database is created, migrated or modified. Names remain in the host's
  existing user-account data, so cross-region visibility and cache behaviour
  are unchanged.
- Upstream owns the `GetDisplayNames` CAPS handler. That read path is
  deliberately not copied into this plugin.
- If a future version needs plugin-owned storage, it must use a separate
  database configured in `[TasiaDisplayNames]`, never an upstream table.
