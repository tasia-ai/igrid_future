# TasiaAddons.DisplayNameService

Robust feature that owns Tasia display names in a dedicated MySQL table. It is
loaded by `TasiaAddons.RobustLoader` and registers
`GET|POST /tasia-display-names`.

## Table

The plugin creates only this table with `CREATE TABLE IF NOT EXISTS`:

| Column | Type | Meaning |
|---|---|---|
| `UserUUID` | `CHAR(36)` | User principal UUID, primary key |
| `DisplayName` | `VARCHAR(255)` | Custom display name; empty means use the legacy name |
| `UpdatedAt` | `DATETIME` | UTC time of the last successful set |
| `ExpiresAt` | `DATETIME` | UTC time when this custom name stops being displayed |

Expired rows are ignored by reads. They are not deleted automatically, so the
last change time remains available for cooldown enforcement. `schema.sql` is
included for manual installation; the feature applies the same statement at
startup.

No upstream OpenSim table is created, altered, migrated, read or written by this
plugin. If `ConnectionString` is empty, the service reuses the existing
`[DatabaseService] ConnectionString` only as a database target; it still writes
only to its own table.

## Install

1. Install `TasiaAddons.RobustLoader.zip` on Robust.
2. Install this package with the installer, or copy
   `TasiaAddons.DisplayNameService.dll` into:

   ```text
   <robust-bin>/tasia/robust/features/TasiaAddons.DisplayNameService/
   ```

3. Apply `config-snippet.ini` to `Robust.ini`:
   - `Enabled = true`
   - set a strong `ApiKey`
   - optionally set `ConnectionString`; otherwise `[DatabaseService]` is used
4. Install `TasiaAddons.DisplayNameCaps.zip` on each region server with the same
   `ApiKey` and a `ServiceURI` pointing at this Robust endpoint.
5. Restart Robust, then the region servers.

The API key must match on both sides. It is sent in the `X-Api-Key` header and
is never logged.

## API

`GET /tasia-display-names?ids=<uuid,uuid,...>`

Returns only live, non-expired rows:

```json
{
  "ok": true,
  "names": [
    {
      "id": "...",
      "display_name": "...",
      "updated_at": "2026-11-26T12:00:00.0000000Z",
      "expires_at": "2026-12-03T12:00:00.0000000Z"
    }
  ]
}
```

`POST /tasia-display-names`

```json
{
  "id": "...",
  "display_name": "New Name",
  "expires_at": "2026-12-03T12:00:00.0000000Z"
}
```

An empty `display_name` deletes the row, which makes the viewer fall back to the
legacy name. `expires_at` is optional on POST and defaults to seven days.

## Uninstall

1. Uninstall `TasiaAddons.DisplayNameCaps.zip` from region servers first.
2. Remove `<robust-bin>/tasia/robust/features/TasiaAddons.DisplayNameService/`.
3. Remove the managed `[TasiaDisplayNameService]` config block.
4. Restart Robust.

Uninstall leaves the plugin-owned table and its data in place. Drop
`TasiaDisplayNames` manually only if you no longer want any Tasia display-name
history.
