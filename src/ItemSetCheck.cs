// safe-r3: the join-time item-type check, game side (rule: Logic/ItemSet.cs). Each client sends the server the sorted set of the
// item-type hashes its ObjectDB knows (name.GetStableHashCode() over ObjectDB.m_items: the identity a stored stack carries,
// ItemDrop.ItemData.Save flag 0x40, and the key Inventory.Load looks up, game code); the server compares with its own set and
// answers with the verdict and the names of what the client lacks. Transport: the mod's own routed RPCs (Names.RpcItemSet,
// Names.RpcItemSetReply), registered at Game.Start like Rescue's. A poll coroutine recomputes the local digest (every second while
// unanswered, every 5 s after) so a set that changes later (a mod adding items after config sync) is checked again, and a server
// whose own set changes re-answers every peer it has heard from. Status feeds the write guard (WriteGuardHooks.Facts): Unknown or
// Mismatch = every building of ours read-only on this machine. A server (dedicated, host, single player) is its own reference.
// Never kicks, never disconnects. Logs: client Warning with up to 20 names + count and one centre message; server Warning with the
// peer's SESSION NUMBER only (never a player name, host name or id).
using System.Collections;
using System.Collections.Generic;
using BepInEx.Configuration;
using HarmonyLib;
using Jotunn.Configs;
using StorageStructures.Logic;
using UnityEngine;

namespace StorageStructures
{
    public static class ItemSetCheck
    {
        internal static ConfigEntry<bool> Enabled;
        static ZRoutedRpc registeredOn;                 // the session's ZRoutedRpc the RPCs were registered on (a new session makes a new one)
        static bool running, loggedOff, toldCentre;
        public static readonly ItemCheckState State = new ItemCheckState();
        public static int MissingCount;                 // from the last answer (for the refusal reason)
        static long serverDigest;                       // the server's own last digest (re-answer peers when it changes)
        static readonly Dictionary<long, int[]> peerSets = new Dictionary<long, int[]>();   // server: the last set each peer sent

        public static void Bind(ConfigFile config)
        {
            Enabled = config.Bind(Names.CfgGuards, Names.CfgGuardsItemSet, true, new ConfigDescription(
                "At join, compare each player's list of item types with the server's; a player whose game lacks item types the server has "
                + "sees every Storage Structures building as read-only (a save from that game would drop those stacks) until the lists match. "
                + "Nobody is kicked. OFF is logged at start. Server-synced and admin-only: the server's value decides on every client.",
                null, new ConfigurationManagerAttributes { IsAdminOnly = true }));
        }

        [HarmonyPatch(typeof(Game), "Start")]
        static class GameStart
        {
            static void Postfix() { Reset(); Register(); Start(); }
        }

        // Game.Start runs once per session (a new Game object and a new ZRoutedRpc each time): the standing of the last session must not
        // carry over to the next server, and the poll coroutine (owned by the old Game object) is gone.
        static void Reset()
        {
            State.Reset(); MissingCount = 0; serverDigest = 0; peerSets.Clear(); running = false; loggedOff = false; toldCentre = false;
        }

        public static void Register()
        {
            if (ZRoutedRpc.instance == null || ReferenceEquals(registeredOn, ZRoutedRpc.instance)) return;
            registeredOn = ZRoutedRpc.instance;
            ZRoutedRpc.instance.Register<long, int, ZPackage>(Names.RpcItemSet, RPC_ItemSet);
            ZRoutedRpc.instance.Register<long, int, int, int, ZPackage, int>(Names.RpcItemSetReply, RPC_ItemSetReply);
        }

        static void Start()
        {
            if (running || !Game.instance) return;
            running = true;
            if (IsServer && Enabled != null && !Enabled.Value) Plugin.Log.LogInfo(ItemCheck.OffLine(server: true));
            if (!IsServer && Enabled != null && !Enabled.Value) Plugin.Log.LogInfo(ItemCheck.OffLine(server: false));
            try { Step(); } catch (System.Exception ex) { Plugin.Log.LogWarning("Storage Structures: item-type check first step failed: " + ex.Message); }   // a server is clean at once; a client asks now when its peer is ready
            Game.instance.StartCoroutine(Poll());
        }

        static bool IsServer => ZNet.instance && ZNet.instance.IsServer();
        public static ItemSetStatus Status => State.Status;

        // The local set: every non-null entry of ObjectDB.m_items by the hash a stored stack carries.
        public static int[] LocalSet()
        {
            var db = ObjectDB.instance;
            if (db == null || db.m_items == null) return new int[0];
            var list = new List<int>(db.m_items.Count);
            foreach (var go in db.m_items) if (go) list.Add(go.name.GetStableHashCode());
            return ItemSet.Sorted(list);
        }

        static IEnumerator Poll()
        {
            var fast = new WaitForSeconds(1f); var slow = new WaitForSeconds(5f);
            while (true)
            {
                yield return State.Status == ItemSetStatus.Unknown ? fast : slow;
                if (!ZNet.instance || ZRoutedRpc.instance == null) { running = false; yield break; }
                try { Step(); }
                catch (System.Exception ex) { Plugin.Log.LogWarning("Storage Structures: item-type check step failed: " + ex.Message); }
            }
        }

        static void Step()
        {
            var set = LocalSet();
            long digest = ItemSet.Digest(set);
            if (IsServer)
            {
                ItemCheck.Tick(State, digest, Time.time, true, false, Enabled?.Value ?? true);
                if (digest != serverDigest && serverDigest != 0 && peerSets.Count > 0)
                {
                    Plugin.Log.LogInfo($"Storage Structures: this server's item set changed ({set.Length} types); re-answering {peerSets.Count} peer(s).");
                    foreach (var kv in new List<KeyValuePair<long, int[]>>(peerSets)) Answer(kv.Key, ItemSet.Digest(kv.Value), kv.Value, set);
                }
                serverDigest = digest;
                return;
            }
            var peer = ZNet.instance.GetServerPeer();
            var act = ItemCheck.Tick(State, digest, Time.time, false, peer != null && peer.IsReady(), Enabled?.Value ?? true);
            if (act == ItemCheckAction.Send && peer != null)
            {
                var pkg = new ZPackage();
                foreach (var h in set) pkg.Write(h);
                ZRoutedRpc.instance.InvokeRoutedRPC(peer.m_uid, Names.RpcItemSet, digest, set.Length, pkg);
                Plugin.Log.LogInfo($"Storage Structures: item-type check sent to the server: {set.Length} types, digest {digest:x16}.");
            }
            else if (act == ItemCheckAction.GiveUp) Plugin.Log.LogWarning(ItemCheck.GiveUpWarning);
        }

        // ---- server: a client's set arrives ----
        static void RPC_ItemSet(long sender, long digest, int count, ZPackage pkg)
        {
            if (!IsServer) return;
            var list = new List<int>(count < 0 ? 0 : count > 4096 ? 4096 : count);
            for (int i = 0; i < count && pkg.GetPos() < pkg.Size(); i++) list.Add(pkg.ReadInt());
            var client = ItemSet.Sorted(list);
            peerSets[sender] = client;
            Answer(sender, digest, client, LocalSet());
        }

        static void Answer(long peer, long digest, int[] client, int[] server)
        {
            var d = ItemCheck.ServerVerdict(Enabled?.Value ?? true, server, client);
            var names = new ZPackage();
            int shown = d.Missing.Count < ItemSet.NameLimit ? d.Missing.Count : ItemSet.NameLimit;
            names.Write(shown);
            var nameList = new List<string>(shown);
            for (int i = 0; i < shown; i++)
            {
                var go = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(d.Missing[i]) : null;
                string n = go ? go.name : d.Missing[i].ToString();
                nameList.Add(n); names.Write(d.Missing[i]); names.Write(n);
            }
            if (ItemCheck.ServerShouldWarn(d.Verdict)) Plugin.Log.LogWarning(ItemCheck.ServerWarning(peer, client.Length, server.Length, nameList, d.Missing.Count, d.Extra.Count));
            else if (d.Verdict == ItemSetVerdict.ExtraOnClient) Plugin.Log.LogInfo(ItemCheck.ExtraInfo(true, peer, d.Extra.Count));
            else Plugin.Log.LogInfo($"Storage Structures: item-type check for peer session {peer}: {d.Verdict} ({client.Length} types, server {server.Length}).");
            if (peer == ZDOMan.GetSessionID()) { RPC_ItemSetReply(peer, digest, (int)d.Verdict, server.Length, client.Length, names, d.Extra.Count); return; }
            ZRoutedRpc.instance.InvokeRoutedRPC(peer, Names.RpcItemSetReply, digest, (int)d.Verdict, server.Length, client.Length, names, d.Extra.Count);
        }

        // ---- client: the server's answer ----
        static void RPC_ItemSetReply(long sender, long digest, int verdictCode, int serverCount, int clientCount, ZPackage names, int extra)
        {
            var verdict = (ItemSetVerdict)verdictCode;
            var nameList = new List<string>();
            int shown = names.GetPos() < names.Size() ? names.ReadInt() : 0;
            for (int i = 0; i < shown && names.GetPos() < names.Size(); i++) { names.ReadInt(); nameList.Add(names.ReadString()); }
            int missing = verdict == ItemSetVerdict.MissingOnClient ? System.Math.Max(shown, serverCount - clientCount + extra) : 0;
            if (!ItemCheck.Answered(State, digest, verdict)) { Plugin.Log.LogInfo($"Storage Structures: item-type answer for an older set ignored ({verdict})."); return; }
            MissingCount = missing;
            switch (verdict)
            {
                case ItemSetVerdict.MissingOnClient:
                    Plugin.Log.LogWarning(ItemCheck.ClientWarning(verdict, clientCount, serverCount, nameList, missing, extra));
                    var p = Player.m_localPlayer;
                    if (p && !toldCentre) { toldCentre = true; p.Message(MessageHud.MessageType.Center, ItemCheck.ClientCentre); }
                    break;
                case ItemSetVerdict.ExtraOnClient: Plugin.Log.LogInfo(ItemCheck.ExtraInfo(false, 0, extra) + $" Item-type check clean otherwise ({clientCount} types, server {serverCount})."); break;
                case ItemSetVerdict.Clean: Plugin.Log.LogInfo($"Storage Structures: item-type check clean: this game and the server know the same {clientCount} item types."); toldCentre = false; break;
                case ItemSetVerdict.Off: if (!loggedOff) { loggedOff = true; Plugin.Log.LogInfo(ItemCheck.OffLine(server: false)); } break;
                default: Plugin.Log.LogInfo("Storage Structures: the server's item set is not final yet; asking again."); break;
            }
        }
    }
}
