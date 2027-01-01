// step 2a. Ties one DisplayIndex to each warehouse Container without touching its storage: a second Container.Awake postfix
// subscribes to Inventory.m_onChanged (raised by every add, remove, move and by Container.Load when another player's change arrives,
// Inventory.Changed, game code) and only marks the index dirty. The index is rebuilt lazily, the first time it is asked for after a
// change, so a burst of moves costs one rebuild. Headless servers never ask, so they never build one.
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using HarmonyLib;

namespace StorageStructures.Display
{
    public sealed class WarehouseIndex
    {
        readonly Inventory inventory;
        bool dirty = true;
        readonly IndexRefresh refresh;
        public DisplayIndex Index => refresh.Index;
        public int SameContentReads => refresh.Skipped;

        internal WarehouseIndex(Inventory inv) { inventory = inv; refresh = new IndexRefresh(new DisplayIndex(DisplayConfig.Table)); }

        internal void MarkDirty() => dirty = true;
        public bool Dirty => dirty || refresh.TableMoved;

        static readonly System.Func<ItemDrop.ItemData, StackFacts> Facts = it => it?.m_shared == null ? default(StackFacts) : new StackFacts
        {
            Prefab = it.m_dropPrefab ? it.m_dropPrefab.name : null, Token = it.m_shared.m_name, Stack = it.m_stack,
            Quality = it.m_quality, Variant = it.m_variant, MaxStack = it.m_shared.m_maxStackSize,
        };
        static readonly System.Func<ItemDrop.ItemData, ItemFacts> Full = it => it?.m_shared != null ? GameFacts.From(it) : null;

        // The current index. perf-r1: after a change mark, the stacks are compared EXACTLY with the ones the index was built from
        // (ContentsCheck); the index is rebuilt (and its Revision moves) only when they differ or the admin's section table moved.
        // A reload that brought back the same stacks (door, in-use flag, health: all rewrite the same ZDO) costs one O(n) compare.
        public DisplayIndex Current()
        {
            if (!Dirty) return Index;
            refresh.Refresh(inventory.GetAllItems(), Facts, Full);
            dirty = false;
            return Index;
        }
    }

    public static class IndexBinding
    {
        static readonly ConditionalWeakTable<Container, WarehouseIndex> bound = new ConditionalWeakTable<Container, WarehouseIndex>();

        public static WarehouseIndex For(Container c)
        {
            if (!Warehouse.Is(c)) return null;
            return bound.TryGetValue(c, out var w) ? w : Bind(c);
        }

        static WarehouseIndex Bind(Container c)
        {
            var inv = c.GetInventory();
            if (inv == null) return null;
            var w = new WarehouseIndex(inv);
            inv.m_onChanged += w.MarkDirty;
            bound.Add(c, w);
            return w;
        }

        // The player left the world (logout, disconnect, quit: the game's ZNet object goes and its instance is null): no remembered layout outlives it.
        [HarmonyPatch(typeof(ZNet), "OnDestroy")]
        static class ForgetOnLeave
        {
            static void Postfix() => ShelfPresenter.Kept.Clear();
        }

        [HarmonyPatch(typeof(Container), "Awake")]
        static class BindOnAwake
        {
            [HarmonyPriority(Priority.Low)]
            static void Postfix(Container __instance)
            {
                if (!Warehouse.Is(__instance) || __instance.GetInventory() == null) return;
                For(__instance);
                // 0.9.0: the client-only presenter of shown contents (ShelfPresenter). Never on a headless server; a placement ghost
                // has no valid ZNetView and is skipped (its Container never loads items). A failure there is one ERROR line and that
                // building's presenter only; storage is untouched.
                var nview = __instance.GetComponent<ZNetView>();
                if (!ShownRules.MayAttach(Jotunn.Managers.GUIManager.IsHeadless(), ShownPart.Ok, nview && nview.IsValid())) return;
                try { ShelfPresenter.Attach(__instance); }
                catch (System.Exception e) { Plugin.Log.LogError($"Shown contents: could not attach to {__instance.m_name} ({e.GetType().Name}: {e.Message}); storage is unaffected."); }
            }
        }
    }

    // [Display sections] in the plugin's config: one line per section id, its match rule. Admin-only and synced from the server
    // (Jotunn IsAdminOnly), so every client groups the same way. A changed value re-maps live; the next index read rebuilds.
    public static class DisplayConfig
    {
        public static readonly SectionTable Table = SectionTable.Default();
        public static ConfigEntry<bool> Show;
        public static ConfigEntry<bool> Cabinets;       // cabinets r2: client-side, like Show contents; off = the plan without cabinets
        public static ConfigEntry<bool> ItemNames;      // wow-r1 step 2: the stored kind's name and count under the crosshair (client only)
        public static ConfigEntry<bool> Trophies;       // wow-r1 step 3: trophies on the gable walls (client only; needs Cabinets on)
        public static ConfigEntry<bool> Rafters;        // wow-r1 step 4: wood bundles on tie beams under the roof (client only; needs Cabinets on)
        public static ConfigEntry<bool> Hooks;          // wow-r1 step 5: produce and seeds hung from hooks under the ties (client only; needs Cabinets on)
        public static ConfigEntry<bool> Crates;         // real-r1 step 2: berries, mushrooms, eggs, seeds in open produce crates (client only; needs Cabinets on)
        public static ConfigEntry<bool> Bunches;        // real-r1 step 2: hooks hang bunches of onions, carrots, flax... only (client only; needs Cabinets and Produce on hooks on)
        public static ConfigEntry<bool> Trays;          // real-r1: coins, gold and gems in low open trays instead of a bunker heap (client only; needs Cabinets on)
        public static ConfigEntry<bool> BunchCrates;    // real-r2 step 4: bunch kinds' bulk (barley, carrots, flax beyond the one hung bunch) heaped in produce crates, not larder rows
        public static ConfigEntry<bool> CrateCards;     // real-r3 step 2: a picture card (the kind's inventory icon) on each boxed crate's front
        public static ConfigEntry<bool> SizeCap;        // real-r2 step 2: drawn-size cap per place and the small crate for many kinds sharing one big model (client only)
        public static ConfigEntry<bool> JewelTrays;     // real-r4 step 2: gem-like kinds of any section (modded jewels, uncut gems, crystals) in the trays
        public static ConfigEntry<bool> SheetCrates;    // real-r4 step 3: a big sheet-like kind held in many shelf places is kept in small crates (one card each)
        public static ConfigEntry<bool> LidSamples;     // real-r4 step 4: no lid sample where the bay's crates share one model (the card tells the kind)
        public static ConfigEntry<bool> ScrollRacks;    // combined containers: scrolls, maps and hall-room tokens rolled in pigeonhole racks, many kinds to a rack
        public static ConfigEntry<bool> ArmourPegs;     // combined containers: armour, helmets and capes hung in a row on peg racks, three kinds a level
        public static ConfigEntry<bool> Tubs;           // family shelves: seeds, berries, creature parts and cores heaped in small tubs, four kinds a level
        public static ConfigEntry<bool> TrinketTrays;   // family shelves: trinkets, rings, belts, keys and gems laid in shallow trays, four kinds a level
        public static ConfigEntry<bool> BottleCrates;   // family shelves: meads and potions standing in divided crates, four kinds a level
        public static ConfigEntry<bool> FoodVessels;    // family shelves: cooked food on boards, meat, sausages and fish hung from a rail, the pantry in tubs
        public static ConfigEntry<bool> ArrowTubs;      // family shelves: arrows and bolts standing in quiver tubs, four kinds a level
        public static ConfigEntry<bool> BarPiles;       // combined containers: bars, ingots and alloys (modded ones too) in piles, two kinds a level
        public static ConfigEntry<bool> FoldedGarments; // armour pegs: chest, legs and shoulder pieces whose drop model is a placeholder lie folded on a plank under the pegs
        public static ConfigEntry<float> EmissionCap;   // shown copies' glow: 0 = none, 1 = as the game has it; set through a property block, no material copied
        public static ConfigEntry<float> BrightnessCap; // shown copies' albedo brightness (main colour x texture average) held to this; 1 = off
        public static ConfigEntry<bool> WeaponsStood;   // weapon racks: long weapons stand leaning in the corner, blades and bows hang from the board, shields lean on edge
        public static ConfigEntry<bool> SectionUnits;   // section units: the racks divided into 1 m x 1 m sections, modular units of whole sections packed from the stock, the rest generic shelves
        public static ConfigEntry<bool> StoreUnits;      // round 12: section units for the other mod's stores (ember cabinet, apothecary, cooper's row ...)
        public static ConfigEntry<StorageStructures.Logic.UnsortedMode> Unsorted;   // server-synced: where goods that came in since the last re-sort are shown
        public static ConfigEntry<int> ResortMinutes;   // server-synced: the section units are re-sorted at most once in so many minutes of world time (0 = never)
        public static ConfigEntry<bool> IrregularCrates; // the small crates sit a little off centre and a little turned (seeded, the same on every client)
        public static ConfigEntry<bool> Lights;         // real-r1 step 4: a few warm lanterns inside (client-side lights; no fuel, nothing networked)
        public static ConfigEntry<float> Distance;
        public static ConfigEntry<int> MaxShown;        // 0.9.0 round 1 key, kept so a round-1 config file keeps its line; round 2 no longer reads it
        public static ConfigEntry<int> ModelsPerSlot;   // 0.9.0 round 2 (the author 3.1): 1..4 models per occupied cell, by fullness above 1

        public static void Bind(ConfigFile config)
        {
            var synced = new ConfigurationManagerAttributes { IsAdminOnly = true };
            foreach (var s in Table.Sections)
            {
                var section = s;
                var entry = config.Bind("Display sections", section.Id, section.Rule, new ConfigDescription(
                    $"{section.Title}: which items this section shows. Terms joined by commas: type:<ItemType>, skill:<SkillType>, "
                    + "ammo:<ammo type>, tag:<ore|bar|fuel|meat|mead|meal|produce|modded>, token:<$item_name>, a prefab name with * wildcards, "
                    + "or all; a leading ! excludes. First matching section wins, in this order. Display only: storage is never affected.",
                    null, synced));
                Table.SetRule(section.Id, entry.Value);
                entry.SettingChanged += (_, __) => Table.SetRule(section.Id, entry.Value);
            }
            // Client-side, per player: drawing on/off and how far (the drawing itself is a later step).
            Show = config.Bind("Display", "Show contents", true, "Draw the stored item models in the warehouse (client only).");
            Distance = config.Bind("Display", "Contents distance", 35f, new ConfigDescription(
                "Draw contents only within this many metres of the camera (client only).", new AcceptableValueRange<float>(5f, 150f)));
            MaxShown = config.Bind("Display", "Max shown", 300, new ConfigDescription(
                "0.9.0 round 1 setting, no longer used: round 2 shows everything, bounded only by the building's tier slots x Models per slot.",
                new AcceptableValueRange<int>(0, 2000)));
            ModelsPerSlot = config.Bind("Display", "Models per slot", 1, new ConfigDescription(
                "0.9.0 round 2: item models drawn per occupied storage cell (client only). 1 = one model per cell; 2-4 = between 1 and this many by how full the cell is.",
                new AcceptableValueRange<int>(1, 4)));
            Cabinets = config.Bind("Display", "Cabinets", true,
                "Show stored items in cabinet-style units (racks, bins, cribs) instead of plain shelves where one fits. Drawn on your own game only.");
            Trophies = config.Bind("Display", "Trophies on gables", true,
                "Hang stored trophies on the gable walls (inside at the back, outside above the door) instead of a shelf, one per kind while the gable has room. Your own game only; needs Cabinets on.");
            Rafters = config.Bind("Display", "Lumber in rafters", true,
                "Lay stored wood as bundles across tie beams under the roof, more bundles for more wood, instead of a crib. Your own game only; needs Cabinets on.");
            Hooks = config.Bind("Display", "Produce on hooks", true,
                "Hang stored vegetables, grain and seeds from hooks under the roof beams, one hook per kind while there is room (storehouse and warehouse; the shed keeps its baskets). Your own game only; needs Cabinets on.");
            Crates = config.Bind("Display", "Produce crates", true,
                "Keep berries, mushrooms, eggs, seeds and other small produce heaped in open crates on the shelves (never hung, never one big copy). Your own game only; needs Cabinets on.");
            Bunches = config.Bind("Display", "Bunches on hooks", true,
                "Hooks hang bunches of several onions, carrots, turnips, flax or barley close together at natural size; nothing else hangs. Off = one copy of any produce or seed kind per hook, as 0.9.3. Your own game only; needs Produce on hooks on.");
            Trays = config.Bind("Display", "Gem trays", true,
                "Keep coins, gold and gems heaped in low open trays on the shelves instead of a stone bunker. Your own game only; needs Cabinets on.");
            BunchCrates = config.Bind("Display", "Produce bulk in crates", true,
                "Keep the bulk of carrots, turnips, onions, barley and flax (everything beyond the one bunch hung per kind) heaped in open produce crates instead of standing in larder rows. Off = larder rows as before. Your own game only; needs Produce crates on.");
            SizeCap = config.Bind("Display", "Size cap", true,
                "Draw each stored item copy no larger than a part of its shelf cell (about a third of a shelf), so the shelf shows around it; and when several kinds share one big model, keep each in a small crate with one sample on the lid. Off = round 1's drawing (a copy fills its cell). Your own game only; the counts and labels are unchanged.");
            CrateCards = config.Bind("Display", "Crate cards", true,
                "Put a small picture card (the item's own inventory icon) on the front of each small crate that holds one of many look-alike kinds, so you can tell them apart without the label. Off = plain crates as before. Your own game only; needs Size cap on.");
            JewelTrays = config.Bind("Display", "Jewels in trays", true,
                "Keep gem-like items of any kind (modded jewels, uncut gems, crystals) as a few small copies in the low trays with the coins and gems, instead of one copy on its own shelf place. Off = as 0.9.7. Your own game only; needs Gem trays on.");
            SheetCrates = config.Bind("Display", "Sheets in crates", true,
                "When a big, flat, paper-like item (a scroll, a sheet) fills several shelf places, keep it in small crates with its picture card on the front instead of one large sheet lying on each shelf place. Off = as 0.9.7. Your own game only; needs Size cap on.");
            LidSamples = config.Bind("Display", "Lid samples only when different", true,
                "Leave the sample off a small crate's lid when other crates beside it would show the very same model (their picture cards already say what is inside); a crate whose item has its own model keeps its sample. Off = a sample on every crate, as 0.9.7. Your own game only; needs Crate cards on.");
            ScrollRacks = config.Bind("Display", "Scroll racks", true,
                "Keep scrolls, maps, deeds and similar papers rolled in pigeonhole racks, many kinds to one rack (one kind to a hole, its picture tag above it), instead of one small crate per stack. Off = as 0.9.9. Your own game only; needs Cabinets on.");
            ArmourPegs = config.Bind("Display", "Armour pegs", true,
                "Hang stored armour, helmets and capes in a row from peg racks, three kinds a level, instead of one piece (or one small crate) per shelf place. Off = as 0.9.9. Your own game only; needs Cabinets on.");
            BarPiles = config.Bind("Display", "Bar piles", true,
                "Keep metal bars, ingots and alloys (other mods' too) as piles of a few bars, two kinds a level on a bar rack, instead of one small crate per stack. Off = as 0.9.9. Your own game only; needs Cabinets on.");
            EmissionCap = config.Bind("Display", "Emission cap", StorageStructures.Logic.EmissionCap.Default, new ConfigDescription(
                "How much of its own glow a displayed item copy keeps (glowing bars, cores, crystals): 0 = no glow, 1 = as bright as the game draws it, 0.25 = a quarter. Your own game only; the items themselves are unchanged.",
                new AcceptableValueRange<float>(0f, 1f)));
            BrightnessCap = config.Bind("Display", "Brightness cap", StorageStructures.Logic.BrightCap.Default, new ConfigDescription(
                "How bright a displayed item copy's own surface may be: the copy's main colour is scaled down when its strongest channel times the average brightness of its texture is over this value, so a near-white bar or crystal sits in the room's light instead of shining under the game's bloom. 1 = off (as the game draws it). Glow that comes from emission is the Emission cap's; the room's lamps are untouched. Your own game only; the items themselves are unchanged.",
                new AcceptableValueRange<float>(0f, 1f)));
            FoldedGarments = config.Bind("Display", "Folded garments", true,
                "Show chest, legs and cape pieces on the armour pegs as a folded bundle of cloth on a plank, tinted like the garment, instead of the game's dark drop bundle hung from the pole (helmets and pieces with their own model still hang). Off = as 0.9.12. Your own game only; needs Armour pegs on.");
            WeaponsStood = config.Bind("Display", "Weapons stood and hung", true,
                "On the weapon racks, stand spears, polearms and staffs leaning in the corner, hang swords, axes, maces and knives by the head and bows by the limb, and lean shields on edge overlapping, instead of laying each weapon flat on a rail. Off = as 0.9.12. Your own game only; needs Cabinets on.");
            Tubs = config.Bind("Display", "Tubs", true,
                "Keep many small kinds of seeds, berries, creature parts and cores heaped in small wooden tubs, four kinds to a shelf level, instead of one or two loose copies a shelf place. Off = as 0.9.10. Your own game only; needs Cabinets on.");
            TrinketTrays = config.Bind("Display", "Trinket trays", true,
                "Lay trinkets, rings, belts, keys and gems in shallow trays, four kinds to a shelf level, instead of one or two loose copies a shelf place. Off = as 0.9.10. Your own game only; needs Cabinets on.");
            BottleCrates = config.Bind("Display", "Bottle crates", true,
                "Stand meads and potions in rows in divided crates, four kinds to a shelf level, when that needs fewer shelves than the mead rack. Off = as 0.9.10. Your own game only; needs Cabinets on.");
            FoodVessels = config.Bind("Display", "Food vessels", true,
                "Keep food as a household does, four kinds to a shelf level: cooked food on boards, meat, sausages and fish hung from a rail, flour and spices in tubs, when that needs fewer shelves than the larder. Off = as 0.9.11. Your own game only; needs Cabinets on.");
            ArrowTubs = config.Bind("Display", "Arrow tubs", true,
                "Stand arrows and bolts upright in quiver tubs, four kinds to a shelf level, instead of loose on a shelf. Off = as 0.9.11. Your own game only; needs Cabinets on.");
            SectionUnits = config.Bind("Display", "Section units", true,
                "Divide each rack face into 1 m x 1 m sections and furnish them with modular storage units of whole sections (a dresser two wide for garments, a metal rack two tall for bars, a shield and weapon stand on the floor, scroll racks, tub stacks, a larder and meat rail, timber cribs and ore bins), as many as the stock needs; what is left is generic shelving. Off = one unit type per full-height bay, as 0.9.14. Your own game only; needs Cabinets on.");
            StoreUnits = config.Bind("Display", "Store units", true,
                "With Section units on: furnish the sections with a unit for each kind of store (an ember cabinet of cubbies, apothecary shelves of jars and crocks, a cooper's row of barrels, an ossuary bin, a coal and stone bunker, smith's drawers, a cloth rack, a brewer's cabinet, a pantry dresser, fletcher's barrels, bolt and bomb crates, a trophy board, a treasure coffer, a jeweller's casket, an armour cabinet, a metal pallet, a tool wall) instead of plain shelves for those goods. Off = as 0.9.15. Your own game only.");
            ResortMinutes = config.Bind("Display", "Re-sort minutes", StorageStructures.Logic.ResortClock.DefaultMinutes, new ConfigDescription(
                "How often at most the units inside a storage building are re-arranged so that goods of a kind stand together, in minutes. It happens only when something new is waiting for its place or the units have become scattered. Until then new goods wait where 'Unsorted goods' says and nothing else moves. 0 = never while you are near: new goods stay on the plain shelves. Decided by the server for everyone; only how things are shown, never what is stored.",
                new AcceptableValueRange<int>(0, StorageStructures.Logic.ResortClock.MaxMinutes), synced));
            Unsorted = config.Bind("Display", "Unsorted goods", StorageStructures.Logic.UnsortedMode.Shelves, new ConfigDescription(
                "Where goods that came in since the last re-sort are shown until the next one. Shelves: on the plain shelves. Table: lying on a table on the open floor, as they fell. FloorPile: in a heap on the floor. OpenCrate: heaped in a big open crate. A sign counts what does not fit; a thing too big to lie there waits on the shelves. With 'Re-sort minutes' at 0 unsorted goods always stay on the plain shelves. Decided by the server for everyone; only how things are shown: an item is stored, listed and can be taken out the moment it is deposited.",
                null, synced));
            IrregularCrates = config.Bind("Display", "Irregular crates", true,
                "Set the small crates a little off centre and a little turned on their shelf places, so a store room does not look like a grid (the same on every player's game; nothing moves on a redraw). Off = centred and square, as 0.9.9. Your own game only; needs Size cap on.");
            Lights = config.Bind("Display", "Interior lights", true,
                "Warm lanterns inside each storage building, one in every aisle (2 shed, 3 storehouse, 7 warehouse; each lights about 6 m), lit while you are within 20 m. Drawn on your own game only: no fuel, nothing networked, no shadows.");
            ItemNames = config.Bind("Display", "Item names", true,
                "Show the name and stored count of the item under your crosshair when you look at a displayed item in a storage building (your own game only; never while the storage window is open).");
        }
    }
}
