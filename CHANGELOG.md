# Changelog

## 0.9.34
A display update. Update the server and every player together. Buildings from 0.9.32 load as they are; nothing about how items are stored has changed.

- **A full building shows every kind of item it holds.** Until now a full shed could leave a third of them out, even while places on its shelves stood empty.
- **Pigeonholes.** When a building is too full for its usual racks, some plain shelves become cabinets with twelve small places a metre, each with a different kind of item in it. Small goods go in there, like beside like. Weapons, tools and other big things stay on the racks and shelves, or stand there as a small crate with their picture.
- A building that is not that full keeps the look it had.
- Every kind gets one item on display before any kind gets a second one. So in a full shed a kind may show one piece where it showed two or three.
- In a shed, stored wood lies on the beams under the roof, close to the ridge, above your head.
- The line "N kinds inside are not on display" stays, for a building that still cannot show everything.
- No setting was added or changed.
- Known limits: when a building fills up, some of its racks move at the next re-sort. Just after new goods come in, the line about kinds not on display can show until the next re-sort. In a full shed the pigeonhole cabinets stand beside the door, so from the doorway it can look emptier than it is. Some dark items are hard to tell apart in a pigeonhole; point at one to read its name. The limits of 0.9.32 stay, except the first.

## 0.9.32
A display update. Update the server and every player together. Buildings from 0.9.24 load as they are; nothing about how items are stored has changed. After the update a building is laid out afresh once.

- **Weapons and tools hang the right way up,** the same way everywhere: axes, maces, hammers, picks, spears, polearms and staffs head up; swords, knives and daggers by the hilt, point down; crossbows level; paired axes evenly crossed.
- **Like goes with like.** Each kind of goods gets one cabinet, 1 to 4 metres wide as needed, instead of several small ones. A cabinet that outgrows its place grows where it stands or moves as a whole. On the shared shelves hats stand with hats, fish with fish, food with food.
- **Cabinets side by side look like one piece of furniture:** the same height and depth along a wall, closed ends, a back, one top board, and a cupboard door where a place is empty.
- **A building keeps its layout.** Walking away and coming back, or storing a batch of new things, no longer rearranges the room.
- Goods on stumps and round stands rest on top of them, about the middle. Short ammunition no longer hangs in the air.
- Goods stand under the outside roof only when there is no room inside, and the outside has cabinets only where goods stand.
- Taking goods out tidies the building at the next re-sort: empty racks go, and what stood outside comes in.
- An item whose model cannot be drawn is shown as a small crate with its picture instead of a flat magenta shape.
- Turning `[Display] Section units` off shows the older display at once.
- No setting was added or changed.
- Known limits: a very full building cannot show every kind; what is not shown is still in the list. After you rejoin, a building may be laid out differently with the same goods, and two players can see the same goods in different places. A long tool lying flat on a wall can sit a little off its two arms. Closed cupboard doors can show on free places after a sort.

## 0.9.24
Update the server and every player together. Buildings from 0.9.23 load as they are; nothing about how items are stored has changed.

- **With SeneaL UI: no more stutter at a full building.** Its chest preview (the grid of item pictures under the hover text) is no longer drawn for the storage buildings. With a full warehouse the game stuttered while you looked at the building or had its window open. The hover text stays, and all other chests keep their preview.
- New setting `[Compatibility] SeneaL UI chest preview on storage buildings` (off; each player's own): on brings the preview back, for those with a small building.
- Known limits: after changing the setting, look away from the building and back. The fix is made for SeneaL UI 1.2.10; with a version that differs there, the log has one warning and the preview is drawn as before.

## 0.9.23
Update the server and every player together. Buildings from 0.9.4 load as they are; nothing about how items are stored has changed.

- **Fixed: Ctrl-click could lose the item.** Ctrl-click on a stack in your bag with a building window open now stores the stack or does nothing. When Ctrl is let go a moment before the click, the stack is stored all the same; the price is that a plain click within 0.3 seconds after Ctrl is let go stores the stack too. When a stack is kept, the window's bottom line says why.
- **With SeneaL UI:** the building window steps aside while the split box or the "Delete the item?" box is up, and comes back after it.
- While the window is open and the contents change (another player, another mod), the window reads them again.
- **Goods are shown at the size they have.** Weapons, tools, shields, helmets, belts and trinkets are drawn as large as when worn, on racks and walls that fit them. Gems, coins, rings, brooches and pendants are small. A served dish is 20 cm across at most.
- **New furniture:** open helmet stands, a felt ring tray, gem trays, an idol cabinet, a great wall rack for long and broad weapons, trophy boards that stand clear of stone walls.
- Goods rest on their shelves, and goods of a kind stand together. Other mods' goods are sorted by the words of their names.
- The middle racks of a building appear only when the walls are full; until then the middle of the room is open floor.
- New server setting `Re-sort minutes` (default 5, 0 = never): how often at most the furniture is re-arranged. It replaces each player's own `Restructure seconds`.
- New server setting `Unsorted goods`: where goods that came in since the last re-sort are shown: `Shelves` (default), `Table`, `FloorPile` or `OpenCrate`.
- The name under the crosshair no longer reads through a chest of drawers or a back board.
- Known limits (only how things are shown): goods not yet sorted may lie differently for two players until the next re-sort; raw food and vegetables keep their sizes (up to 28 cm on a shelf); a weapon that would stand more than 57 cm out from the wall is shown as a crate with its picture.

## 0.9.4
Update the server and every player together. Nothing about how items are stored has changed, and buildings from 0.9.3 load as they are.

- **Protection against losing stored items.** A game that has not finished loading a building's contents, or that could load only part of them, can no longer write that building. Until now such a game could save an empty or shortened list over the real one, for example when another mod stored items into a building the moment you arrived. A refused store or take changes nothing: the items stay where they were, and you see "Nothing was stored or taken" with the reason.
- **A building is read-only for a game that is missing some of its items.** If your mod set lacks items that are kept in a building, you can look but not change it, so those stacks cannot be dropped by a save from your game.
- **The server keeps a copy when a building suddenly empties.** When a building loses most of its stacks in one step that the server did not make itself, the server logs a warning and keeps the contents from just before as a held copy, which the normal rotation of backup copies never removes. `sstruct_backups` lists held copies and `sstruct_restore` puts one back. Settings under `[Backups]`.
- **Optional check of item types at join** (`[Guards] Item set check`, a server setting). The server compares each joining player's list of item types with its own. A player whose game lacks types the server has sees the storage buildings as read-only and is told which types are missing; nobody is kicked.
- **A full building re-reads much faster for everyone near it.** The game used to announce "contents changed" once for every stack while re-reading a building; now it is told once, at the end. A change that did not touch the items (a door swing, someone opening or closing the building) no longer rebuilds every stack. Settings for your own game under `[Performance]`, with `Log reloads` for measuring.
- **Shown contents: furniture by kind of goods.** The racks are divided into sections and furnished with units that suit what is stored: dressers and peg racks for clothing and armour, weapon stands, scroll racks, tubs and trays for small things, crates with picture cards, bar racks and pallets for metal, a larder and meat rail for food, barrels, jars and more. Each has its own switch under `[Display]`; `Section units` and `Store units` turn the whole arrangement off.
- **Lanterns inside the buildings**, lit while you are near. Drawn on your own game only; no fuel. `[Display] Interior lights`.
- Glowing items shown on the shelves are toned down (`[Display] Emission cap`, `Brightness cap`).
- The page now says where to report a bug.

## 0.9.3
The server and every player need 0.9.3 together; a player on 0.9.0 is refused at the door. Nothing about how items are stored has changed.

- **Look at a stored item to see what it is.** Point your crosshair at an item shown inside a storage building and its name and stored count appear above the crosshair ("Corewood x 50"). Turn it off with `[Display] Item names`.
- **Trophies hang on the gables.** Inside at the back, and outside above the door on the storehouse and warehouse, one per kind while there is room.
- **Lumber lies in the rafters.** Wood is laid in bundles across tie beams under the roof, more bundles the more you store.
- **Produce hangs from hooks.** Vegetables, grain and seeds hang from pegs under the beams in the storehouse and warehouse.
- **Cabinets and weapon racks.** Kinds of item get furniture that suits them instead of plain shelves, and weapons stand on racks.
- Each of these can be turned off by itself in the `[Display]` settings. Whatever has no room stays on its shelf, and no count is ever hidden.

## 0.9.0
The server and every player need 0.9.0 together; a player on 0.8.4 is refused at the door.

- **Stored items are shown inside the buildings.** Each kind of item gets a place on shelves, in timber cribs, bins, basket crates or on hide rails, planned from what the building holds. Bulk goods can also sit under a lean-to on the outside of the side walls. A fuller building packs tighter. The display is drawn on your own game only and can be turned off with `[Display] Show contents`.
- Long items such as logs and metal bars lie along their shelf instead of across it.
- **Storage window: more detail.** New columns for quality, durability, a main stat (damage, armour, block or food values), weight and rarity (when an enchantment mod provides one). Click a column header to sort by it, click again to reverse. Hover over a row to see the item's full tooltip.
- **Recycle from the storage window** when SeneaL Recycle is installed: an `Rcy` button on a row shows what will be destroyed and what comes back, and asks you to confirm every time. The materials go into the same building. SeneaL Recycle's own rules decide what can be recycled and what it yields, including the crafting station it needs nearby. Turn it off with `[Recycling] Recycle from the storage window`.
- The deposit buttons leave alone the extra inventory slots added by inventory mods.

## 0.8.4
- First public release: storage shed, storehouse and warehouse, each one walk-in building with a single storage window, upgrades, server-side backup copies and an admin panel.
