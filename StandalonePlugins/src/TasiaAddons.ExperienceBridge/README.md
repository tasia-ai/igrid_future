# TasiaAddons.ExperienceBridge

**Legacy package retained for reference; not included in the all-in-one bundle.**
Use `TasiaAddons.ExperienceModule.zip` and `TasiaAddons.ExperienceService.zip`
with the dedicated loaders for the full Experience feature.

Independently removable, read-only Experience capability probe. It adds the
console command:

```text
tasia experience status
```

The command reports, per region, whether the clean host provides
`IExperienceModule` and whether a native Experience LSL API is loaded.

## Why this is not a full extraction

Experience is compiled through several core layers: CAPS handlers,
`IExperienceService`, service connectors, database providers/migrations, scene
events and script APIs. OpenSimulator exposes no supported public extension
point that allows an external addon to replace all of those layers. Copying or
patching core assemblies would violate the compatibility contract, so this
package does not pretend to do that. No Experience data is copied, migrated or
modified.

Unsupported without upstream changes:

- external replacement of `GetExperiences`, `UpdateExperience`,
  `AgentExperiences`, `RegionExperiences` and related CAPS handlers;
- external replacement of `IExperienceModule` consumed by `Scene` and script
  engines;
- removal of core Experience tables or permissions while keeping native LSL
  behaviour;
- plugin-owned Experience storage without a new upstream service interface.

## Install

1. Extract `TasiaAddons.ExperienceBridge.zip`.
2. Copy `TasiaAddons.ExperienceBridge.dll` into
   `<server-bin>/addins/TasiaAddons.ExperienceBridge/`.
3. Add `[TasiaExperience] Enabled = true` to the region server INI.
4. Restart the region server and run `tasia experience status`.

## Uninstall

1. Remove `<server-bin>/addins/TasiaAddons.ExperienceBridge/`.
2. Remove the managed config block.
3. Restart the region server.

## Data

No database is created or modified. If a future version needs storage, it must
be a separate database configured in this plugin's own INI.

## Compatibility

- Built with .NET SDK 8.x, `net8.0`.
- No upstream DLLs are shipped.
- Managed DLL only: works on Windows and Linux.
