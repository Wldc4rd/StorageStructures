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
            ItemNames = config.Bind("Display", "Item names", true,
                "Show the name and stored count of the item under your crosshair when you look at a displayed item in a storage building (your own game only; never while the storage window is open).");
        }
    }
}
