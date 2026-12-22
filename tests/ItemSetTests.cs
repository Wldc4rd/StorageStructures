// safe-r3: the join-time item-type check as plain C# (src/Logic/ItemSet.cs). A client whose game lacks an item type that a building
// holds loads fewer stacks (guard E catches that per building, after the fact); this check compares the client's whole item-type set
// with the server's at join and makes every building of ours read-only for that client while types are missing. Fail closed: before
// the server's answer, writes are refused too; a server that never answers (older build) lifts that after a bounded wait, logged once.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Logic;

static class ItemSetTests
{
    static int H(string name) => ItemBytes.StableHash(name);

    public static void Run(Action<bool, string> Check)
    {
        // --- identity and the sorted set ---
        var server = ItemSet.Sorted(new[] { H("Wood"), H("Stone"), H("SwordIron"), H("Wood"), H("ModArrow") });
        Check(server.Length == 4 && server.SequenceEqual(server.OrderBy(x => x)), "SET: sorted, distinct (a duplicate name counts once)");
        Check(ItemSet.Digest(server) == ItemSet.Digest(ItemSet.Sorted(new[] { H("ModArrow"), H("SwordIron"), H("Stone"), H("Wood") })), "SET: the digest does not depend on the order given");
        Check(ItemSet.Digest(server) != ItemSet.Digest(ItemSet.Sorted(new[] { H("Wood"), H("Stone"), H("SwordIron") })), "SET: one type fewer changes the digest");
        Check(ItemSet.Digest(ItemSet.Sorted(new[] { H("Wood"), H("Stone") })) != ItemSet.Digest(ItemSet.Sorted(new[] { H("Wood"), H("Bronze") })), "SET: a swapped type with the same count changes the digest");
        Check(ItemSet.Digest(new int[0]) != 0 && ItemSet.Digest(null) == ItemSet.Digest(new int[0]), "SET: an empty set has a digest; null counts as empty");

        // --- the comparison ---
        var client = ItemSet.Sorted(new[] { H("Wood"), H("Stone"), H("SwordIron"), H("ModArrow") });
        var d = ItemSet.Compare(server, client);
        Check(d.Verdict == ItemSetVerdict.Clean && d.Missing.Count == 0 && d.Extra.Count == 0, "COMPARE: identical sets are clean");
        client = ItemSet.Sorted(new[] { H("Wood"), H("Stone"), H("SwordIron") });
        d = ItemSet.Compare(server, client);
        Check(d.Verdict == ItemSetVerdict.MissingOnClient && d.Missing.Count == 1 && d.Missing[0] == H("ModArrow") && d.Extra.Count == 0, "COMPARE: a type the server has and the client lacks -> MissingOnClient, named by hash");
        client = ItemSet.Sorted(new[] { H("Wood"), H("Stone"), H("SwordIron"), H("ModArrow"), H("ClientOnlyThing") });
        d = ItemSet.Compare(server, client);
        Check(d.Verdict == ItemSetVerdict.ExtraOnClient && d.Extra.Count == 1 && d.Extra[0] == H("ClientOnlyThing") && d.Missing.Count == 0, "COMPARE: a type only the client has -> ExtraOnClient (logged, no restriction)");
        client = ItemSet.Sorted(new[] { H("Wood"), H("Stone"), H("ClientOnlyThing") });
        d = ItemSet.Compare(server, client);
        Check(d.Verdict == ItemSetVerdict.MissingOnClient && d.Missing.Count == 2 && d.Extra.Count == 1, "COMPARE: missing AND extra -> MissingOnClient (missing decides), both lists filled");
        d = ItemSet.Compare(server, new int[0]);
        Check(d.Verdict == ItemSetVerdict.MissingOnClient && d.Missing.Count == 4, "COMPARE: an empty client set misses everything");
        d = ItemSet.Compare(new int[0], client);
        Check(d.Verdict == ItemSetVerdict.ServerNotReady, "COMPARE: a server set with no items is not ready (its ObjectDB is not final): no verdict on the client");
        Check(ItemSet.Restricts(ItemSetVerdict.MissingOnClient) && !ItemSet.Restricts(ItemSetVerdict.Clean) && !ItemSet.Restricts(ItemSetVerdict.ExtraOnClient)
            && !ItemSet.Restricts(ItemSetVerdict.Off) && !ItemSet.Restricts(ItemSetVerdict.ServerNotReady), "COMPARE: only MissingOnClient restricts");
        // a big set: 2,000 types compare in well under a second and the diff is exact
        var big = ItemSet.Sorted(Enumerable.Range(0, 2000).Select(i => H("Item" + i)));
        var bigClient = ItemSet.Sorted(Enumerable.Range(0, 2000).Where(i => i % 100 != 7).Select(i => H("Item" + i)).Concat(new[] { H("Other1"), H("Other2") }));
        d = ItemSet.Compare(big, bigClient);
        Check(d.Verdict == ItemSetVerdict.MissingOnClient && d.Missing.Count == 20 && d.Extra.Count == 2, "COMPARE: 2,000 vs 1,982: 20 missing, 2 extra, exact");
        Check(ItemSet.WireBytes(2000) <= 8200 && ItemSet.WireBytes(2000) >= 8000, $"WIRE: 2,000 types travel in about 8 KB ({ItemSet.WireBytes(2000)} B, routed envelope included)");

        // --- names for the messages: up to 20, then a count ---
        var names = Enumerable.Range(0, 25).Select(i => "ModItem" + i).ToList();
        string list = ItemSet.NameList(names, 25);
        Check(list.Contains("ModItem0") && list.Contains("ModItem19") && !list.Contains("ModItem20") && list.Contains("and 5 more"), "NAMES: at most 20 names, then 'and N more'");
        Check(ItemSet.NameList(names.Take(3).ToList(), 3) == "ModItem0, ModItem1, ModItem2", "NAMES: a short list is given whole");
        Check(ItemSet.NameList(new List<string>(), 7).Contains("7"), "NAMES: no names known (older reply) still gives the count");
        Check(ItemSet.NameLimit == 20, "NAMES: the limit is 20");

        // --- the client state machine (ItemCheck) ---
        // A server (dedicated, host-and-play or single player) is its own reference: Clean at once, nothing sent.
        var st = new ItemCheckState();
        var act = ItemCheck.Tick(st, digest: 11, now: 0, isServer: true, peerReady: false, enabled: true);
        Check(act == ItemCheckAction.None && st.Status == ItemSetStatus.Clean, "CHECK server: compares with itself, Clean at once, nothing sent");
        // A client: Unknown until the answer; sends when the peer is ready; re-sends every 2 s while unanswered.
        st = new ItemCheckState();
        Check(st.Status == ItemSetStatus.Unknown, "CHECK client: starts Unknown (fail closed)");
        act = ItemCheck.Tick(st, 11, 0, false, peerReady: false, true);
        Check(act == ItemCheckAction.None && st.Status == ItemSetStatus.Unknown, "CHECK client: no send while the server peer is not ready (a routed call to a peer not ready is dropped by the game)");
        act = ItemCheck.Tick(st, 11, 1, false, true, true);
        Check(act == ItemCheckAction.Send && st.SentDigest == 11 && st.FirstSent == 1, "CHECK client: sends once the peer is ready; remembers the digest sent");
        act = ItemCheck.Tick(st, 11, 2, false, true, true);
        Check(act == ItemCheckAction.None, "CHECK client: no second send within 2 s");
        act = ItemCheck.Tick(st, 11, 3.5, false, true, true);
        Check(act == ItemCheckAction.Send, "CHECK client: unanswered after 2 s -> sends again");
        // An answer for the digest sent settles the status; an answer for another digest is ignored.
        Check(!ItemCheck.Answered(st, 99, ItemSetVerdict.Clean) && st.Status == ItemSetStatus.Unknown, "CHECK client: an answer for a digest no longer current is ignored");
        Check(ItemCheck.Answered(st, 11, ItemSetVerdict.Clean) && st.Status == ItemSetStatus.Clean, "CHECK client: Clean answer -> Clean");
        act = ItemCheck.Tick(st, 11, 10, false, true, true);
        Check(act == ItemCheckAction.None, "CHECK client: answered: nothing more to send while the set is unchanged");
        // The set changes (a mod added items later): back to Unknown and re-sent; the old answer no longer counts.
        act = ItemCheck.Tick(st, 12, 11, false, true, true);
        Check(act == ItemCheckAction.Send && st.Status == ItemSetStatus.Unknown && st.SentDigest == 12, "CHECK client: the set changed -> Unknown again and re-sent (RE-RUN on change)");
        Check(ItemCheck.Answered(st, 12, ItemSetVerdict.MissingOnClient) && st.Status == ItemSetStatus.Mismatch, "CHECK client: MissingOnClient -> Mismatch (read-only)");
        Check(ItemCheck.Answered(st, 12, ItemSetVerdict.ExtraOnClient) && st.Status == ItemSetStatus.Clean, "CHECK client: ExtraOnClient -> Clean (logged only); a later clean answer lifts the restriction");
        Check(ItemCheck.Answered(st, 12, ItemSetVerdict.Off) && st.Status == ItemSetStatus.NotChecked, "CHECK client: the server says the check is off -> NotChecked (writes allowed, logged)");
        // ServerNotReady: stays Unknown, keeps asking, never gives up on that answer (the server will become ready).
        st = new ItemCheckState(); ItemCheck.Tick(st, 5, 0, false, true, true);
        Check(ItemCheck.Answered(st, 5, ItemSetVerdict.ServerNotReady) && st.Status == ItemSetStatus.Unknown && st.ServerAnswered, "CHECK client: ServerNotReady -> still Unknown, but the server is known to answer");
        act = ItemCheck.Tick(st, 5, 60, false, true, true);
        Check(act == ItemCheckAction.Send && st.Status == ItemSetStatus.Unknown, "CHECK client: a server that answered 'not ready' is asked again (no give-up at 20 s: it has the RPC)");
        // No answer at all for 20 s: an older server build without the RPC. One GiveUp, writes allowed, logged once.
        st = new ItemCheckState(); ItemCheck.Tick(st, 5, 0, false, true, true);
        act = ItemCheck.Tick(st, 5, 19, false, true, true);
        Check(act != ItemCheckAction.GiveUp && st.Status == ItemSetStatus.Unknown, "CHECK client: at 19 s still waiting (refusing)");
        act = ItemCheck.Tick(st, 5, 20.5, false, true, true);
        Check(act == ItemCheckAction.GiveUp && st.Status == ItemSetStatus.NotChecked, "CHECK client: 20 s without any answer -> GiveUp once, NotChecked (an older server without the RPC must not lock everyone out)");
        act = ItemCheck.Tick(st, 5, 30, false, true, true);
        Check(act == ItemCheckAction.None && st.Status == ItemSetStatus.NotChecked, "CHECK client: after giving up nothing more is sent for the same set");
        act = ItemCheck.Tick(st, 6, 31, false, true, true);
        Check(act == ItemCheckAction.Send && st.Status == ItemSetStatus.Unknown, "CHECK client: a changed set after a give-up is tried again (fail closed again until answered or 20 s)");
        Check(ItemCheck.GiveUpSeconds == 20 && ItemCheck.ResendSeconds == 2, "CHECK: the bounds are 20 s and 2 s");
        // Setting off locally: the client still asks (the server decides); the status follows the server's answer.
        st = new ItemCheckState();
        act = ItemCheck.Tick(st, 5, 0, false, true, enabled: false);
        Check(act == ItemCheckAction.Send, "CHECK client: a client whose own setting is off still asks; the server's synced value decides");
        // A late Clean answer after a give-up still counts (it is the current digest).
        st = new ItemCheckState(); ItemCheck.Tick(st, 5, 0, false, true, true); ItemCheck.Tick(st, 5, 21, false, true, true);
        Check(st.Status == ItemSetStatus.NotChecked && ItemCheck.Answered(st, 5, ItemSetVerdict.MissingOnClient) && st.Status == ItemSetStatus.Mismatch, "CHECK client: an answer that arrives late (after the give-up) still applies");

        // A new session: the state starts over (a client that leaves a clean server and joins another is Unknown again).
        st = new ItemCheckState(); ItemCheck.Tick(st, 5, 0, false, true, true); ItemCheck.Answered(st, 5, ItemSetVerdict.Clean);
        st.Reset();
        Check(st.Status == ItemSetStatus.Unknown && st.SentDigest == 0 && !st.ServerAnswered && !st.GaveUp && ItemCheck.Tick(st, 5, 100, false, true, true) == ItemCheckAction.Send,
            "CHECK client: Reset (new session) -> Unknown and the same set is sent again to the new server");

        // --- the server side: when the server answers what ---
        var sv = ItemCheck.ServerVerdict(enabled: true, serverSet: server, clientSet: ItemSet.Sorted(new[] { H("Wood"), H("Stone"), H("SwordIron"), H("ModArrow") }));
        Check(sv.Verdict == ItemSetVerdict.Clean, "SERVER: enabled and ready -> the comparison");
        sv = ItemCheck.ServerVerdict(false, server, client);
        Check(sv.Verdict == ItemSetVerdict.Off && sv.Missing.Count == 0, "SERVER: setting off -> Off, no lists (OFF is logged at start)");
        sv = ItemCheck.ServerVerdict(true, null, client);
        Check(sv.Verdict == ItemSetVerdict.ServerNotReady, "SERVER: no ObjectDB yet -> ServerNotReady");
        Check(ItemCheck.ServerShouldWarn(ItemSetVerdict.MissingOnClient) && !ItemCheck.ServerShouldWarn(ItemSetVerdict.Clean) && !ItemCheck.ServerShouldWarn(ItemSetVerdict.ExtraOnClient),
            "SERVER: one Warning only for a client that is missing types (extras are Info)");

        // --- texts ---
        string w = ItemCheck.ClientWarning(ItemSetVerdict.MissingOnClient, 1983, 2003, names.Take(20).ToList(), 20, 0);
        Check(w.Contains("20") && w.Contains("ModItem0") && w.Contains("read-only") && !w.Contains("and 0 more"), "TEXT client warning: count, names, says read-only");
        string s2 = ItemCheck.ServerWarning(123456789L, 1983, 2003, names.Take(20).ToList(), 20, 0);
        Check(s2.Contains("123456789") && s2.Contains("ModItem19") && !s2.ToLowerInvariant().Contains("player") && !s2.Contains("host"), "TEXT server warning: the peer's session number only, the same list, no player word");
        Check(ItemCheck.ClientCentre.Contains("missing") && ItemCheck.ClientCentre.Contains("read-only"), "TEXT centre message in plain words");
        Check(ItemCheck.GiveUpWarning.Contains("did not answer") && ItemCheck.GiveUpWarning.Contains("writable"), "TEXT give-up warning says the server did not answer and that buildings are writable");
        Check(ItemCheck.OffLine(true).Contains("OFF") && ItemCheck.OffLine(false).Contains("OFF"), "TEXT the OFF state line names OFF on server and client");
    }
}
