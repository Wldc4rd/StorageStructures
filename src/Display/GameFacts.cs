// step 2a. The game side of the index: ItemDrop.ItemData -> ItemFacts, with the derived tags read once from the game's
// own data (recipes, smelters, cooking stations, fermenters, plants), the way Storehouse's ItemRules.Refresh does it (Storehouse.cs
// ~10460, MIT). Refreshed only when ObjectDB or ZNetScene is a new instance. No rendering here.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace StorageStructures.Display
{
    public static class GameFacts
    {
        static ObjectDB forDb;
        static ZNetScene forScene;
        static readonly HashSet<string> made = new HashSet<string>(StringComparer.Ordinal), meat = new HashSet<string>(StringComparer.Ordinal),
            ore = new HashSet<string>(StringComparer.Ordinal), bar = new HashSet<string>(StringComparer.Ordinal),
            fuel = new HashSet<string>(StringComparer.Ordinal), brew = new HashSet<string>(StringComparer.Ordinal),
            crop = new HashSet<string>(StringComparer.Ordinal), modded = new HashSet<string>(StringComparer.Ordinal);

        static string Token(ItemDrop d) => d && d.m_itemData?.m_shared != null ? d.m_itemData.m_shared.m_name : null;
        static void Add(HashSet<string> set, ItemDrop d) { var t = Token(d); if (t != null) set.Add(t); }

        static bool Edible(ItemDrop d) => d && d.m_itemData?.m_shared is ItemDrop.ItemData.SharedData s
            && (s.m_food > 0f || s.m_foodStamina > 0f || s.m_foodEitr > 0f
                || s.m_itemType == ItemDrop.ItemData.ItemType.Fish || s.m_itemType == ItemDrop.ItemData.ItemType.Consumable);

        static void Refresh()
        {
            var db = ObjectDB.instance;
            var scene = ZNetScene.instance;
            if (db == forDb && scene == forScene) return;
            forDb = db;
            forScene = scene;
            foreach (var set in new[] { made, meat, ore, bar, fuel, brew, crop, modded }) set.Clear();
            if (db) foreach (var r in db.m_recipes) if (r && r.m_item) Add(made, r.m_item);
            if (scene)
                foreach (var p in scene.m_prefabs)
                {
                    if (!p) continue;
                    var cs = p.GetComponent<CookingStation>();
                    if (cs)
                        foreach (var c in cs.m_conversion)
                        {
                            if (c == null) continue;
                            Add(made, c.m_to);
                            if (!p.name.Contains("cookingstation")) continue;   // spit and griddle, not the oven
                            Add(meat, c.m_from);
                            Add(meat, c.m_to);
                        }
                    var f = p.GetComponent<Fermenter>();
                    if (f) foreach (var c in f.m_conversion) if (c != null) { Add(made, c.m_to); Add(brew, c.m_to); Add(brew, c.m_from); }
                    var sm = p.GetComponent<Smelter>();
                    // Bars and ore: only coal-fired smelters (the charcoal kiln is a Smelter too, and would make wood "ore").
                    if (sm && sm.m_fuelItem && sm.m_fuelItem.name == "Coal")
                    {
                        Add(fuel, sm.m_fuelItem);
                        foreach (var c in sm.m_conversion)
                            if (c != null && c.m_from && c.m_to && !Edible(c.m_from) && !Edible(c.m_to)) { Add(ore, c.m_from); Add(bar, c.m_to); }
                    }
                    var plant = p.GetComponent<Plant>();
                    if (plant)
                        foreach (var g in plant.m_grownPrefabs)
                        {
                            var pick = g ? g.GetComponent<Pickable>() : null;
                            if (pick && pick.m_itemPrefab) Add(crop, pick.m_itemPrefab.GetComponent<ItemDrop>());
                        }
                }
            try
            {
                foreach (var ci in Jotunn.Utils.ModRegistry.GetItems())
                    if (ci?.ItemDrop) Add(modded, ci.ItemDrop);
            }
            catch (Exception e) { Plugin.Log?.LogWarning($"Display index: could not list other mods' items ({e.Message})."); }
        }

        // A served dish by the game's own data: eaten, and made by a recipe, in an oven or on the fire; no brew. (The "meal" tag below, without the brews.)
        public static bool IsMeal(ItemDrop.ItemData.SharedData s)
        {
            if (s == null || s.m_itemType != ItemDrop.ItemData.ItemType.Consumable || !(s.m_food > 0f || s.m_foodStamina > 0f || s.m_foodEitr > 0f)) return false;
            Refresh();
            return made.Contains(s.m_name ?? "") && !brew.Contains(s.m_name ?? "");
        }

        public static ItemFacts From(ItemDrop.ItemData it)
        {
            Refresh();
            var s = it.m_shared;
            var f = new ItemFacts
            {
                Prefab = it.m_dropPrefab ? it.m_dropPrefab.name : null,
                Token = s?.m_name,
                Type = s != null ? s.m_itemType.ToString() : "None",
                Skill = s != null ? s.m_skillType.ToString() : "None",
                Ammo = s?.m_ammoType ?? "",
                Stack = it.m_stack,
                MaxStack = s != null ? Math.Max(1, s.m_maxStackSize) : 1,
                Quality = it.m_quality,
                Variant = it.m_variant,
            };
            if (s == null) return f;
            string t = s.m_name ?? "";
            bool food = s.m_food > 0f || s.m_foodStamina > 0f || s.m_foodEitr > 0f;
            bool consumable = s.m_itemType == ItemDrop.ItemData.ItemType.Consumable;
            if (s.m_icons == null || s.m_icons.Length == 0 || !s.m_icons[0]) f.Tags.Add("noicon");
            if (food) f.Tags.Add("food");
            if (ore.Contains(t)) f.Tags.Add("ore");
            if (bar.Contains(t)) f.Tags.Add("bar");
            if (fuel.Contains(t)) f.Tags.Add("fuel");
            if (modded.Contains(t)) f.Tags.Add("modded");
            if (s.m_itemType != ItemDrop.ItemData.ItemType.Fish && meat.Contains(t)) f.Tags.Add("meat");
            if (brew.Contains(t) || (consumable && !food)) f.Tags.Add("mead");
            if (consumable && food && made.Contains(t)) f.Tags.Add("meal");
            if (crop.Contains(t) || (consumable && food && !made.Contains(t))) f.Tags.Add("produce");
            return f;
        }
    }
}
