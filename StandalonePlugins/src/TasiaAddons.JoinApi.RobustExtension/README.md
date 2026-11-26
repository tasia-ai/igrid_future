# TasiaAddons.JoinApi.RobustExtension

**Legacy package retained for reference; not included in the all-in-one bundle.**
Use `TasiaAddons.RobustLoader.zip` with `TasiaAddons.JoinApi.zip` instead.

Optional adapter for a Robust grid that already runs the generic Tasia extension
host — the `pluginloader.dll:Tasia` style service connector. It loads the same
`/1-join` connector as `TasiaAddons.JoinApi.zip`, but through `plugin.json` +
`IGridExtension` instead of a direct `[ServiceList]` entry.

Use **one** registration route, not both.

## How the `pluginloader.dll:Tasia` style works

`Server/ServerMain.cs` reads `[ServiceList]` and calls
`ServerUtils.LoadPlugin<IServiceConnector>` with:

1. `(IConfigSource, IHttpServer, configName)`
2. `(IConfigSource, IHttpServer)` as a fallback

The value format is `config@port/assembly.dll:ShortClassName`. The class name is
**short**: `ServerUtils` compares `namespace + "." + className`, so
`Tasia.Extensions.Host.Robust.dll:TasiaExtensionsRobustConnector` resolves
`Tasia.Extensions.Host.Robust.TasiaExtensionsRobustConnector`. A line such as
`Tasia@.../PluginLoader.dll:Tasia` resolves the short class `Tasia` in that
assembly's namespace.

That generic connector reads its own INI section (`configName`, or
`TasiaExtensions` when omitted), then scans
`<bin>/extensions/*/plugin.json`. For each enabled manifest whose `target`
matches `Robust`, it loads `<name>.dll` (or `bin/<name>.dll`), creates the
`entryPoint` type as `IGridExtension`, and calls `Initialize`, `PostInitialise`
and `Start`. Dependencies belong in that folder's `deps/` directory.

## Install with the generic loader

1. Keep the generic Robust extension host registered in `Robust.ini`, for
   example:

   ```ini
   [ServiceList]
   TasiaExtensions = "${Const|PrivatePort}/Tasia.Extensions.Host.Robust.dll:TasiaExtensionsRobustConnector"

   [TasiaExtensions]
   Enabled = true
   ExtensionsPath = "bin/extensions"
   ```

   If your grid uses a local build named `PluginLoader.dll` with class `Tasia`,
   keep that line; the mechanism is identical.

2. Extract this ZIP and install it with `install.ps1` / `install.sh`, or copy the
   contents to:

   ```text
   <server-bin>/extensions/TasiaAddons.JoinApi.RobustExtension/
     plugin.json
     TasiaAddons.JoinApi.RobustExtension.dll
     deps/TasiaAddons.JoinApi.dll
   ```

3. Apply `[JoinApi]` from `config-snippet.ini` to `Robust.ini` and replace
   `change-me` with a strong API key.
4. Restart Robust.

## Uninstall

Remove `<server-bin>/extensions/TasiaAddons.JoinApi.RobustExtension/`, remove
the managed config block, and restart Robust. No other plugin is affected.

## Direct alternative

`TasiaAddons.JoinApi.zip` does **not** need this wrapper or the Tasia SDK. It
registers itself directly:

```ini
[ServiceList]
JoinApi = "${Const|PrivatePort}/TasiaAddons.JoinApi.dll:JoinApiConnector"

[JoinApi]
Enabled = true
ApiKey = change-me
```

Again, use only one of the two routes. No database is created or migrated in
either case; accounts are written through the host's configured services.

## Compatibility

- Built with .NET SDK 8.x, `net8.0`.
- Requires `Tasia.Extensions.SDK.dll` in the Robust program home.
- No upstream DLL is shipped.
- Managed DLL only: works on Windows and Linux.
