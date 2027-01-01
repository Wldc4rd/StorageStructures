// Round 23 : the layout a player left is the layout he finds; in the running game's memory only.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class R23Tests
{
    public static void Run(Action<bool, string> Check)
    {
        Rules(Check); SameAsLeft(Check); ChangedAway(Check); StillWaiting(Check); Size(Check); Glue(Check);
    }

    static readonly List<ItemFacts> Pool = LiveStock.Items().GroupBy(i => i.Prefab).Select(x => x.First()).ToList();
    static (List<PackKind> worn, List<PackKind> with, SectionGrid grid) Kinds(List<ItemFacts> items)
    {
        var idx = R13Tests.Index(items); var worn = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, null, 1, out var g), idx, R13Tests.SizeOf, true);
        return (worn, SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, null, 1, out _), idx, R13Tests.SizeOf, false), g);
    }
    static readonly int Top = UnitTests.Sizes[2].top;

    // One building's presenter as far as it plans (ShelfPresenter.Pass and Sections_, goods waiting on the shelves): made anew at every load, its index counting from 1.
    sealed class Visit
    {
        public SectionPlan Shown; public bool AsLeft; public UnsortedStock Stock = new UnsortedStock(); public ResortClock Clock = new ResortClock();
        bool drew; int key; readonly DisplayIndex idx = new DisplayIndex(SectionTable.Default());
        readonly PlanMemory<int> kept; readonly object session; readonly int id;
        public Visit(PlanMemory<int> kept, object session, int id) { this.kept = kept; this.session = session; this.id = id; }
        public SectionPlan Look(List<ItemFacts> items, double now, int settings = 1, bool sections = true)
        {
            idx.Rebuild(items); AsLeft = false;
            if (!sections) { Shown = null; key = settings; if (items.Count > 0) drew = true; kept.Forget(id); return null; }
            var left = !drew && items.Count > 0 ? kept.Of(session, id) : null; AsLeft = left != null && left.TakeOver(settings, 0, Goods.Of(idx), idx.Revision, ref Stock, ref Clock);
            bool sortNow = AsLeft ? Stock.None : Shown == null || settings != key || Stock.None; var before = left?.Plan ?? Shown; var (worn, with, grid) = Kinds(items);
            var next = before == null || sortNow ? null : RestructureRule.Patch(before, before.Variant == 0 ? worn : with, 1, Top);
            if (Shown == null && next != null) before = next;
            if (next == null || Clock.Sort(now, 5, idx.Revision, next)) { next = SectionPlanBuild.Guarded(before?.Grid ?? grid, worn, with, null, 1, Top, before); Clock.Done(now, idx.Revision); Stock.Sorted(idx); }
            Shown = next; key = settings; if (items.Count > 0) drew = true;
            if (drew) kept.Keep(session, id, Shown, Stock, Clock, key, 0, Goods.Of(idx), idx.Revision);
            return Shown;
        }
    }
    static bool Same(SectionPlan a, SectionPlan b) { var (draw, clear) = SectionPlan.ChangedUnits(a, b); return draw.Count == 0 && clear.Count == 0; }

    static void Rules(Action<bool, string> Check)
    {
        var m = new PlanMemory<int>(); object w1 = new object(), w2 = new object(); var stock = new UnsortedStock(); var clock = new ResortClock();
        void Keep(object w, int id, SectionPlan p) => m.Keep(w, id, p, stock, clock, 1, 0, 5UL, 1);
        var a = new SectionPlan(); var b = new SectionPlan(); Keep(w1, 1, a); Keep(w1, 2, b);
        Check(m.Of(w1, 1)?.Plan == a && m.Of(w1, 2)?.Plan == b && m.Of(w1, 3) == null, "RULE memory: each building gets its own plan back, an unknown one none");
        Keep(w1, 1, b); Check(m.Of(w1, 1).Plan == b && m.Count == 2, "RULE memory: the last drawing takes the place of the one before");
        m.Forget(1); Check(m.Of(w1, 1) == null && m.Of(w1, 2) != null && m.Count == 1, "RULE memory: one building forgotten, the others kept");
        Check(m.Of(w2, 2) == null && m.Count == 0 && m.Of(w1, 2) == null, "RULE leaving: in another world a building with the same id gets nothing, and what was remembered is gone for good");
        Keep(w1, 1, a); Keep(w2, 2, b); Check(m.Count == 1 && m.Of(w2, 1) == null && m.Of(w2, 2)?.Plan == b, "RULE leaving: the first drawing in another world empties it too");
        Keep(null, 7, a); Check(m.Count == 0 && m.Of(null, 7) == null, "RULE leaving: between two worlds nothing is remembered or handed out");
        Keep(w1, 1, a); m.Clear(); Check(m.Count == 0 && m.Of(w1, 1) == null, "RULE leaving: emptied when the world is left");
        for (int i = 0; i < 64; i++) Keep(w1, i, a); Check(m.Count == 64 && PlanMemory<int>.Most == 64, "RULE bound: 64 buildings are remembered");
        Keep(w1, 0, b); Keep(w1, 100, a);   // 0 is drawn again, so 1 is the one drawn longest ago
        Check(m.Count == 64 && m.Of(w1, 1) == null && m.Of(w1, 0)?.Plan == b && m.Of(w1, 100) != null, "RULE bound: the 65th drops the one drawn longest ago, not the one kept first");
        for (int i = 200; i < 1000; i++) Keep(w1, i, a); Check(m.Count == 64 && Enumerable.Range(936, 64).All(i => m.Of(w1, i) != null), "RULE bound: never more than 64, the last 64 drawn");
        Keep(w1, 999, a); long was = GC.GetAllocatedBytesForCurrentThread(); for (int i = 0; i < 1000; i++) Keep(w1, 999 - i % 2, a); long by = GC.GetAllocatedBytesForCurrentThread() - was;
        Check(by == 0, $"RULE memory: a building already known is written in place, nothing allocated ({by} bytes in 1,000 drawings)");
        var x = Pool.Take(30).ToList(); var ix = R13Tests.Index(x); ulong g = Goods.Of(ix); Goods.Of(ix); was = GC.GetAllocatedBytesForCurrentThread(); Goods.Of(ix); by = GC.GetAllocatedBytesForCurrentThread() - was;
        Check(g == Goods.Of(R13Tests.Index(Enumerable.Reverse(x))) && g != Goods.Of(R13Tests.Index(x.Skip(1))) && g != Goods.Of(R13Tests.Index(x.Concat(x.Take(1)))) && by == 0, $"RULE goods: the same whatever their order in the chest (another player sorted), another number when a stack came or went ({by} bytes)");
        var c = new ResortClock(); c.Done(0, 7); c.Renumber(7, 1); bool settled = !c.Look(1e6, 5, 1); var d = new ResortClock(); d.Done(0, 6); d.Look(10, 5, 7); d.Renumber(7, 1);
        Check(settled && !d.Look(20, 5, 1) && d.Look(301, 5, 1), "RULE clock: under the new index's number sorted goods stay sorted, waiting ones wait from when they came in");
    }

    // The probe of round 22: 30 stocks, each filled in three sorts; then away and back.
    static void SameAsLeft(Action<bool, string> Check)
    {
        var rng = new Random(23); int old = 0, off = 0, not = 0, twice = 0, offTwo = 0; var world = new object();
        for (int t = 0; t < 30; t++)
        {
            var some = Pool.OrderBy(_ => rng.Next()).Take(60).ToList(); var m = new PlanMemory<int>(); var v = new Visit(m, world, 1); int i = 0;
            foreach (int c in new[] { 20, 40, 60 }) { v.Look(some.Take(c).ToList(), 400 * i); v.Look(some.Take(c).ToList(), 400 * ++i); }
            var left = v.Shown; if (!Same(left, new Visit(new PlanMemory<int>(), world, 1).Look(some, 5000))) old++;
            var back = new Visit(m, world, 1); if (!Same(left, back.Look(some.OrderBy(_ => rng.Next()).ToList(), 5000))) off++; if (!back.AsLeft) not++;
            back.Look(some, 9000); if (!Same(left, back.Shown)) twice++; var again = new Visit(m, world, 1); if (!Same(left, again.Look(some, 20000))) offTwo++;
        }
        System.Console.WriteLine($"  AS LEFT, 30 stocks: without the memory {old} of 30 stand otherwise after a walk; with it {off}");
        Check(old == 30, $"probe: a first drawing of its own differs from the plan left ({old} of 30, as in 0.9.27)");
        Check(off == 0 && not == 0, $"RULE as left: the same goods after an unload = every unit and every cell as left ({30 - off} of 30)");
        Check(twice == 0 && offTwo == 0, $"RULE as left: it stays so at the next sort times and after a second walk ({twice}, {offTwo})");
        var pool = Pool.Take(60).ToList(); var mem = new PlanMemory<int>(); var one = new Visit(mem, world, 1); foreach (int c in new[] { 20, 40, 60 }) one.Look(pool.Take(c).ToList(), 0, c);
        var fresh = new Visit(new PlanMemory<int>(), world, 1).Look(pool, 0);
        Check(!Same(one.Shown, fresh) && Same(new Visit(mem, world, 2).Look(pool, 0), fresh), "RULE as left: another building with the same goods gets its own first drawing");
        Check(Same(new Visit(mem, new object(), 1).Look(pool, 0), fresh), "RULE leaving: after a rejoin the building gets a first drawing of its own (known limit)");
        // Contents not read yet at the first look: what is remembered waits for them.
        mem = new PlanMemory<int>(); one = new Visit(mem, world, 1); foreach (int c in new[] { 20, 40, 60 }) one.Look(pool.Take(c).ToList(), 0, c);
        var late = new Visit(mem, world, 1); late.Look(new List<ItemFacts>(), 0, 60); Check(Same(one.Shown, late.Look(pool, 1, 60)) && late.AsLeft, "RULE as left: an empty first look does not use up or replace what is remembered");
        one.Look(new List<ItemFacts>(), 2, 60); Check(mem.Of(world, 1).Plan.UnitsUsed == 0, "RULE as left: a building emptied before the player's eyes is remembered empty");
        // Section units off.
        mem = new PlanMemory<int>(); one = new Visit(mem, world, 1); foreach (int c in new[] { 20, 40, 60 }) one.Look(pool.Take(c).ToList(), 0, c); var was = one.Shown;
        Check(Same(was, new Visit(mem, world, 1).Look(pool, 1, 60)), "RULE switch: turned off and on again while away, nothing is noticed: as left");
        var older = new Visit(mem, world, 1); older.Look(pool, 1, 61, false); Check(mem.Count == 0 && older.Shown == null, "RULE switch: the older display takes nothing from the memory and forgets the building");
        Check(Same(older.Look(pool, 2, 60), fresh), "RULE switch: turned on again it is a first drawing of its own, as before this round");
        // Another setting changed while away: a sort over the plan left, as if he had stood there.
        mem = new PlanMemory<int>(); one = new Visit(mem, world, 1); foreach (int c in new[] { 20, 40, 60 }) one.Look(pool.Take(c).ToList(), 0, c); var set = new Visit(mem, world, 1); set.Look(pool, 1, 99); one.Look(pool, 1, 99);
        Check(!set.AsLeft && Same(set.Shown, one.Shown), "RULE switch: another setting changed while away gives what changing it on the spot gives");
    }

    // Every kind drawn, with all its stacks, or counted as not shown.
    static string Lost(SectionPlan p, List<ItemFacts> items)
    {
        var (worn, with, _) = Kinds(items); var kinds = p.Variant == 0 ? worn : with; var by = p.Units.SelectMany(u => u.Cells).GroupBy(c => c.Key).ToDictionary(g => g.Key, g => g.Sum(c => c.Stacks));
        if (p.NotShownKinds > 0 || p.SectionNotShown.Count > 0) return "a kind not shown";
        foreach (var k in kinds) { if (!by.TryGetValue(k.Key, out int n)) return k.Key + " has no place"; if (n != k.Stacks) return $"{k.Key}: {n} of {k.Stacks} stacks"; }
        foreach (var k in by.Keys) if (kinds.All(x => x.Key != k)) return k + " is gone but drawn";
        foreach (var u in p.Units) if (u.Cells.Select(c => c.Cell).Distinct().Count() != u.Cells.Count) return "two kinds in one place";
        var seen = new HashSet<(int, int, int)>(); foreach (var u in p.Units.Where(u => !u.Strip)) for (int c = u.Col; c < u.Col + u.Wide; c++) for (int r = u.Row; r < u.Row + u.Tall; r++) if (!seen.Add((u.Run, c, r))) return "two units in one place";
        return null;
    }
    static void ChangedAway(Action<bool, string> Check)
    {
        var rng = new Random(24); var world = new object(); string lost = null, other = null; int n = 0, apart = 0, shifted = 0, stoodOn = 0, gone = 0, inOut = 0; var moved = new SortedDictionary<string, (int mem, int first)>(StringComparer.Ordinal);
        for (int t = 0; t < 12; t++)
        {
            var some = Pool.OrderBy(_ => rng.Next()).Take(90).ToList(); var had = some.Take(60).ToList();
            foreach (var (name, now) in new[] { ("one more kind", some.Take(61).ToList()), ("20 more kinds", some.Take(80).ToList()), ("more stacks", had.Concat(had.Take(25)).Concat(had.Take(10)).ToList()), ("20 kinds taken", had.Skip(20).ToList()), ("some in, some out", some.Skip(15).Take(65).ToList()), ("all other goods", some.Skip(60).ToList()), ("one stack left", had.Take(1).ToList()) })
            {
                var m = new PlanMemory<int>(); var v = new Visit(m, world, 1); foreach (int c in new[] { 20, 40, 60 }) v.Look(had.Take(c).ToList(), 0, c); var left = v.Shown;
                var back = new Visit(m, world, 1); var p = back.Look(now, 1, 60); n++; if (Lost(p, now) is string l) lost ??= $"stock {t}, {name}: {l}"; var (worn, with, g) = Kinds(now);
                v.Look(now, 1, 60); v.Look(now, 400, 60); if (SectionPlan.UnitsMoved(p, v.Shown) > 0) { apart++; other ??= $"stock {t}, {name}"; }   // the player who stood there, after his next sort time
                if (name == "20 kinds taken") { var mo = SectionPlan.Moves(left, p); shifted += mo.moved; gone += mo.gone; stoodOn += p.Units.Count(u => u.SpecId != SectionCatalogue.Generic) - mo.added; inOut += left.Units.Count(u => u.Cells.Count > 0 && left.Grid.Runs[u.Run].Outside) - p.Units.Count(u => u.Cells.Count > 0 && p.Grid.Runs[u.Run].Outside); }
                moved.TryGetValue(name, out var mv); moved[name] = (mv.mem + SectionPlan.UnitsMoved(left, p), mv.first + SectionPlan.UnitsMoved(left, SectionPlanBuild.Guarded(g, worn, with, null, 1, Top, null)));
            }
        }
        System.Console.WriteLine("  CHANGED WHILE AWAY, places old and new per stock (0.9.27 in brackets): " + string.Join(", ", moved.Select(k => $"{k.Key} {k.Value.mem / 12.0:F1} ({k.Value.first / 12.0:F1})")));
        Check(lost == null && n == 84, $"RULE changed away: every kind has a place, with every stack of it, none that is gone, no two in one place ({n} cases; {lost ?? "ok"})");
        System.Console.WriteLine($"  CHANGED WHILE AWAY against a player who stood there: {apart} of {n} differ ({other})"); Check(apart == 0, $"RULE changed away: the same layout as a player has who stood there and saw the next sort ({apart} of {n} differ; {other ?? "ok"})");
        // Until round 27 goods taken out never led to a sort, and this asked for 0 places changed. Now the racks they leave empty go at the next sort; of those that stay at least three in four stand where they stood (a family whose middle rack went is set together again).
        System.Console.WriteLine($"  CHANGED WHILE AWAY, 20 kinds of 60 taken, 12 rooms: {gone} racks gone, {shifted} of the {stoodOn} that stay moved, {inOut} fewer outside");
        Check(gone > 0 && shifted * 4 <= stoodOn && moved["more stacks"].mem < 12, $"RULE changed away: goods taken out take their empty racks with them and leave three in four of the others where they stood (moved: {shifted} of {stoodOn}), more of the same nearly nothing");
        Check(moved["one more kind"].mem * 2 < moved["one more kind"].first, "RULE changed away: with one kind more, most stands where it stood");
    }

    // Left with goods that wait on a plain shelf: found so when he is back before the sort, sorted when its time went by.
    static void StillWaiting(Action<bool, string> Check)
    {
        var rng = new Random(25); var world = new object(); int bad = 0, late = 0, waits = 0;
        for (int t = 0; t < 12; t++)
        {
            var some = Pool.OrderBy(_ => rng.Next()).Take(64).ToList(); PlanMemory<int> m = null; Visit v = null; void Leave() { m = new PlanMemory<int>(); v = new Visit(m, world, 1); v.Look(some.Take(60).ToList(), 10); v.Look(some, 20); }
            Leave(); var left = v.Shown; if (left.Waiting) waits++; if (!Same(left, new Visit(m, world, 1).Look(some, 200))) bad++;
            Leave(); left = v.Shown; var b = new Visit(m, world, 1).Look(some, 400); if (left.Waiting && (b.Waiting || Lost(b, some) != null)) late++;
        }
        Check(waits > 3 && bad == 0, $"RULE waiting: back before the sort, what waited still waits where it did ({waits} stocks with goods waiting; {bad} differ)");
        Check(late == 0, $"RULE waiting: back after its time, it is sorted at the first look ({late})");
    }

    // What one kept plan holds: the live warehouse's stock, the fullest there is.
    static void Size(Action<bool, string> Check)
    {
        var (worn, with, g) = Kinds(LiveStock.Items()); var ix = R13Tests.Index(LiveStock.Items()); var keep = new List<object>(); long Mem() { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); return GC.GetTotalMemory(true); }
        SectionPlan p = null; long a = Mem(); for (int i = 0; i < 20; i++) { p = SectionPlanBuild.Guarded(SectionGrid.Build(g.Runs, UnitTests.Sizes[2].w, UnitTests.Sizes[2].h), worn, with, null, 1, Top, null); var st = new UnsortedStock(); st.Sorted(ix); keep.Add(new KeptPlan { Plan = p, Stock = st, Clock = new ResortClock() }); } long by = (Mem() - a) / 20; int cells = p.CellCount; GC.KeepAlive(keep);
        System.Console.WriteLine($"  ONE KEPT PLAN, live stock: {p.Units.Count} units, {cells} cells, {ix.Models} kinds, with its grid, stock and clock about {by / 1024} KB measured; 64 of them {by * 64 / 1048576.0:F1} MB");
        Check(by < 400_000, $"RULE bound: one kept plan is small ({by} bytes)");
    }

    static void Glue(Action<bool, string> Check)
    {
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs")), bind = System.IO.File.ReadAllText(R4Tests.Src("Display/IndexBinding.cs")), mem = System.IO.File.ReadAllText(R4Tests.Src("Display/PlanMemory.cs")), plug = System.IO.File.ReadAllText(R4Tests.Src("Plugin.cs"));
        int At(string s) { int i = pres.IndexOf(s); return i < 0 ? -1 : pres.IndexOf(s, i + 1) >= 0 ? -2 : i; }
        int early = At("if (!RestructureRule.PassNeeded("), of = At("var left = sections && !drew && whole.Stacks > 0 && !id.IsNone() ? Kept.Of(ZNet.instance, id) : null;"), asl = At("bool goesOn = left != null && left.TakeOver(key, mapVersion, Goods.Of(whole), whole.Revision, ref stock, ref clock);"), no = At("if (goesOn) sortNow = stock.None;"), draw = At("Sections_(idx, plan, left?.Plan ?? shownSections, lookup,"), keep = At("else if (drew) Kept.Keep(ZNet.instance, id, shownSections, stock, clock, key, mapVersion, Goods.Of(whole), whole.Revision); }");
        Check(early > 0 && early < of && of < asl && asl < no && no < draw && draw < keep, "glue: asked on the first drawing, kept after each, and only on a pass that draws: nothing on a pass that changes nothing");
        Check(pres.Contains("if (whole.Stacks > 0) drew = true;") && pres.Contains("if (!sections) Kept.Forget(id);") && pres.Contains("id = Warehouse.Zdo(container)?.m_uid ?? ZDOID.None;"), "glue: keyed by the building's own id; the older display forgets it; an empty first look keeps nothing");
        Check(At("if (shownSections == null && next != null) before = next;") is int o && o > At("SectionPlan next = before == null || sortNow ? null : RestructureRule.Patch(before,") && o < At("next = SectionPlanBuild.Guarded(grid, kindsWorn, kinds, kindsPlain, mps, CapFor(container, mps), before);"), "glue: a due sort on the first drawing builds on the remembered plan with the new goods put to wait");
        Check(pres.Contains("var (draw, clear) = SectionPlan.ChangedUnits(shownSections, next);"), "glue: what is drawn is told by what is drawn now, so a first drawing draws every unit");
        Check(bind.Contains("[HarmonyPatch(typeof(ZNet), \"OnDestroy\")]") && bind.Contains("static void Postfix() => ShelfPresenter.Kept.Clear();") && plug.Contains("\"BindOnAwake\", \"ForgetOnLeave\""), "glue: emptied when the world is left");
        string code = string.Join("\n", mem.Split('\n').Where(l => !l.TrimStart().StartsWith("//"))); var bad = new[] { "File", "PlayerPrefs", "Config", "ZDO", "Rpc", "RPC", "ZPackage", "UnityEngine" }.Where(w => code.Contains(w)).ToList();
        Check(bad.Count == 0, $"RULE memory only: the memory's code names no file, setting, ZDO or RPC ({string.Join(" ", bad)})");
    }
}
