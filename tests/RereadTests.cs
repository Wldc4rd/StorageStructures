// r2, part B: the stored contents change under an open window. A model of one building on the owner's game, with the game's
// rule that Container.Load is skipped while in use, driven through the real WriteGuard and RereadRules.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using StorageStructures.Logic;

static class RereadTests
{
    // `items` bytes in the game's format 110: (kind, amount, durability) per stack.
    static byte[] B(params (int kind, int n, int dur)[] stacks)
    {
        using (var ms = new MemoryStream()) using (var w = new BinaryWriter(ms))
        {
            w.Write(110); w.Write((ushort)stacks.Length);
            for (int i = 0; i < stacks.Length; i++)
            {
                w.Write(stacks[i].dur); w.Write((byte)(i % 10)); w.Write((byte)(i / 10)); w.Write((byte)0); w.Write((byte)(8 | 64));
                w.Write((ushort)stacks[i].n); w.Write(stacks[i].kind); w.Write((byte)0);
            }
            return ms.ToArray();
        }
    }
    static long Units(byte[] b, int kind) => WriteGuard.StacksOf(b) == 0 ? 0 : ItemBytes.Parse(b).Items.Where(i => i.PrefabHash == kind).Sum(i => (long)i.Stack);

    sealed class Game
    {
        public byte[] World, Memory = B();
        public WriteGuardState S = new WriteGuardState();
        public bool InUse, Owner = true, Window = true, MidChange;
        public int Loads, Writes, Bag, Compares, Notes;
        public double Now = 100;
        public ItemSetStatus Items = ItemSetStatus.Clean;
        public string Said;
        public int Lacks = -1;                                     // an item kind this game does not have: its stacks are dropped at a load

        WriteFacts F => new WriteFacts { Stored = World, MemoryStacks = WriteGuard.StacksOf(Memory), Width = 10, Height = 240, ExpectedWidth = 10, MinRows = 240, ItemSet = Items };
        public WriteVerdict Verdict => WriteGuard.Decide(S, F);
        public void Load(bool evenInUse = false)
        {
            if (InUse && !evenInUse) return;                       // Container.Load, game code 485
            bool was = WriteGuard.LoadStarting(S);
            Memory = World ?? Memory; Loads++;
            if (Units(Memory, Lacks) > 0) Memory = B(ItemBytes.Parse(Memory).Items.Where(i => i.PrefabHash != Lacks).Select(i => (i.PrefabHash, i.Stack, 0)).ToArray());
            WriteGuard.LoadEnded(S, true, was, World, WriteGuard.StacksOf(Memory));
        }
        // take n of kind 1 (a click); true = moved
        public bool Take(int n)
        {
            var v = Verdict; Said = null;
            if (v != WriteVerdict.Ok) { if (RereadRules.Deferred(v, Owner, Window)) S.RereadFor = v; else Said = WriteGuard.MessageFor(v); return false; }
            Memory = B((1, (int)Units(Memory, 1) - n, 0)); Bag += n; World = Memory; Writes++;
            WriteGuard.SaveEnded(S, true, World);
            return true;
        }
        public RereadAct Frame()
        {
            if (S.RereadFor == WriteVerdict.Ok) return RereadAct.None;
            var look = RereadRules.Look(Now - S.LastReread, Now - S.LastCompared);
            if (look == RereadLook.Wait) return RereadAct.Later;
            if (look == RereadLook.Repeat) { Said = WriteGuard.MessageFor(S.RereadFor); S.RereadFor = WriteVerdict.Ok; return RereadAct.TellOnly; }
            var v = Verdict;
            bool compare = RereadRules.Recovers(v), readable = compare && RereadRules.Readable(World);
            if (compare) { S.LastCompared = Now; Compares++; }
            var act = RereadRules.Decide(new RereadFacts { Verdict = v, Owner = Owner, WindowOpen = Window, MidChange = MidChange, Readable = readable, Unsaved = readable && RereadRules.HasUnsaved(S.Known, World, Memory), SinceLast = Now - S.LastReread });
            if (act == RereadAct.Later) return act;
            S.RereadFor = WriteVerdict.Ok;
            if (act == RereadAct.Load)
            {
                S.LastReread = Now; Load(evenInUse: true);
                Said = WriteGuard.MessageFor(RereadRules.VerdictAfterLoad(v, S.Partial), RereadRules.ShownAgain(S.Loaded && WriteGuard.SameBytes(S.Known, World), S.Partial));
            }
            else { Said = WriteGuard.MessageFor(v); if (act == RereadAct.TellOnly && RereadRules.ShouldNote(S, Now)) Notes++; }
            return act;
        }
    }

    static Game Open(byte[] world) { var g = new Game { World = world }; g.Load(); g.InUse = true; return g; }

    public static void Run(Action<bool, string> Check)
    {
        // the player's case: same stack count, other bytes, window open for minutes
        var g = Open(B((1, 50, 100)));
        var theirs = B((1, 50, 99)); g.World = theirs;
        for (int i = 0; i < 300; i++) g.Load();
        Check(g.Verdict == WriteVerdict.Stale && g.Loads == 1, "REREAD MODEL the game alone: 300 looks with the window open read nothing, still Stale");
        Check(!g.Take(10) && g.Said == null, "REREAD the take on changed contents is refused; the window answers it");
        Check(g.Frame() == RereadAct.Load && g.Verdict == WriteVerdict.Ok && g.Said == "Nothing was stored or taken: this building's contents changed. They are shown again now.", "REREAD the next frame reads the stored contents again and says so; the building works again");
        Check(g.Bag == 0 && g.Writes == 0 && ReferenceEquals(g.World, theirs), "REREAD the refused take is not retried and nothing is written");
        Check(g.Take(10) && g.Bag == 10 && Units(g.World, 1) == 40, "REREAD the player's next click works: 10 in the bag, 40 stored");

        g = Open(null); g.World = B((1, 7, 0));
        Check(g.Verdict == WriteVerdict.EmptyOverFull && !g.Take(1) && g.Frame() == RereadAct.Load && Units(g.Memory, 1) == 7, "REREAD empty memory over stored stacks is read again too");
        g = Open(B((1, 7, 0))); g.World = B();
        Check(!g.Take(1) && g.Frame() == RereadAct.Load && WriteGuard.StacksOf(g.Memory) == 0 && g.Bag == 0, "REREAD emptied by someone else: shown empty, nothing handed out");

        // r3 step 1: the new contents hold a kind this game lacks: the re-read shows a part only and must not claim "shown again"
        g = Open(B((1, 7, 0))); g.Lacks = 9; g.World = B((1, 7, 0), (9, 4, 0)); g.Take(1);
        Check(g.Frame() == RereadAct.Load && g.S.Partial && g.Said == "Nothing was stored or taken: your game is missing some items kept in this building (a mod or item set differs), so it is read-only for you.", "REREAD PARTIAL fewer stacks rebuilt than stored: the guard's own read-only sentence, not 'shown again'");
        Check(!g.Take(1) && g.Said == WriteGuard.PartialMessage && g.Frame() == RereadAct.None && g.Loads == 2 && g.Bag == 0 && g.Writes == 0, "REREAD PARTIAL the next click is refused with the same sentence; no second re-read, nothing moved or written");
        Check(RereadRules.ShownAgain(true, false) && !RereadRules.ShownAgain(true, true) && !RereadRules.ShownAgain(false, false) && !RereadRules.ShownAgain(false, true), "REREAD RULE 'shown again' only when the load brought the stored contents and all of them");
        Check(RereadRules.VerdictAfterLoad(WriteVerdict.Stale, true) == WriteVerdict.PartialLoad && RereadRules.VerdictAfterLoad(WriteVerdict.Stale, false) == WriteVerdict.Stale, "REREAD RULE after a partial load the refusal is PartialLoad; else the cause stays");

        // at most one per second, and the refusal is still answered afterwards
        g = Open(B((1, 5, 0))); g.World = B((1, 6, 0)); g.Take(1); g.Frame();
        g.World = B((1, 7, 0)); g.Now += 0.5; g.Take(1);
        Check(g.Frame() == RereadAct.Later && g.Loads == 2, "REREAD a second change within a second waits");
        g.Now += 0.5;
        Check(g.Frame() == RereadAct.Load && Units(g.Memory, 1) == 7, "REREAD and is read when the second is over");

        // a change in memory that was never stored
        g = Open(B((1, 5, 0))); g.Memory = B((1, 5, 0), (2, 3, 0)); g.World = B((1, 6, 0)); g.Take(1);
        Check(g.Frame() == RereadAct.TellOnly && Units(g.Memory, 2) == 3 && g.Said == "Nothing was stored or taken: this building's contents changed. Close it and open it again.", "REREAD a deposit that was never stored: not read over, the sentence only");
        g = Open(B((1, 5, 0))); g.Memory = B((1, 2, 0)); g.World = B((1, 6, 0)); g.Take(1);
        Check(g.Frame() == RereadAct.TellOnly && Units(g.Memory, 1) == 2, "REREAD a take that was never stored: not read over (the item would be in the bag and shown stored)");
        g = Open(B((1, 5, 0))); g.Memory = B((1, 4, 0)); g.World = (byte[])g.Memory.Clone(); g.Take(1);
        Check(g.Frame() == RereadAct.Load && g.Verdict == WriteVerdict.Ok, "REREAD our own save that was not recorded: memory equals the stored contents, reading is harmless");

        // r3 step 2: a player who keeps clicking on a building that cannot be read again
        foreach (bool cutOff in new[] { false, true })
        {
            g = Open(B((1, 5, 0))); g.Memory = B((1, 5, 0), (2, 3, 0)); g.World = cutOff ? B((1, 6, 0)).Take(12).ToArray() : B((1, 6, 0));
            bool same = true; string how = cutOff ? " (stored bytes cut off)" : "";
            void Clicks() { for (int i = 0; i < 60; i++) { g.Take(1); same &= g.Frame() == RereadAct.TellOnly && g.Said == WriteGuard.ChangedReopenMessage; g.Now += 10.0 / 60; } }
            Clicks();
            Check(g.Notes == 1, $"REREAD FLOOD 60 clicks in 10 s give one log line, not 60{how} (got {g.Notes})");
            Check(g.Compares <= 10 && g.Compares >= 8, $"REREAD FLOOD 60 clicks in 10 s compare at most once a second{how} (got {g.Compares})");
            Check(same && g.Loads == 1 && g.Bag == 0 && g.Writes == 0, "REREAD FLOOD every click is still answered in its own frame with the same sentence; nothing read, moved or written" + how);
            Clicks(); Clicks(); Clicks();
            Check(g.Notes == 2, $"REREAD FLOOD 40 s of clicks: a second line after 30 s{how} (got {g.Notes})");
        }
        var other = Open(B((1, 5, 0))); other.Memory = B((2, 3, 0)); other.World = B((1, 6, 0)); other.Now = g.Now; other.Take(1); other.Frame();
        Check(other.Notes == 1 && other.Compares == 1, "REREAD FLOOD each building has its own limit");
        g = Open(B((1, 5, 0))); g.Memory = B((2, 3, 0)); g.World = B((1, 6, 0)); g.Take(1); g.Frame(); g.Memory = B((1, 5, 0)); g.Now += 1; g.Take(1);
        Check(g.Frame() == RereadAct.Load && g.Verdict == WriteVerdict.Ok, "REREAD FLOOD a second later the comparison runs again and the building recovers");
        Check(RereadRules.Look(0.99, 5) == RereadLook.Wait && RereadRules.Look(0.5, 0.5) == RereadLook.Wait && RereadRules.Look(5, 0.99) == RereadLook.Repeat && RereadRules.Look(1, 1) == RereadLook.Compare, "REREAD RULE just read: wait; just compared: the same answer; else compare");
        var ns = new WriteGuardState();
        Check(RereadRules.ShouldNote(ns, 0) && !RereadRules.ShouldNote(ns, 29.9) && RereadRules.ShouldNote(ns, 30) && !RereadRules.ShouldNote(ns, 59.9), "REREAD RULE one 'not read again' line per 30 s");

        // which refusals recover
        var ok = new RereadFacts { Verdict = WriteVerdict.Stale, Owner = true, WindowOpen = true, Readable = true, SinceLast = 1 };
        Check(RereadRules.Decide(ok) == RereadAct.Load, "REREAD RULE stale, owner, window open, readable -> Load");
        foreach (WriteVerdict v in Enum.GetValues(typeof(WriteVerdict)))
        {
            bool want = v == WriteVerdict.Stale || v == WriteVerdict.EmptyOverFull;
            var f = ok; f.Verdict = v;
            Check((RereadRules.Decide(f) == RereadAct.Load) == want && RereadRules.Deferred(v, true, true) == want, $"REREAD CONTROL {v}: {(want ? "read again" : "never read again")}");
        }
        var x = ok; x.Owner = false; Check(RereadRules.Decide(x) == RereadAct.TellOnly && !RereadRules.Deferred(WriteVerdict.Stale, false, true), "REREAD RULE not the owner -> no re-read");
        x = ok; x.WindowOpen = false; Check(RereadRules.Decide(x) == RereadAct.TellOnly && !RereadRules.Deferred(WriteVerdict.Stale, true, false), "REREAD RULE no window -> no re-read, told at once");
        x = ok; x.MidChange = true; Check(RereadRules.Decide(x) == RereadAct.TellOnly, "REREAD RULE in the middle of a batch or load -> no re-read");
        x = ok; x.Readable = false; Check(RereadRules.Decide(x) == RereadAct.TellOnly, "REREAD RULE unreadable stored bytes -> no re-read");
        x = ok; x.Unsaved = true; Check(RereadRules.Decide(x) == RereadAct.TellOnly, "REREAD RULE unsaved change in memory -> no re-read");
        x = ok; x.SinceLast = 0.99; Check(RereadRules.Decide(x) == RereadAct.Later, "REREAD RULE 0.99 s after the last one -> later");
        var good = B((1, 5, 0));
        Check(RereadRules.Readable(good) && RereadRules.Readable(B()) && !RereadRules.Readable(null) && !RereadRules.Readable(good.Take(good.Length - 2).ToArray()), "REREAD bytes: whole and empty lists are readable; none or cut-off are not");
        Check(RereadRules.SameItems(B((1, 5, 10), (2, 1, 0)), B((2, 1, 0), (1, 3, 9), (1, 2, 9))) && !RereadRules.SameItems(good, B((1, 4, 0))) && !RereadRules.SameItems(good, B((3, 5, 0))), "REREAD items compared by kind and amount, not by place or wear");
        byte[] Q(int at, byte val) { var b = B((1, 2, 0)); var l = b.ToList(); l[13] |= (byte)at; l.InsertRange(at == 4 ? 14 : 16, at == 4 ? new byte[] { val, 0 } : at == 16 ? new byte[] { val, 0, 0, 0 } : new byte[] { val, 0, 0, 0, 0, 0, 0, 0, 0 }); return l.ToArray(); }
        Check(!RereadRules.SameItems(Q(4, 2), Q(4, 3)) && !RereadRules.SameItems(Q(16, 2), Q(16, 3)) && !RereadRules.SameItems(Q(32, 2), Q(32, 3)), "REREAD another quality, variant or maker is another item");

        // ownership handed over and back while the window is open
        Check(RereadRules.DropUse(false, true) && !RereadRules.DropUse(true, true) && !RereadRules.DropUse(false, false), "REREAD the in-use mark goes only when this game is not the owner");
        g = Open(B((1, 5, 0))); g.Owner = false; g.World = B((1, 9, 0));
        if (RereadRules.DropUse(g.Owner, g.InUse)) g.InUse = false;
        g.Load(); g.Owner = true;
        Check(g.Verdict == WriteVerdict.Ok, "REREAD ownership lost and back with the window open: read by the game itself, not stale");

        // one sentence per verdict
        string shown = "Nothing was stored or taken: this building's contents changed. They are shown again now.", reopen = "Nothing was stored or taken: this building's contents changed. Close it and open it again.";
        string size = "Nothing was stored or taken: this building's size does not match its level in your game. Step back, then open it again.", loading = "Nothing was stored or taken: this building has not finished loading. Step back, then open it again.";
        var texts = new Dictionary<WriteVerdict, string>   // the whole table: a new verdict without a line here fails
        {
            [WriteVerdict.Ok] = loading, [WriteVerdict.NotLoaded] = loading, [WriteVerdict.EmptyOverFull] = reopen, [WriteVerdict.Stale] = reopen, [WriteVerdict.WrongWidth] = size, [WriteVerdict.TooFewRows] = size,
            [WriteVerdict.PartialLoad] = "Nothing was stored or taken: your game is missing some items kept in this building (a mod or item set differs), so it is read-only for you.",
            [WriteVerdict.ItemCheckPending] = ItemCheck.PendingCentre, [WriteVerdict.ItemSetMismatch] = ItemCheck.ClientCentre,
        };
        foreach (WriteVerdict v in Enum.GetValues(typeof(WriteVerdict)))
            Check(texts.TryGetValue(v, out string want) && WriteGuard.MessageFor(v) == want && WriteGuard.MessageFor(v, true) == (want == reopen ? shown : want), "REREAD MESSAGE " + v);
        Wiring(Check);
    }

    static void Wiring(Action<bool, string> Check)
    {
        string r = CloseTests.Src("Reread.cs"), logic = CloseTests.Src("UI/WindowLogic.cs"), win = CloseTests.Src("UI/WarehouseWindow.cs"), hooks = CloseTests.Src("UI/WindowHooks.cs"), sen = CloseTests.Src("Compat/SeneaL.cs");
        if (r == null) { System.Console.WriteLine("  (skip: sources not found)"); return; }
        void Has(string src, string text, string what) => Check(src.Contains(text), "REREAD WIRING " + what);
        Has(r, "FieldRefAccess<Container, bool>(\"m_inUse\")", "the in-use field"); Has(r, "FieldRefAccess<Container, uint>(\"m_lastRevision\")", "the revision field"); Has(r, "Load = AccessTools.Method(typeof(Container), \"Load\")", "the game's own load");
        Has(r, "if (!RereadRules.Deferred(v, c.IsOwner(), UI.WarehouseWindow.Serves(c))) return false; s.RereadFor = v; return true;", "a refusal is handed to the window by the rule");
        Has(r, "if (s == null || s.RereadFor == WriteVerdict.Ok) return null; try { return Run(c, s, Time.unscaledTime); }", "nothing is done without a refusal");
        Has(r, "s.RereadFor = WriteVerdict.Ok; Plugin.Log.LogWarning(", "a failure is not repeated every frame");
        Has(r, "var look = RereadRules.Look(now - s.LastReread, now - s.LastCompared); if (look == RereadLook.Wait) return null; var cause = s.RereadFor; if (look == RereadLook.Repeat) { s.RereadFor = WriteVerdict.Ok; return Tell(s, cause, false); } var w = WriteGuardHooks.Facts(c); var v = WriteGuard.Decide(s, w); bool compare = RereadRules.Recovers(v), readable = compare && RereadRules.Readable(w.Stored); if (compare) s.LastCompared = now;", "judged by the guard's own verdict, at most once a second");
        Has(r, "Verdict = v, Owner = c.IsOwner(), WindowOpen = UI.WarehouseWindow.Serves(c), MidChange = Dev.Loading(c), Readable = readable, Unsaved = readable && RereadRules.HasUnsaved(s.Known, w.Stored, Memory(c)), SinceLast = now - s.LastReread, });", "every fact is read from the game's state");
        Has(r, "if (act == RereadAct.Later) return null; s.RereadFor = WriteVerdict.Ok; if (act == RereadAct.None) return v == WriteVerdict.Ok ? Tell(s, cause, true) : Tell(s, v, false); if (act == RereadAct.TellOnly) {", "each refusal is answered once");
        Has(r, "return Tell(s, v, false); } s.LastReread = now; int before = w.MemoryStacks; Load(c); bool ok = RereadRules.ShownAgain(s.Loaded && WriteGuard.SameBytes(s.Known, w.Stored), s.Partial);", "TellOnly never reaches the load; 'shown again' only when the load brought the stored bytes");
        Has(r, "bool was = Fields.InUse(c), done = false; Fields.InUse(c) = false; Fields.LastRevision(c) = unseen; try { done = (bool)Fields.Load.Invoke(c, null); } finally { Fields.InUse(c) = was; if (!done) { Fields.LastRevision(c) = unseen; Dev.Loading(c) = false; } }", "the load runs once with the in-use mark off, and the mark is put back whatever happens");
        Check(!r.Contains("SetInUse") && !r.Contains("ContainerSave") && !r.Contains(".Set(") && !r.Contains("Batch("), "REREAD WIRING the file writes nothing into the record");
        Has(r, "if (s != null) s.RereadFor = WriteVerdict.Ok; DropUse(c); }", "closing forgets an unanswered refusal");
        Has(r, "if (RereadRules.DropUse(c.IsOwner(), c.IsInUse())) Fields.InUse(c) = false;", "the in-use mark by the rule");
        Has(r, "(WriteGuard.ShouldTell(s, Time.time) || shownAgain || always)) p.Message(MessageHud.MessageType.Center, text); return text; }", "the sentence reaches the player and the status line");
        Has(r, "uint unseen = unchecked(Warehouse.Zdo(c).DataRevision - 1);", "the revision is set to one not seen yet, or the game's load would do nothing");
        Has(r, "var pkg = new ZPackage(); c.GetInventory().Save(pkg); return pkg.GetArray();", "what is at stake in memory is read from the building's own list");
        Has(r, "string text = WriteGuard.MessageFor(v, shownAgain);", "the sentence follows whether the contents were read again");
        Has(r, "failed ({e.GetType().Name}: {e.Message}); nothing was written.\"); return Tell(s, WriteVerdict.Stale, false);", "a failed re-read never says 'shown again'");
        Has(r, "Load(c); bool ok = RereadRules.ShownAgain(s.Loaded && WriteGuard.SameBytes(s.Known, w.Stored), s.Partial); Plugin.Log.LogInfo($\"Storage Structures: contents of {Id(c)} read again, they had changed while its window was open ({v}): {before} stacks before, {c.GetInventory().NrOfItems()} after{(ok ? \"\" : \"; NOT complete\")}. Nothing was written.\"); return Tell(s, RereadRules.VerdictAfterLoad(v, s.Partial), ok, always: s.Partial);", "one Info line per re-read: building, stacks before and after, verdict");
        Has(r, "if (act == RereadAct.TellOnly) { if (RereadRules.ShouldNote(s, now)) Plugin.Log.LogInfo($\"Storage Structures: the changed contents of {Id(c)} were not read again ({v}):", "contents that are not read again are logged with the verdict, by the 30 s rule");
        Has(logic, "string told = Reread.Pump(open); if (told != null) SetStatus(told); if (dirty) Rebuild();", "re-read, then redrawn in the same frame");
        Has(win, "public static bool Serves(Container c) => c && Showing && inst.open == c;", "the window serves this very building");
        Has(win, "Reread.Closed(open); open = null;", "the window's close is told");
        Check(hooks.Split(new[] { "WarehouseWindow.Hide(); Reread.DropUse(c);" }, StringSplitOptions.None).Length == 3, "REREAD WIRING not the owner: the in-use mark goes in both modes");
        Has(sen, "if (c && c.IsOwner()) c.SetInUse(false); else Reread.DropUse(c); }", "releasing a building we no longer own clears our mark");
    }
}
