// perf-r1: the display index keeps its revision when a reload brings back the same stacks, and always rebuilds on a real change.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;

static class PerfTests
{
    sealed class S { public string P, T; public int N = 1, Q = 1, V, M = 50; public string Type = "Material"; }
    static StackFacts Facts(S s) => new StackFacts { Prefab = s.P, Token = s.T, Stack = s.N, Quality = s.Q, Variant = s.V, MaxStack = s.M };
    static ItemFacts Full(S s) => new ItemFacts { Prefab = s.P, Token = s.T, Type = s.Type, Stack = s.N, Quality = s.Q, Variant = s.V, MaxStack = s.M };
    static List<S> Box(int n) { var l = new List<S>(); for (int i = 0; i < n; i++) l.Add(new S { P = "Mod" + (i % 60), T = "$item_mod" + (i % 60), N = 1 + i % 50 }); return l; }
    static List<S> Copy(List<S> a) => a.Select(s => new S { P = s.P, T = s.T, N = s.N, Q = s.Q, V = s.V, M = s.M, Type = s.Type }).ToList();
    static long Total(DisplayIndex i) => i.Sections.Sum(s => s.Total);

    public static void Run(Action<bool, string> Check)
    {
        var r = new IndexRefresh(new DisplayIndex(SectionTable.Default()));
        var box = Box(2400);
        Check(r.Refresh(box, Facts, Full), "PERF first read builds the index");
        int rev = r.Index.Revision;
        // A reload (door, in-use flag, health) rebuilds the inventory from the same bytes: new objects, same facts.
        Check(!r.Refresh(Copy(box), Facts, Full) && r.Index.Revision == rev, "RULE identical stacks after a reload: no rebuild, revision kept");
        Check(r.Skipped == 1, "PERF the skipped read is counted");

        // Every real change rebuilds the same read (no lost update), and the counts follow exactly (never hidden).
        var b1 = Copy(box); b1[1234].N += 1;
        Check(r.Refresh(b1, Facts, Full) && r.Index.Revision == rev + 1 && Total(r.Index) == b1.Sum(s => (long)s.N), "RULE one more item in one stack: rebuilt at once, total exact");
        var b2 = Copy(b1); b2.RemoveAt(2399);
        Check(r.Refresh(b2, Facts, Full) && r.Index.Stacks == 2399, "RULE a stack taken out (count differs): rebuilt");
        var b3 = Copy(b2); b3[0].Q = 3;
        Check(r.Refresh(b3, Facts, Full), "RULE quality only changed: rebuilt");
        var b4 = Copy(b3); b4[5].V = 2;
        Check(r.Refresh(b4, Facts, Full), "RULE variant only changed: rebuilt");
        var b5 = Copy(b4); b5[7].P = "Other";
        Check(r.Refresh(b5, Facts, Full), "RULE prefab only changed: rebuilt");
        var b6 = Copy(b5); b6[8].T = "$item_other";
        Check(r.Refresh(b6, Facts, Full), "RULE token only changed: rebuilt");
        var b7 = Copy(b6); b7[9].M = 100;
        Check(r.Refresh(b7, Facts, Full), "RULE max stack only changed: rebuilt");
        var b8 = Copy(b7); var t = b8[0]; b8[0] = b8[1]; b8[1] = t;
        Check(r.Refresh(b8, Facts, Full), "RULE two stacks swapped in the list: rebuilt (order is compared)");
        var b9 = Copy(b8); b9.Add(new S { P = "New", T = "$item_new", N = 1 });
        Check(r.Refresh(b9, Facts, Full) && r.Index.Stacks == 2400, "RULE a stack added: rebuilt");
        Check(!r.Refresh(Copy(b9), Facts, Full), "same again: kept");

        // The admin's section table moved: rebuilt even with the same stacks.
        r.Index.Table.SetRule("trophies", "Nothing*");
        Check(r.TableMoved && r.Refresh(Copy(b9), Facts, Full) && !r.TableMoved, "RULE section table changed: rebuilt with the same stacks");

        // Empty <-> one stack, and a first read of an empty building.
        var e = new IndexRefresh(new DisplayIndex(SectionTable.Default()));
        Check(e.Refresh(new List<S>(), Facts, Full) && e.Index.Stacks == 0, "empty building: first read builds");
        Check(!e.Refresh(new List<S>(), Facts, Full), "empty again: kept");
        Check(e.Refresh(new List<S> { new S { P = "Wood", T = "$item_wood", N = 1 } }, Facts, Full) && Total(e.Index) == 1, "RULE empty -> one item: rebuilt, total 1");

        // Interleaved reloads never hide a change: after any mix the index equals a fresh build of the final stacks.
        var rnd = new Random(7);
        var cur = Copy(box);
        var z = new IndexRefresh(new DisplayIndex(SectionTable.Default()));
        bool ok = true;
        for (int step = 0; step < 300; step++)
        {
            if (rnd.Next(3) == 0) { var c = cur[rnd.Next(cur.Count)]; c.N = Math.Max(1, c.N + rnd.Next(-3, 4)); }
            z.Refresh(Copy(cur), Facts, Full);
            var fresh = new DisplayIndex(SectionTable.Default()); fresh.Rebuild(cur.Select(Full));
            if (Total(z.Index) != Total(fresh) || z.Index.Stacks != fresh.Stacks || z.Index.Models != fresh.Models) { ok = false; break; }
        }
        Check(ok, "RULE 300 random reads (changes and plain reloads mixed): every read shows exactly the current totals");

        // A2: the presenter recounts and logs only when a pass rebuilt something; a real change that moves a bay always does.
        Check(!ShownRules.Recount(0, false), "RULE nothing rebuilt and no roof moved: no recount, no log line");
        Check(ShownRules.Recount(1, false), "RULE a bay rebuilt: recount and log line");
        Check(ShownRules.Recount(0, true), "RULE a roof put up or taken down: recount and log line");
        var wr = StorageStructures.Logic.ShelfLayout.Runs(StorageStructures.Logic.Size.Warehouse, 10, 6, 12);
        DisplayIndex Ix(IEnumerable<S> l) { var i = new DisplayIndex(SectionTable.Default()); i.Rebuild(l.Select(Full)); return i; }
        var arrows = new List<S> { new S { P = "ArrowWood", T = "$item_arrowwood", N = 40, M = 100, Type = "Ammo" } };
        var p0 = UnitPlanner.Plan(Ix(arrows), wr, 2400, 1, 2400);
        var more = Copy(arrows); more[0].N = 41;
        var p1 = UnitPlanner.Plan(Ix(more), wr, 2400, 1, 2400);
        Check(UnitPlanner.ChangedBays(p0, p1).Count == 0 && !ShownRules.Recount(UnitPlanner.ChangedBays(p0, p1).Count, false), "one more arrow in a drawn stack: no bay moves, so no recount (the planner already said nothing changed)");
        var kinds = Copy(more); kinds.Add(new S { P = "SwordBronze", T = "$item_swordbronze", N = 1, M = 1, Type = "OneHandedWeapon" });
        var p2 = UnitPlanner.Plan(Ix(kinds), wr, 2400, 1, 2400);
        Check(ShownRules.Recount(UnitPlanner.ChangedBays(p1, p2).Count, false), "RULE a new kind stored: its bay is rebuilt and recounted (never hidden)");

        // A3: the server's backup look hashes only when the building's revision or items array moved; a change is always copied.
        int hashes = 0;
        Func<byte[], byte[]> H = b => { hashes++; return StorageStructures.Logic.Journal.Sha256(b); };
        var J = typeof(StorageStructures.Logic.Journal);
        var st = new StorageStructures.Logic.CopyState { Seeded = true };
        var iv = TimeSpan.FromSeconds(60);
        var t0 = new DateTime(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc);
        byte[] a = { 110, 0, 0, 0, 1, 0, 9, 9 }, a2 = (byte[])a.Clone(), b = { 110, 0, 0, 0, 1, 0, 9, 8 };
        var due = StorageStructures.Logic.Journal.Look(st, a, t0, iv, false, H);
        Check(due != null && hashes == 1, "first look: hashed and a copy is due");
        StorageStructures.Logic.Journal.Written(st, a, due, t0);
        for (int k = 1; k <= 30; k++) StorageStructures.Logic.Journal.Look(st, a, t0.AddSeconds(k), iv, false, H);
        Check(hashes == 1, "RULE 30 looks at the same revision and array after a copy: no hash at all");
        Check(StorageStructures.Logic.Journal.Look(st, a2, t0.AddSeconds(31), iv, false, H) == null && hashes == 2, "RULE a new array with equal bytes (door, in-use: the ZDO was re-sent): hashed once, no copy");
        StorageStructures.Logic.Journal.Look(st, a2, t0.AddSeconds(32), iv, false, H);
        Check(hashes == 2, "RULE equal bytes settle the new revision: no further hash");
        Check(StorageStructures.Logic.Journal.Look(st, b, t0.AddSeconds(33), iv, false, H) == null && hashes == 3, "RULE a new items array with other bytes: hashed (identity of the array, never a counter)");
        Check(StorageStructures.Logic.Journal.Look(st, b, t0.AddSeconds(34), iv, false, H) == null && hashes == 4, "changed items before the interval: hashed, not yet copied");
        StorageStructures.Logic.Journal.Look(st, b, t0.AddSeconds(35), iv, false, H);
        Check(hashes == 5, "RULE a change waiting for the interval is NOT settled: looked at again every second");
        var late = StorageStructures.Logic.Journal.Look(st, b, t0.AddSeconds(61), iv, false, H);
        Check(late != null, "RULE the waiting change is copied at the interval (no lost backup)");
        var st2 = new StorageStructures.Logic.CopyState { Seeded = true };
        StorageStructures.Logic.Journal.Written(st2, a, StorageStructures.Logic.Journal.Sha256(a), t0);
        StorageStructures.Logic.Journal.Look(st2, b, t0.AddSeconds(2), iv, false, H);
        Check(StorageStructures.Logic.Journal.Look(st2, b, t0.AddSeconds(3), iv, true, H) != null, "RULE a change waiting for the interval is copied at once by a world save (forced)");
        var st3 = new StorageStructures.Logic.CopyState { Seeded = true };
        var d3 = StorageStructures.Logic.Journal.Look(st3, a, t0, iv, false, H);
        // the write failed: Written is not called
        Check(d3 != null && StorageStructures.Logic.Journal.Look(st3, a, t0.AddSeconds(1), iv, false, H) != null, "RULE a failed write is not settled: due again on the next look");
        _ = J;

        // B: the hover card is lifted above the window's canvas.
        var HR = typeof(StorageStructures.Logic.HoverRules);
        Check(StorageStructures.Logic.HoverRules.DrawOrder(false, true, 2000, 0) == 2000, "RULE hover: an overriding nested canvas (the window's, sorting 2000) draws at its own order");
        Check(StorageStructures.Logic.HoverRules.DrawOrder(false, false, 5, 300) == 300, "RULE hover: a non-overriding nested canvas draws at its root's order");
        Check(StorageStructures.Logic.HoverRules.DrawOrder(true, false, 7, 300) == 7, "hover: a root canvas draws at its own order");
        Check(StorageStructures.Logic.HoverRules.CardOrder(2000) > 2000, "RULE hover: the card's order is above the window's");
        Check(StorageStructures.Logic.HoverRules.NeedsLift(true, 1000, 2000) && StorageStructures.Logic.HoverRules.NeedsLift(true, 2000, 2000), "RULE hover: a card canvas at or below the window's order is lifted");
        Check(StorageStructures.Logic.HoverRules.NeedsLift(false, 5000, 2000), "RULE hover: a card canvas that does not override sorting is lifted");
        Check(!StorageStructures.Logic.HoverRules.NeedsLift(true, 2001, 2000), "hover: a card canvas already above the window is left alone");
        Check(StorageStructures.Logic.HoverRules.NeedsMove(false) && !StorageStructures.Logic.HoverRules.NeedsMove(true), "RULE hover: a tooltip reused from another canvas is moved under the window's canvas");
        _ = HR;

        var sw = System.Diagnostics.Stopwatch.StartNew();
        for (int k = 0; k < 50; k++) z.Refresh(Copy(cur), Facts, Full);
        sw.Stop();
        System.Console.WriteLine($"  identical-read check of 2,400 stacks: {sw.Elapsed.TotalMilliseconds / 50:F3} ms incl. the copy (build host, .NET 10; indicative only)");
    }
}
