// step 2b. Headless self-test, OFF by default ([Dev] Self test = true). Runs only on a server with no graphics device
// (Jotunn GUIUtils.IsHeadless) that is the ZNet server and has no local player. NOTE: ZNet.IsDedicated() returns true in every build
// of this game (read in decomp), so it cannot tell a dedicated server and is not used.
//
// First start (no self-test piece in the world): one piece of each size is placed at a fixed spot, raised through its own tiers
// (shed 0-1, storehouse 2-3, warehouse 4: together all five tiers), filled at each tier with the sstruct_fill items (seed 495), measured,
// and its final hashes written into its own ZDO; then the world is saved (timed). Next start: the pieces are found by prefab, their
// stored bytes are hashed again and compared, and one line SSTRUCT SELFTEST PASS or SSTRUCT SELFTEST FAIL <reason> is logged.
//
// How placing differs from a player (read in Player.PlacePiece / ZNetScene.CreateObject, game code): no player, so no build cost, no
// station or ward check, no creator id (Piece.SetCreator not called), no ghost/ground placement, no placement effects. The prefab is
// Instantiated the way ZNetScene does; ZNetView.Awake gives it a new persistent ZDO. The server keeps no objects alive far from its
// reference point (Game.FixedUpdate sets it to 1e6,0,1e6; ZNetScene.RemoveObjects), so the GameObject is dropped by the game within a
// frame and the ZDO stays (Persistent) - all work on it is done synchronously before that. The upgrade is the owner-side raise
// (Warehouse.RaiseAsOwner), not the paid route: paying needs a player inventory and a station in range.
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using StorageStructures.Logic;
using HarmonyLib;
using UnityEngine;

namespace StorageStructures
{
    public static class SelfTest
    {
        public const int Seed = 495;
        static readonly int MarkKey = Logic.Names.ZdoSelfTest.GetStableHashCode();     // 1 on our test pieces
        static readonly int ShaKey = Logic.Names.ZdoSelfTestSha.GetStableHashCode();
        static readonly int CanonKey = Logic.Names.ZdoSelfTestCanon.GetStableHashCode();
        static readonly int StacksKey = Logic.Names.ZdoSelfTestStacks.GetStableHashCode();
        // Fixed spot: 60 m east of the world centre, sizes 20 m apart along z. Terrain height from the generator (no terrain edits).
        static Vector3 Spot(Size s) => new Vector3(60f, 0f, 20f * (int)s);

        // Started from Game.Start (the main scene's Game object, present on a dedicated server: Game.Start, game code), so it does not
        // depend on the BepInEx manager object surviving the scene load. Nothing is started when the flag is off.
        [HarmonyPatch(typeof(Game), "Start")]
        static class GameStart
        {
            static void Postfix(Game __instance)
            {
                if (Settings.SelfTest != null && Settings.SelfTest.Value) __instance.StartCoroutine(Run());
            }
        }

        static readonly System.Reflection.MethodInfo ContainerLoad = AccessTools.Method(typeof(Container), "Load");

        static void Log(string s) => Plugin.Log.LogInfo("SSTRUCT SELFTEST " + s);

        public static IEnumerator Run()
        {
            if (!Settings.SelfTest.Value) yield break;
            if (!Jotunn.Managers.GUIManager.IsHeadless()) yield break;   // a client: do nothing at all
            float waited = 0;
            while (!(ZNet.instance && ZNet.instance.IsServer() && ZNet.World != null && ZNetScene.instance && ObjectDB.instance
                     && ObjectDB.instance.m_items.Count > 0 && ZDOMan.instance != null && WorldGenerator.instance != null && Game.instance))
            {
                waited += 1f;
                if (waited > 600f) { Plugin.Log.LogWarning("SSTRUCT SELFTEST FAIL world not ready after 600 s"); yield break; }
                yield return new WaitForSeconds(1f);
            }
            if (Player.m_localPlayer) yield break;   // a hosting client, not a headless server
            yield return new WaitForSeconds(10f);    // let ZNet finish its own start-up work
            Log($"enabled on world '{ZNet.World.m_name}', seed {Seed}");
            var found = Find();
            string result;
            try { result = found.Count == 0 ? PlaceAndFill() : Verify(found); }
            catch (System.Exception e) { result = "FAIL exception " + e.GetType().Name + ": " + e.Message; Plugin.Log.LogError(e); }
            if (result != null && result.StartsWith("SAVE"))
            {
                // Phase 1 succeeded so far: time a synchronous world save (ZNet.Save -> SaveWorld(sync) joins the save thread).
                var sw = Stopwatch.StartNew();
                ZNet.instance.Save(sync: true);
                sw.Stop();
                Log($"world save {sw.ElapsedMilliseconds} ms (sync, includes the chunk write; the game's own '(1/5)..' lines give the parts)");
                Log("phase 1 done; restart the server with the flag still on to check the contents after a restart");
                yield break;
            }
            Plugin.Log.LogInfo("SSTRUCT SELFTEST " + result);
        }

        static List<ZDO> Find()
        {
            var all = new List<ZDO>();
            foreach (var d in Settings.Sizes)
            {
                var list = new List<ZDO>();
                int index = 0;
                while (!ZDOMan.instance.GetAllZDOsWithPrefabIterative(d.Prefab, list, ref index)) { }
                foreach (var z in list) if (z.GetInt(MarkKey) == 1) all.Add(z);
            }
            return all;
        }

        static string PlaceAndFill()
        {
            Log("phase 1: no self-test piece found; placing one of each size");
            foreach (var d in Settings.Sizes)
            {
                var prefab = Pieces.Prefab(d.Size);
                if (!prefab) return $"FAIL prefab {d.Prefab} not registered";
                var p = Spot(d.Size);
                p.y = WorldGenerator.instance.GetHeight(p.x, p.z);
                var go = Object.Instantiate(prefab, p, Quaternion.identity);
                var c = go.GetComponentInChildren<Container>();
                var nview = go.GetComponent<ZNetView>();
                if (!c || !nview || !nview.IsValid() || c.GetInventory() == null) return $"FAIL {d.Prefab} did not get a ZDO/inventory when instantiated";
                var zdo = nview.GetZDO();
                if (!zdo.Persistent) return $"FAIL {d.Prefab} ZDO is not persistent";
                zdo.Set(MarkKey, 1);
                Log($"{d.Prefab} placed at {p.x:F0},{p.y:F1},{p.z:F0} zdo {zdo.m_uid} owner-is-server {nview.IsOwner()}");
                Measure last = null;
                while (true)
                {
                    int tier = Warehouse.Tier(c);
                    int free = c.GetInventory().GetWidth() * c.GetInventory().GetHeight() - c.GetInventory().NrOfItems();
                    var sw = Stopwatch.StartNew();
                    int added;
                    Dev.Loading(c) = true;
                    try { added = FillCommand.Fill(c.GetInventory(), free, Seed); }
                    finally { Dev.Loading(c) = false; }
                    Dev.ContainerSave.Invoke(c, null);
                    double fillMs = sw.Elapsed.TotalMilliseconds;
                    if (added < 0) return "FAIL ObjectDB has no items to fill with";
                    last = Measure.Of(c);
                    Log($"{d.Prefab} tier {tier} capacity {Plugin.Capacity(tier)} rows {last.Rows}: added {added} in {fillMs:F0} ms; stacks {last.Stacks} "
                        + $"items {last.Items} stored bytes {last.StoredBytes} sha256 {last.StoredSha} canonical {last.ScratchCanonical} "
                        + $"serialize {last.SerializeMs:F1} ms load-copy {last.LoadCopyMs:F1} ms");
                    if (last.StoredSha != last.LiveSha) return $"FAIL {d.Prefab} tier {tier}: stored bytes differ from a fresh serialization";
                    // The reference content is the loaded copy (what a restart reads); the in-memory original may differ by the
                    // durability rounding only, which is logged, not failed.
                    if (last.Canonical != last.ScratchCanonical) Log($"{d.Prefab} tier {tier}: in-memory and loaded copy differ (durability rounding, LIMITS.md section 8)");
                    if (last.ScratchStacks != last.Stacks) return $"FAIL {d.Prefab} tier {tier}: a loaded copy has {last.ScratchStacks} stacks, not {last.Stacks}";
                    if (last.Stacks != Plugin.Capacity(tier) && last.Stacks != last.Rows * Plugin.Width)
                        return $"FAIL {d.Prefab} tier {tier}: {last.Stacks} stacks after filling {Plugin.Capacity(tier)} slots";
                    if (!Warehouse.CanUpgrade(c)) break;
                    int before = last.Stacks;
                    if (Warehouse.RaiseAsOwner(c, "selftest") < 0) return $"FAIL {d.Prefab}: raise from tier {tier} refused";
                    if (c.GetInventory().NrOfItems() != before) return $"FAIL {d.Prefab}: upgrade changed the stack count";
                }
                zdo.Set(ShaKey, last.StoredSha);
                zdo.Set(CanonKey, last.ScratchCanonical);
                zdo.Set(StacksKey, last.Stacks);
            }
            return "SAVE";
        }

        static string Verify(List<ZDO> found)
        {
            Log($"phase 2: found {found.Count} self-test piece(s); checking contents after restart");
            var fails = new List<string>();
            var seen = new HashSet<string>();
            foreach (var zdo in found)
            {
                var d = PrefabDef(zdo.GetPrefab());
                string name = d?.Prefab ?? zdo.GetPrefab().ToString();
                seen.Add(name);
                byte[] stored = zdo.GetByteArray(ZDOVars.s_items);
                if (stored == null) { fails.Add(name + " has no stored items"); continue; }
                string sha;
                using (var h = System.Security.Cryptography.SHA256.Create()) sha = Dev.Hex(h.ComputeHash(stored));
                int rows = Mathf.Max(zdo.GetInt(Warehouse.RowsKey), 1);
                var inv = new Inventory("sstruct_verify", null, Plugin.Width, rows);
                var sw = Stopwatch.StartNew();
                inv.Load(new ZPackage(stored));
                double loadMs = sw.Elapsed.TotalMilliseconds;
                string canon = StatCommand.Canonical(inv);
                bool shaOk = sha == zdo.GetString(ShaKey), canonOk = canon == zdo.GetString(CanonKey);
                bool stacksOk = inv.NrOfItems() == zdo.GetInt(StacksKey);
                // Also as the game would: instantiate on this ZDO like ZNetScene.CreateObject and let Container.Load read it.
                string live = Instantiated(zdo, d, out int liveRows, out string liveCanon);
                Log($"{name} zdo {zdo.m_uid} tier {zdo.GetInt(Warehouse.TierKey)} rows {rows} stacks {inv.NrOfItems()} bytes {stored.Length} "
                    + $"sha256 {sha} (equal {shaOk}) canonical {canon} (equal {canonOk}) load {loadMs:F1} ms; as a game object: {live}");
                if (!shaOk && canonOk) Log($"{name}: raw bytes moved but the content is equal (durability x100 rounding, LIMITS.md section 8)");
                if (!canonOk) fails.Add(name + " canonical hash differs after restart");
                if (!stacksOk) fails.Add(name + " stack count differs after restart");
                if (live != "ok") fails.Add(name + " as a game object: " + live);
                else if (liveCanon != canon) fails.Add(name + " instantiated contents differ from the stored bytes");
            }
            foreach (var d in Settings.Sizes) if (!seen.Contains(d.Prefab)) fails.Add(d.Prefab + " self-test piece missing after restart");
            return fails.Count == 0 ? "PASS" : "FAIL " + string.Join("; ", fails);
        }

        static SizeDef PrefabDef(int hash)
        {
            foreach (var d in Settings.Sizes) if (d.Prefab.GetStableHashCode() == hash) return d;
            return null;
        }

        static string Instantiated(ZDO zdo, SizeDef d, out int rows, out string canon)
        {
            rows = 0; canon = null;
            if (d == null || !Pieces.Prefab(d.Size)) return "prefab not registered";
            var existing = ZNetScene.instance.FindInstance(zdo);
            GameObject go;
            if (existing) go = existing.gameObject;
            else
            {
                ZNetView.m_useInitZDO = true;
                ZNetView.m_initZDO = zdo;
                go = Object.Instantiate(Pieces.Prefab(d.Size), zdo.GetPosition(), zdo.GetRotation());
                ZNetView.m_initZDO = null;
                ZNetView.m_useInitZDO = false;
            }
            var c = go.GetComponentInChildren<Container>();
            if (!c || c.GetInventory() == null) return "no container";
            ContainerLoad.Invoke(c, null);
            rows = c.GetInventory().GetHeight();
            canon = StatCommand.Canonical(c.GetInventory());
            int want = Warehouse.WantedRows(c);
            return rows == want ? "ok" : $"rows {rows}, expected {want}";
        }
    }
}
