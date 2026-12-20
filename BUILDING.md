# Building from source

`main` is the source of the version published on Thunderstore. Work in progress lives on other branches.

## What you need

- .NET SDK 8 or newer (the tests target .NET 10).
- A folder `refs/` next to `src/`, holding assemblies you copy from your own installation. They are not in this repository
  and must not be added to it:
  - from `valheim_Data/Managed/` of the game or the dedicated server: `assembly_valheim.dll`, `assembly_utils.dll`,
    `assembly_guiutils.dll`, `SoftReferenceableAssets.dll`, `Splatform.dll`, `PlayFab*.dll`, `Unity.InputSystem.dll`,
    `Unity.TextMeshPro.dll` and the `UnityEngine*.dll` files;
  - from BepInEx: `BepInEx.dll`, `0Harmony.dll`;
  - Jötunn: `Jotunn.dll` (2.30.3 at the time of writing).

## Build and test

```
dotnet build src/StorageStructures.csproj -c Release
dotnet run --project tests/IndexTests.csproj
```

The mod is `src/bin/Release/netstandard2.1/StorageStructures.dll`. The tests print one `PASS` or `FAIL` line each and end
with `ALL PASS`; they cover the pure logic under `src/Logic` and do not start the game.

`tools/sstruct-backup-read` prints one of the mod's backup files (`.sstruct`) as text.

## About the comments

The code comments are a working log: they say why each rule exists and which version introduced it. "The author" in them
is the person who runs the server the mod was written for. Much of the code was written with AI assistance; the package
carries Thunderstore's category for that.
