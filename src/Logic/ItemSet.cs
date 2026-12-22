// safe-r3: the join-time item-type check, as plain C# (tests/ItemSetTests.cs). Game side: src/ItemSetCheck.cs.
// A stored stack names its item type by the stable hash of its prefab name (ItemDrop.ItemData.Save, flag 0x40), and Inventory.Load
// rebuilds it through ObjectDB.GetItemPrefab(hash), filled from ObjectDB.m_items by the same hash (game code). A client whose
// ObjectDB lacks a type the server has loads fewer stacks and would save them away. So each client sends the server the sorted set
// of its item-type hashes; the server compares with its own and answers; a client missing types treats every building of ours as
// read-only until a later comparison is clean. Before the answer: refused too (fail closed), with a bounded wait for a server that
// never answers (an older mod build without the RPC).
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public enum ItemSetVerdict { Clean, ExtraOnClient, MissingOnClient, ServerNotReady, Off }
    public enum ItemSetStatus { Unknown, Clean, Mismatch, NotChecked }
    public enum ItemCheckAction { None, Send, GiveUp }

    public sealed class ItemSetDiff
    {
        public ItemSetVerdict Verdict;
        public List<int> Missing = new List<int>();   // hashes the server has and the client lacks
        public List<int> Extra = new List<int>();     // hashes the client has and the server lacks
    }

    public sealed class ItemCheckState
    {
        public ItemSetStatus Status = ItemSetStatus.Unknown;
        public long SentDigest;          // the digest of the set last sent (0 = none)
        public double FirstSent = double.NaN, LastSent = double.NaN;   // game time of the first and last send of SentDigest
        public bool ServerAnswered;      // any answer (incl. ServerNotReady) came for SentDigest
        public bool GaveUp;              // the 20 s bound passed for SentDigest
        public int Missing;              // count from the last answer

        // A new session (another server, or the same one after a restart): everything starts over, Unknown first.
        public void Reset() { Status = ItemSetStatus.Unknown; SentDigest = 0; FirstSent = double.NaN; LastSent = double.NaN; ServerAnswered = false; GaveUp = false; Missing = 0; }
    }

    public static class ItemSet
    {
        // Distinct, ascending: the same set in any order gives the same array and digest.
        public static int[] Sorted(IEnumerable<int> hashes)
        {
            var set = new SortedSet<int>();
            if (hashes != null) foreach (var h in hashes) set.Add(h);
            var a = new int[set.Count]; set.CopyTo(a);
            return a;
        }

        // FNV-1a 64 over every hash of the sorted set: the change detector of the local set (one type more, fewer or swapped differs).
        // The count is not mixed in: a mutant without it survived every test (the hashes alone separate the sets), so the term was redundant.
        public static long Digest(int[] sorted)
        {
            ulong h = 14695981039346656037UL;
            int n = sorted?.Length ?? 0;
            for (int i = 0; i < n; i++) h = (h ^ (ulong)(uint)sorted[i]) * 1099511628211UL;
            return (long)h;
        }

        // Both sorted. Missing on the client decides; extras only are logged; a server with no items is not final yet.
        public static ItemSetDiff Compare(int[] server, int[] client)
        {
            var d = new ItemSetDiff();
            if (server == null || server.Length == 0) { d.Verdict = ItemSetVerdict.ServerNotReady; return d; }
            client = client ?? new int[0];
            int i = 0, j = 0;
            while (i < server.Length || j < client.Length)
            {
                if (j >= client.Length || (i < server.Length && server[i] < client[j])) d.Missing.Add(server[i++]);
                else if (i >= server.Length || client[j] < server[i]) d.Extra.Add(client[j++]);
                else { i++; j++; }
            }
            d.Verdict = d.Missing.Count > 0 ? ItemSetVerdict.MissingOnClient : d.Extra.Count > 0 ? ItemSetVerdict.ExtraOnClient : ItemSetVerdict.Clean;
            return d;
        }

        public static bool Restricts(ItemSetVerdict v) => v == ItemSetVerdict.MissingOnClient;

        // The request on the wire: routed-RPC envelope (msg id, sender, target, ZDOID, method hash: 8+8+8+12+4) + digest + count + 4 B per type.
        public static int WireBytes(int types) => 40 + 8 + 4 + 4 * types;

        public const int NameLimit = 20;
        public static string NameList(List<string> names, int total)
        {
            int shown = names == null ? 0 : names.Count < NameLimit ? names.Count : NameLimit;
            string list = shown > 0 ? string.Join(", ", names.GetRange(0, shown)) : "";
            if (total > shown) list += (shown > 0 ? " and " : "") + (total - shown) + " more";
            return list;
        }
    }

    public static class ItemCheck
    {
        public const double GiveUpSeconds = 20, ResendSeconds = 2;

        // Called every poll with the digest of the local set. A server is its own reference (Clean, never sends). A client sends
        // the set when it has not been sent (first time, or the set changed), again every ResendSeconds while unanswered; after
        // GiveUpSeconds with no answer of any kind the server has no such RPC (older build): GiveUp once -> NotChecked. The
        // local setting is NOT consulted here: the server's synced value decides, through its answer.
        public static ItemCheckAction Tick(ItemCheckState s, long digest, double now, bool isServer, bool peerReady, bool enabled)
        {
            if (isServer) { s.Status = ItemSetStatus.Clean; s.SentDigest = digest; return ItemCheckAction.None; }
            if (digest != s.SentDigest)
            {
                // a new set: the old answer no longer counts
                s.Status = ItemSetStatus.Unknown; s.ServerAnswered = false; s.GaveUp = false; s.FirstSent = double.NaN; s.LastSent = double.NaN; s.Missing = 0;
                if (!peerReady) return ItemCheckAction.None;
                s.SentDigest = digest; s.FirstSent = now; s.LastSent = now;
                return ItemCheckAction.Send;
            }
            if (s.Status != ItemSetStatus.Unknown) return ItemCheckAction.None;
            if (!s.ServerAnswered && !s.GaveUp && now - s.FirstSent >= GiveUpSeconds) { s.GaveUp = true; s.Status = ItemSetStatus.NotChecked; return ItemCheckAction.GiveUp; }
            if (!peerReady || now - s.LastSent < ResendSeconds) return ItemCheckAction.None;
            s.LastSent = now;
            return ItemCheckAction.Send;
        }

        // The server's answer for `digest`: ignored unless it is the set last sent. Returns whether it applied.
        public static bool Answered(ItemCheckState s, long digest, ItemSetVerdict verdict)
        {
            if (digest != s.SentDigest) return false;
            s.ServerAnswered = true;
            switch (verdict)
            {
                case ItemSetVerdict.Clean: case ItemSetVerdict.ExtraOnClient: s.Status = ItemSetStatus.Clean; break;
                case ItemSetVerdict.MissingOnClient: s.Status = ItemSetStatus.Mismatch; break;
                case ItemSetVerdict.Off: s.Status = ItemSetStatus.NotChecked; break;
                default: s.Status = ItemSetStatus.Unknown; break;   // ServerNotReady: keep asking
            }
            return true;
        }

        public static ItemSetDiff ServerVerdict(bool enabled, int[] serverSet, int[] clientSet)
        {
            if (!enabled) return new ItemSetDiff { Verdict = ItemSetVerdict.Off };
            return ItemSet.Compare(serverSet, clientSet);
        }

        public static bool ServerShouldWarn(ItemSetVerdict v) => v == ItemSetVerdict.MissingOnClient;

        public static string ClientWarning(ItemSetVerdict v, int clientCount, int serverCount, List<string> missingNames, int missing, int extra)
            => $"Storage Structures: this game is missing {missing} item type(s) the server has ({ItemSet.NameList(missingNames, missing)}); it knows {clientCount} item types, the server {serverCount}"
             + (extra > 0 ? $", and {extra} of its types are not on the server" : "")
             + ". Every Storage Structures building is read-only for this game until its item set matches (a mod or item set differs).";

        public static string ServerWarning(long session, int clientCount, int serverCount, List<string> missingNames, int missing, int extra)
            => $"Storage Structures: peer session {session} is missing {missing} item type(s) this server has ({ItemSet.NameList(missingNames, missing)}); it knows {clientCount} item types, this server {serverCount}"
             + (extra > 0 ? $", and {extra} of its types are not on this server" : "") + ". Its Storage Structures buildings are read-only until its item set matches.";

        public static string ExtraInfo(bool server, long session, int extra)
            => $"Storage Structures: {(server ? $"peer session {session} has" : "this game has")} {extra} item type(s) the {(server ? "server" : "server")} does not; no restriction.";

        public const string ClientCentre = "Nothing was stored or taken: your game is missing some item types the server has (a mod or item set differs), so Storage Structures buildings are read-only for you. See the log for the names.";
        public const string PendingCentre = "Nothing was stored or taken: your item list is still being checked with the server. Try again in a moment.";
        public const string GiveUpWarning = "Storage Structures: the server did not answer the item-type check within 20 s (an older mod build there, or no answer); buildings are writable as before, and the per-building load check still applies.";
        public static string OffLine(bool server) => server ? "Storage Structures: the join-time item-type check is OFF ([Guards] Item set check = false); clients are not compared with this server." : "Storage Structures: the join-time item-type check is OFF on the server; this game's item set was not compared.";
    }
}
