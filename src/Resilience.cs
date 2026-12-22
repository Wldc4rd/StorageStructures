// 0.6.0 tasks A and B, game side. Plugin.Awake runs every part through Guard.Run (one ERROR line with the consequence when
// it fails; the rest still loads) and patches Harmony classes PER PART (Harmony.PatchAll(Type)) in priority order: prefabs (hooked
// through Jotunn), then the size hooks, then the guards, then the rest. The LoadReport decides whether our window may open; with
// the size part failed the building is READ-ONLY-SAFE: the window refuses with a plain message (RESILIENCE.md section 3 shows the
// items are safe in the save either way; refusing stops us from acting on rows that are not there).
// Data version (B): ZdoStore adapts a ZDO to Logic.IStore; DataGate.Check runs DataVersion.Plan/Run on the OWNER only, once per
// loaded instance; a NEWER building is never written and refuses to open (Refusal(c) returns the message).
using System;
using System.Collections.Generic;
using HarmonyLib;
using StorageStructures.Logic;

namespace StorageStructures
{
    public static class Guard
    {
        public static readonly LoadReport Report = new LoadReport();

        // Run `work` for `part`; true when it completed. A failure is one ERROR line naming the part and its consequence.
        public static bool Run(Part part, Action work)
        {
            try { work(); Report.Set(part, true); return true; }
            catch (Exception ex)
            {
                Report.Set(part, false, ex.GetType().Name + ": " + ex.Message);
                Plugin.Log.LogError(LoadReport.ErrorLine(part, ex.GetType().Name + ": " + ex.Message));
                Plugin.Log.LogDebug(ex.ToString());
                return false;
            }
        }

        static readonly HashSet<Type> patched = new HashSet<Type>();

        // Patch the named nested Harmony classes of `outer` as one part. Harmony.PatchAll(Type) processes one annotated class
        // (0Harmony Harmony.PatchAll(Type)); a class that fails stops this part only. Names are resolved first so a missing class
        // (a refactor) is a loud failure, not a silent skip.
        public static bool PatchNested(Harmony harmony, Part part, Type outer, params string[] names) => Run(part, () =>
        {
            var types = new List<Type>();
            foreach (var n in names)
            {
                var t = AccessTools.Inner(outer, n) ?? throw new MissingMemberException(outer.Name, n);
                types.Add(t);
            }
            foreach (var t in types) { harmony.PatchAll(t); patched.Add(t); }
        });

        public static bool Patch(Harmony harmony, Part part, params Type[] classes) => Run(part, () =>
        {
            foreach (var t in classes) { harmony.PatchAll(t); patched.Add(t); }
        });

        // Safety net: any [HarmonyPatch] class in the assembly that no part claimed is patched under Part.Other, with a warning
        // naming it (so a future class cannot be forgotten silently; it should be added to a part).
        public static void PatchLeftovers(Harmony harmony)
        {
            var left = new List<Type>();
            foreach (var t in AccessTools.GetTypesFromAssembly(typeof(Guard).Assembly))
                if (!patched.Contains(t) && t.GetCustomAttributes(typeof(HarmonyPatch), true).Length > 0) left.Add(t);
            if (left.Count == 0) { Report.Set(Part.Other, true); return; }
            foreach (var t in left) Plugin.Log.LogWarning($"Storage Structures: Harmony class {t.FullName} belongs to no load part; patched as Other.");
            Patch(harmony, Part.Other, left.ToArray());
        }

        // Why a building may not open through our window right now; null = fine.
        public static string Refusal(Container c)
        {
            if (!Report.MayOpen) return Report.RefusalMessage ?? "Storage Structures did not finish loading; this building is read-only (its items are safe).";
            return DataGate.Refusal(c);
        }
    }

    // Logic.IStore over a ZDO: keys by name, hashed here (the only place the game's hashing meets the pure runner).
    public sealed class ZdoStore : IStore
    {
        readonly ZDO zdo;
        public ZdoStore(ZDO zdo) { this.zdo = zdo; }
        static int H(string key) => key.GetStableHashCode();
        public int GetInt(string key, int fallback) => zdo.GetInt(H(key), fallback);
        public void SetInt(string key, int value) => zdo.Set(H(key), value);
        public float GetFloat(string key, float fallback) => zdo.GetFloat(H(key), fallback);
        public void SetFloat(string key, float value) => zdo.Set(H(key), value);
        public string GetString(string key, string fallback) => zdo.GetString(H(key), fallback);
        public void SetString(string key, string value) => zdo.Set(H(key), value);
        public byte[] GetBytes(string key) => zdo.GetByteArray(H(key));
        public void SetBytes(string key, byte[] value) => zdo.Set(H(key), value);
    }

    public static class DataGate
    {
        public static readonly int DataKey = Names.ZdoData.GetStableHashCode();
        // Buildings seen this session whose stored version is newer than ours (so the refusal is cheap and logged once).
        static readonly HashSet<ZDOID> newer = new HashSet<ZDOID>();

        public static int Stored(Container c) => Warehouse.Zdo(c)?.GetInt(DataKey, 0) ?? 0;

        // Called from Container.Awake (postfix) and Container.Load (postfix): stamp or migrate as owner; remember a newer one.
        public static void Check(Container c)
        {
            var nview = c ? c.GetComponent<ZNetView>() : null;
            if (!nview || !nview.IsValid()) return;
            var zdo = nview.GetZDO();
            int stored = zdo.GetInt(DataKey, 0);
            var plan = DataVersion.Plan(stored, nview.IsOwner());
            switch (plan.Verdict)
            {
                case DataVerdict.Current: newer.Remove(zdo.m_uid); return;
                case DataVerdict.NotOwner: return;
                case DataVerdict.Newer:
                    if (newer.Add(zdo.m_uid)) Plugin.Log.LogWarning($"{Warehouse.SizeOf(c)} {zdo.m_uid}: stored data version {stored} is newer than this mod reads ({DataVersion.Current}); left untouched, refuses to open.");
                    return;
            }
            int at = DataVersion.Run(new ZdoStore(zdo), plan, DataVersion.Steps, out string err);
            if (err != null) Plugin.Log.LogError($"{Warehouse.SizeOf(c)} {zdo.m_uid}: {err}; building stays at data version {at} and is read-only until repaired.");
            else if (plan.Verdict == DataVerdict.Migrate) Plugin.Log.LogInfo($"{Warehouse.SizeOf(c)} {zdo.m_uid}: data version {plan.From} -> {at}.");
        }

        public static string Refusal(Container c)
        {
            int stored = Stored(c);
            if (stored <= DataVersion.Current) return null;
            return DataVersion.Plan(stored, true).Message;
        }

        [HarmonyPatch(typeof(Container), "Awake")]
        static class AwakeStamp
        {
            [HarmonyPriority(Priority.Low)]
            static void Postfix(Container __instance) { if (Warehouse.Is(__instance)) Check(__instance); }
        }

        [HarmonyPatch(typeof(Container), "Load")]
        static class LoadStamp
        {
            [HarmonyPriority(Priority.Low)]
            static void Postfix(Container __instance, bool __result)
            {
                if (!__result || !Warehouse.Is(__instance)) return;
                // lag-r3, log only: this postfix's own time goes to the reload meter (nothing when Log reloads is off).
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                Check(__instance);
                Reload.ReportStamp(__instance, Reload.Ms(t0));
            }
        }

        // The open gate, on the player's side: Container.Interact is the E press (game code: Interact -> RPC_RequestOpen on the owner).
        // Refusing here shows the message and never asks the owner, so no ownership hand-over and no window.
        [HarmonyPatch(typeof(Container), nameof(Container.Interact))]
        static class InteractGate
        {
            static bool Prefix(Container __instance, Humanoid character, ref bool __result)
            {
                if (!Warehouse.Is(__instance)) return true;
                string why = Guard.Refusal(__instance);
                if (why == null) return true;
                if (character is Player p) p.Message(MessageHud.MessageType.Center, why);
                __result = false;
                return false;
            }
        }
    }
}
