// 0.4.0 task C: toughness and no-spill. Game code read in the CLIENT assembly (WearNTear, Container, Piece; same bodies in
// the server assembly). Vanilla health/modifier NUMBERS are prefab data, unread on this box; nothing here depends on them except the
// stone and iron modifiers, which are copied from named vanilla prefabs at run time (fallback: our own explicit set, logged).
//  - Health: WearNTear.m_health (prefab field) is the maximum; the ZDO stores the ABSOLUTE current value (ZDOVars.s_health), absent
//    while never damaged. Awake: m_health *= 1 + worldLevel * Game.m_worldLevelPieceHPMultiplier. Synced by the ZDO and the
//    RPC_HealthChanged broadcast; each client has its own m_health from the prefab, so the setting must be the same on all sides:
//    it is server-synced (Jotunn IsAdminOnly).
//  - Wear: UpdateWear adds rain wear only if m_noRoofWear and support collapse only if m_noSupportWear. Both set false here.
//  - Damage: RPC_Damage (owner) -> ApplyResistance(m_damages) -> tool tier -> ApplyDamage; UpdateWear -> ApplyDamage; ApplyDamage
//    -> Destroy at <= 0 -> m_onDestroyed -> Container.OnDestroyed -> DropAllItems(m_destroyedLootPrefab or loose drops).
//    No-spill hooks ApplyDamage (public; every damage path ends there) and caps the damage so health stops at 1%.
using HarmonyLib;
using StorageStructures.Logic;
using UnityEngine;

namespace StorageStructures
{
    public static class Tough
    {
        public const string StonePiece = "stone_wall_2x1", IronPiece = "iron_grate", Crate = Names.Crate;
        // ZDO key: the maximum (after the world-level factor) this building's stored health was last scaled against.
        public static readonly int MaxKey = Names.ZdoMaxHp.GetStableHashCode();
        static float chestBaseHealth = -1f;

        public static bool IsOurs(WearNTear w, out Container c)
        {
            c = null;
            // Fast path: these hooks run for every piece in the world; ours are named sstruct_* (prefab name, "(Clone)" on instances).
            if (!w || !w.name.StartsWith("sstruct_")) return false;
            c = w.GetComponentInChildren<Container>(true);
            return Warehouse.Is(c);
        }

        static float WorldFactor() => Toughness.WorldFactor(Game.m_worldLevel, Game.instance ? Game.instance.m_worldLevelPieceHPMultiplier : 1f);

        // At registration, on the prefab: health, no rain wear, no support collapse, modifiers by size, drop crate for DropInCrates.
        public static void ApplyToPrefab(SizeDef d, GameObject prefab)
        {
            var w = prefab.GetComponent<WearNTear>();
            if (!w) { Plugin.Log.LogWarning($"{d.Prefab} has no WearNTear; toughness not applied."); return; }
            var chest = PrefabManagerGet(Plugin.BaseChest);
            var cw = chest ? chest.GetComponent<WearNTear>() : null;
            if (cw) chestBaseHealth = cw.m_health;
            w.m_health = d.Health.Value;
            w.m_noRoofWear = false;
            w.m_noSupportWear = false;
            if (d.Size != Size.Shed)
            {
                string src = d.Size == Size.Storehouse ? StonePiece : IronPiece;
                var donor = PrefabManagerGet(src);
                var dw = donor ? donor.GetComponent<WearNTear>() : null;
                if (dw)
                {
                    w.m_damages = dw.m_damages;
                    w.m_materialType = dw.m_materialType;
                    Plugin.Log.LogInfo($"{d.Prefab}: damage modifiers and material copied from {src}.");
                }
                else
                {
                    w.m_damages = Fallback();
                    w.m_materialType = d.Size == Size.Storehouse ? WearNTear.MaterialType.Stone : WearNTear.MaterialType.Iron;
                    Plugin.Log.LogWarning($"{d.Prefab}: vanilla {src} not found; using our explicit stone/iron modifiers instead.");
                }
            }
            var c = prefab.GetComponentInChildren<Container>(true);
            if (c && !c.m_destroyedLootPrefab)
            {
                var crate = PrefabManagerGet(Crate);
                if (crate) c.m_destroyedLootPrefab = crate;
                else Plugin.Log.LogWarning($"{d.Prefab}: no {Crate} prefab; if destroyed with items (DropInCrates) they fall loose.");
            }
            Plugin.Log.LogInfo($"{d.Prefab}: health {w.m_health:N0} (x world-level factor in game), rain wear off, support collapse off, "
                + $"material {w.m_materialType}, chest's own prefab health {(cw ? cw.m_health.ToString("N0") : "unread")}.");
        }

        // Owner only: rescale the stored absolute health to the new maximum, keeping its fraction (Toughness.Rehealth). A building with
        // no MaxKey was placed before 0.4.0 as a scaled chest: its old maximum is the chest prefab's health x world factor (read at
        // run time); if that is unread, the stored value is kept and only capped. A never-damaged building (no health key) is untouched.
        public static void Rescale(WearNTear w)
        {
            var nview = w ? w.GetComponent<ZNetView>() : null;
            if (!nview || !nview.IsValid() || !nview.IsOwner()) return;
            var zdo = nview.GetZDO();
            float newMax = w.m_health;
            float oldMax = zdo.GetFloat(MaxKey, chestBaseHealth > 0f ? chestBaseHealth * WorldFactor() : -1f);
            if (Mathf.Approximately(oldMax, newMax)) return;
            float? stored = zdo.GetFloat(ZDOVars.s_health, out float s) ? s : (float?)null;
            float? now = Toughness.Rehealth(stored, oldMax, newMax);
            zdo.Set(MaxKey, newMax);
            if (now == null || stored == null || Mathf.Approximately(now.Value, stored.Value) || stored.Value <= 0f) return;
            zdo.Set(ZDOVars.s_health, now.Value);
            nview.InvokeRPC(ZNetView.Everybody, "RPC_HealthChanged", now.Value);   // updates every client's percentage and visual
            Plugin.Log.LogInfo($"{zdo.m_uid}: health {stored.Value:N0}/{oldMax:N0} -> {now.Value:N0}/{newMax:N0}.");
        }

        // A changed or newly synced setting: the prefab and every loaded building of that size.
        public static void ReapplyAll()
        {
            foreach (var d in Settings.Sizes)
            {
                var p = Pieces.Prefab(d.Size);
                var pw = p ? p.GetComponent<WearNTear>() : null;
                if (pw) pw.m_health = d.Health.Value;
            }
            foreach (var w in WearNTear.GetAllInstances())
            {
                if (!IsOurs(w, out var c)) continue;
                float want = Settings.Def(Warehouse.SizeOf(c)).Health.Value * WorldFactor();
                if (Mathf.Approximately(w.m_health, want)) continue;
                w.m_health = want;
                Rescale(w);
            }
        }

        static GameObject PrefabManagerGet(string name) => Jotunn.Managers.PrefabManager.Instance.GetPrefab(name);

        // Our own choice when the vanilla donor is absent; NOT claimed to be vanilla figures.
        static HitData.DamageModifiers Fallback() => new HitData.DamageModifiers
        {
            m_blunt = HitData.DamageModifier.Normal, m_slash = HitData.DamageModifier.Resistant, m_pierce = HitData.DamageModifier.VeryResistant,
            m_chop = HitData.DamageModifier.Resistant, m_pickaxe = HitData.DamageModifier.Normal, m_fire = HitData.DamageModifier.Immune,
            m_frost = HitData.DamageModifier.Immune, m_lightning = HitData.DamageModifier.Resistant, m_poison = HitData.DamageModifier.Immune,
            m_spirit = HitData.DamageModifier.Immune,
        };

        [HarmonyPatch(typeof(WearNTear), "Awake")]
        static class AwakePatch
        {
            // Before Awake multiplies m_health by the world-level factor: take the (synced) setting, not a stale prefab value.
            static void Prefix(WearNTear __instance)
            {
                if (IsOurs(__instance, out var c)) __instance.m_health = Settings.Def(Warehouse.SizeOf(c)).Health.Value;
            }

            static void Postfix(WearNTear __instance)
            {
                if (IsOurs(__instance, out _)) Rescale(__instance);
            }
        }

        // No-spill: every damage path (hits, wear, fire, other mods calling it) ends in ApplyDamage, which calls Destroy at <= 0.
        [HarmonyPatch(typeof(WearNTear), nameof(WearNTear.ApplyDamage))]
        static class ApplyDamagePatch
        {
            static bool Prefix(WearNTear __instance, ref float damage, ref bool __result)
            {
                if (!IsOurs(__instance, out var c)) return true;
                var nview = __instance.GetComponent<ZNetView>();
                if (!nview || !nview.IsValid()) return true;
                var inv = c.GetInventory();
                bool holds = inv != null && WriteGuardHooks.MayHold(c);   // safe-r1: contents not loaded count as holding
                float current = nview.GetZDO().GetFloat(ZDOVars.s_health, __instance.m_health);
                float allowed = Toughness.AllowedDamage(current, damage, __instance.m_health, holds, Settings.Spill.Value);
                if (allowed <= 0f && damage > 0f) { __result = false; return false; }
                damage = allowed;
                return true;
            }
        }
    }
}
