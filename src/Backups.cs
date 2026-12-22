// 0.6.0 task D. A copy of every building's contents OUTSIDE the world file, on the SERVER only (headless: Jotunn
// GUIManager.IsHeadless, the same test SelfTest uses; a client never writes). One file per copy in [Backups] Folder (default
// BepInEx/config/StorageStructures/backups), format Logic/Journal.cs, keeping the last N copies per building; written when the
// contents changed and the interval passed (Journal.Due), and forced at every world save (ZNet.WorldSaveStarted, public static
// Action, game code decomp/ZNet.cs 167/1701) and on shutdown. Reading the contents is a plain ZDO read (GetByteArray(s_items)):
// a DEDICATED server instantiates NO objects (its reference position is parked at 1e6, LIMITS.md 9), so the journal works on the
// ZDOs themselves: ZDOMan.m_objectsByID is scanned for our three prefab hashes every RescanSeconds (and at every save), and the
// known buildings are checked once a second. Tier/rows come from the ZDO keys, never from a Container. Nothing is patched.
// Writes are atomic (temp file in the same folder + File.Move/Replace) and NEVER block play: any exception is logged once per
// building and the loop goes on. Bound: LIMITS.md section 6 worst case 86.4 KB (2,400 all-crafted stacks) + 128 B header, times N
// copies, per building: N=5 -> about 432 KB per warehouse; 100 warehouses -> about 42 MB. Pruning removes the oldest copies only
// after a successful write, so a building that vanished from the world keeps its last copies forever.
// 0.6.1: the "last copy" memory of a building is seeded from its newest file on disk on the first look after a process start
// (Journal.Seed), so a restart with nothing changed writes no duplicate copy (0.6.0 wrote one per building per start).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using StorageStructures.Logic;
using UnityEngine;

namespace StorageStructures
{
    public static class Backups
    {
        public static ConfigEntry<bool> Enabled;
        public static ConfigEntry<string> Folder;
        public static ConfigEntry<int> Keep;
        public static ConfigEntry<int> IntervalSeconds;
        public static ConfigEntry<bool> DropGuardOn;     // safe-r1 B
        public static ConfigEntry<int> HeldMax;
        // safe-r1 B: the last `items` array seen per building and its stack count; restore/evacuate writes the server expects.
        static readonly Dictionary<ZDOID, KeyValuePair<byte[], int>> seen = new Dictionary<ZDOID, KeyValuePair<byte[], int>>();
        static readonly ExpectedWrites expected = new ExpectedWrites();
        public static int Held;

        // ZDOMan.m_objectsByID (private Dictionary<ZDOID, ZDO>): every ZDO the server holds, loaded or not (game code decomp/ZDOMan.cs 91).
        static readonly HarmonyLib.AccessTools.FieldRef<ZDOMan, Dictionary<ZDOID, ZDO>> ObjectsById =
            HarmonyLib.AccessTools.FieldRefAccess<ZDOMan, Dictionary<ZDOID, ZDO>>("m_objectsByID");
        static readonly Dictionary<int, SizeDef> ByHash = new Dictionary<int, SizeDef>();
        static readonly List<ZDO> known = new List<ZDO>();
        public const float RescanSeconds = 30f;
        static float sinceScan = RescanSeconds;
        static readonly Dictionary<ZDOID, CopyState> last = new Dictionary<ZDOID, CopyState>();
        static bool running, seedWarned;
        public static int Written, Failed;   // counters for the log / sstruct_backups

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind(Names.CfgBackups, Names.CfgBackupsOn, true,
                "Server only: write a copy of each building's stored items to a file whenever they change (debounced) and at every world save, so the items can be restored (sstruct_restore) or dropped (sstruct_spill) even if the mod fails to load later.");
            Folder = config.Bind(Names.CfgBackups, Names.CfgBackupsFolder, "",
                "Folder for the copies. Blank = BepInEx/config/StorageStructures/backups. Relative paths are under the BepInEx config folder.");
            Keep = config.Bind(Names.CfgBackups, Names.CfgBackupsKeep, 5, new ConfigDescription(
                "How many copies to keep per building (oldest removed after a new one is written; a building gone from the world keeps its copies).", new AcceptableValueRange<int>(1, 100)));
            IntervalSeconds = config.Bind(Names.CfgBackups, Names.CfgBackupsInterval, 60, new ConfigDescription(
                "At most one copy per building per this many seconds while its contents keep changing (a world save or shutdown always writes a copy if anything changed).", new AcceptableValueRange<int>(5, 3600)));
            DropGuardOn = config.Bind(Names.CfgBackups, Names.CfgBackupsDropGuard, true,
                "Server only: when a building suddenly loses most of its stacks (from 10 or more to none, or more than half at once) and the server did not do it itself (restore, evacuate), log a warning and keep the contents from just before as a HELD copy in the 'held' folder beside the copies. Held copies are never removed by the normal rotation; sstruct_backups lists them and sstruct_restore can put one back.");
            HeldMax = config.Bind(Names.CfgBackups, Names.CfgBackupsHeld, DropGuard.DefaultHeld, new ConfigDescription(
                "How many held copies to keep per building (oldest held removed first when a new one is kept).", new AcceptableValueRange<int>(1, 20)));
        }

        public static string Dir()
        {
            string f = Folder?.Value?.Trim();
            if (string.IsNullOrEmpty(f)) return Path.Combine(Paths.ConfigPath, "StorageStructures", "backups");
            return Path.IsPathRooted(f) ? f : Path.Combine(Paths.ConfigPath, f);
        }

        // Called from Plugin.Awake under Guard (Part.Backups). Starts the server loop when the world is up.
        public static void Start(MonoBehaviour host)
        {
            if (!Jotunn.Managers.GUIManager.IsHeadless()) { Plugin.Log.LogInfo("Backups: client, nothing to write."); return; }
            ZNet.WorldSaveStarted += () => Sweep(force: true, why: "world save");
            host.StartCoroutine(Loop());
        }

        static IEnumerator Loop()
        {
            if (running) yield break;
            running = true;
            foreach (var d in Settings.Sizes) ByHash[d.Prefab.GetStableHashCode()] = d;
            Plugin.Log.LogInfo($"Backups: {(Enabled.Value ? "on" : "off")}, folder {Dir()}, keep {Keep.Value}, interval {IntervalSeconds.Value} s.");
            var wait = new WaitForSeconds(1f);
            while (true)
            {
                yield return wait;
                if (!Enabled.Value || !ZNet.instance || !ZNet.instance.IsServer() || ZDOMan.instance == null) continue;
                sinceScan += 1f;
                try { Sweep(force: false, why: null); }
                catch (Exception ex) { Plugin.Log.LogError($"Backups: sweep failed: {ex.Message}"); }
            }
        }

        // Every building ZDO of ours (rescanned every RescanSeconds or when forced): copy when due.
        public static void Sweep(bool force, string why)
        {
            if (!Enabled.Value || ZDOMan.instance == null) return;
            if (force || sinceScan >= RescanSeconds) Rescan();
            int n = 0;
            foreach (var zdo in known)
                if (zdo != null && zdo.IsValid() && TryCopy(zdo, force)) n++;
            if (why != null && n > 0) Plugin.Log.LogInfo($"Backups: {n} building(s) copied at {why}.");
        }

        // Full pass over every ZDO: our prefab hashes only. Cost grows with the world's ZDO count [not measured; a field read per ZDO].
        public static void Rescan()
        {
            sinceScan = 0f;
            known.Clear();
            var all = ObjectsById(ZDOMan.instance);
            if (all == null) return;
            foreach (var zdo in all.Values)
                if (zdo != null && ByHash.ContainsKey(zdo.GetPrefab())) known.Add(zdo);
        }

        public static int Known => known.Count;
        public static IEnumerable<ZDO> KnownZdos => new List<ZDO>(known);

        public static bool TryCopy(ZDO zdo, bool force)
        {
            if (zdo == null) return false;
            var bytes = zdo.GetByteArray(ZDOVars.s_items);
            if (bytes == null || bytes.Length < 6) return false;   // never written yet (an empty container has 6 bytes)
            WatchDrop(zdo, bytes);
            if (!last.TryGetValue(zdo.m_uid, out var l)) last[zdo.m_uid] = l = new CopyState();
            if (!l.Seeded) SeedFromDisk(l, Journal.IdOf(zdo.m_uid.UserID, zdo.m_uid.ID));
            var now = DateTime.UtcNow;
            // perf-r1: no SHA-256 while this building's items array is the one already settled (Journal.Look).
            var sha = Journal.Look(l, bytes, now, TimeSpan.FromSeconds(IntervalSeconds.Value), force, Journal.Sha256);
            if (sha == null) return false;
            try
            {
                var rec = Record(zdo, bytes, now);
                Write(rec);
                Journal.Written(l, bytes, sha, now);
                Written++;
                return true;
            }
            catch (Exception ex)
            {
                Failed++;
                if (!l.Warned) { l.Warned = true; Plugin.Log.LogError($"Backups: could not write a copy of {zdo.m_uid}: {ex.Message} (play continues; logged once until it works again)"); }
                return false;
            }
        }

        // safe-r1 B: a new items array whose stacks fell sharply (DropGuard.IsDrop) and that the server did not write itself: one Warning
        // and the PREVIOUS array kept as a held copy. Never changes the world. Any failure is logged and play goes on.
        static void WatchDrop(ZDO zdo, byte[] bytes)
        {
            int now = Rescue.StacksOf(bytes);
            bool had = seen.TryGetValue(zdo.m_uid, out var prev);
            seen[zdo.m_uid] = new KeyValuePair<byte[], int>(bytes, now);
            if (DropGuardOn == null || !DropGuardOn.Value) return;
            if (!had) { WatchAcrossRestart(zdo, now); return; }
            if (ReferenceEquals(prev.Key, bytes)) return;
            if (!DropGuard.IsDrop(prev.Value, now)) return;
            string id = Journal.IdOf(zdo.m_uid.UserID, zdo.m_uid.ID);
            if (expected.IsExpected(id, DateTime.UtcNow)) return;
            ByHash.TryGetValue(zdo.GetPrefab(), out var def);
            Plugin.Log.LogWarning(DropGuard.WarningLine(id, def?.Prefab ?? "building", prev.Value, now, zdo.GetOwner()));
            try { Plugin.Log.LogWarning("Storage Structures: held copy " + KeepHeld(zdo, prev.Key, id)); }
            catch (Exception ex) { Plugin.Log.LogError($"Storage Structures: could not keep a held copy of {id}: {ex.Message} (the normal copies are unchanged)."); }
        }

        // First look at a building since the process started: its id is new after a restart (DropGuard.Predecessor), so compare
        // with the newest copy at the same place under an older id. Reads the copy headers once per process (cached).
        static List<BackupRecord> diskIndex;
        static void WatchAcrossRestart(ZDO zdo, int now)
        {
            try
            {
                if (now >= DropGuard.MinStacks) return;
                if (diskIndex == null)
                {
                    diskIndex = new List<BackupRecord>();
                    foreach (var e in List()) if (e.rec != null) diskIndex.Add(e.rec);
                }
                ByHash.TryGetValue(zdo.GetPrefab(), out var def);
                if (def == null) return;
                var p = zdo.GetPosition();
                string id = Journal.IdOf(zdo.m_uid.UserID, zdo.m_uid.ID);
                var pred = DropGuard.Predecessor(diskIndex, def.Prefab, p.x, p.y, p.z, id,
                    old => { var parts = old.Split('_'); return parts.Length == 2 && long.TryParse(parts[0], out long u) && uint.TryParse(parts[1], out uint n) && ZDOMan.instance.GetZDO(new ZDOID(u, n)) != null; });
                if (pred == null || !DropGuard.IsDrop(pred.Stacks, now) || expected.IsExpected(id, DateTime.UtcNow)) return;
                Plugin.Log.LogWarning(DropGuard.RestartLine(id, pred.Id, def.Prefab, pred.Stacks, now));
                Plugin.Log.LogWarning("Storage Structures: held copy " + KeepHeld(zdo, pred.Items, id));
            }
            catch (Exception ex) { Plugin.Log.LogError($"Storage Structures: drop check after start failed for {zdo.m_uid}: {ex.Message} (play continues)."); }
        }

        // Called by restore and evacuate just before the server writes a building's items itself.
        public static void Expect(ZDO zdo) { if (zdo != null) expected.Mark(Journal.IdOf(zdo.m_uid.UserID, zdo.m_uid.ID), DateTime.UtcNow); }

        public static string HeldDir() => Path.Combine(Dir(), DropGuard.HeldFolder);

        // Writes `items` as a held copy (unless an identical held copy is on disk) and prunes held copies of this building to HeldMax.
        static string KeepHeld(ZDO zdo, byte[] items, string id)
        {
            string dir = HeldDir();
            Directory.CreateDirectory(dir);
            var files = Directory.GetFiles(dir, "*" + Journal.Extension);
            string same = Journal.HeldOnDisk(files, id, Journal.Sha256(items), File.ReadAllBytes, out _);
            if (same != null) return Path.GetFileName(same) + " (identical contents already held)";
            var rec = Record(zdo, items, DateTime.UtcNow);
            string final = Path.Combine(dir, Journal.FileName(rec.Id, rec.Utc));
            string tmp = final + ".tmp";
            File.WriteAllBytes(tmp, Journal.Encode(rec));
            if (File.Exists(final)) File.Delete(final);
            File.Move(tmp, final);
            Held++;
            foreach (var old in DropGuard.HeldToPrune(Directory.GetFiles(dir, "*" + Journal.Extension), id, HeldMax?.Value ?? DropGuard.DefaultHeld))
                try { File.Delete(old); } catch (Exception ex) { Plugin.Log.LogWarning($"Backups: could not prune held {Path.GetFileName(old)}: {ex.Message}"); }
            return $"{Path.GetFileName(final)}: {rec.Stacks} stacks kept in {dir}";
        }

        static int StacksInFile(string path) => Journal.Decode(File.ReadAllBytes(path)).Stacks;

        // 0.8.0 (sstruct_evacuate, Logic/EvacuateRules.cs): a copy NOW, with a three-way answer. Unlike TryCopy this never answers
        // "not due": if a verified copy of exactly these bytes is on disk (Journal.HeldOnDisk reads every copy of the building) the
        // answer is IdenticalHeld and nothing is written; otherwise a copy is written whatever the debounce says (Written), and a
        // write error or missing item bytes is Failed (logged as TryCopy logs it). The memory of the last copy is updated either way.
        public static CopyOutcome CopyNow(ZDO zdo, out string detail)
        {
            detail = null;
            if (zdo == null) { detail = "no building"; return CopyOutcome.Failed; }
            var bytes = zdo.GetByteArray(ZDOVars.s_items);
            if (bytes == null || bytes.Length < 6) { detail = "the building has no item bytes to copy"; return CopyOutcome.Failed; }
            if (!last.TryGetValue(zdo.m_uid, out var l)) last[zdo.m_uid] = l = new CopyState();
            l.Seeded = true;   // CopyNow reads the disk itself; no seed pass needed afterwards
            string id = Journal.IdOf(zdo.m_uid.UserID, zdo.m_uid.ID);
            var sha = Journal.Sha256(bytes);
            var now = DateTime.UtcNow;
            try
            {
                string dir = Dir();
                var files = Directory.Exists(dir) ? Directory.GetFiles(dir, "*" + Journal.Extension) : new string[0];
                string held = Journal.HeldOnDisk(files, id, sha, File.ReadAllBytes, out var heldUtc);
                if (held != null)
                {
                    l.Sha = sha; if (l.Utc == null || heldUtc > l.Utc) l.Utc = heldUtc;
                    detail = Path.GetFileName(held);
                    return CopyOutcome.IdenticalHeld;
                }
            }
            catch (Exception ex) { Plugin.Log.LogWarning($"Backups: could not read the existing copies of {id} ({ex.Message}); writing a new one."); }
            try
            {
                var rec = Record(zdo, bytes, now);
                detail = Path.GetFileName(Write(rec));
                l.Sha = sha; l.Utc = now; l.Warned = false;
                Written++;
                return CopyOutcome.Written;
            }
            catch (Exception ex)
            {
                Failed++;
                detail = ex.Message;
                Plugin.Log.LogError($"Backups: could not write a copy of {zdo.m_uid}: {ex.Message}");
                return CopyOutcome.Failed;
            }
        }

        // 0.6.1: first look after start: remember the newest copy on disk (Journal.Seed decides; this only reads the folder and the
        // file). Any failure is logged once per process and the building is treated as never copied (= 0.6.0 behaviour).
        static void SeedFromDisk(CopyState l, string id)
        {
            try
            {
                string dir = Dir();
                var files = Directory.Exists(dir) ? Directory.GetFiles(dir, "*" + Journal.Extension) : new string[0];
                string why = Journal.Seed(l, files, id, File.ReadAllBytes);
                if (why != null) Plugin.Log.LogWarning($"Backups: newest copy of {id} not usable ({why}); a new copy will be written.");
            }
            catch (Exception ex)
            {
                l.Seeded = true; l.Sha = null; l.Utc = null;
                if (!seedWarned) { seedWarned = true; Plugin.Log.LogWarning($"Backups: could not read the existing copies ({ex.Message}); copies are written as if none existed."); }
            }
        }

        // Header from the ZDO alone (no Container exists on a dedicated server).
        public static BackupRecord Record(ZDO zdo, byte[] bytes, DateTime utc)
        {
            int fmt = bytes.Length >= 4 ? BitConverter.ToInt32(bytes, 0) : 0;
            int stacks = bytes.Length >= 6 ? BitConverter.ToUInt16(bytes, 4) : 0;
            var p = zdo.GetPosition();
            ByHash.TryGetValue(zdo.GetPrefab(), out var def);
            int tier = def != null ? Tiers.Effective(def.Size, zdo.GetInt(Warehouse.TierKey)) : zdo.GetInt(Warehouse.TierKey);
            return new BackupRecord
            {
                Prefab = def?.Prefab ?? ("#" + zdo.GetPrefab()), ZdoUser = zdo.m_uid.UserID, ZdoId = zdo.m_uid.ID, X = p.x, Y = p.y, Z = p.z,
                Tier = tier, Rows = Math.Max(zdo.GetInt(Warehouse.RowsKey), Plugin.Rows(tier)), DataVersion = zdo.GetInt(DataGate.DataKey, 0),
                ModVersion = Plugin.Version, ItemFormat = fmt, Utc = utc, Stacks = stacks, Items = bytes,
            };
        }

        // Atomic: write to a temp file in the same folder, then move into place; then prune the oldest copies of this building.
        public static string Write(BackupRecord rec)
        {
            string dir = Dir();
            Directory.CreateDirectory(dir);
            string final = Path.Combine(dir, Journal.FileName(rec.Id, rec.Utc));
            string tmp = final + ".tmp";
            File.WriteAllBytes(tmp, Journal.Encode(rec));
            if (File.Exists(final)) File.Delete(final);
            File.Move(tmp, final);
            // safe-r1 C: while the newest copy is empty, the newest full copy is never pruned.
            foreach (var old in Journal.ToPrune(Directory.GetFiles(dir, "*" + Journal.Extension), rec.Id, Keep.Value, StacksInFile))
                try { File.Delete(old); } catch (Exception ex) { Plugin.Log.LogWarning($"Backups: could not prune {Path.GetFileName(old)}: {ex.Message}"); }
            return final;
        }

        // All copies on disk, newest first per building (for sstruct_backups / restore). Bad files are listed with their error.
        public static List<(string path, BackupRecord rec, string error)> List()
        {
            var result = new List<(string, BackupRecord, string)>();
            string dir = Dir();
            if (!Directory.Exists(dir)) return result;
            var files = new List<string>(Directory.GetFiles(dir, "*" + Journal.Extension));
            // safe-r1 D: held copies are listed with the others (one numbering, newest first by the time in the file name).
            if (Directory.Exists(HeldDir())) files.AddRange(Directory.GetFiles(HeldDir(), "*" + Journal.Extension));
            files.Sort((a, b) => StringComparer.Ordinal.Compare(Path.GetFileName(a), Path.GetFileName(b)));
            files.Reverse();
            foreach (var f in files)
            {
                if (!Journal.ParseFileName(Path.GetFileName(f), out _, out _)) continue;
                try { result.Add((f, Journal.Decode(File.ReadAllBytes(f)), null)); }
                catch (Exception ex) { result.Add((f, null, ex.Message)); }
            }
            return result;
        }
    }
}
