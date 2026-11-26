# TasiaAddons.ExperienceService

Robust-side Experience service extracted from the custom I-Grid host and driven
by `TasiaAddons.RobustLoader`. It hosts the `/experience` endpoint and uses the
host's configured `IExperienceData` provider.

## Install order

1. Install `TasiaAddons.RobustLoader.zip`.
2. Install this package on Robust.
3. Install `TasiaAddons.ExperienceModule.zip` on each region server.
4. Restart Robust and the region servers.

## Configuration

```ini
[TasiaExperienceService]
Enabled = true
```

Keep the existing host sections unchanged:

```ini
[ExperienceService]
StorageProvider = "...existing provider..."
; ConnectionString is optional when [DatabaseService] already has it.
ExperienceServerURI = "${Const|BaseURL}:${Const|PrivatePort}"
```

The feature instantiates the upstream-compatible `ExperienceService` directly,
so `LocalServiceModule` is not required. It registers the same
`ExperienceServerPostHandler` and honors `ServiceAuth.Create(config,
"ExperienceService")`.

## Database

No database is created or migrated by this package. It uses the existing
`IExperienceData` provider configured in `[ExperienceService]` or
`[DatabaseService]`.

## Uninstall

Uninstall this feature ZIP and restart Robust. Remove
`[TasiaExperienceService]` if the managed INI block was used. No core service
connector is modified.
