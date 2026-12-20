// recycle r2 (internal design note design-recycle-r1.md). SeneaL Recycle 1.1.0 (seneaL.valheim.ui.recycle) as a SOFT dependency:
// no reference, no Harmony patch on it; its own decision and yield methods are called by reflection, bound once by name AND signature.
// The rules are that mod's, not ours: `Logic.On` (client Enabled, server AllowRecycle, stands down for Recycle N Reclaim / Valheim
// Recycle), `Logic.Why()`, `Logic.Raw(item)`, `Logic.Batches(item, recipe)`, `Logic.Blocked(item, recipe, station)` (own station,
// station level, magic) and `Logic.Gains(item, recipe, list)` (rate, every quality level, durability, MinimumOne, client AND server),
// `Rules.AllowUnknown` (SeneaL-Recycle decompile Logic.cs:17-27, 29-44, 85-112, 114-155, 209-236; Rules.cs:180-190). Its only
// mutating method, Logic.Take, is never called: the store change is ours (Transfer.Recycle) and all-or-nothing.
// The station question (the author 12/18): its tab compares against the station the player stands AT; our window has none, so we pass
// the highest-level station of the required kind within the game's own build range of the player (CraftingStation.FindStationsInRange
// + GetStationBuildRange, the HaveBuildStationInRange test, game code) and let ITS rule decide. Nothing in range = its own refusal.
// Any missing member or exception: state -1, ONE warning line, the action hidden for the session; the window otherwise works as before.
using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Configuration;
using StorageStructures.Logic;
using UnityEngine;

namespace StorageStructures.Compat
{
    public static class SeneaLRecycle
    {
        public const string Guid = "seneaL.valheim.ui.recycle";
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;

        static ConfigEntry<bool> setting;
        static int state;   // 0 unread, 1 bound, -1 not available (absent, another version, or a failure: hidden for the session)
        static PropertyInfo on, allowUnknown;
        static MethodInfo why, raw, batches, blocked, gains;

        public static void Bind(ConfigFile config)
        {
            setting = config.Bind("Recycling", "Recycle from the storage window", true,
                "With SeneaL Recycle installed: a Recycle button on each row of the storage window takes the stored item apart into materials, "
                + "under SeneaL Recycle's own rules (its rate, its server rules, magic items, unknown recipes; its station rules are met by a "
                + "station of the needed kind within build range of you). Always asks first. Client only. False = no Recycle button.");
        }

        public static bool SettingOn => setting == null || setting.Value;

        // True when every member is bound. Reads lazily (every plugin is loaded by the time a window opens).
        public static bool Bound
        {
            get
            {
                if (state != 0) return state == 1;
                state = -1;
                try
                {
                    if (Chainloader.PluginInfos == null || !Chainloader.PluginInfos.TryGetValue(Guid, out var info) || !info.Instance)
                    {
                        Plugin.Log.LogInfo("SeneaL Recycle not installed; the storage window has no Recycle button.");
                        return false;
                    }
                    var asm = info.Instance.GetType().Assembly;
                    var logic = asm.GetType("SeneaL.Recycle.Logic");
                    var rules = asm.GetType("SeneaL.Recycle.Rules");
                    var item = typeof(ItemDrop.ItemData);
                    var listT = typeof(List<KeyValuePair<ItemDrop, int>>);
                    on = logic?.GetProperty("On", Any);
                    why = logic?.GetMethod("Why", Any, null, Type.EmptyTypes, null);
                    raw = logic?.GetMethod("Raw", Any, null, new[] { item }, null);
                    batches = logic?.GetMethod("Batches", Any, null, new[] { item, typeof(Recipe) }, null);
                    blocked = logic?.GetMethod("Blocked", Any, null, new[] { item, typeof(Recipe), typeof(CraftingStation) }, null);
                    gains = logic?.GetMethod("Gains", Any, null, new[] { item, typeof(Recipe), listT }, null);
                    allowUnknown = rules?.GetProperty("AllowUnknown", Any);
                    bool ok = on?.PropertyType == typeof(bool) && why?.ReturnType == typeof(string) && raw?.ReturnType == typeof(bool)
                        && batches?.ReturnType == typeof(int) && blocked?.ReturnType == typeof(string) && gains != null
                        && allowUnknown?.PropertyType == typeof(bool);
                    if (!ok)
                    {
                        Plugin.Log.LogWarning($"SeneaL Recycle {info.Metadata.Version} found, but its decision methods are not the ones this version knows (Logic.On/Why/Raw/Batches/Blocked/Gains, Rules.AllowUnknown); the storage window has no Recycle button.");
                        return false;
                    }
                    state = 1;
                    Plugin.Log.LogInfo($"SeneaL Recycle {info.Metadata.Version} found: the storage window's Recycle button follows its rules.");
                    return true;
                }
                catch (Exception e) { Fail("binding", e); return false; }
            }
        }

        static void Fail(string what, Exception e)
        {
            state = -1;
            Plugin.Log.LogWarning($"SeneaL Recycle: {what} failed ({e?.GetType().Name}: {e?.Message}); the storage window's Recycle button is hidden for this session. Rows, take and deposit are unaffected.");
        }

        // The mod's own On (client Enabled && no other recycler && server AllowRecycle). False on any failure.
        public static bool ModOn()
        {
            if (!Bound) return false;
            try { return (bool)on.GetValue(null); }
            catch (Exception e) { Fail("On", e); return false; }
        }

        public static bool Offered => RecycleRules.Offered(SettingOn, Bound, ModOn());

        // The station the mod's rule is judged against: the highest-level station of the recipe's required kind within the game's own
        // build range of the player (CraftingStation.FindStationsInRange / GetStationBuildRange, game code). Null = none in range.
        public static CraftingStation StationInRange(Recipe recipe, int quality, Vector3 at)
        {
            var need = recipe.GetRequiredStation(Mathf.Max(1, quality));   // the mod's own choice (Blocked :87-92), Unity-null aware
            if (!need) need = recipe.m_craftingStation;
            if (!need) return null;
            var near = new List<CraftingStation>();
            CraftingStation.FindStationsInRange(need.m_name, at, 40f, near);
            CraftingStation best = null;
            foreach (var s in near)
            {
                var p = at; p.y = s.transform.position.y;
                if (Vector3.Distance(s.transform.position, p) >= s.GetStationBuildRange()) continue;   // HaveBuildStationInRange's test
                if (!best || s.GetLevel() > best.GetLevel()) best = s;
            }
            return best;
        }

        // Everything the pure rules need for one stored stack, read from the mod and the game. Null = a failure (already logged).
        public static RecycleAsk Ask(Player p, ItemDrop.ItemData it)
        {
            var a = new RecycleAsk { Stack = it.m_stack, Stackable = it.m_shared.m_maxStackSize > 1 };
            try
            {
                a.Offered = Offered;
                if (!a.Offered) { a.OffReason = Bound ? (string)why.Invoke(null, null) : null; return a; }
                a.Raw = (bool)raw.Invoke(null, new object[] { it });
                if (a.Raw) return a;
                var recipe = ObjectDB.instance ? ObjectDB.instance.GetRecipe(it) : null;
                a.HasRecipe = recipe && recipe.m_enabled && recipe.m_item && recipe.m_resources != null && recipe.m_resources.Length != 0;   // Logic.List :65
                if (!a.HasRecipe) return a;
                a.RecipeAmount = Mathf.Max(1, recipe.m_amount);
                a.Known = p.IsRecipeKnown(recipe.m_item.m_itemData.m_shared.m_name);
                a.AllowUnknown = (bool)allowUnknown.GetValue(null);
                a.Blocked = (string)blocked.Invoke(null, new object[] { it, recipe, StationInRange(recipe, it.m_quality, p.transform.position) });
                a.Batches = (int)batches.Invoke(null, new object[] { it, recipe });
                var list = new List<KeyValuePair<ItemDrop, int>>();
                gains.Invoke(null, new object[] { it, recipe, list });
                foreach (var kv in list)
                {
                    if (!kv.Key || kv.Value <= 0) continue;
                    var d = kv.Key.m_itemData.m_shared;
                    a.Gives.Add(new Yield { Name = d.m_name, Shown = Localization.instance != null ? Localization.instance.Localize(d.m_name) : d.m_name,
                                            Amount = kv.Value, MaxStack = Mathf.Max(1, d.m_maxStackSize), Ref = kv.Key });
                }
                return a;
            }
            catch (Exception e) { Fail("asking", e); return null; }
        }
    }
}
