// 0.6.0 tasks E and F, game side. Admin console commands that work on the SERVER's backup folder and ZDOs, so they need
// no healthy building on the client: the client sends one routed RPC (Names.Rpc*), the server checks adminlist.txt
// (ZNet.IsAdmin(hostName), game code decomp/ZNet.cs 3003; the server console itself is always allowed), decides with
// Logic/RestoreRules, acts on the ZDO and answers with text (Names.RpcBackupsReply -> Console). A dedicated server has no
// Container instances (LIMITS.md 9), so everything here reads and writes ZDOs: `items` bytes (the game's own format), sstruct_rows.
//  - sstruct_backups [filter]             list copies: id, prefab, age, stacks, tier/rows, sha prefix
//  - sstruct_restore <id> [copy] [force]  write copy N (0 = newest) of building <id> into the HOVERED EMPTY building of ours
//  - sstruct_spill <id> [copy]            put copy N's items into CargoCrate crates at the admin's feet (vanilla chests; no mod needed to open)
//  - sstruct_evacuate [all]               move the hovered building's (or every building's) items into crates OUTSIDE it, in front of its
//                                          door (Logic/CratePlan; 0.6.2: 0.6.0-0.6.1 laid them inside the solid shell), after a forced
//                                          backup copy; the building is left empty so the mod can be removed without loss
// Writing a ZDO from the server: ZDO.Set has no owner check (decomp/ZDO.cs 462-468) and bumps DataRevision; the server first takes
// ownership (SetOwner) so the client that had it stops saving; its Container.Load then reads the new bytes on its 1 s poll
// (Container.cs 479-500) and ReleaseNearbyZDOS hands ownership back within 2 s (ZDOMan.cs 936-962). [game code]
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using HarmonyLib;
using Jotunn.Entities;
using StorageStructures.Logic;
using UnityEngine;

namespace StorageStructures
{
    public static class Rescue
    {
        static bool registered;

        [HarmonyPatch(typeof(Game), "Start")]
        static class GameStart
        {
            static void Postfix() => Register();
        }

        public static void Register()
        {
            if (registered || ZRoutedRpc.instance == null) return;
            registered = true;
            ZRoutedRpc.instance.Register<string>(Names.RpcBackups, RPC_Backups);
            ZRoutedRpc.instance.Register<string>(Names.RpcBackupsReply, RPC_Reply);
            ZRoutedRpc.instance.Register<ZDOID, string, int, bool>(Names.RpcRestore, RPC_Restore);
            ZRoutedRpc.instance.Register<string, int, Vector3>(Names.RpcSpill, RPC_Spill);
            ZRoutedRpc.instance.Register<ZDOID, bool>(Names.RpcEvacuate, RPC_Evacuate);
        }

        // ---- plumbing ----
        static bool IsServer => ZNet.instance && ZNet.instance.IsServer();

        static bool Admin(long sender)
        {
            if (!IsServer) return false;
            if (sender == ZDOMan.GetSessionID()) return true;   // the server's own console
            var peer = ZNet.instance.GetPeer(sender);
            return peer != null && peer.m_socket != null && ZNet.instance.IsAdmin(peer.m_socket.GetHostName());
        }

        static void Reply(long to, string text)
        {
            Plugin.Log.LogInfo("rescue: " + text.Replace("\n", " | "));
            if (to == ZDOMan.GetSessionID()) { RPC_Reply(to, text); return; }   // 0.8.0: the local path goes through RPC_Reply too, so the panel hears it on a host
            ZRoutedRpc.instance.InvokeRoutedRPC(to, Names.RpcBackupsReply, text);
        }

        // 0.8.0: the storage window's admin panel (UI/AdminPanelView.cs) listens too; a panel list answer (AdminPanel.IsListReply) is
        // for the panel only and is not printed to the console. Command replies print exactly as before.
        public static event Action<string> Replied;

        static void RPC_Reply(long sender, string text)
        {
            bool panelOnly = AdminPanel.IsListReply(text);
            if (!panelOnly && Console.instance) Console.instance.Print(text);
            else if (!panelOnly) Plugin.Log.LogInfo(text);
            try { Replied?.Invoke(text); } catch (Exception ex) { Plugin.Log.LogWarning("rescue: a reply listener failed: " + ex.Message); }
        }

        static void Send(string rpc, params object[] args)
        {
            if (ZRoutedRpc.instance == null) return;
            ZRoutedRpc.instance.InvokeRoutedRPC(IsServer ? ZDOMan.GetSessionID() : ServerPeer(), rpc, args);
        }

        static long ServerPeer()
        {
            var peers = ZNet.instance.GetConnectedPeers();
            return peers.Count > 0 ? peers[0].m_uid : 0L;
        }

        // Stacks in an `items` byte array without parsing it (int32 version, uint16 count: Inventory.Save, game code).
        public static int StacksOf(byte[] items) => items != null && items.Length >= 6 ? BitConverter.ToUInt16(items, 4) : 0;

        static byte[] EmptyItems()
        {
            var pkg = new ZPackage();
            new Inventory("sstruct_empty", null, Plugin.Width, 1).Save(pkg);
            return pkg.GetArray();
        }

        // Find copy `index` (0 = newest) of building `id`; error text when absent or unreadable.
        static BackupRecord Find(string id, int index, out string error)
        {
            error = null;
            var mine = new List<(string path, BackupRecord rec, string err)>();
            foreach (var e in Backups.List())
                if (Journal.ParseFileName(Path.GetFileName(e.path), out var fid, out _) && fid == id) mine.Add(e);
            if (mine.Count == 0) { error = "none"; return null; }
            if (index < 0 || index >= mine.Count) { error = $"building {id} has {mine.Count} copies (0..{mine.Count - 1})"; return null; }
            if (mine[index].rec == null) { error = mine[index].err; return null; }
            return mine[index].rec;
        }

        // ---- sstruct_backups ----
        static void RPC_Backups(long sender, string filter)
        {
            if (!Admin(sender)) { Reply(sender, RestoreRules.Message(RestoreVerdict.NotAdmin, null, "")); return; }
            // 0.8.0: the admin panel asks for ONE building's copies on this same RPC with a "panel:<id>" filter (Logic/AdminPanel.cs);
            // the answer is the panel's line format on the same reply RPC. The console command's plain filter is unchanged.
            if (AdminPanel.IsListRequest(filter, out string panelId)) { Reply(sender, PanelList(panelId)); return; }
            var sb = new StringBuilder();
            var now = DateTime.UtcNow;
            int n = 0;
            foreach (var e in Backups.List())
            {
                string name = Path.GetFileName(e.path);
                if (!string.IsNullOrEmpty(filter) && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                n++;
                if (e.rec == null) { sb.AppendLine($"{name}: CANNOT READ ({e.error})"); continue; }
                var r = e.rec;
                var age = now - r.Utc;
                string ago = age.TotalHours >= 48 ? $"{age.TotalDays:0.#} d" : age.TotalMinutes >= 120 ? $"{age.TotalHours:0.#} h" : $"{age.TotalMinutes:0} min";
                bool alive = ZDOMan.instance?.GetZDO(new ZDOID(r.ZdoUser, r.ZdoId)) != null;
                sb.AppendLine($"{(DropGuard.IsHeldPath(e.path) ? "HELD " : "")}{r.Id} {r.Prefab} {ago} ago: {r.Stacks} stacks, tier {r.Tier}, rows {r.Rows}, data v{r.DataVersion}, mod {r.ModVersion}, sha {r.ShaHex.Substring(0, 12)}{(alive ? "" : " (building no longer in the world)")}");
            }
            sb.Append($"{n} copies in {Backups.Dir()} (HELD = kept after a sudden drop, in {DropGuard.HeldFolder}/, never rotated out; written {Backups.Written}, failed {Backups.Failed}, {Backups.Known} buildings known).");
            Reply(sender, sb.ToString());
        }

        static string PanelList(string id)
        {
            var entries = new List<CopyEntry>();
            int i = 0;
            foreach (var e in Backups.List())
            {
                if (!Journal.ParseFileName(Path.GetFileName(e.path), out var fid, out var utc) || fid != id) continue;
                // Index = position among this building's copies in Backups.List order (newest first by file name), the same index Find uses.
                entries.Add(new CopyEntry { Index = i, Utc = e.rec?.Utc ?? utc, Stacks = e.rec?.Stacks ?? -1, ShaPrefix = e.rec != null ? e.rec.ShaHex.Substring(0, 12) : "unreadable", Held = DropGuard.IsHeldPath(e.path) });
                i++;
            }
            return AdminPanel.EncodeList(id, entries);
        }

        // ---- sstruct_restore ----
        static void RPC_Restore(long sender, ZDOID target, string id, int copy, bool force)
        {
            var f = new RestoreFacts { Admin = Admin(sender), Force = force };
            BackupRecord rec = null;
            if (f.Admin)
            {
                rec = Find(id, copy, out string err);
                if (rec == null) { if (err == "none") f.BackupFound = false; else f.CopyError = err; }
            }
            var zdo = ZDOMan.instance?.GetZDO(target);
            f.TargetExists = zdo != null;
            SizeDef def = null;
            if (zdo != null)
            {
                foreach (var d in Settings.Sizes) if (d.Prefab.GetStableHashCode() == zdo.GetPrefab()) def = d;
                f.TargetIsOurs = def != null;
                f.TargetStacks = StacksOf(zdo.GetByteArray(ZDOVars.s_items));
                f.TargetInUse = zdo.GetInt(ZDOVars.s_inUse) == 1;
                f.TargetDataVersion = zdo.GetInt(DataGate.DataKey, 0);
                if (def != null) f.TargetMaxRows = Plugin.Rows(Tiers.Max(def.Size));
            }
            if (rec != null)
            {
                var src = ZDOMan.instance.GetZDO(new ZDOID(rec.ZdoUser, rec.ZdoId));
                f.SourceExists = src != null;
                f.SourceStacks = src != null ? StacksOf(src.GetByteArray(ZDOVars.s_items)) : 0;
                f.SameBuilding = src != null && zdo != null && src.m_uid == zdo.m_uid;
                try { f.CopyRows = ItemBytes.RowsUsed(ItemBytes.Parse(rec.Items)); } catch (Exception ex) { f.CopyError = ex.Message; }
            }
            var v = RestoreRules.Decide(f, DataVersion.Current);
            if (v != RestoreVerdict.Ok) { Reply(sender, "sstruct_restore: " + RestoreRules.Message(v, f, id)); return; }
            // 0.8.2: what the building holds now is saved BEFORE it is overwritten; no copy, no restore.
            string savedFirst = "";
            if (RestoreRules.NeedsCopyFirst(f))
            {
                var pre = Backups.CopyNow(zdo, out string preDetail);
                if (!RestoreRules.OverwriteMayProceed(pre))
                {
                    string refusal = "sstruct_restore: " + RestoreRules.PreCopyFailed(f.TargetStacks, preDetail);
                    Plugin.Log.LogWarning(refusal);
                    Reply(sender, refusal);
                    return;
                }
                savedFirst = RestoreRules.SavedFirst(f.TargetStacks, preDetail);
            }
            Backups.Expect(zdo);   // safe-r1 B: the server's own write is not a drop
            zdo.SetOwner(ZDOMan.GetSessionID());
            zdo.Set(Warehouse.RowsKey, Math.Max(zdo.GetInt(Warehouse.RowsKey), f.CopyRows));
            zdo.Set(ZDOVars.s_items, rec.Items);
            string line = $"sstruct_restore: {RestoreRules.Message(v, f, id)}: {rec.Stacks} stacks from {id} copy {copy} ({rec.Utc:yyyy-MM-dd HH:mm}Z, sha {rec.ShaHex.Substring(0, 12)}) into {def.Prefab} {zdo.m_uid}"
                + (force ? $" FORCE by {sender}: target held {f.TargetStacks}, source holds {f.SourceStacks}" : "") + savedFirst;
            Plugin.Log.LogWarning(line);
            Reply(sender, line);
            Backups.TryCopy(zdo, force: true);
        }

        // ---- sstruct_spill ----
        static void RPC_Spill(long sender, string id, int copy, Vector3 at)
        {
            var f = new RestoreFacts { Admin = Admin(sender) };
            BackupRecord rec = null;
            if (f.Admin) { rec = Find(id, copy, out string err); if (rec == null) { if (err == "none") f.BackupFound = false; else f.CopyError = err; } }
            var v = RestoreRules.DecideSpill(f);
            if (v != RestoreVerdict.Ok) { Reply(sender, "sstruct_spill: " + RestoreRules.Message(v, f, id)); return; }
            // Unchanged since 0.6.0: rows of 4 in WORLD axes starting 1 m in front of `at` (the player's position + 2 m forward).
            int crates = Crates(rec.Items, (count, i) => at + new Vector3(((i % 4) - 1.5f) * 1.2f, 0.3f, (i / 4) * 1.2f + 1f), out string why);
            string line = crates < 0 ? $"sstruct_spill: refused: {why}" : $"sstruct_spill: {rec.Stacks} stacks from {id} copy {copy} placed in {crates} crate(s) at {at} by {sender}. The copy stays on disk.";
            Plugin.Log.LogWarning(line);
            Reply(sender, line);
        }

        // Spawn CargoCrate ZDOs holding the items (repacked by ItemBytes.Repack into the crate's own grid; bytes copied verbatim).
        // The crate is a vanilla Container: any client opens it without this mod. Done as ZDOs (no instance on a dedicated server):
        // the same fields ZNetView.Awake sets for a new object (Persistent, Type, Distant, prefab, rotation; decomp/ZNetView.cs 90-95).
        // `place(count, i)` gives crate i's world position once the crate count is known; the callers decide where (0.6.2).
        public static int Crates(byte[] items, Func<int, int, Vector3> place, out string why)
        {
            why = null;
            var prefab = ZNetScene.instance ? ZNetScene.instance.GetPrefab(Names.Crate) : null;
            var nv = prefab ? prefab.GetComponent<ZNetView>() : null;
            var cc = prefab ? prefab.GetComponent<Container>() : null;
            if (!prefab || !nv || !cc) { why = $"the game has no {Names.Crate} container prefab"; return -1; }
            List<byte[]> parts;
            try { parts = ItemBytes.Repack(items, cc.m_width * cc.m_height, cc.m_width); }
            catch (Exception ex) { why = "items unreadable: " + ex.Message; return -1; }
            int hash = Names.Crate.GetStableHashCode();
            for (int i = 0; i < parts.Count; i++)
            {
                var pos = place(parts.Count, i);
                var z = ZDOMan.instance.CreateNewZDO(pos, hash);
                z.Persistent = nv.m_persistent; z.Type = nv.m_type; z.Distant = nv.m_distant;
                z.SetPrefab(hash);
                z.SetRotation(Quaternion.Euler(0f, (i * 37) % 360, 0f));
                z.Set(ZDOVars.s_addedDefaultItems, true);
                z.Set(ZDOVars.s_items, parts[i]);
            }
            return parts.Count;
        }

        // ---- sstruct_evacuate ----
        static void RPC_Evacuate(long sender, ZDOID target, bool all)
        {
            if (!Admin(sender)) { Reply(sender, RestoreRules.Message(RestoreVerdict.NotAdmin, null, "")); return; }
            var list = new List<ZDO>();
            if (all) { Backups.Rescan(); foreach (var z in Backups.KnownZdos) list.Add(z); }
            else { var z = ZDOMan.instance?.GetZDO(target); if (z != null) list.Add(z); }
            if (list.Count == 0) { Reply(sender, "sstruct_evacuate: look at one of our buildings, or add `all`."); return; }
            var sb = new StringBuilder();
            int done = 0, crates = 0, written = 0, held = 0, none = 0;
            foreach (var z in list)
            {
                // 0.8.0: the go-ahead is Logic/EvacuateRules over a three-way copy outcome (Backups.CopyNow). 0.6.0-0.7.0 read
                // Backups.TryCopy's false as a failure, but it is also false when the contents equal the last copy, so a building
                // whose copy was already on disk answered "backup copy FAILED" (the author, 12/17).
                var f = new EvacuateFacts { Admin = true, BackupsOn = Backups.Enabled.Value };
                SizeDef def = null; foreach (var d in Settings.Sizes) if (d.Prefab.GetStableHashCode() == z.GetPrefab()) def = d;
                f.Ours = def != null;
                var items = z.GetByteArray(ZDOVars.s_items);
                f.Stacks = StacksOf(items);
                f.InUse = z.GetInt(ZDOVars.s_inUse) == 1;
                string detail = null;
                if (f.Ours && f.Stacks > 0 && !f.InUse) f.Copy = Backups.CopyNow(z, out detail);
                var v = EvacuateRules.Decide(f);
                if (v != EvacuateVerdict.Ok) { sb.AppendLine($"{z.m_uid}: {EvacuateRules.Message(v, f)}"); continue; }
                if (f.Copy == CopyOutcome.Written) written++; else if (f.Copy == CopyOutcome.IdenticalHeld) held++; else none++;
                Plugin.Log.LogInfo($"sstruct_evacuate: {z.m_uid}: {EvacuateRules.CopyNote(f.Copy, f.BackupsOn)}{(detail != null ? " (" + detail + ")" : "")}");
                // 0.6.2: outside the shell, in front of the door, using this size's footprint and the building's own yaw (pure arithmetic in
                // Logic/CratePlan, tests/CrateTests.cs). Height = base + CratePlan.Lift as before; sloped ground is not probed.
                Vector3 at = z.GetPosition(); float yaw = z.GetRotation().eulerAngles.y;
                List<CrateSpot> spots = null;
                int n = Crates(items, (count, i) =>
                {
                    if (spots == null) spots = CratePlan.Positions(def.W, def.D, yaw, count);
                    return at + new Vector3(spots[i].X, spots[i].Y, spots[i].Z);
                }, out string why);
                if (n < 0) { sb.AppendLine($"{z.m_uid}: {why}; untouched."); continue; }
                Backups.Expect(z);   // safe-r1 B: the server's own write is not a drop
                z.SetOwner(ZDOMan.GetSessionID());
                z.Set(ZDOVars.s_items, EmptyItems());
                done++; crates += n;
                sb.AppendLine($"{z.m_uid}: {StacksOf(items)} stacks -> {n} crate(s) outside, in front of its door ({EvacuateRules.CopyNote(f.Copy, f.BackupsOn)}).");
            }
            sb.Append(EvacuateRules.Closing(done, crates, sender, written, held, none));
            Plugin.Log.LogWarning(sb.ToString().Replace("\n", " | "));
            Reply(sender, sb.ToString());
        }

        // ---- client side: what each command sends ----
        public static ZDOID Hovered()
        {
            var c = Dev.Hovered();
            var zdo = c ? Warehouse.Zdo(c) : null;
            return zdo?.m_uid ?? ZDOID.None;
        }

        public static void AskBackups(string filter) => Send(Names.RpcBackups, filter ?? "");
        public static void AskRestore(string id, int copy, bool force) => Send(Names.RpcRestore, Hovered(), id, copy, force);
        public static void AskSpill(string id, int copy, Vector3 at) => Send(Names.RpcSpill, id, copy, at);
        public static void AskEvacuate(bool all) => Send(Names.RpcEvacuate, Hovered(), all);

        // 0.8.0: the admin panel's sends (UI/AdminPanelView.cs): the OPEN building by its ZDOID instead of the hovered one, the same
        // RPCs, never `all`; force only for a restore the admin confirmed as an overwrite (0.8.2, AdminPanel.RestoreOverwrites). The server checks adminlist.txt on each exactly as for the commands (Admin(sender) above).
        public static void AskPanelList(ZDOID building) => Send(Names.RpcBackups, AdminPanel.ListRequest(Journal.IdOf(building.UserID, building.ID)));
        public static void AskRestoreInto(ZDOID building, int copy, bool overwrite) => Send(Names.RpcRestore, building, Journal.IdOf(building.UserID, building.ID), copy, overwrite);
        public static void AskEvacuateOne(ZDOID building) => Send(Names.RpcEvacuate, building, false);
    }
}

namespace StorageStructures
{
    // Admin commands (not cheats: the server checks adminlist.txt itself; a non-admin gets a refusal line). Always registered.
    public sealed class BackupsCommand : ConsoleCommand
    {
        public override string Name => Logic.Names.CmdBackups;
        public override string Help => "sstruct_backups [filter]: list the server's backup copies of Storage Structures buildings (admin)";
        public override void Run(string[] args) => Rescue.AskBackups(args.Length > 0 ? args[0] : "");
    }

    public sealed class RestoreCommand : ConsoleCommand
    {
        public override string Name => Logic.Names.CmdRestore;
        public override string Help => "sstruct_restore <id> [copy] [force]: write backup copy N (0 = newest, numbered as sstruct_backups lists them, HELD copies included) of building <id> into the hovered EMPTY building (admin). A HELD copy is the one kept when the building suddenly lost most of its stacks; sstruct_backups marks it HELD.";
        public override void Run(string[] args) => Run(args, null);
        public override void Run(string[] args, Terminal context)
        {
            if (args.Length < 1) { Dev.Say(context, Help); return; }
            int copy = args.Length > 1 && int.TryParse(args[1], out int c) ? c : 0;
            bool force = System.Array.IndexOf(args, "force") >= 0;
            if (Rescue.Hovered() == ZDOID.None) { Dev.Say(context, "sstruct_restore: look at one of our buildings first."); return; }
            Rescue.AskRestore(args[0], copy, force);
        }
    }

    public sealed class SpillCommand : ConsoleCommand
    {
        public override string Name => Logic.Names.CmdSpill;
        public override string Help => "sstruct_spill <id> [copy]: put backup copy N's items into vanilla crates at your feet (admin; works without a usable building)";
        public override void Run(string[] args) => Run(args, null);
        public override void Run(string[] args, Terminal context)
        {
            if (args.Length < 1) { Dev.Say(context, Help); return; }
            int copy = args.Length > 1 && int.TryParse(args[1], out int c) ? c : 0;
            var p = Player.m_localPlayer;
            if (!p) { Dev.Say(context, "sstruct_spill: needs a player in the world (run it from a client as admin)."); return; }
            Rescue.AskSpill(args[0], copy, p.transform.position + p.transform.forward * 2f);
        }
    }

    public sealed class EvacuateCommand : ConsoleCommand
    {
        public override string Name => Logic.Names.CmdEvacuate;
        public override string Help => "sstruct_evacuate [all]: move the hovered building's items (or every building's) into vanilla crates outside it, in front of its door, after a backup copy, so the mod can be removed (admin)";
        public override void Run(string[] args) => Run(args, null);
        public override void Run(string[] args, Terminal context)
        {
            bool all = args.Length > 0 && args[0] == "all";
            if (!all && Rescue.Hovered() == ZDOID.None) { Dev.Say(context, "sstruct_evacuate: look at one of our buildings, or add `all`."); return; }
            Rescue.AskEvacuate(all);
        }
    }
}
