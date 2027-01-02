// Round 30 : everything is shown. The wood on the shed's beams again, small and near the ridge; where the places of a full building go; the dense cabinets.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static partial class R30Tests
{
    public static void Run(Action<bool, string> Check) { Wood(Check); Table(Check); Cap(Check); Same(Check); Again(Check); Mixes(Check); Holes(Check); Most(Check); Grow(Check); Late(Check); }
    public static readonly (Size s, float w, float h, float d, int top) Shed = (Size.Shed, 4, 3, 4, 120), House = (Size.Storehouse, 6, 4, 8, 600), Ware = (Size.Warehouse, 10, 6, 12, 2400);
    static float Lid(float w, float h) => ShelfLayout.LevelY(ShelfLayout.Levels(w, h) - 1) + ShelfLayout.SlotH;
    public static readonly (string name, CabinetMap map)[] Ways = { ("ours", null), ("lists", R12Tests.Lists()) };
    public static IEnumerable<(string name, (Size s, float w, float h, float d, int top) z, List<ItemFacts> items)> Fills()
    {
        yield return ("shed", Shed, ShedStock.Items()); yield return ("storehouse", House, LiveStock.Items(HStock.Rows)); yield return ("warehouse W", Ware, LiveStock.Items(WStock.Rows));
    }
    public static UnitPlan Bay(List<ItemFacts> items, CabinetMap map, (Size s, float w, float h, float d, int top) z)
    {
        var (s, w, h, d, top) = z; float lid = Lid(w, h);
        var extras = ShownRules.ExtrasFor(true, true, GableMounts.For(s, w, h, d, lid).Count, true, RafterPlan.Segments(s, w, h, d, lid).Count, true, HookPlan.Hooks(s, w, h, d, lid).Count, true, true);
        return UnitPlanner.Plan(R13Tests.Index(items), ShelfLayout.Runs(s, w, h, d), top, 1, top, ShownRules.CabinetLookup(true, map, true, true, true, true, R11Tests.AllOn), extras);
    }

    // WOOD ON THE BEAMS. In the shed it lies there again, above head height and under the roof, in a smaller bundle; the crib places are free for other goods.
    static void Wood(Action<bool, string> Check)
    {
        var (s, w, h, d, top) = Shed; float lid = Lid(w, h); var seg = RafterPlan.Segments(s, w, h, d, lid); var ties = RafterPlan.Ties(s, w, h, d, lid);
        foreach (var g in seg.Take(1)) System.Console.WriteLine($"  WOOD shed: {seg.Count} bundles {g.Sx:F2} x {g.Sy:F2} x {g.Sz:F2} m, underside {g.Cy - g.Sy / 2f - Layout.FloorT:F2} m over the floor, top {g.Cy + g.Sy / 2f:F2} m; beams' underside {ties[0].Cy - ties[0].Sy / 2f - Layout.FloorT:F2} m over the floor, {ties[0].Sx:F2} m long");
        Check(seg.Count == 3, $"RULE wood: the shed has three places for lumber under its roof ({seg.Count})");
        float under = ties.Count == 0 ? 0f : ties.Min(t => t.Cy - t.Sy / 2f) - Layout.FloorT;
        Check(seg.Count > 0 && under >= 2.0f, $"RULE wood: their beams hang two metres or more over the floor ({under:F2} m; they hung at 1.80)");
        Check(seg.Count > 0 && seg.All(g => g.Sy <= 0.25f && g.Sz <= 1.7f), "RULE wood: the bundles are small: a quarter of a metre high, no longer than 1.7 m (they were 0.4 and 2.4)");
        Check(seg.Count > 0 && seg.All(g => Math.Abs(g.Cx) + g.Sx / 2f <= RafterPlan.HalfAt(w, h, g.Cy + g.Sy / 2f) + 1e-3f), "RULE wood: and wholly under the roof");
        // The shortest wood as drawn there (a round log is thick, so it shrinks most) still lies on both beams.
        var woods = new[] { ("Wood", 0.399f, 0.329f, 2.071f), ("RoundLog", 2.218f, 0.518f, 0.551f), ("ElderBark", 0.589f, 0.122f, 1.695f), ("Blackwood", 0.352f, 0.207f, 2.102f), ("YggdrasilWood", 2.093f, 0.342f, 0.374f) };
        foreach (var (name, bx, by, bz) in woods)
        {
            var g = seg.FirstOrDefault(); var p = ShownOrient.Fit(bx, by, bz, g.Sx, g.Sy, g.Sz, 90f, 1f); float len = p.FootZ * p.Scale, need = ties.Count < 2 ? 99f : ties.Max(t => t.Cz + t.Sz / 2f) - ties.Min(t => t.Cz - t.Sz / 2f);
            Check(len >= need, $"RULE wood: {name}, {len:F2} m long there, lies on both beams ({need:F2} m over all)");
        }
        foreach (var (name, map) in Ways)
        {
            var items = ShedStock.Items(); var bay = Bay(items, map, Shed); var p = R28Tests.Sorted(items, null, map, Shed, true);
            Check(bay.Rafters.Any(e => e.Prefab == "Wood") && !p.Units.SelectMany(u => u.Cells).Any(c => c.Prefab == "Wood"), $"RULE wood ({name}): the full shed's wood lies on the beams and takes no crib and no shelf");
        }
    }

    // WHERE THE PLACES GO, for the three kept fills.
    public static (int shown, int not) Count(SectionPlan p, List<PackKind> kinds) { var has = new HashSet<string>(p.Units.SelectMany(u => u.Cells).Select(c => c.Key)); return (kinds.Count(k => has.Contains(k.Key)), kinds.Count(k => !has.Contains(k.Key))); }
    static string FamilyOf(PackKind k) => k.Cabinet == null ? "plain shelf" : UnitFamilies.Of(SectionCatalogue.SpecFor(k.Cabinet, 1, 1)) ?? "plain shelf";
    static void Table(Action<bool, string> Check)
    {
        foreach (var (fill, z, items) in Fills()) foreach (var (name, map) in Ways)
        {
            var p = R28Tests.Sorted(items, null, map, z, true); var bay = Bay(items, map, z); var g = p.Grid; var idx = R13Tests.Index(items);
            var kinds = R28Tests.KindsOf(items, map, z, p.Variant); var (shown, not) = Count(p, kinds);
            int inM = Enumerable.Range(0, g.Runs.Count).Where(r => !g.Runs[r].Outside).Sum(g.Cols), outM = Enumerable.Range(0, g.Runs.Count).Where(r => g.Runs[r].Outside).Sum(g.Cols);
            int all = p.Units.Sum(u => u.CellCount(SectionCatalogue.Get(u.SpecId)));
            System.Console.WriteLine($"  TABLE {fill} ({name}): {items.Count} stacks, {idx.Models} kinds, {idx.Models - kinds.Count} of them on beams, hooks and gables; {inM} m of wall inside + {outM} m under the lean-tos, {g.Count} sections; places {all}, used {p.CellCount}, empty {all - p.CellCount}; kinds on racks {shown}, NOT shown {not}; density {p.Density}, plan {p.Variant}");
            int own = p.Units.Where(u => u.SpecId != SectionCatalogue.Generic && u.SpecId != SectionCatalogue.Pigeonholes).SelectMany(u => u.Cells).Select(c => c.Key).Distinct().Count(), hole = p.Units.Where(u => u.SpecId == SectionCatalogue.Pigeonholes).SelectMany(u => u.Cells).Select(c => c.Key).Distinct().Count();
            var wornKeys = new HashSet<string>(kinds.Where(k => k.Worn).Select(k => k.Key)); int crates = p.Units.Where(u => u.SpecId == SectionCatalogue.Generic || u.SpecId == SectionCatalogue.Pigeonholes).SelectMany(u => u.Cells).Select(c => c.Key).Distinct().Count(wornKeys.Contains);
            System.Console.WriteLine($"  STYLE {fill} ({name}): {own} kinds in cabinets of their family, {hole} in {p.Units.Count(u => u.SpecId == SectionCatalogue.Pigeonholes)} m of pigeonholes, {shown - own - hole} on plain shelves; {crates} of {wornKeys.Count} worn kinds as picture crates; {p.ModelCount} copies");
            foreach (var f in p.Units.GroupBy(u => UnitFamilies.Of(u.SpecId) ?? "plain shelf").OrderByDescending(f => f.Sum(u => u.Strip ? 0 : u.Wide * u.Tall)))
            {
                int area = f.Sum(u => u.Strip ? 0 : u.Wide * u.Tall), cells = f.Sum(u => u.CellCount(SectionCatalogue.Get(u.SpecId))), used = f.Sum(u => u.Cells.Count), ks = f.SelectMany(u => u.Cells).Select(c => c.Key).Distinct().Count();
                System.Console.WriteLine($"  TABLE   {f.Key}: {area} sections, {cells} places, {used} used, {ks} kinds ({string.Join(", ", f.GroupBy(u => u.SpecId).Select(x => $"{x.Count()} {x.Key}"))})");
            }
            var has = new HashSet<string>(p.Units.SelectMany(u => u.Cells).Select(c => c.Key));
            foreach (var f in kinds.Where(k => !has.Contains(k.Key)).GroupBy(FamilyOf)) System.Console.WriteLine($"  TABLE   not shown, {f.Key}: {f.Count()} ({(f.Key == "plain shelf" ? "every plain place is taken" : "its racks are full or found no free place, and every plain place is taken")}): {string.Join(" ", f.Select(k => k.Prefab + (k.Worn ? "*" : "")).Take(14))}");
            Check(not == 0, $"RULE all shown ({fill}, {name}): every kind is on display ({not} are not)");
            Check(not == p.NotShownKinds, $"table {fill} ({name}): the count is the plan's own ({not}, {p.NotShownKinds})");
        }
    }

    // THE CAP ON DRAWN COPIES (the tier's stacks): one copy of every kind first. In the game's shed 120 copies stood in 80 places and the kinds after them were left out.
    static void Cap(Action<bool, string> Check)
    {
        var grid = SectionGrid.Build(ShelfLayout.Runs(Shed.s, Shed.w, Shed.h, Shed.d), Shed.w, Shed.h);
        var kinds = Enumerable.Range(0, 30).Select(i => new PackKind { Key = $"K{i:00}", Prefab = $"K{i:00}", SectionId = "materials", Cabinet = i < 20 ? CabinetFamilies.TubShelf : null, Stacks = 3, Units = 30 }).ToList();
        foreach (int cap in new[] { 30, 40, 2400 })
        {
            var p = SectionPacker.Pack(grid, kinds, 1, cap); var again = RestructureRule.Patch(p, kinds, 1, cap);
            Check(Count(p, kinds).shown == 30 && p.ModelCount <= cap, $"RULE cap {cap}: every one of 30 kinds has a copy ({Count(p, kinds).shown} shown, {p.ModelCount} copies)");
            Check(p.Tight == (cap < 2400) && again.ModelCount == p.ModelCount, $"RULE cap {cap}: and loaded again it shows the same copies ({p.ModelCount}, {again.ModelCount})");
        }
    }
    // A BUILDING THAT IS NOT FULL LOOKS AS ON 0.9.32 (sums taken on 3d877ea).
    public static IEnumerable<(string name, (Size s, float w, float h, float d, int top) z, List<ItemFacts> items)> NotFull()
    {
        yield return ("half-full shed", Shed, ShedStock.Items().Where((x, n) => n % 2 == 0).ToList()); yield return ("shed, a third", Shed, ShedStock.Items().Where((x, n) => n % 3 == 1).ToList());
        yield return ("storehouse", House, LiveStock.Items(HStock.Rows)); yield return ("live warehouse", Ware, LiveStock.Items());
        yield return ("W, three kinds of four", Ware, LiveStock.Items(WStock.Rows.Where((x, n) => n % 4 != 0).ToArray()));
    }
    public static readonly string[] Was = { "84f4b4c1d4d0842d", "f8eb2244fdd45d28", "a6b7712c937ab861", "12117a5f62e05070", "d632d1b699eb4ab0", "dfc1a93997179ce9", "a5483aafe989b551", "71c9d97fd8fa10f0", "e134ebc411e7d115", "122e41e2d12dc864" };
    static void Same(Action<bool, string> Check)
    {
        int i = 0;
        foreach (var (what, z, items) in NotFull()) foreach (var (name, map) in Ways)
        {
            var p = R28Tests.Sorted(items, null, map, z, true); string g = R29Tests.Digest(p, Bay(items, map, z)), was = i < Was.Length ? Was[i] : "?"; i++;
            System.Console.WriteLine($"  SAME {what} ({name}): {items.Count} stacks, {p.NotShownKinds} not shown, {p.ModelCount} copies: {g}");
            Check(g == was, $"RULE not full ({what}, {name}): planned as on 0.9.32, place for place ({g}, {was})");
            Check(!p.Units.Any(u => u.SpecId == SectionCatalogue.Pigeonholes), $"RULE not full ({what}, {name}): no pigeonholes");
        }
    }
    // SORTED AGAIN with the same goods a full building does not move; loaded again it shows the same; and when goods leave it goes back to its usual racks.
    static void Again(Action<bool, string> Check)
    {
        foreach (var (fill, z, items) in Fills()) foreach (var (name, map) in Ways)
        {
            var t0 = System.Diagnostics.Stopwatch.StartNew(); var p = R28Tests.Sorted(items, null, map, z, true); long first = t0.ElapsedMilliseconds; t0.Restart(); var q = R28Tests.Sorted(items, p, map, z, false); long second = t0.ElapsedMilliseconds; var m = SectionPlan.Moves(p, q); var (draw, clear) = SectionPlan.ChangedUnits(p, q);
            System.Console.WriteLine($"  AGAIN {fill} ({name}): sorted again {m.moved} moved, {m.added} new, {m.gone} gone, {draw.Count} drawn anew, {q.NotShownKinds} not shown; {first} ms, {second} ms; afresh {q.Fresh}");
            Check(q.NotShownKinds == 0, $"RULE again ({fill}, {name}): still everything shown ({q.NotShownKinds} not)");
            Check(m.moved + m.added + m.gone == 0, $"RULE again ({fill}, {name}): no rack moves when the same goods are sorted again ({m.moved} moved, {m.added} new, {m.gone} gone)");
            var r = RestructureRule.Patch(p, R28Tests.KindsOf(items, map, z, p.Variant), 1, z.top); Check(r.NotShownKinds == 0 && r.ModelCount == p.ModelCount, $"RULE again ({fill}, {name}): loaded again the same is shown ({r.NotShownKinds} not, {r.ModelCount} copies, {p.ModelCount})");
            var few = items.Take(items.Count / 4).ToList(); var s = R28Tests.Sorted(few, p, map, z, false); Check(s.NotShownKinds == 0 && !s.Units.Any(u => u.SpecId == SectionCatalogue.Pigeonholes), $"RULE again ({fill}, {name}): with a quarter of the goods left the usual racks are back ({s.Units.Count(u => u.SpecId == SectionCatalogue.Pigeonholes)} pigeonholes)");
        }
    }
    // ANY MIX. Full sheds and storehouses of random goods out of W's 1,222 kinds, every stack another kind: the hardest case there is.
    static void Mixes(Action<bool, string> Check)
    {
        var pool = LiveStock.Items(WStock.Rows).GroupBy(x => x.Prefab).Select(x => x.First()).ToList();
        foreach (var (what, z, stacks, n) in new[] { ("shed, 120 stacks", Shed, 120, 12), ("shed, 240 stacks", (Shed.s, Shed.w, Shed.h, Shed.d, 240), 240, 8), ("storehouse, 600 stacks", House, 600, 3) }) foreach (var (name, map) in Ways)
        {
            var rng = new Random(30); int worst = 0, sum = 0, holes = 0;
            for (int t = 0; t < n; t++) { var mix = pool.OrderBy(_ => rng.Next()).Take(stacks).ToList(); var p = R28Tests.Sorted(mix, null, map, z, true); worst = Math.Max(worst, p.NotShownKinds); sum += p.NotShownKinds; holes += p.Units.Count(u => u.SpecId == SectionCatalogue.Pigeonholes); }
            System.Console.WriteLine($"  MIX {what} ({name}), every stack another kind: {n} tried, at worst {worst} not shown, {sum} in all, {holes / n} m of pigeonholes on average");
            Check(worst == 0, $"RULE mix ({what}, {name}): every kind is shown ({worst} not, at worst)");
        }
    }
    // THE HOLES: every place lies inside its hole, at the front; its goods are like beside like.
    static void Holes(Action<bool, string> Check)
    {
        var spec = SectionCatalogue.Get(SectionCatalogue.Pigeonholes); var t = UnitTypes.Get(spec.Draw); string why = null; int n = 0;
        foreach (var z in new[] { Shed, House, Ware })
        {
            var g = SectionGrid.Build(ShelfLayout.Runs(z.s, z.w, z.h, z.d), z.w, z.h);
            foreach (var sec in g.Sections)
            {
                var run = SectionCatalogue.UnitRun(spec, g.Runs[sec.RunIndex], sec); var one = new List<Rack> { run }; var places = ShelfLayout.Places(one); var info = ShelfLayout.BayInfos(one)[0]; var parts = UnitTypes.BayParts(t, run, 0, Layout.StyleOf(z.s)).Where(b => b.Fit == Fit.Panel).ToList();
                for (int c = 0; c < spec.Cells; c++)
                {
                    var q = ShelfLayout.CellPlaceIn(run, places, info, t, c); n++; float front = run.AlongZ ? (run.FaceX > 0 ? run.X1 - q.Cx - q.Sx / 2f : q.Cx - q.Sx / 2f - run.X0) : (run.FaceZ > 0 ? run.Z1 - q.Cz - q.Sz / 2f : q.Cz - q.Sz / 2f - run.Z0);
                    if (Math.Abs(front) > 1e-3f) why ??= $"{z.s} place {c}: {front:F2} m behind the front edge";
                    float k = ShelfLayout.FillBox;   // the box the presenter draws in
                    foreach (var b in parts) if (Math.Abs(b.Cx - q.Cx) < (b.Sx + q.Sx * k) / 2f - 2e-3f && Math.Abs(b.Cz - q.Cz) < (b.Sz + q.Sz * k) / 2f - 2e-3f && Math.Abs(b.Cy - (q.Cy - ShelfLayout.RestDrop(true, false, q.Sy))) < (b.Sy + q.Sy * k) / 2f - 2e-3f) why ??= $"{z.s} place {c} cuts a board";
                }
            }
        }
        Check(n > 0 && why == null, $"RULE holes: each of {n} places lies in its own hole, at the front ({why ?? "ok"})");
        Check(SizeCap.TryRule(t.Id + " cell", out var rule) && rule.Abs <= 0.25f, "RULE holes: nothing in a hole is drawn wider than the hole");
        var w = R28Tests.Sorted(LiveStock.Items(WStock.Rows), null, null, Ware, true); var by = R28Tests.KindsOf(LiveStock.Items(WStock.Rows), null, Ware, w.Variant).ToDictionary(k => k.Key); int pairs = 0, unlike = 0;
        foreach (var u in w.Units.Where(u => u.SpecId == spec.Id)) foreach (var c in u.Cells) { var o = u.Cells.FirstOrDefault(x => x.Cell == c.Cell + 1 && x.Cell / t.CellsPerLevel == c.Cell / t.CellsPerLevel); if (o == null) continue; pairs++; if (GoodsSort.Rank(by[c.Key]) != GoodsSort.Rank(by[o.Key])) unlike++; }
        System.Console.WriteLine($"  HOLES in W: {pairs} pairs of neighbours, {unlike} of two sorts"); Check(pairs > 50 && unlike * 5 <= pairs, $"RULE holes: like beside like ({unlike} of {pairs} neighbours are of two sorts)");
        // Two sorts whose names alternate (A0 a fish, A1 a gem, ...): in the holes each sort stands together, so along a metre's boards the sort changes once.
        var one0 = SectionGrid.Build(ShelfLayout.Runs(Shed.s, Shed.w, Shed.h, Shed.d).Take(1).ToList(), Shed.w, Shed.h); int room = one0.Count * 4 + 32;   // so full that both sorts go into the holes
        var two = Enumerable.Range(0, room).Select(i => new PackKind { Key = $"A{i:00}", Prefab = $"A{i:00}", SectionId = i % 2 == 0 ? "fish" : "valuables", Stacks = 1, Units = 1 }).ToList(); var dp = SectionPacker.Dense(one0, two, 1, 2400);
        var hu = dp.Units.Where(u => u.SpecId == spec.Id).ToList(); var order = GoodsSort.Along(hu.SelectMany(u => u.Cells.Select(c => (u, c.Cell))).ToList(), t.CellsPerLevel).Select(x => x.u.Cells.First(c => c.Cell == x.Item2).SectionId).ToList(); int changes = Enumerable.Range(1, Math.Max(0, order.Count - 1)).Count(i => order[i] != order[i - 1]);
        Check(hu.Count > 0 && order.Count >= 12 && order.Distinct().Count() == 2 && changes == 1, $"RULE holes: two sorts with alternating names stand apart ({hu.Count} m of holes, {order.Count} goods, the sort changes {changes} times)");
        Check(!w.Units.Where(u => u.SpecId == spec.Id).SelectMany(u => u.Cells).Any(c => by[c.Key].Worn), "RULE holes: no worn or wielded thing in a hole while plain shelves take it");
    }
    // HOW MANY KINDS A BUILDING CAN SHOW AT MOST, against the stacks it holds.
    static void Most(Action<bool, string> Check)
    {
        foreach (var (z, most) in new[] { (Shed, 240), (House, 1200), (Ware, 2400) })
        {
            var g = SectionGrid.Build(ShelfLayout.Runs(z.s, z.w, z.h, z.d), z.w, z.h); int per = SectionCatalogue.Get(SectionCatalogue.Pigeonholes).Cells, strips = 0;
            foreach (var st in g.Strips) if (st.Usable) strips += g.Cols(st.RunIndex) * 2;
            int all = g.Count * per + strips, metres = Enumerable.Range(0, g.Runs.Count).Sum(g.Cols), rows = Enumerable.Range(0, g.Runs.Count).Max(g.Rows), lack = Math.Max(0, most - all);
            int usual = g.Count * 4 + strips;
            System.Console.WriteLine($"  MOST {z.s}: {metres} m of wall, {g.Count} sections; all plain shelves {usual} places, all pigeonholes {all}; holds {most} stacks at its last tier; short by {lack} places = {Math.Ceiling(lack / (double)(per * rows))} m of wall {rows} rows high");
            // What still looks like a store room: half the sections pigeonholes, half shelves and family cabinets (counted as shelves: four a section).
            int Good(float d2) { var q = SectionGrid.Build(ShelfLayout.Runs(z.s, z.w, z.h, d2), z.w, z.h); int k = q.Count * (per + 4) / 2; foreach (var st in q.Strips) if (st.Usable) k += q.Cols(st.RunIndex) * 2; return k; }
            float need = z.d; while (Good(need) < most && need < 99f) need += 1f; int good = Good(z.d);
            System.Console.WriteLine($"  MOST {z.s}: with half its sections pigeonholes {good} kinds, of {most} stacks; for all of them, each another kind: {Math.Ceiling(Math.Max(0, most - good) / (double)((per + 4) / 2 * rows))} m of wall more, or {need} m deep in place of {z.d}");
            foreach (var (how, w2, h2, d2) in new[] { ("2 m longer", z.w, z.h, z.d + 2f), ("half a metre higher", z.w, z.h + 0.5f, z.d) })
            {
                var g2 = SectionGrid.Build(ShelfLayout.Runs(z.s, w2, h2, d2), w2, h2); int n2 = g2.Count * per; foreach (var st in g2.Strips) if (st.Usable) n2 += g2.Cols(st.RunIndex) * 2;
                System.Console.WriteLine($"  MOST {z.s}, {how} ({w2} x {h2} x {d2}): {n2} places, all pigeonholes");
            }
            var kinds = Enumerable.Range(0, Math.Min(all, most)).Select(i => new PackKind { Key = $"K{i:0000}", Prefab = $"K{i:0000}", SectionId = "materials", Stacks = 1, Units = 1 }).ToList(); var p = SectionPacker.Dense(g, kinds, 1, most);
            Check(p.NotShownKinds == 0, $"RULE most {z.s}: {kinds.Count} kinds, one stack each, are all shown ({p.NotShownKinds} not)");
        }
    }

    // FILLED BIT BY BIT, as a player does: ten stacks at a time, sorted after each. Everything is shown after every sort, and a sort that changes the style of a shelf moves few racks.
    static void Grow(Action<bool, string> Check)
    {
        foreach (var (name, map) in Ways)
        {
            var all = ShedStock.Items(); SectionPlan p = R28Tests.Sorted(new List<ItemFacts>(), null, map, Shed, true); int worst = 0; var line = new List<string>();
            for (int n = 10; n <= 120; n += 10)
            {
                var some = all.Take(n).ToList(); var q = R28Tests.Sorted(some, p, map, Shed, n == 10); var m = SectionPlan.Moves(p, q); worst = Math.Max(worst, q.NotShownKinds);
                line.Add($"{some.Count}: {q.NotShownKinds} not shown, {m.moved} moved, {q.Units.Count(u => u.SpecId == SectionCatalogue.Pigeonholes)} m of holes"); p = q;
            }
            System.Console.WriteLine($"  GROW shed ({name}): {string.Join("; ", line)}");
            Check(worst == 0, $"RULE grow ({name}): every kind is shown after every sort ({worst} not, at worst)");
        }
    }

    // GOODS COME INTO A BUILDING ALREADY FULL: W from three quarters to all at one sort. Everything is shown; the time is printed.
    static void Late(Action<bool, string> Check)
    {
        foreach (var (name, map) in Ways)
        {
            var all = LiveStock.Items(WStock.Rows); var some = LiveStock.Items(WStock.Rows.Where((x, n) => n % 4 != 0).ToArray()); var p = R28Tests.Sorted(some, null, map, Ware, true);
            var t = System.Diagnostics.Stopwatch.StartNew(); var q = R28Tests.Sorted(all, p, map, Ware, false); System.Console.WriteLine($"  LATE W ({name}): {t.ElapsedMilliseconds} ms, {SectionPlan.Moves(p, q)}, {q.NotShownKinds} not shown");
            Check(q.NotShownKinds == 0, $"RULE late ({name}): the last quarter of W's goods comes in, and all of it is shown ({q.NotShownKinds} not)");
            Check(!ResortClock.Spare(q), $"RULE late ({name}): and it asks for no further sort by itself");
        }
        // Flat things stand on edge in a hole as on a shelf.
        Check(ShownOrient.FlatOnEdge(1.07f, 0.117f, 1.071f, "pigeonhole cell", true) && ShownOrient.MayTurnOver("pigeonhole cell"), "RULE holes: goods are turned there as on the plain shelf");
    }
}
