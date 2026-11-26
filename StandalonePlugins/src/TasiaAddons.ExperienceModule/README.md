# TasiaAddons.ExperienceModule

Full Experience region module extracted from the custom I-Grid host and driven
by `TasiaAddons.RegionLoader`. It registers `IExperienceModule`, the Experience
CAPS set, permission handling, Acquire policy and scene hooks.

## Install order

1. Install `TasiaAddons.RegionLoader.zip`.
2. Install `TasiaAddons.ExperienceService.zip` on Robust.
3. Install this package on the region server.
4. Restart both servers.

## Configuration

```ini
[Experience]
Enabled = false

[TasiaExperience]
Enabled = true
ExperienceCreators = EstateManagersAndRegionOwners
```

The core `[Experience]` module must be disabled. The loader-driven module uses
the same `[TasiaExperience]` section and registers the same CAPS names.

Region-to-service connection keeps the existing configuration, for example:

```ini
[ExperienceService]
ExperienceServerURI = "${Const|BaseURL}:${Const|PrivatePort}"
```

## Included behavior

- All standard Experience CAPS handlers.
- `AgentExperiences` GET and POST, including viewer Acquire support.
- Permission grant/block/forget and parcel revocation hooks.
- `ExperienceCreators` policy: `EstateManagersAndRegionOwners`, `Anyone`,
  `AdminsOnly`.
- Existing LSL Experience functions continue to work because they resolve
  `IExperienceModule` from the scene.

No core source, DLL, database schema, or migration is changed by this package.
The service uses the host's already configured Experience data provider.

## Uninstall

Uninstall this feature ZIP, then restore `[Experience] Enabled = true` if the
core module should be active again. Restart the region server.
