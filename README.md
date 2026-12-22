# Storage Structures

Three buildings you build with the hammer and walk into, each one a single big storage container with its own window:
no more rows of chests. Built from the game's own timber, log, stone and iron parts, so they look like they belong.

![Storage shed, storehouse and warehouse](https://raw.githubusercontent.com/Wldc4rd/StorageStructures/main/screenshots/three-buildings.png)

## The three buildings

| Building | Size (W x H x D) | Stacks | Upgrade |
| --- | --- | --- | --- |
| Storage shed | 4 x 3 x 4 m, timber | 120 | to 240 |
| Storehouse | 6 x 4 x 8 m, log frame on a stone footing | 600 | to 1,200 |
| Warehouse | 10 x 6 x 12 m, stone walls with iron bands | 2,400 | – |

Each has a pitched roof and a working door on the front (press E to open and close it); you can walk in, drop things
inside and pick them up again. The capacity of each tier is a server setting.

## How to build one

1. Craft a hammer and stand near a workbench.
2. Open the build menu, Furniture tab: Storage shed, Storehouse, Warehouse. Each shows its own picture (from 0.8.4).

   ![The three buildings in the build menu](https://raw.githubusercontent.com/Wldc4rd/StorageStructures/main/screenshots/build-menu.png)

3. Default costs: shed 120 Wood + 20 Stone; storehouse 180 Wood, 80 Core wood, 60 Stone, 30 Iron; warehouse 240 Wood,
   120 Core wood, 100 Stone, 60 Iron, 30 Black metal. Server admins can change these.
4. Look at any wall and press E to open the storage window.

## The storage window

- Search box, sort by type, amount or name; items grouped by kind with totals, expandable to single stacks.
- Take 1 / 5 / a number / the whole stack; Ctrl+click a row to take its stack.
- Deposit: +1, everything of the kinds already stored, everything except your hotbar, equipped and pinned items, or the
  stack you are holding. Pins are per player.
- Capacity bar and an Upgrade button (shed and storehouse): pay the upgrade cost from your inventory first, then from
  the building; needs a forge in range. Upgrades never shrink.
- Admins see an extra Admin button: a list of the server's backup copies of that building, Restore, and Empty into
  crates outside the door.

## Safety of your items

- A building that holds anything cannot be taken down ("Empty the building before taking it down") and cannot be
  destroyed: damage stops at 1% health. An empty building breaks normally. Server setting to change this.
- Items are stored in the game's own container format inside the world save. If the mod is removed from a dedicated
  server the buildings stay in the save (invisible) and come back with their contents when the mod returns. On a LISTEN
  server (a player hosting from their own game) without the mod the game deletes them, as it does any unknown object:
  do not host a modded world without the mod.
- The server writes a backup copy of each building's contents (last 5 copies) under
  `BepInEx/config/StorageStructures/backups/`; admin commands `sstruct_backups`, `sstruct_restore`, `sstruct_spill`
  and `sstruct_evacuate` list, restore, or turn a copy into vanilla crates.
- From 0.9.4: a game that has not finished loading a building, or could load only part of its contents (its mod set lacks
  some of the items), cannot write that building. A refused store or take changes nothing and says "Nothing was stored
  or taken" with the reason. This also covers other mods that store into a building for you.
- From 0.9.4: when a building suddenly loses most of its stacks and the server did not do it itself, the server logs a
  warning and keeps the contents from just before as a held copy (`held` folder beside the copies), never rotated away.

## Installation: server AND every player

Both the dedicated server and every player who joins need this mod, plus BepInEx and Jotunn. Keep everyone on the same
version: update the server and the players together. A player without it, or with an incompatible version, is refused
at the door with Jotunn's "Mod version mismatch" screen.
Mod manager (Gale, r2modman, Thunderstore Mod Manager): install it on the profile the server and the players use.
By hand: `StorageStructures.dll` into `BepInEx/plugins/`.

## Configuration

`BepInEx/config/storage.structures.cfg`. Most settings are server-synced and admin-only (the server's value wins on every
client):
- `[Tiers]` stacks per tier; `[Sizes]` build cost per building; `[Upgrades]` upgrade cost and station per tier;
- `[Toughness]` health per building and whether a full building can be destroyed;
- `[Backups]` on/off, folder, copies per building, seconds between copies, the drop guard and its held copies (server
  only);
- `[Guards] Item set check`: at join, compare each player's item types with the server's; a player missing types the
  server has sees the storage buildings as read-only and is told which. Nobody is kicked;
- `[Display]` what is shown inside the buildings and how (your own game only; every look has its own switch);
- `[Performance]` re-read settings for your own game, and `Log reloads` for measuring;
- `[Window] Close distance` and `[Compatibility]` (client only);
- `[Dev]` test-world commands and the headless self-test, both off by default.

## Known limits

- The storage window is this mod's own; the vanilla chest grid is not shown for these buildings.
- A building open on one player's screen is "in use" for everyone else, as a vanilla chest is.
- A very full warehouse (2,400 stacks) is resent whole to nearby players whenever it changes, about 36-86 KB; the
  game's per-item load cost grows with the stack count. Fine on a LAN, still being measured in play.
- Crates from the admin "Empty" command are laid on flat ground in front of the door; on a slope they may sit in or
  above the ground.
- Dev commands (`sstruct_fill`, `sstruct_stat`, `sstruct_upgrade`) are cheat commands: they need `devcommands`
  and, on a dedicated server, a mod such as Server Devcommands on both sides.
- Works alongside SeneaL UI (its chest panel is hidden for these buildings).

## Found a bug?

Please open an issue: https://github.com/Wldc4rd/StorageStructures/issues

It helps most to include the mod version, the Valheim version, whether it happened on a dedicated server or in single
player, and the file `BepInEx/LogOutput.log`. The issue form asks for each. Ideas and requests are welcome there too.

## Source

The source of the published version is in `src/`, with its tests in `tests/`. See `BUILDING.md`.

## Credits

- Built on [Jötunn](https://valheim-modding.github.io/Jotunn/) and BepInEx.
- Item name lists and item tags in the shown-contents index follow Storehouse by Joost Liebregts
  (https://github.com/joostliebregts/valheim-storehouse, MIT licence, (c) 2026 Joost Liebregts). No Storehouse models,
  textures or layouts are included.
- No game files are included; the buildings are assembled at run time from the game's own building parts.

## Licence

MIT. See `LICENSE` and `THIRD-PARTY.md` in the package.
