// Round 24 : a batch of new kinds does not rearrange the room; every cupboard door has its whole line.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class R24Tests
{
    public static void Run(Action<bool, string> Check)
    {
        TheLook(Check); Batches(Check); Mixed(Check); Counting(Check); GivesWay(Check); PlainGoods(Check); Doors(Check); Glue(Check);
    }

    // The stock of the 0.9.28 game look, deposit by deposit, as the server's copies of that building have it (one kind there is of unknown name). The hall room papers are
    // named K00 to K57: 13, 35 and 52 hall rooms, two enchant scrolls with the second batch, four maps with the third.
    const string One = "AxeBerzerkr AxeBerzerkrNature AxeEarly Club Club CrossbowArbalest CrossbowEvoCoreSwamp_DO CrossbowEvoRenegadeSwamp_DO CrossbowGold CrossbowRipper Hammer Hammer KnifeSkollAndHati MaceBronze MeadowsDefender_RtD MistlandsDefender_RtD OffhandCrossbowBronze_DO OffhandThrowingJavelinIron_DO PageArcane_DO PlainsDefender_RtD SledgeIron SwampDefender_RtD";
    const string Two = "UnknownAxe AtgeirIron Battleaxe BlackForestDualMaces Cultivator KnifeChitin KnifeFlint Lantern MaceSilver PT_BriarWard PT_StaffWarboneCall PickaxeIron ShieldBlackmetal ShieldIronTower SpearFlint SwordBronze SwordIron THSwordKrom Tankard ToolSignalBoarding_DO";
    const string Plain = "BoneFragments CarrotSeeds Coal Dandelion Feathers Flint Honey LeatherScraps Mushroom Raspberry Resin Stone";
    static ItemFacts Fact(string p, string type = "Material", string skill = "None", int units = 1) => new ItemFacts { Prefab = p, Token = "$" + p, Type = type, Skill = skill, Ammo = "", Stack = units, MaxStack = Math.Max(1, units), Quality = 1 };
    static ItemFacts Gear(string p)
    {
        var r = HeldModels.Rows.FirstOrDefault(x => x.StartsWith(p + "|"))?.Split('|'); if (r != null) return Fact(p, r[1], r[2]);
        return p == "PT_BriarWard" ? Fact(p, "Shield", "Blocking") : p == "Lantern" ? Fact(p, "Torch") : p == "PageArcane_DO" ? Fact(p, units: 30) : Fact(p, "TwoHandedWeapon");
    }
    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    // The held model's own size where it was read; its thickness is assumed.
    static (float x, float y, float z)? SizeOf(string p) { var r = HeldModels.Rows.FirstOrDefault(x => x.StartsWith(p + "|"))?.Split('|'); return r != null ? (F(r[7]), 0.12f, F(r[6])) : R13Tests.SizeOf(p); }
    static ItemFacts Paper(int i) => Fact("PT_HallRoom_K" + i.ToString("D2"));
    public static List<List<ItemFacts>> Deposits()
    {
        IEnumerable<ItemFacts> P(int a, int b) => Enumerable.Range(a, b - a).Select(Paper); var maps = "Meadows Mountain Plains Swamp".Split(' ').Select(x => Fact("PoV_TreasureMap_" + x));
        var steps = new[] { One.Split(' ').Select(Gear), Two.Split(' ').Select(Gear), P(0, 13), P(13, 35).Concat(new[] { Fact("PT_EnchantScroll"), Fact("PT_EnchantScrollBoss") }), P(35, 52).Concat(maps), Plain.Split(' ').Select(x => Fact(x, x == "Honey" || x == "Mushroom" || x == "Raspberry" ? "Consumable" : "Material", "None", 50)) };
        var L = new List<List<ItemFacts>>(); var sum = new List<ItemFacts>(); foreach (var s in steps) { sum = sum.Concat(s).ToList(); L.Add(sum); } return L;
    }
    public static SectionPlan Sorted(List<ItemFacts> items, SectionPlan prev, CabinetMap map = null)
    {
        var idx = R13Tests.Index(items); var worn = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, map, 1, out var g), idx, SizeOf, true); var with = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, map, 1, out _), idx, SizeOf, false);
        if (prev != null) prev = RestructureRule.Patch(prev, prev.Variant == 0 ? worn : with, 1, UnitTests.Sizes[2].top);   // the goods waited first, as in the game
        return SectionPlanBuild.Guarded(prev?.Grid ?? g, worn, with, null, 1, UnitTests.Sizes[2].top, prev);
    }
    // Only shown at once, as between two sorts.
    public static SectionPlan Patched(List<ItemFacts> items, SectionPlan prev, CabinetMap map = null)
    {
        var idx = R13Tests.Index(items); var k = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, map, 1, out _), idx, SizeOf, prev.Variant == 0); return RestructureRule.Patch(prev, k, 1, UnitTests.Sizes[2].top);
    }
    // Units of `a` that stand elsewhere (or not at all) in `b`, by family.
    static Dictionary<string, int> Gone(SectionPlan a, SectionPlan b)
    {
        var now = new HashSet<string>(b.Units.Select(u => u.SpecId + "@" + u.PlaceKey)); return a.Units.Where(u => u.SpecId != SectionCatalogue.Generic && !now.Contains(u.SpecId + "@" + u.PlaceKey)).GroupBy(u => UnitFamilies.Of(u.SpecId)).ToDictionary(g => g.Key, g => g.Count());
    }
    static string Map(SectionPlan p) => string.Join("\n", Enumerable.Range(0, p.Grid.Runs.Count).Where(r => !SectionPacker.InMiddle(p.Grid, r)).Select(r => "      " + p.Grid.Runs[r].Name.PadRight(9) + string.Join(" | ", Enumerable.Range(0, p.Grid.Rows(r)).Reverse().Select(row => string.Concat(Enumerable.Range(0, p.Grid.Cols(r)).Select(c => { var u = p.CoverOf(r, c, row); var f = u == null ? null : UnitFamilies.Of(u.SpecId); return f == null ? "." : f.Substring(0, 1); }))))));

    static void TheLook(Action<bool, string> Check)
    {
        foreach (var (name, map) in new[] { ("ours", (CabinetMap)null), ("lists", R12Tests.Lists()) })
        {
            SectionPlan p = null; List<ItemFacts> had = null; int i = 0;
            foreach (var s in Deposits())
            {
                var q = Sorted(s, p, map); System.Console.WriteLine($"  LOOK {name} {i++}: {s.Count} stacks, units {q.Units.Count(u => u.SpecId != SectionCatalogue.Generic)} used {q.UnitsUsed}, places {SectionPlan.UnitsMoved(p, q)} {RestructureRule.Counts(SectionPlan.Moves(p, q))}{(q.Fresh ? " FRESH" : "")} gone {(p == null ? "" : string.Join(" ", Gone(p, q).Select(k => k.Key + "=" + k.Value)))} runs {string.Join(" ", UnitFamilies.Runs(q).Select(k => k.Key + "=" + k.Value))} short {q.Short} middle {q.Middle} dens {q.Density}\n{Map(q)}"); if (i > 2 && i < 6) { var m = SectionPlan.Moves(p, q); var gone = Gone(p, q); var o = Others(p, q, had, s); bool inside = !q.Units.Any(u => u.SpecId == SectionCatalogue.ScrollRack && q.Grid.Runs[u.Run].Outside);
                    Check(o.moved == 0 && m.moved <= 1 && gone.Keys.All(k => k == "papers") && !q.Fresh && UnitFamilies.Runs(q)["papers"] == 1 && inside, $"RULE room stays ({name}): the look's paper batch {i - 2}: {o.moved} of {o.all} units with the same goods moved, {m.moved} in all, papers in one place inside"); }
                p = q; had = s;
            }
        }
    }

    // Units whose goods did not change (every group with the same kinds and stacks as before) and that do not stand where they stood. `all` = how many there are.
    static (int moved, int all) Others(SectionPlan a, SectionPlan b, List<ItemFacts> had, List<ItemFacts> has)
    {
        Dictionary<string, string> Of(SectionPlan p) => p.Units.Where(u => u.SpecId != SectionCatalogue.Generic).GroupBy(u => u.SpecId).ToDictionary(g => g.Key, g => string.Join(",", g.SelectMany(u => u.Cells).Where(c => !c.Patched).GroupBy(c => c.Key).OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key + ":" + k.Sum(c => c.Stacks))));
        var x = Of(a); var y = Of(b); var same = new HashSet<string>(x.Keys.Where(k => y.TryGetValue(k, out var v) && v == x[k])); var now = new HashSet<string>(b.Units.Select(u => u.SpecId + "#" + u.Ordinal + "@" + u.PlaceKey));
        var L = a.Units.Where(u => same.Contains(u.SpecId)).ToList(); return (L.Count(u => !now.Contains(u.SpecId + "#" + u.Ordinal + "@" + u.PlaceKey)), L.Count);
    }
    // The look's gear in other orders, so its rooms stand otherwise; then its three paper batches.
    static void Batches(Action<bool, string> Check)
    {
        var d = Deposits(); var gear = d[1]; var n = new int[3]; var once = new int[3]; var fresh2 = new int[3]; var others = new List<int>[] { new List<int>(), new List<int>(), new List<int>() }; int fresh = 0, torn = 0, outside = 0; long worst = 0; var rng = new Random(24);
        for (int t = 0; t < 40; t++)
        {
            var g = gear.OrderBy(_ => rng.Next()).ToList(); var p = Sorted(g, Sorted(g.Take(22).ToList(), null)); var had = g;
            for (int b = 0; b < 3; b++)
            {
                var has = g.Concat(d[2 + b].Skip(gear.Count)).ToList(); var w = System.Diagnostics.Stopwatch.StartNew(); var q = Sorted(has, p); worst = Math.Max(worst, w.ElapsedMilliseconds);
                n[b] += SectionPlan.UnitsMoved(p, q); var mv = SectionPlan.Moves(p, q); once[b] += mv.moved; fresh2[b] += mv.added; others[b].Add(Others(p, q, had, has).moved); if (q.Fresh) fresh++; if (UnitFamilies.Runs(q)["papers"] > 1) torn++; if (q.Units.Any(u => u.SpecId == SectionCatalogue.ScrollRack && q.Grid.Runs[u.Run].Outside)) outside++; p = q; had = has;
            }
        }
        System.Console.WriteLine($"  BATCHES 40 rooms of the look's gear, places per sort: {string.Join(", ", n.Select(x => $"{x / 40.0:F1}"))}; units moved, each once: {string.Join(", ", once.Select(x => $"{x / 40.0:F1}"))}, new {string.Join(", ", fresh2.Select(x => $"{x / 40.0:F1}"))}; units moved whose goods did not change: {string.Join(", ", others.Select(o => $"mean {o.Average():F1} most {o.Max()} none in {o.Count(v => v == 0)}"))}; afresh {fresh} torn {torn} outside {outside}; slowest {worst} ms");
        Check(others.All(o => o.Max() == 0) && torn == 0 && outside == 0 && fresh == 0, $"RULE room stays: 40 rooms of the look's gear, three paper batches each: no unit whose goods did not change moves, the papers stay whole and inside ({string.Join(", ", others.Select(o => o.Sum()))} moved, torn {torn}, outside {outside}, afresh {fresh})");
    }
    // Any goods into rooms of any filling.
    static void Mixed(Action<bool, string> Check)
    {
        var pool = LiveStock.Items().GroupBy(i => i.Prefab).Select(x => x.First()).ToList(); var rng = new Random(2424); int smallSum = 0, smallMost = 0, fullSum = 0; string two = null;
        foreach (int size in new[] { 40, 80, 120, 160 }) foreach (int add in new[] { 1, 12, 24 })
        {
            int fresh = 0, cases = 0, any = 0, sum = 0, all = 0, torn = 0, sent = 0, worst = 0; long ms = 0; string who = "";
            for (int t = 0; t < 30; t++)
            {
                var some = pool.OrderBy(_ => rng.Next()).Take(size + add).ToList(); var had = some.Take(size).ToList(); SectionPlan p = null; foreach (int c in new[] { size / 2, size * 3 / 4, size }) p = R24Sorted(some.Take(c).ToList(), p);
                var w = System.Diagnostics.Stopwatch.StartNew(); var q = R24Sorted(some, p); ms = Math.Max(ms, w.ElapsedMilliseconds); var o = Others(p, q, had, some); cases++; two ??= Overlap(q); sum += o.moved; all += o.all; if (o.moved > 0) any++; if (o.moved > worst) { worst = o.moved; who = $"{t}"; } if (q.Fresh) fresh++;
                var a = UnitFamilies.Runs(p); var b = UnitFamilies.Runs(q); torn += b.Count(k => k.Value > 1 && (!a.TryGetValue(k.Key, out int v) || v == 1));
                bool Out(SectionPlan x, string f) => x.Units.Any(u => u.SpecId != SectionCatalogue.Generic && UnitFamilies.Of(u.SpecId) == f && x.Grid.Runs[u.Run].Outside); sent += a.Keys.Count(f => f != "raw" && !Out(p, f) && Out(q, f));
            }
            System.Console.WriteLine($"  MIXED {size} kinds + {add}: of {all} units with the same goods {sum} moved, in {any} of {cases} sorts, most {worst} (stock {who}); afresh {fresh}, torn {torn}, families sent out {sent}, slowest {ms} ms"); if (size <= 80) { smallSum += sum; smallMost = Math.Max(smallMost, worst); } else fullSum += sum;
        }
        Check(two == null, $"RULE plan: no two units in one place ({two ?? "ok"})");
        Check(smallMost <= 3 && smallSum <= 55, $"RULE room stays: rooms of 40 and 80 kinds, any goods added: at most 3 units with the same goods move in a sort, {smallSum} in 180 sorts (0.9.28: 13, and 111)");
        // Round 26 (nothing outside while there is room inside) moves more in rooms of 120 and 160 kinds: 410, 234 in 0.9.29.
        Check(fullSum <= 420, $"RULE room stays: nearly full rooms: what bringing goods inside costs stays bounded ({fullSum} in 180 sorts; 234 in 0.9.29, 360 in 0.9.28)");
    }
    static SectionPlan R24Sorted(List<ItemFacts> items, SectionPlan prev)
    {
        var idx = R13Tests.Index(items); var worn = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, null, 1, out var g), idx, R13Tests.SizeOf, true); var with = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, null, 1, out _), idx, R13Tests.SizeOf, false);
        if (prev != null) prev = RestructureRule.Patch(prev, prev.Variant == 0 ? worn : with, 1, UnitTests.Sizes[2].top); return SectionPlanBuild.Guarded(prev?.Grid ?? g, worn, with, null, 1, UnitTests.Sizes[2].top, prev);
    }

    static void Counting(Action<bool, string> Check)
    {
        PlacedUnit U(string spec, int o, int col) => new PlacedUnit { SpecId = spec, Ordinal = o, Run = 0, Col = col, Row = 0, Wide = 1, Tall = 1 };
        var a = new SectionPlan(); var b = new SectionPlan(); foreach (int i in new[] { 0, 1, 2 }) a.Units.Add(U("scrollrack", i, i)); a.Units.Add(U("tubstack", 0, 5)); a.Units.Add(U(SectionCatalogue.Generic, 0, 7));
        b.Units.Add(U("scrollrack", 0, 0)); b.Units.Add(U("scrollrack", 1, 8)); b.Units.Add(U("scrollrack", 2, 9)); b.Units.Add(U("scrollrack", 3, 3)); b.Units.Add(U(SectionCatalogue.Generic, 0, 1));
        Check(SectionPlan.Moves(a, b) == (2, 1, 1) && SectionPlan.UnitsMoved(a, b) == 6 && SectionPlan.Moves(a, a) == (0, 0, 0) && SectionPlan.Moves(null, b) == (0, 4, 0), $"RULE log: a moved unit is counted once, new and gone ones apart ({SectionPlan.Moves(a, b)}); 0.9.28's number, {SectionPlan.UnitsMoved(a, b)}, was two a moved unit and one a new or gone one");
        Check(RestructureRule.Line((2, 1, 1), 3.0, false) == "Shown restructure: 2 units moved, 1 new, 1 gone, 3.0 ms.", "RULE log: the line says what it counts and starts as before");
    }

    // Rows of 1 to 8 doors over open places, in cabinets of 1 to 4 metres, on a side wall and the back wall: every door has one line and one handle, the line as high as its door and
    // never behind a board.
    static void Doors(Action<bool, string> Check)
    {
        var g = SectionGrid.Build(ShelfLayout.Runs(UnitTests.Sizes[2].s, UnitTests.Sizes[2].w, UnitTests.Sizes[2].h, UnitTests.Sizes[2].d), UnitTests.Sizes[2].w, UnitTests.Sizes[2].h);
        var fam = new[] { SectionCatalogue.Get(SectionCatalogue.TubStack), SectionCatalogue.Get(SectionCatalogue.ScrollRack) }; var tall = SectionCatalogue.Get(SectionCatalogue.Generic); string bad = null; int doors = 0, rows = 0; var sizes = new HashSet<int>();
        foreach (string wall in new[] { "left", "right", "back" }) foreach (int wide in new[] { 1, 2, 3, 4 }) for (int n = 1; n <= 8; n++)
        {
            int run = g.Runs.FindIndex(x => x.Name == wall); if (n + 1 > g.Cols(run)) continue; rows++;
            var p = new SectionPlan { Grid = g, Density = 1 };
            void U(UnitSpec s, int c, int r, bool goods) { var q = g.At(run, c, r); var u = new PlacedUnit { SpecId = s.Id, GroupId = s.Id, Ordinal = p.Units.Count, Run = run, Col = c, Row = r, Wide = 1, Tall = 1, Levels = s.Levels, Pitch = s.Pitch, SlotH = s.SlotH, Base = q.Cy - q.Sy / 2f + s.Lift, Lift = s.Lift }; if (goods) u.Cells.Add(new SectionCell { Cell = 0, Key = "x", Prefab = "x", Models = 1, Stacks = 1 }); p.Units.Add(u); }
            for (int r = 0; r < g.Rows(run); r++) for (int c = 0; c <= n; c++) if (c < n && r == 0) U(fam[c / wide % 2], c, 0, true); else U(tall, c, r, c == n);   // the last metre is open shelves up to the top: the row's height
            var cabs = CabinetRuns.Of(p); var parts = cabs.SelectMany(c => CabinetRuns.Parts(c, g, Layout.StyleOf(Size.Warehouse))).ToList(); foreach (var c in cabs) if (c.Family != null) sizes.Add(c.Wide);
            var k = g.Runs[run]; float back = k.AlongZ ? (k.FaceX > 0 ? k.X0 : k.X1) : (k.FaceZ > 0 ? k.Z0 : k.Z1), sign = k.AlongZ ? k.FaceX : k.FaceZ;
            float A(PartBox q) => k.AlongZ ? k.Z1 - q.Cz : q.Cx - k.X0; float SA(PartBox q) => k.AlongZ ? q.Sz : q.Sx; float Face(PartBox q) => ((k.AlongZ ? q.Cx : q.Cz) - back) * sign + (k.AlongZ ? q.Sx : q.Sz) / 2f;
            var felt = parts.Where(q => q.Name == RingBed.Felt).ToList(); var fronts = parts.Where(q => CabinetRuns.IsFront(q) && q.Sy > 0.9f).ToList();
            float high = g.Rows(run) - 1 + ShelfLayout.BoardT - ShelfLayout.BoardT;   // from the open row's shelf board to under the top board
            for (int d = 0; d < n; d++)
            {
                doors++; string at = $"{wall}, {n} doors, cabinets of {wide} m, door {d + 1}"; var front = fronts.Where(q => Math.Abs(A(q) - (d + 0.5f)) < SA(q) / 2f).ToList();
                var lines = felt.Where(q => A(q) > d - 0.02f && A(q) < d + 0.06f && Math.Abs(SA(q) - CabinetRuns.LineW) < 1e-4f && q.Sy > 0.3f).ToList(); var hands = felt.Where(q => A(q) > d + 0.05f && A(q) < d + 0.13f && Math.Abs(q.Sy - CabinetRuns.HandleH) < 1e-4f).ToList();
                if (front.Count != 1 || lines.Count != 1 || hands.Count != 1) { bad ??= $"{at}: {front.Count} fronts, {lines.Count} lines, {hands.Count} handles"; continue; }
                var f = front[0]; var l = lines[0];
                if (Math.Abs(l.Sy - f.Sy) > 1e-4f || Math.Abs(l.Cy - f.Cy) > 1e-4f || Math.Abs(l.Sy - high) > 1e-3f) bad ??= $"{at}: line {l.Sy:F3} at {l.Cy:F3}, front {f.Sy:F3} at {f.Cy:F3}, open height {high:F3}";
                if (Math.Abs(Face(l) - Face(f) - CabinetRuns.LineT) > 1e-4f) bad ??= $"{at}: line {(Face(l) - Face(f)) * 1000:F1} mm proud";
                var over = parts.FirstOrDefault(q => q.Name != RingBed.Felt && Math.Abs(A(q) - A(l)) < (SA(q) + SA(l)) / 2f - 1e-4f && Math.Abs(q.Cy - l.Cy) < (q.Sy + l.Sy) / 2f - 1e-3f && Face(q) > Face(l) - 1e-4f); if (over.Name != null) bad ??= $"{at}: {over.Name} stands before its line";
            }
            if (felt.Count != 2 * n) bad ??= $"{wall}, {n} doors, cabinets of {wide} m: {felt.Count} dark parts";
        }
        Check(bad == null && doors > 300 && sizes.SetEquals(new[] { 1, 2, 3, 4 }), $"RULE doors: in rows of 1 to 8 doors, cabinets of 1 to 4 m, each door has one line over its whole height and one handle, no board before it ({doors} doors in {rows} rows; {bad ?? "ok"})");
    }

    static void Glue(Action<bool, string> Check)
    {
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs")); int bed = pres.IndexOf("static int FeltBed("), still = pres.IndexOf("if (feltMat.HasProperty(\"_RippleDistance\")) feltMat.SetFloat(\"_RippleDistance\", 0f);"), drawn = pres.IndexOf("mr.sharedMaterial = feltMat;");
        Check(bed > 0 && bed < still && still < drawn, "glue: the doors' lines and handles are drawn in a material that stands still, as the fronts are");
        Check(pres.Contains("var moved = SectionPlan.Moves(shownSections, next);") && pres.Contains("{RestructureRule.Counts(movedSince)}."), "glue: both log lines count a moved unit once");
    }
    // Fault 3 of the look, answered: the plain goods' cabinets go under the lean-to when no free stretch inside holds the family whole. Each of the kinds alone still finds a place inside.
    static void PlainGoods(Action<bool, string> Check)
    {
        var d = Deposits(); SectionPlan p = null; foreach (var x in d.Take(5)) p = Sorted(x, p); var q = Sorted(d[5], p); var g = p.Grid;
        int free = 0; for (int run = 0; run < g.Runs.Count; run++) if (!g.Runs[run].Outside && !SectionPacker.InMiddle(g, run)) for (int c = 0, n = 0; c < g.Cols(run); c++) { n = p.CoverOf(run, c, 0)?.SpecId == SectionCatalogue.Generic ? n + 1 : 0; free = Math.Max(free, n); }
        int floor = q.Units.Where(u => UnitFamilies.Of(u.SpecId) == "craft goods" && SectionCatalogue.Get(u.SpecId).FloorOnly).Sum(u => u.Wide); bool Out(SectionPlan x, string f) => x.Units.Any(u => u.SpecId != SectionCatalogue.Generic && UnitFamilies.Of(u.SpecId) == f && x.Grid.Runs[u.Run].Outside);
        var alone = d[5].Skip(d[4].Count).Where(x => { var one = Sorted(d[4].Concat(new[] { x }).ToList(), p); return Out(one, "craft goods") || Out(one, "raw"); }).Select(x => x.Prefab).ToList();
        System.Console.WriteLine($"  PLAIN: the widest free floor inside {free} m, floor units of the family {floor} m; outside: craft goods {Out(q, "craft goods")}, raw {Out(q, "raw")}; alone outside: {string.Join(" ", alone)}\n{Map(p)}\n{Map(q)}");
        var empty = Sorted(d[5].Skip(d[4].Count).ToList(), null); Check(!Out(empty, "craft goods"), "ANSWER plain goods: the same twelve in an empty warehouse: the craft goods stand inside");
        // Round 26: their neighbours give way, so they stand inside, and the coal and stone bunker with them.
        Check(free < floor && !Out(q, "craft goods") && !Out(q, "raw") && alone.Count == 0 && UnitFamilies.Runs(q)["craft goods"] == 1, $"RULE plain goods: their floor units need {floor} m side by side, the widest free floor inside is {free} m, and yet they stand inside, whole, the bunker too");
    }
    static string Overlap(SectionPlan q)
    {
        var at = new Dictionary<(int, int, int), PlacedUnit>();
        foreach (var u in q.Units.Where(u => !u.Strip)) for (int c = u.Col; c < u.Col + u.Wide; c++) for (int r = u.Row; r < u.Row + u.Tall; r++) { if (at.TryGetValue((u.Run, c, r), out var o)) return $"{o.SpecId} and {u.SpecId} at {u.PlaceKey}"; at[(u.Run, c, r)] = u; }
        return null;
    }

    // By hand: walls and lean-tos full of tubs but for single free places, and a new cabinet two metres wide. One or two tubs give way to it; the room is not laid out afresh.
    static void GivesWay(Action<bool, string> Check)
    {
        var g = SectionGrid.Build(ShelfLayout.Runs(UnitTests.Sizes[2].s, UnitTests.Sizes[2].w, UnitTests.Sizes[2].h, UnitTests.Sizes[2].d), UnitTests.Sizes[2].w, UnitTests.Sizes[2].h);
        var tub = SectionCatalogue.Get(SectionCatalogue.TubStack); var dress = SectionCatalogue.Get(SectionCatalogue.Dresser); var p = new SectionPlan { Grid = g, Density = 1, Middle = MiddleUse.None }; int o = 0, free = 0;
        foreach (var q in g.Sections)
        {
            if (SectionPacker.InMiddle(g, q.RunIndex)) continue; if (q.Row == 1 && q.Col % 4 == 1) { free++; continue; }
            p.Units.Add(new PlacedUnit { SpecId = tub.Id, GroupId = tub.Id, Ordinal = o++, Run = q.RunIndex, Col = q.Col, Row = q.Row, Wide = 1, Tall = 1, Levels = tub.Levels, Pitch = tub.Pitch, SlotH = tub.SlotH, Base = q.Cy - q.Sy / 2f + tub.Lift, Lift = tub.Lift });
        }
        PackKind K(string cab, int i) => new PackKind { Key = cab + i.ToString("D4"), Prefab = cab + i, SectionId = "x", Cabinet = cab, Stacks = 1, Fullness = 1f };
        var n = SectionPacker.PackWallsFirst(g, Enumerable.Range(0, o * tub.Cells).Select(i => K(CabinetFamilies.TubShelf, i)).Concat(new[] { K(CabinetFamilies.ArmourRack, 0) }).ToList(), 1, 100000, p); var m = SectionPlan.Moves(p, n);
        Check(!n.Fresh && n.Units.Count(u => u.SpecId == dress.Id) == 1 && m.moved >= 1 && m.moved <= 2 && m.gone == 0 && Overlap(n) == null, $"RULE gives way: a cabinet of two metres and only single free places ({free}): the units in its place give way, no others ({RestructureRule.Counts(m)}{(n.Fresh ? ", afresh" : "")})");
    }
}
