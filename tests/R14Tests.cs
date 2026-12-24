// Round 14: closed fronts hide what is behind them, helmets on open stands, twin weapons as pairs, a place for every long thing, the felt ring tray, the
// re-sort timer and the holding place for unsorted goods.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class R14Tests
{
    static readonly (Size s, float w, float h, float d, int top) WH = UnitTests.Sizes[2];

    public static void Run(Action<bool, string> Check)
    {
        ClosedFronts(Check);
        Helmets(Check);
        Twins(Check);
        LongThings(Check);
        FeltTray(Check);
        Timer(Check);
        Sites(Check);
        Heaps(Check);
        Waiting(Check);
        OnePass(Check);
        Told(Check);
        Gaps(Check);
    }

    // The numbers and rules the player was told, by plain numbers and never by the code's own constant.
    static void Told(Action<bool, string> Check)
    {
        var rt = UnitTypes.Get(WornUnits.RingTray); var many = WornUnits.Copies(WornUnits.RingTray, 100, 0.160f, 0.158f, 0.094f, 0.25f, 0.45f, 0.6f, 0f, 3u);
        Check(RingBed.Full == 15 && many.Count == 15 && rt.StacksPerCell == 15 && rt.CellsPerLevel * many.Count == 60, $"RULE ring tray: 15 rings a place, 60 a tray ({many.Count} a place, {rt.CellsPerLevel * many.Count} a tray)");
        TwinWeapons.Span S(float a0, float a1, float l1) => new TwinWeapons.Span { A0 = a0, A1 = a1, L0 = 0f, L1 = l1 };
        Check(TwinWeapons.Holds(new[] { S(-0.14f, 0.06f, 1.3f), S(0.08f, 0.14f, 1.2f) }, null, 0.28f, 1.3f) == 1 && TwinWeapons.Holds(new[] { S(-0.14f, -0.01f, 1.3f), S(0.01f, 0.14f, 1.2f) }, null, 0.28f, 1.3f) == 2,
            "RULE twins: a broad blade with a long narrow part beside it is one weapon; two parts alike are two");
        string bad = null; var m = new float[] { 0.8f, 0.1f, 0.2f, 0.4f, 0.3f, 0.9f, 0.1f, 0.5f, 0.2f, 0.3f, 0.7f, 0.6f }; var mid = new[] { 0.3f, -0.2f, 0.5f };
        foreach (var (z, len, broad) in new[] { (new[] { 0.3f, 0.08f, 1.4f }, 2, 0), (new[] { 0.08f, 1.2f, 0.3f }, 1, 2), (new[] { 1.3f, 0.3f, 0.06f }, 0, 1) })
        {
            var a = TwinWeapons.Placed(m, mid, z, 0); var b = TwinWeapons.Placed(m, mid, z, 1); float half = (z[broad] + 0.02f) / 2f;
            for (int row = 0; row < 3; row++) for (int c = 0; c < 4; c++)
            {
                float side = row == broad && c == 3 ? half : 0f, turned = row == len ? m[row * 4 + c] : c < 3 ? -m[row * 4 + c] : 2f * mid[row] - m[row * 4 + 3];
                if (Math.Abs(a[row * 4 + c] - (m[row * 4 + c] - side)) > 1e-5f) bad ??= $"the first is turned (long axis {len})"; if (Math.Abs(b[row * 4 + c] - (turned + side)) > 1e-5f) bad ??= $"the second is not turned half round about its length (long axis {len})";
            }
        }
        Check(bad == null, $"RULE twins: the second blade mirrors the first: turned half round about its length ({bad ?? "ok"})");
        // Separate groups, on plans laid out by hand with a known answer.
        var g = Grid(WH); int run = Enumerable.Range(0, g.Runs.Count).First(i => g.Cols(i) >= 6 && g.Rows(i) >= 2), other = Enumerable.Range(0, g.Runs.Count).First(i => i != run && g.Cols(i) >= 1);
        string Runs(params (string id, int run, int col, int row)[] us) { var p = new SectionPlan { Grid = g }; foreach (var u in us) p.Units.Add(Unit(g, u.id, u.run, u.col, u.row, null)); return string.Join(" ", UnitFamilies.Runs(p).Select(k => k.Key + "=" + k.Value)); }
        string papers = SectionCatalogue.ScrollRack, idols = StoreUnits.IdolCab;
        string r1 = Runs((papers, run, 0, 0), (idols, run, 1, 0)), r2 = Runs((papers, run, 0, 0), (idols, run, 1, 0), (papers, run, 2, 0)), r3 = Runs((papers, run, 0, 0), (papers, run, 1, 0), (papers, run, 1, 1)), r4 = Runs((papers, run, 0, 0), (papers, other, 0, 0)), r5 = Runs((papers, run, 0, 0), (idols, run, 0, 1), (idols, run, 1, 0), (papers, run, 1, 1), (SectionCatalogue.Generic, run, 3, 0));
        Check(r1 == "idols=1 papers=1" && r2 == "idols=1 papers=2" && r3 == "papers=1" && r4 == "papers=2" && r5 == "idols=2 papers=2", $"RULE separate groups: two families side by side are one group each; a family parted by another, or on two racks, is two; touching by a corner is apart ({r1} | {r2} | {r3} | {r4} | {r5})");
        var cls = WornUnits.ClassOf("Shield", "weapons", "ShieldBanded");
        Check(cls == WornClass.Shield && WornUnits.Pick(cls, 0.7f, 0.12f, 0.7f) == WornUnits.ShieldRack && WornUnits.ClassOf("OneHandedWeapon", "weapons", "SwordIron") == WornClass.Weapon, $"RULE worn size: a shield is a shield and hangs on the shield rack, not on the tool pegs ({cls}, {WornUnits.Pick(cls, 0.7f, 0.12f, 0.7f)})");
        Check(HoldingPile.SignText(1) == "Unsorted\n+ 1 more", "RULE heap: one stack without a copy is on the sign: + 1 more");
    }

    // Rules no test held (the held look's surviving edits).
    static void Gaps(Action<bool, string> Check)
    {
        ItemFacts I(string n, int stack) => new ItemFacts { Prefab = n, Token = "$" + n, Type = "Material", Skill = "None", Ammo = "", Stack = stack, MaxStack = 50, Quality = 1 };
        string pres = Read("Display/ShelfPresenter.cs");
        Check(pres.Contains("bool sortNow = shownSections == null || !sameSettings || stock.None;"), "glue: a change of a display setting packs at once, as the first plan does");
        Check(pres.Contains("HoldSign(heapOf.Sum(w => w.stacks) - heap.Count);"), "glue: the sign counts the waiting stacks less the copies that lie there");
        Check(HoldingPile.Pick(Enumerable.Repeat(3, 60).ToList()).Count == 40 && HoldingPile.Pick(Enumerable.Repeat(9, 7).ToList()).Count == 40, "RULE heap: 40 copies in all");
        var table = HoldingSites.For(UnsortedMode.Table, WH.s, WH.w, WH.h, WH.d); float br = Math.Min(1f, table.Wid - 0.07f);
        Check(!HoldingPile.Fits(table, br, 0.85f, br) && HoldingPile.Fits(table, br, 0.6f, br), "RULE heap: a thing thicker than 0.8 m does not lie there (it waits on the shelves)");
        var st = new UnsortedStock(); var tin = R13Tests.Index(new[] { I("Tin", 40), I("Ore", 5) }); st.Sorted(tin); st.Lower(R13Tests.Index(new[] { I("Ore", 5) }));
        var of = tin.Sections.SelectMany(s => s.Models).ToDictionary(m => m.Key, m => st.Of(m)); Check(of["Tin"].Equals((1, 40L)) && of["Ore"].Equals((0, 0L)), $"RULE unsorted: a kind taken out whole and put back is new again ({of["Tin"]})");
        var g = Grid(WH); int run = Enumerable.Range(0, g.Runs.Count).OrderByDescending(i => g.Cols(i) * g.Rows(i)).First();
        SectionPlan Apart(int n) { var p = new SectionPlan { Grid = g }; int k = 0; for (int rn = 0; rn < g.Runs.Count && k < n; rn++) for (int c = 0; c < g.Cols(rn) && k < n; c += 2) { p.Units.Add(Unit(g, SectionCatalogue.ScrollRack, rn, c, 0, null)); k++; } return p; }
        Check(UnitFamilies.Total(Apart(4)) == 4 && !ResortClock.Scattered(Apart(4)) && !ResortClock.Scattered(Apart(7)) && ResortClock.Scattered(Apart(8)), "RULE re-sort: a family in up to seven groups is not scattered (six to spare), in eight it is");
        Check(TwinWeapons.IsPair("TwoHandedWeapon", "Knives", "knife_stab", "dual_knives_secondary", false), "RULE twins: a weapon marked dual only by its second attack is a pair");
        var u0 = Unit(g, WornUnits.RingTray, run, 1, 0, null).UnitRun(g); var felt = RingBed.FeltParts(u0, 0, 0, 0.06f);
        Check(felt.Count(b => Math.Abs(b.Sy - 0.02f) < 1e-4f) == 6 && felt.Count == 11, "RULE felt tray: the ridges reach a third of the ring's height: 2 cm of a 6 cm ring");
        // Far more rings than the low rows hold: a tray never stands above the second row, where nobody can look into it.
        var rings = Enumerable.Range(0, 400).Select(k => new PackKind { Key = "Ring" + k, Prefab = "Ring" + k, SectionId = "utility", Cabinet = WornUnits.RingTray, Stacks = 15, Fullness = 1f, HasModel = true, Worn = true }).ToList();
        var trays = SectionPacker.Pack(g, rings, 1, 24000).OfSpec(WornUnits.RingTray).ToList();
        Check(trays.Count > 20 && trays.All(t => t.Row <= 1), $"RULE ring tray: never above the second row ({trays.Count} trays, highest row {(trays.Count == 0 ? 0 : trays.Max(t => t.Row) + 1)})");
        var items = LiveStock.Items(); var crates = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, null, 1, out _), R13Tests.Index(items), R13Tests.SizeOf, false).Where(k => k.Worn).ToList();
        Check(crates.Count > 20 && crates.All(k => k.Cabinet == null), $"RULE worn size: the fallback for a full building gives no worn kind a rack ({crates.Count} kinds, {crates.Count(k => k.Cabinet != null)} with one)");
        var shed = Grid(UnitTests.Sizes[0]); List<PackKind> Too() => Enumerable.Range(0, 1500).Select(k => new PackKind { Key = "K" + k, Prefab = "K" + k, SectionId = "x", Stacks = 1, Fullness = 1f, HasModel = true }).ToList();
        var tie = SectionPlanBuild.Guarded(shed, Too(), Too(), Too(), 1, 100000, null); Check(tie.NotShownKinds > 0 && tie.Variant == 0, $"RULE guard: when no list shows more kinds the first one, with the racks, is kept (list {tie.Variant}, {tie.NotShownKinds} not shown)");
        // Two bare racks, ten metres and four, one section high: a family of three sections takes the short one and leaves the long one whole.
        Rack Bare(string n, int cols, float z) => new Rack { Name = n, X0 = 0f, X1 = cols, Z0 = z, Z1 = z + 0.6f, FaceZ = 1, Cols = cols * ShelfLayout.ColsPerBay, Levels = 2, Base = 0f };
        var two = SectionGrid.Build(new List<Rack> { Bare("long", 10, 0f), Bare("short", 4, 3f) }, 6f, 3f); var fam = new List<PackKind>(); SectionPlan fp = null;
        for (int k = 0; k < 200; k++) { fam.Add(new PackKind { Key = "Map" + k, Prefab = "Map" + k, SectionId = "x", Cabinet = CabinetFamilies.ScrollRack, Stacks = 1, Fullness = 1f, HasModel = true }); fp = SectionPacker.Pack(two, fam, 1, 2400); if (fp.OfSpec(SectionCatalogue.ScrollRack).Count() >= 3) break; }
        var stood = fp.OfSpec(SectionCatalogue.ScrollRack).ToList(); Check(stood.Count == 3 && stood.All(u => u.Run == 1), $"RULE families: a new family starts in the smallest free stretch that holds it ({two.Cols(0)} x {two.Rows(0)} and {two.Cols(1)} x {two.Rows(1)} free, {stood.Count} units on {string.Join(" ", stood.Select(u => two.Runs[u.Run].Name))})");
        // What counts as a closed board: 0.2 m high, 0.4 m along the run, at most 0.1 m through; each limit from both sides.
        PartBox B(float along, float high, float thick, bool z) => new PartBox { Fit = Fit.Panel, Sx = z ? thick : along, Sy = high, Sz = z ? along : thick }; bool lim = true;
        foreach (bool z in new[] { false, true })
        {
            var r = new Rack { FaceX = z ? 1 : 0, FaceZ = z ? 0 : 1 }; bool C(float a, float h, float t) => PickTableBuild.Closed(B(a, h, t, z), r);
            lim &= C(0.41f, 0.21f, 0.09f) && !C(0.41f, 0.19f, 0.09f) && !C(0.39f, 0.21f, 0.09f) && !C(0.41f, 0.21f, 0.11f);
        }
        Check(lim, "RULE closed front: a board closes a unit from 0.2 m high and 0.4 m wide, up to 0.1 m thick");
    }

    // One pass while goods wait, replayed in the ORDER THE PRESENTER'S SOURCE GIVES (its file needs the game and cannot run here). The two steps that swap the
    // index are done here only where the source does them: the racks' index loses the waiting goods BEFORE the racks are planned, and is the whole
    // building's again BEFORE the crosshair's table is made. Then what comes out is judged: nothing drawn twice, no total short.
    static void OnePass(Action<bool, string> Check)
    {
        string src = string.Join("\n", Read("Display/ShelfPresenter.cs").Split('\n').Select(l => { int i = l.IndexOf("//"); return i < 0 ? l : l.Substring(0, i); }));
        int from = src.IndexOf("void Pass(DisplayIndex idx)"), to = src.IndexOf("int DrawKey()"); string pass = from >= 0 && to > from ? src.Substring(from, to - from) : "";
        int At(string s) { int i = pass.IndexOf(s); return i >= 0 && pass.IndexOf(s, i + 1) < 0 ? i : -1; }   // exactly once, else -1
        int gather = At("waiting.Add((m, u.stacks))"), less = At("if (waiting.Count > 0) idx = stock.SortedPart(idx, m => Lies(site, m));"), racksAt = At("made += Sections_(idx, plan,"), whole = At("idx = whole;"), names = At("PickTableBuild.FromSections(shownSections, plan, idx,");
        Check(gather >= 0 && racksAt > gather && names > racksAt, "glue: a pass gathers what waits, plans the racks, then makes the crosshair's table (each found once)");
        ItemFacts I(string n, int stack) => new ItemFacts { Prefab = n, Token = "$" + n, Type = "Material", Skill = "None", Ammo = "", Stack = stack, MaxStack = 50, Quality = 1 };
        foreach (var (name, items) in new[] { ("real stock", LiveStock.Items()), ("Loose", R7Tests.Loose()) }) foreach (var mode in Modes)
        {
            var site = HoldingSites.For(mode, WH.s, WH.w, WH.h, WH.d); var stock = new UnsortedStock(); var before = R13Tests.Index(items); stock.Sorted(before);
            bool Lies(ModelEntry m) { var z = R13Tests.SizeOf(m.Prefab).Value; return HoldingPile.Fits(site, z.x, z.y, z.z); }
            // Two new kinds, and more of three kinds that are on the racks already.
            var olds = before.Sections.SelectMany(s => s.Models).Where(m => m.HasModel && m.Prefab != null && m.Prefab == m.Key && Lies(m)).Take(3).Select(m => m.Prefab).ToList();
            var now = R13Tests.Index(items.Concat(new[] { I("NewThing", 7), I("NewOther", 3) }).Concat(olds.Select(o => { var f = items.First(x => x.Prefab == o); return new ItemFacts { Prefab = f.Prefab, Token = f.Token, Type = f.Type, Skill = f.Skill, Ammo = f.Ammo, Stack = 4, MaxStack = f.MaxStack, Quality = f.Quality, Variant = f.Variant }; })).ToList());
            var all = now.Sections.SelectMany(s => s.Models).ToDictionary(m => m.Key, m => m.Total); var idx = now;
            var g = Grid(WH); List<PackKind> Kinds(DisplayIndex x) => x.Sections.SelectMany(s => s.Models.Select(m => new PackKind { Key = m.Key, Prefab = m.Prefab, SectionId = s.Section.Id, Stacks = m.Stacks, Fullness = m.Fullness, HasModel = m.HasModel })).ToList();
            var p0 = SectionPacker.Pack(g, Kinds(before), 1, 2400);
            stock.Lower(idx); var heap = new Dictionary<string, long>();
            foreach (var m in idx.Sections.SelectMany(s => s.Models)) { var u = stock.Of(m); if (u.units > 0 && Lies(m)) heap[m.Key] = u.units; }
            if (less > gather && less < racksAt) idx = stock.SortedPart(idx, Lies);
            var racks = idx.Sections.SelectMany(s => s.Models).ToDictionary(m => m.Key, m => m.Total); var plan = RestructureRule.Patch(p0, Kinds(idx), 1, 2400);
            if (whole > racksAt && whole < names) idx = now;
            var picks = PickTableBuild.FromSections(plan, null, idx, null, null, null, null, WH.s, null, false);
            var twice = heap.Where(h => (racks.TryGetValue(h.Key, out var n) ? n : 0) + h.Value != all[h.Key]).Select(h => h.Key)
                .Concat(plan.Units.SelectMany(u => u.Cells).Where(c => c.Key == "NewThing" || c.Key == "NewOther" || c.Patched).Select(c => c.Key + " on a shelf")).Distinct().ToList();
            Check(heap.Count == 5 && olds.Count == 3 && twice.Count == 0, $"RULE one pass ({name}, {mode}): what waits in the heap is not on a shelf as well: shelves and heap together hold each kind once ({heap.Count} kinds wait; twice: {(twice.Count == 0 ? "none" : string.Join(", ", twice.Take(4)))})");
            var shorted = picks.Boxes.Where(b => b.Total != all[b.Key]).Select(b => $"{b.Key} {b.Total} of {all[b.Key]}").Distinct().ToList();
            Check(picks.Boxes.Count > 50 && olds.All(o => picks.Boxes.Any(b => b.Key == o)) && shorted.Count == 0, $"RULE one pass ({name}, {mode}): the crosshair names every kind with the whole building's total while part of it waits ({picks.Boxes.Count} places; short: {(shorted.Count == 0 ? "none" : string.Join(", ", shorted.Take(4)))})");
        }
    }

    static readonly UnsortedMode[] Modes = { UnsortedMode.Table, UnsortedMode.FloorPile, UnsortedMode.OpenCrate };

    // Where the holding place stands: on free floor, clear of racks and the door, and the way from the door to every rack stays open.
    static void Sites(Action<bool, string> Check)
    {
        foreach (var z in UnitTests.Sizes)
        {
            var obs = HoldingSites.Obstacles(z.s, z.w, z.h, z.d); string bad = null; float hx = z.w / 2f - Layout.ColT, hz = z.d / 2f - Layout.ColT, door = Layout.StyleOf(z.s).DoorW;
            if (HoldingSites.Unreached(z.s, z.w, z.h, z.d, obs, null) != 0) bad ??= "a rack cannot be reached even with nothing there";
            foreach (var m in Modes)
            {
                var t = HoldingSites.For(m, z.s, z.w, z.h, z.d); if (t == null) { bad ??= $"{m}: no place"; continue; }
                var b = t.Box; System.Console.WriteLine($"  HOLDING {z.s} {m}: middle {t.Cx:F1}, {t.Cz:F1}; {t.Len:F1} x {t.Wid:F1} m, long things {t.Over:F1} m past each end");
                if (b.x0 < -hx || b.x1 > hx || b.z0 < -hz || b.z1 > hz) bad ??= $"{m}: in a wall";
                foreach (var r in ShelfLayout.Racks(z.s, z.w, z.h, z.d)) if (b.x0 < r.X1 && b.x1 > r.X0 && b.z0 < r.Z1 && b.z1 > r.Z0) bad ??= $"{m}: in rack {r.Name}";
                if (b.z1 > hz - ShelfLayout.EntryDepth && b.x0 < door / 2f && b.x1 > -door / 2f) bad ??= $"{m}: in the entry";
                if (HoldingSites.Unreached(z.s, z.w, z.h, z.d, obs, b) != 0) bad ??= $"{m}: closes the way to a rack";
                foreach (var p in HoldingSites.Parts(t, Layout.StyleOf(z.s))) foreach (var c in Layout.Corners(p)) if (c.x < b.x0 - 0.06f || c.x > b.x1 + 0.06f || c.z < b.z0 - 0.06f || c.z > b.z1 + 0.06f || c.y < Layout.FloorT - 1e-3f) bad ??= $"{m}: {p} outside its place";
                if (HoldingSites.Parts(t, Layout.StyleOf(z.s)).Any(p => !Layout.Parts.Contains(p.Name))) bad ??= $"{m}: not a vanilla part";
            }
            Check(bad == null, $"RULE holding place ({z.s}): table, heap and crate each have free floor, clear of racks, walls and the door, and a player 0.7 m wide still walks from the door to every rack ({bad ?? "ok"})");
        }
        // The walk test sees a blocked way: a thing right across the warehouse's middle aisle by the door, and one across the shed.
        var wh = UnitTests.Sizes[2]; var sh = UnitTests.Sizes[0];
        Check(HoldingSites.Unreached(wh.s, wh.w, wh.h, wh.d, HoldingSites.Obstacles(wh.s, wh.w, wh.h, wh.d), (-4.7f, 4.7f, 3.8f, 4.2f)) > 20 && HoldingSites.Unreached(sh.s, sh.w, sh.h, sh.d, HoldingSites.Obstacles(sh.s, sh.w, sh.h, sh.d), (-1.7f, 1.7f, 0.4f, 0.8f)) > 0, "RULE holding place: the walk test fails when the way is shut");
        Check(HoldingSites.For(UnsortedMode.Shelves, wh.s, wh.w, wh.h, wh.d) == null, "RULE holding place: Shelves = no place of its own, as before");
    }

    // The heap, checked apart from how it was made: by the pieces' own turned boxes.
    static void Heaps(Action<bool, string> Check)
    {
        foreach (var (name, items) in new[] { ("real stock", LiveStock.Items()), ("Loose", R7Tests.Loose()), ("Storehouse stock", R12Tests.StorehouseStock()) })
        {
            string bad = null; int asked = 0, placed = 0, aslant = 0, heaps = 0; double slow = 0;
            var pool = items.Select(f => f.Prefab).Where(p => p != null).Distinct().OrderBy(p => p, StringComparer.Ordinal).ToList();
            foreach (var z in UnitTests.Sizes) foreach (var mode in Modes) for (int run = 0; run < 6; run++)
            {
                var t = HoldingSites.For(mode, z.s, z.w, z.h, z.d); var rng = new Random(run * 31 + (int)mode); int n = run % 3 == 0 ? 5 : run % 3 == 1 ? 15 : HoldingPile.MaxCopies;
                var ps = Enumerable.Range(0, n).Select(k => (k, R13Tests.SizeOf(pool[rng.Next(pool.Count)]).Value, (uint)(k * 977 + run))).Where(q => HoldingPile.Fits(t, q.Item2.x, q.Item2.y, q.Item2.z)).Select(q => (q.k, q.Item2.x, q.Item2.y, q.Item2.z, q.Item3)).ToList();
                var sw = System.Diagnostics.Stopwatch.StartNew(); var L = HoldingPile.Settle(t, ps); slow = Math.Max(slow, sw.Elapsed.TotalMilliseconds);
                heaps++; asked += ps.Count; placed += L.Count; aslant += L.Count(q => Math.Abs(q.Lean) > 3f); var why = HeapFault(t, L); if (why != null) bad ??= $"{z.s} {mode} run {run}: {why}";
                if (ps.Count > 0 && L.Count == 0) bad ??= "nothing lies there";
                if (run == 1 && !L.SequenceEqual(HoldingPile.Settle(t, ps))) bad ??= "another heap on the next load";
            }
            System.Console.WriteLine($"  HEAPS {name}: {heaps} heaps, {placed} of {asked} pieces lie (the rest on the sign), {aslant} aslant, slowest {slow:F0} ms on this box, off the game's own thread");
            Check(bad == null && placed > 200, $"RULE heap ({name}): every piece lies on two supports either side of its middle, none in the air, in the surface, in another piece or over the edge of its place; the same heap every time ({bad ?? "ok"})");
        }
        // The long sword on a heap of ore, on the table.
        var site = HoldingSites.For(UnsortedMode.Table, WH.s, WH.w, WH.h, WH.d); int bridged = 0; string wrong = null;
        for (uint s = 0; s < 20; s++)
        {
            var ps = new List<(int, float, float, float, uint)> { (0, 0.676f, 0.079f, 1.393f, s) }   // a pair of twin swords
               ; for (int i = 1; i <= 10; i++) ps.Add((i, 0.30f, 0.22f, 0.26f, s * 100 + (uint)i));
            var ore = HoldingPile.Settle(site, ps.Skip(1).ToList()); var all = HoldingPile.Settle(site, ps); wrong ??= HeapFault(site, ore) ?? HeapFault(site, all);
            var late = ps.ToList(); late[0] = (0, 0.20f, 0.054f, 1.29f, s); var L = HoldingPile.Settle(site, late); wrong ??= HeapFault(site, L); if (L.Any(q => q.Item == 0 && Math.Abs(q.Lean) > 3f)) bridged++;
        }
        System.Console.WriteLine($"  HEAPS a blade let down on ten lumps of ore: aslant in {bridged} of 20 heaps");
        Check(wrong == null && bridged >= 5, $"RULE heap: a long blade on a heap of ore bridges it, one end up, and touches at both sides ({bridged} of 20 aslant; {wrong ?? "ok"})");
        // A board let down on one small stone does not balance there; thick beams let down on beams never cut into one another with their low ends.
        string bal = null; int beams = 0;
        for (uint s = 0; s < 40; s++)
        {
            bal ??= HeapFault(site, HoldingPile.Settle(site, new List<(int, float, float, float, uint)> { (0, 0.12f, 0.14f, 0.13f, s), (1, 0.8f, 0.02f, 0.1f, s + 50), (2, 0.75f, 0.02f, 0.09f, s + 90) }));
        }
        var floor = HoldingSites.For(UnsortedMode.FloorPile, WH.s, WH.w, WH.h, WH.d);
        for (uint s = 0; s < 150; s++) foreach (var t in new[] { site, floor })
        {
            var L = HoldingPile.Settle(t, Enumerable.Range(0, 12).Select(k => (k, 0.2f, 0.18f, 0.5f + 0.03f * k, s * 31 + (uint)k)).ToList()); beams += L.Count(q => Math.Abs(q.Lean) > 5f);
            for (int i = 0; i < L.Count; i++) for (int j = 0; j < i; j++) if (Cut(L[i], L[j]) > 0.008f) bal ??= $"beam {i} cuts {Cut(L[i], L[j]):F3} m into beam {j}";
        }
        Check(bal == null && beams > 20, $"RULE heap: nothing balances on a stone, and no beam's low end cuts into its neighbour ({beams} beams aslant; {bal ?? "ok"})");
        Check(!HoldingPile.Fits(site, 0.3f, 0.2f, 3.1f) && HoldingPile.Fits(site, 0.3f, 0.2f, 2.5f) && !HoldingPile.Fits(site, 1.2f, 0.9f, 1.3f) && !HoldingPile.Fits(HoldingSites.For(UnsortedMode.OpenCrate, Size.Shed, 4, 3, 4), 0.1f, 0.1f, 1.4f), "RULE heap: what is longer or broader than the place does not lie there (it waits on the shelves)");
        var pick = HoldingPile.Pick(new[] { 1, 90, 2 }); Check(pick.SequenceEqual(new[] { 0, 1, 2, 1, 2, 1, 1, 1, 1 }) && HoldingPile.Pick(Enumerable.Repeat(3, 60).ToList()).Count == HoldingPile.MaxCopies, "RULE heap: a copy of every kind first, then more of the plentiful, at most 6 a kind and 40 in all");
        Check(HoldingPile.SignText(0) == "Unsorted" && HoldingPile.SignText(12) == "Unsorted\n+ 12 more", "RULE heap: the sign counts the stacks that have no copy");
        // Laid down: the longest axis along, the thinnest up, for every order of sizes.
        bool laid = true; foreach (var v in new[] { (1f, 2f, 3f), (1f, 3f, 2f), (2f, 1f, 3f), (2f, 3f, 1f), (3f, 1f, 2f), (3f, 2f, 1f) }) { var m = HoldingPile.Lay(v.Item1, v.Item2, v.Item3); float E(int r) => Math.Abs(m[r * 3]) * v.Item1 + Math.Abs(m[r * 3 + 1]) * v.Item2 + Math.Abs(m[r * 3 + 2]) * v.Item3; float det = m[0] * (m[4] * m[8] - m[5] * m[7]) - m[1] * (m[3] * m[8] - m[5] * m[6]) + m[2] * (m[3] * m[7] - m[4] * m[6]); laid &= E(0) == 3f && E(1) == 1f && E(2) == 2f && Math.Abs(det - 1f) < 1e-5f; }
        Check(laid, "RULE heap: a thing lies on its broadest face, by a true turn");
    }

    // How deep two pieces are in each other: the least overlap over the fifteen axes that could part two boxes (0 = apart).
    public static float Cut(HeapPiece a, HeapPiece b)
    {
        double[][] Ax(HeapPiece p) { double y = p.Yaw * Math.PI / 180, l = p.Lean * Math.PI / 180, cl = Math.Cos(l), sl = Math.Sin(l), co = Math.Cos(y), si = Math.Sin(y); return new[] { new[] { cl * co, sl, cl * si }, new[] { -sl * co, cl, -sl * si }, new[] { -si, 0, co } }; }
        double Dot(double[] p, double[] q) => p[0] * q[0] + p[1] * q[1] + p[2] * q[2];
        var A = Ax(a); var B = Ax(b); var ha = new[] { a.L / 2.0, a.T / 2.0, a.B / 2.0 }; var hb = new[] { b.L / 2.0, b.T / 2.0, b.B / 2.0 }; var d = new double[] { b.A - a.A, b.Y - a.Y, b.C - a.C }; double least = 9;
        var axes = A.Concat(B).ToList(); foreach (var p in A) foreach (var q in B) { var c = new[] { p[1] * q[2] - p[2] * q[1], p[2] * q[0] - p[0] * q[2], p[0] * q[1] - p[1] * q[0] }; double n = Math.Sqrt(Dot(c, c)); if (n > 1e-3) axes.Add(c.Select(v => v / n).ToArray()); }
        foreach (var x in axes) least = Math.Min(least, Enumerable.Range(0, 3).Sum(k => ha[k] * Math.Abs(Dot(A[k], x)) + hb[k] * Math.Abs(Dot(B[k], x))) - Math.Abs(Dot(d, x)));
        return (float)Math.Max(0, least);
    }

    // What is wrong with a heap, or null. Site frame: a along, y up from the surface, c across.
    static string HeapFault(HoldingSite t, List<HeapPiece> L)
    {
        float[] W(HeapPiece p, float u, float n, float v) { double y = p.Yaw * Math.PI / 180, l = p.Lean * Math.PI / 180; float cl = (float)Math.Cos(l), sl = (float)Math.Sin(l), h = u * cl - n * sl, up = u * sl + n * cl, co = (float)Math.Cos(y), si = (float)Math.Sin(y); return new[] { p.A + h * co - v * si, p.Y + up, p.C + h * si + v * co }; }
        float[] In(HeapPiece p, float[] w) { double y = p.Yaw * Math.PI / 180, l = p.Lean * Math.PI / 180; float cl = (float)Math.Cos(l), sl = (float)Math.Sin(l), co = (float)Math.Cos(y), si = (float)Math.Sin(y), a = w[0] - p.A, c = w[2] - p.C, h = a * co + c * si, up = w[1] - p.Y; return new[] { h * cl + up * sl, -h * sl + up * cl, c * co - a * si }; }
        for (int i = 0; i < L.Count; i++)
        {
            var p = L[i]; float left = 9f, right = 9f, u0 = 9f, u1 = -9f;
            for (int k = 0; k <= 24; k++) for (int j = 0; j <= 6; j++)
            {
                float u = (k / 24f - 0.5f) * p.L, v = (j / 6f - 0.5f) * p.B;
                foreach (float n in new[] { -0.5f, 0f, 0.5f })
                {
                    var w = W(p, u * 0.98f, n * p.T * 0.9f, v * 0.98f); bool on = Math.Abs(w[0]) <= t.Len / 2f;
                    if (Math.Abs(w[0]) > t.Len / 2f + t.Over + 0.01f || Math.Abs(w[2]) > t.Wid / 2f + 0.01f) return $"piece {i} over the edge of the place";
                    if (on && w[1] < -0.004f) return $"piece {i} sunk {-w[1]:F3} m into the surface"; if (w[1] < -0.25f) return $"piece {i} hangs far below";
                    if (w[1] > t.High + 0.06f) return $"piece {i} too high";
                    for (int o = 0; o < i; o++) { var q = In(L[o], w); if (Math.Abs(q[0]) < L[o].L / 2f - 0.012f && Math.Abs(q[1]) < L[o].T / 2f - 0.012f && Math.Abs(q[2]) < L[o].B / 2f - 0.012f) return $"piece {i} in piece {o}"; }
                }
                // The air under it here: down to the surface, the crate's rim, or the top of an earlier piece (looked for a cell and a half around).
                foreach (float da in new[] { -1f, 0f, 1f }) foreach (float dc in new[] { -1f, 0f, 1f })
                {
                    var w = W(p, u, -p.T / 2f, v); float a = w[0] + da * 0.045f, c = w[2] + dc * 0.045f, air = 9f;
                    if (Math.Abs(a) <= t.Len / 2f || t.Mode == UnsortedMode.FloorPile) air = Math.Min(air, Math.Abs(w[1]));
                    if (t.Mode == UnsortedMode.OpenCrate && (Math.Abs(a) > t.Len / 2f - 0.09f || Math.Abs(c) > t.Wid / 2f - 0.09f)) air = Math.Min(air, Math.Abs(w[1] - HoldingSite.RimH + HoldingSite.RimT));
                    for (int o = 0; o < i && air > 0.03f; o++) for (float dn = -0.05f; dn <= 0.05f; dn += 0.0125f) { var q = In(L[o], new[] { a, w[1] - dn, c }); if (Math.Abs(q[0]) < L[o].L / 2f + 0.01f && Math.Abs(q[1]) < L[o].T / 2f + 0.01f && Math.Abs(q[2]) < L[o].B / 2f + 0.01f) { air = 0f; break; } }
                    if (air <= 0.03f) { u0 = Math.Min(u0, u); u1 = Math.Max(u1, u); if (u <= p.L * 0.06f) left = Math.Min(left, air); if (u >= -p.L * 0.06f) right = Math.Min(right, air); }
                }
            }
            if (u1 - u0 < 0.2f * p.L) return $"piece {i} (length {p.L:F2}) balances on {u1 - u0:F2} m";
            if (left > 1f || right > 1f) return $"piece {i} (length {p.L:F2}, lean {p.Lean:F0}) in the air on {(left > 1f && right > 1f ? "both sides" : "one side")}";
        }
        return null;
    }

    // What waits: only what came in since the last sort; the racks show the rest; a sort empties the place; the setting can change while things wait.
    static void Waiting(Action<bool, string> Check)
    {
        var none = new ItemFacts { Prefab = "TinOre", Token = "$t", Type = "Material", Skill = "None", Ammo = "", Stack = 5, MaxStack = 30, Quality = 1 };
        ItemFacts I(string n, int stack = 1) => new ItemFacts { Prefab = n, Token = "$" + n, Type = "Material", Skill = "None", Ammo = "", Stack = stack, MaxStack = 50, Quality = 1 };
        foreach (var (name, items) in new[] { ("real stock", LiveStock.Items()), ("Loose", R7Tests.Loose()), ("Storehouse stock", R12Tests.StorehouseStock()) })
        {
            var stock = new UnsortedStock(); var before = R13Tests.Index(items); stock.Sorted(before); string bad = null;
            var more = items.ToList(); more.Add(I("NewThing", 7)); more.Add(I("NewOther", 3)); more.Add(I(items[0].Prefab, 4)); var now = R13Tests.Index(more);
            var held = now.Sections.SelectMany(s => s.Models).Select(m => (m, u: stock.Of(m))).Where(x => x.u.units > 0).ToList();
            if (!held.Select(x => x.m.Key).OrderBy(k => k, StringComparer.Ordinal).SequenceEqual(new[] { "NewThing", "NewOther", items[0].Prefab }.OrderBy(k => k, StringComparer.Ordinal))) bad ??= "holds " + string.Join(" ", held.Select(x => x.m.Key));
            var racks = stock.SortedPart(now, m => true);
            string Sum(DisplayIndex x) => string.Join("|", x.Sections.SelectMany(s => s.Models).OrderBy(m => m.Key, StringComparer.Ordinal).Select(m => m.Key + m.Stacks + "/" + m.Total));
            if (Sum(racks) != Sum(before) || racks.Stacks != before.Stacks || racks.Models != before.Models || racks.Revision != now.Revision) bad ??= "the racks do not show the stock of the last sort";
            if (held.Sum(x => x.u.units) + racks.Sections.Sum(s => s.Total) != now.Sections.Sum(s => s.Total)) bad ??= "units lost between the racks and the place";
            // The racks' plan is the plan of before: no unit moves, nothing is redrawn.
            var g = Grid(WH); SectionPlan P(DisplayIndex x, SectionPlan prev) { var k = x.Sections.SelectMany(s => s.Models.Select(m => new PackKind { Key = m.Key, Prefab = m.Prefab, SectionId = s.Section.Id, Cabinet = null, Stacks = m.Stacks, Fullness = m.Fullness, HasModel = m.HasModel })).ToList(); return prev == null ? SectionPacker.Pack(g, k, 1, 2400) : RestructureRule.Patch(prev, k, 1, 2400); }
            var p0 = P(before, null); if (SectionPlan.ChangedUnits(p0, P(racks, p0)).draw.Count != 0) bad ??= "a rack is redrawn by a deposit";
            // The setting changed while they wait: to Shelves, they are on the plain shelves at once and no unit moves; back again, the shelves are as before.
            var onShelf = P(now, p0); if (!onShelf.Units.Any(u => u.SpecId == SectionCatalogue.Generic && u.Cells.Any(c => c.Key == "NewThing")) || SectionPlan.UnitsMoved(p0, onShelf) != 0) bad ??= "changed to Shelves: not on a plain shelf";
            if (SectionPlan.ChangedUnits(p0, P(racks, onShelf)).draw.Count != 0) bad ??= "changed back: the shelves differ";
            // What is too big to lie there waits on the shelves instead, and is in the racks' index.
            if (stock.SortedPart(now, m => m.Key != "NewOther").Sections.SelectMany(s => s.Models).All(m => m.Key != "NewOther")) bad ??= "a thing that cannot lie there is shown nowhere";
            // The sort: nothing waits, all on the racks.
            stock.Sorted(now); if (now.Sections.SelectMany(s => s.Models).Any(m => stock.Of(m).units > 0) || Sum(stock.SortedPart(now, m => true)) != Sum(now)) bad ??= "the sort leaves something waiting";
            Check(bad == null, $"RULE unsorted ({name}): only what came in since the last sort waits, the racks stay as they were, no unit of anything is lost, a sort empties the place ({bad ?? "ok"})");
        }
        var s2 = new UnsortedStock(); Check(s2.None, "RULE unsorted: a building not yet read (or empty) holds nothing back");
        s2.Sorted(R13Tests.Index(new[] { I("Tin", 40), I("Tin", 40) })); s2.Lower(R13Tests.Index(new[] { I("Tin", 40) })); var back = R13Tests.Index(new[] { I("Tin", 40), I("Tin", 30) }).Sections[0].Models[0]; var top = R13Tests.Index(new[] { I("Tin", 45) }).Sections[0].Models[0];
        Check(s2.Of(back).Equals((1, 30L)) && s2.Of(top).Equals((1, 5L)), "RULE unsorted: taken out and put back is new again; five more on a stack wait as one");
        string pres = Read("Display/ShelfPresenter.cs"), bind = Read("Display/IndexBinding.cs"); int hold = pres.IndexOf("void Hold(HoldingSite site"); string body = pres.Substring(hold, pres.IndexOf("static int ResortMinutes =>") - hold);
        Check(bind.Contains("\"Unsorted goods\", StorageStructures.Logic.UnsortedMode.Shelves") && bind.Contains("                null, synced));\n            IrregularCrates") && pres.Contains("var mode = sections && ResortMinutes > 0 &&") && pres.Contains("idx.Revision == shownRevision && mode == shownMode"),
            "glue: Unsorted goods is a server setting, Shelves by default; never re-sorted = plain shelves; a change of it redraws at once and sorts nothing");
        Check(body.Contains("if (sig == holdSig) { heapOf = waiting; return; }") && body.Contains("sig * 31 + (int)site.Mode") && body.Contains("Task.Run(() => HoldingPile.Settle(site, pieces))") && !body.Contains("Rigidbody") && !body.Contains("Collider") && !body.Contains("GetAllItems") && !pres.Contains("AddComponent<Rigidbody"),
            "glue: the heap is worked out once for its contents, off the game's thread, and stands still: no body, no collider; the stored items are not read again");
        Check(pres.Contains("bool looked = next != null && clock.Look(WorldTime, ResortMinutes, idx.Revision);") && pres.Contains("if (looked && !repacked) stock.Sorted(idx);"), "glue: goods that found their own place by a slot's start count as sorted (a later change to Table does not pull them onto the table for good)");
        Check(pres.Contains("clock.Done(WorldTime, idx.Revision); stock.Sorted(idx);") && pres.Contains("{ sortNow = true; waiting.Clear(); }") && pres.Contains("PickTableBuild.FromSections(shownSections, plan, idx,"), "glue: a due sort empties the place in the same pass");
    }

    // The re-sort timer on a fake clock: the presenter's own decision (ResortClock.Sort over the patched plan), one pass a second.
    static void Timer(Action<bool, string> Check)
    {
        var g = Grid(WH); PackKind K(string cab, string n) => new PackKind { Key = n, Prefab = n, SectionId = "x", Cabinet = cab, Stacks = 2, Fullness = 1f };
        var stock = new List<PackKind>(); for (int i = 0; i < 6; i++) { stock.Add(K(CabinetFamilies.BarPile, "Bar" + i)); stock.Add(K(CabinetFamilies.ScrollRack, "Map" + i)); }
        // Runs `seconds` passes from `from`; `deposit` names the second a new kind arrives. Returns when it was sorted, and the most units moved between sorts.
        (List<int> sorts, int moved, SectionPlan plan, int looks) Run(double from, int seconds, int minutes, params int[] deposits)
        {
            var clock = new ResortClock(); var st = stock.ToList(); int rev = 1, moved = 0, looks = 0, drawn = 0; SectionPlan p = null; var sorts = new List<int>();
            for (int s = 0; s < seconds; s++)
            {
                double now = from + s; foreach (int d in deposits) if (d == s) { st.Add(K(StoreUnits.Ember, "New" + d)); rev++; }
                bool owed = p == null || clock.Look(now, minutes, rev); if (!RestructureRule.PassNeeded(rev == drawn, true, !owed)) continue;
                looks++; var next = p == null ? null : RestructureRule.Patch(p, st, 1, 2400);
                if (next == null || clock.Sort(now, minutes, rev, next)) { if (p != null) sorts.Add(s); next = SectionPacker.Pack(g, st, 1, 2400, p); clock.Done(now, rev); }
                else moved = Math.Max(moved, SectionPlan.UnitsMoved(p, next));
                p = next; drawn = rev;
            }
            return (sorts, moved, p, looks);
        }
        var a = Run(6000, 1500, 5, 100);
        Check(a.sorts.SequenceEqual(new[] { 300 }) && a.moved == 0 && a.plan.Patched == 0 && a.plan.OfSpec(StoreUnits.Ember).Any(), $"RULE re-sort: a deposit at 100 s is sorted once, when the five minutes are up at 300 s, and moves nothing before ({string.Join(" ", a.sorts)}; moved {a.moved})");
        Check(a.looks == 3, $"RULE re-sort: 1,500 passes, 3 of them did any work: the first plan, the deposit, the sort ({a.looks})");
        Check(Run(6000, 3000, 5).sorts.Count == 0, "RULE re-sort: nothing changed, never sorted");
        var many = Run(6000, 1500, 5, 10, 60, 200, 290, 310, 700);
        Check(many.sorts.SequenceEqual(new[] { 300, 600, 900 }), $"RULE re-sort: six deposits, at most one sort in five minutes ({string.Join(" ", many.sorts)})");
        Check(Run(6000, 9000, 0, 100, 700).sorts.Count == 0 && Run(6000, 9000, 0, 100).plan.Patched == 1, "RULE re-sort: 0 = never; the new goods stay on the plain shelf");
        // The goods wait out the interval they came in, however long the player has stood there: never sorted in the same second, never before the next boundary.
        foreach (var (d, due) in new[] { (299, 300), (301, 600), (400, 600), (599, 600), (1000, 1200), (2150, 2400) })
        {
            var w = Run(6000, 2700, 5, d);
            Check(w.sorts.SequenceEqual(new[] { due }) && w.moved == 0, $"RULE re-sort: inside since 0 s, goods in at {d} s: sorted at {due} s, the end of the interval they came in, and nothing moves before (sorted at {string.Join(" ", w.sorts)}; moved {w.moved})");
        }
        // Two who arrived in different intervals and were both there when the goods came in.
        var early = Run(5990, 1200, 5, 110); var later = Run(6047, 1200, 5, 53);
        Check(early.sorts.Select(x => 5990 + x).SequenceEqual(new[] { 6300 }) && later.sorts.Select(x => 6047 + x).SequenceEqual(new[] { 6300 }), $"RULE re-sort: one came in the interval before, one in this: both see the goods sorted at 6300 ({string.Join(" ", early.sorts.Select(x => 5990 + x))} / {string.Join(" ", later.sorts.Select(x => 6047 + x))})");
        // The same for goods on the table or in the heap (the presenter asks Look, and sorts when it says so), and when the server's clock is set back.
        var hold = new ResortClock(); hold.Done(6000, 1); int at = -1; for (int t = 6001; t < 7300 && at < 0; t++) if (hold.Look(t, 5, t < 6400 ? 1 : 2)) at = t;
        var set = new ResortClock(); set.Done(9000, 1); set.Look(9001, 5, 2); int bk = -1; for (int t = 100; t < 1000 && bk < 0; t++) if (set.Look(t, 5, 2)) bk = t;
        Check(at == 6600 && bk == 300, $"RULE re-sort: goods lie on the table from 6400 until 6600 ({at}); a world clock set back starts the wait again there ({bk})");
        // Two players who arrived at different times sort at the same world time.
        var one = Run(6000, 1200, 5, 100); var two = Run(6047, 1200, 5, 53);
        Check(one.sorts.Select(x => 6000 + x).SequenceEqual(two.sorts.Select(x => 6047 + x)), "RULE re-sort: two players see the sort at the same moment, whenever each arrived");
        // A change that leaves nothing waiting and nothing scattered sorts nothing; a scattered plan does.
        var c = new ResortClock(); var plan = SectionPacker.Pack(g, stock, 1, 2400); c.Done(0, 1);
        Check(!c.Look(400, 5, 2) && c.Look(600, 5, 2) && !c.Sort(600, 5, 2, plan) && !c.Look(601, 5, 2) && !c.Look(700, 5, 3) && c.Look(900, 5, 3), "RULE re-sort: goods that found their own place ask for no sort, and that slot is used up");
        var sc = new SectionPlan { Grid = g }; for (int i = 0; i < 9; i++) { sc.Units.Add(Unit(g, SectionCatalogue.ScrollRack, i % 2, i / 2 * 2 + i % 2, 0, "M" + i)); }
        var fresh = new ResortClock();
        Check(ResortClock.Scattered(sc) && !ResortClock.Scattered(plan) && !fresh.Sort(400, 5, 1, sc) && fresh.Sort(600, 5, 1, sc), "RULE re-sort: a scattered plan is sorted though nothing waits");
        string bind = Read("Display/IndexBinding.cs"), pres = Read("Display/ShelfPresenter.cs");
        Check(ResortClock.DefaultMinutes == 5 && bind.Contains("\"Re-sort minutes\", StorageStructures.Logic.ResortClock.DefaultMinutes") && bind.Contains("new AcceptableValueRange<int>(0, StorageStructures.Logic.ResortClock.MaxMinutes), synced)") && !bind.Contains("Restructure seconds")
            && pres.Contains("ZNet.instance.GetTimeSeconds()") && pres.Contains("clock.Look(WorldTime, ResortMinutes, idx.Revision)"), "glue: Re-sort minutes is a server setting, default 5, on the world's time; asked in the once-a-second pass only");
    }

    // The ring tray: every ring in a slit of the felt, a third of it sunk, head up, none through another, all inside the tray and seen from the aisle.
    static void FeltTray(Action<bool, string> Check)
    {
        string bad = null; int rings = 0; var spec = SectionCatalogue.Get(WornUnits.RingTray); var t = UnitTypes.Get(WornUnits.RingTray); double th = RingBed.Lean * Math.PI / 180;
        foreach (var z in UnitTests.Sizes)
        {
            var g = Grid(z);
            for (int run = 0; run < g.Runs.Count; run++)
            {
                var r = g.Runs[run]; var u = Unit(g, WornUnits.RingTray, run, 1, 0, null).UnitRun(g); var rl = new List<Rack> { u }; var places = ShelfLayout.Places(rl); var info = ShelfLayout.BayInfos(rl)[0];
                var felt = Enumerable.Range(0, u.Levels).SelectMany(lv => RingBed.FeltParts(u, 0, lv, WornUnits.RingSize)).ToList();
                foreach (var b in felt) foreach (var c in Layout.Corners(b)) if (c.x < u.X0 - 1e-3f || c.x > u.X1 + 1e-3f || c.z < u.Z0 - 1e-3f || c.z > u.Z1 + 1e-3f || c.y < u.BaseY - 1e-3f || c.y > u.BaseY + 1f) bad ??= $"{z.s} {r.Name}: felt out of its section {b}";
                // As DRAWN (the turned box's own corners): the bed's lowest corner is its edge toward the room, its highest the edge at the wall.
                float Room((float x, float y, float z) c) => r.AlongZ ? c.x * r.FaceX : c.z * r.FaceZ;
                foreach (var b in felt.Where(q => Math.Abs(q.Sy - RingBed.BaseT) < 1e-5f)) { var cs = Layout.Corners(b).OrderBy(c => c.y).ToList(); if (Room(cs[0]) < Room(cs[7]) + 0.2f || cs[7].y - cs[0].y < 0.15f) bad ??= $"{z.s} {r.Name}: the bed leans away from the room"; }
                var all = new List<(float a, float s, float n, float w, float h, float d)>();
                for (int cell = 0; cell < spec.Cells; cell++)
                {
                    var p = ShelfLayout.CellPlaceIn(u, places, info, t, cell);
                    foreach (int n in new[] { 1, 7, RingBed.Full, 40 })
                    {
                        var L = WornUnits.Copies(WornUnits.RingTray, n, 0.160f, 0.158f, 0.094f, p.Sx, p.Sy, p.Sz, p.Yaw, (uint)cell); if (L.Count != Math.Min(n, RingBed.Full)) bad ??= $"{L.Count} of {n}";
                        foreach (var q in L.Select(x => x.Box))
                        {
                            rings++; float x = p.Cx + q.Cx, y = p.Cy + q.Cy, zz = p.Cz + q.Cz; if (Math.Abs(q.Sx - WornUnits.RingSize) > 1e-3f) bad ??= $"{q.Sx:F3} m wide";
                            // Into the bed's own frame: the base's middle, up the slope, out of the felt.
                            var bs = felt[cell / t.CellsPerLevel * (felt.Count / u.Levels)]; float room = r.AlongZ ? (x - bs.Cx) * r.FaceX : (zz - bs.Cz) * r.FaceZ, dy = y - bs.Cy, a = r.AlongZ ? zz - bs.Cz : x - bs.Cx;
                            float up = -room * (float)Math.Cos(th) + dy * (float)Math.Sin(th), nn = room * (float)Math.Sin(th) + dy * (float)Math.Cos(th) - RingBed.BaseT / 2f, foot = nn - q.Sy / 2f;
                            if (Math.Abs(foot) > 1e-3f) bad ??= $"{z.s} {r.Name}: a ring's foot {foot:F3} m off the slit's bottom";
                            if (Math.Abs(a) + q.Sx / 2f > bs.Sx / 2f - RingBed.RimT || Math.Abs(up) + q.Sz / 2f > bs.Sz / 2f) bad ??= "a ring over the rim";
                            // In a slit: no ridge under the ring's middle.
                            float pitch = RingBed.RowPitch(r.Depth), row = (up + bs.Sz / 2f - RingBed.RimT) / pitch - 0.5f; if (Math.Abs(row - (float)Math.Round(row)) > 1e-3f) bad ??= "a ring on a ridge";
                            if (n == RingBed.Full) all.Add((a, up, cell / t.CellsPerLevel, q.Sx, q.Sy, q.Sz));
                        }
                    }
                }
                for (int i = 0; i < all.Count; i++) for (int j = 0; j < i; j++) if (all[i].n == all[j].n && Math.Abs(all[i].a - all[j].a) < all[i].w && Math.Abs(all[i].s - all[j].s) < all[i].d) bad ??= "two rings through each other";
            }
        }
        Check(bad == null && rings > 5000, $"RULE felt tray: every ring stands in a slit, a third in the felt, inside the tray, none through another ({rings} rings; {bad ?? "ok"})");
        // Seen from the aisle: from an eye 1.6 m up and 1 m out, over the row before it and under the tray above, for a tray on the first and the second row.
        foreach (int row0 in new[] { 0, 1 })
        {
            int seen = 0, of = 0; float dep = 0.6f, eyeC = dep / 2f + 1f, eyeY = 1.6f - row0 * 1f;
            for (int lv = 0; lv < 2; lv++) for (int k = 0; k < RingBed.Rows; k++)
            {
                of++; var q = RingBed.Point(dep, RingBed.RimT + (k + 0.5f) * RingBed.RowPitch(dep), WornUnits.RingSize * 0.8f); float y = lv * 0.5f + q.up; bool hid = false;
                bool Cross(float c, float y0, float y1) { if (c <= q.room || c >= eyeC) return false; float at = y + (eyeY - y) * (c - q.room) / (eyeC - q.room); return at > y0 && at < y1; }
                if (lv == 0) hid |= Cross(dep / 2f - 1e-3f, 0.45f, 0.5f);
                if (k > 0) { var o = RingBed.Point(dep, RingBed.RimT + (k - 0.5f) * RingBed.RowPitch(dep), WornUnits.RingSize); hid |= Cross(o.room, lv * 0.5f, lv * 0.5f + o.up); }
                if (!hid) seen++;
            }
            System.Console.WriteLine($"  FELT TRAY on row {row0 + 1}: {seen} of {of} rows' heads seen from 1 m out at eye height");
            Check(seen >= (row0 == 0 ? 8 : 9), $"RULE felt tray: the heads are seen from the aisle on row {row0 + 1} ({seen} of {of})");
        }
        // Head up: points of a band with a stone at one end of any axis, thin along any other.
        string why = null;
        for (int ax = 0; ax < 3; ax++) for (int thin = 0; thin < 3; thin++) foreach (float sg in new[] { 1f, -1f })
        {
            if (ax == thin) continue; int o = 3 - ax - thin; var pts = new List<float>();
            void Pt(float h, float w, float d) { var v = new float[3]; v[ax] = h * sg; v[o] = w; v[thin] = d; pts.AddRange(v); }
            for (int i = 0; i < 40; i++) { double f = i * Math.PI / 20; Pt((float)Math.Cos(f), (float)Math.Sin(f), i % 2 * 0.3f); }
            for (int i = 0; i < 60; i++) Pt(0.95f + i % 5 * 0.02f, (i % 6 - 2.5f) * 0.05f, (i % 3) * 0.1f);
            var s = new float[] { 2f, 2f, 2f }; s[thin] = 0.3f; var m = RingBed.HeadUp(pts, s[0], s[1], s[2]);
            float det = m[0] * (m[4] * m[8] - m[5] * m[7]) - m[1] * (m[3] * m[8] - m[5] * m[6]) + m[2] * (m[3] * m[7] - m[4] * m[6]);
            if (m[3 + ax] != sg || Math.Abs(m[6 + thin]) != 1f || Math.Abs(det - 1f) > 1e-5f) why ??= $"axis {ax} thin {thin} sign {sg}";
        }
        Check(why == null, $"RULE felt tray: the end with the most points (the stone) goes up, the band's axle to the room, by a true turn ({why ?? "ok"})");
        float Px(float dist, float h) => (float)(WornUnits.RingSize / (2 * dist * Math.Tan(32.5 * Math.PI / 180)) * h);
        System.Console.WriteLine($"  FELT TRAY {RingBed.Full} rings a place, {RingBed.Full * 4} a tray, {RingBed.Full * spec.Cells} a section; a 0.05 m ring at 1.5 / 3 / 5 m on a 1440-line screen (65 degree view): {Px(1.5f, 1440):F0} / {Px(3f, 1440):F0} / {Px(5f, 1440):F0} lines high");
        string pres = Read("Display/ShelfPresenter.cs");
        Check(pres.Contains("RingBed.FeltParts(run, bayInRun, lv, WornUnits.RingSize)") && pres.Contains("BakedCloth(clothMat, \"sstruct_felt\"") && Read("Display/ItemLook.cs").Contains("RingBed.HeadUp(PointsOf(ms, idx, cands)"), "glue: the felt is one shared dark cloth material; the ring's look is turned head up once, when it is read");
    }

    // Helmets: nothing of the unit between a helmet and the aisle, each on its stand, its own front to the room, over every run of every building.
    static void Helmets(Action<bool, string> Check)
    {
        string bad = null; int shown = 0;
        var sizes = new (float x, float y, float z)[] { (0.303f, 0.373f, 0.393f), (0.355f, 0.116f, 0.367f), (0.245f, 0.164f, 0.317f), (0.515f, 0.304f, 0.498f), (0.506f, 0.137f, 0.160f), (0.368f, 0.276f, 0.553f) };
        foreach (var z in UnitTests.Sizes)
        {
            var g = Grid(z);
            for (int run = 0; run < g.Runs.Count; run++) foreach (var m in sizes)
            {
                string id = WornUnits.Pick(WornClass.Helmet, m.x, m.y, m.z); if (!WornUnits.IsHelm(id)) { bad ??= $"{m} on {id}"; continue; }
                var spec = SectionCatalogue.Get(id); var t = UnitTypes.Get(id); var r = g.Runs[run]; if (!g.Fits(run, 1, 0, 1, 2)) continue;
                var u = Unit(g, id, run, 1, 0, "H"); var rack = u.UnitRun(g); var rl = new List<Rack> { rack }; var places = ShelfLayout.Places(rl); var info = ShelfLayout.BayInfos(rl)[0];
                var parts = UnitTypes.BayParts(t, rack, 0, Layout.StyleOf(z.s));
                for (int cell = 0; cell < spec.Cells; cell++)
                {
                    var p = ShelfLayout.CellPlaceIn(rack, places, info, t, cell); var L = WornUnits.Copies(id, 1, m.x, m.y, m.z, p.Sx, p.Sy, p.Sz, p.Yaw, 7); shown += L.Count;
                    var q = L[0].Box; float cx = p.Cx + q.Cx, cy = p.Cy + q.Cy, cz = p.Cz + q.Cz, y0 = cy - q.Sy / 2f, y1 = cy + q.Sy / 2f;
                    var stand = WornUnits.Stand(q, p.Sy, p.Yaw).Select(b => { b.Cx += p.Cx; b.Cy += p.Cy; b.Cz += p.Cz; return b; }).ToList();
                    // The room side of the helmet's front plane: no part of the unit or the stand at the helmet's height and width.
                    float Front(float x, float zz, float hx, float hz) => r.AlongZ ? x * r.FaceX + hx : zz * r.FaceZ + hz;
                    float face = Front(cx, cz, q.Sx / 2f, q.Sz / 2f);
                    foreach (var b in parts.Concat(stand))
                    {
                        float ov = r.AlongZ ? Math.Min(b.Cz + b.Sz / 2f, cz + q.Sz / 2f) - Math.Max(b.Cz - b.Sz / 2f, cz - q.Sz / 2f) : Math.Min(b.Cx + b.Sx / 2f, cx + q.Sx / 2f) - Math.Max(b.Cx - b.Sx / 2f, cx - q.Sx / 2f);
                        if (ov > 1e-3f && Math.Min(b.Cy + b.Sy / 2f, y1) - Math.Max(b.Cy - b.Sy / 2f, y0) > 1e-3f && Front(b.Cx, b.Cz, b.Sx / 2f, b.Sz / 2f) > face - 1e-3f) bad ??= $"{z.s} {id} on {r.Name}: {b} before the helmet";
                    }
                    if (!stand.Any(b => Math.Abs(b.Cy + b.Sy / 2f - y0) < 1e-3f && Math.Abs(b.Cx - cx) < 1e-3f)) bad ??= $"{id}: the helmet's rim on nothing";
                    if (Math.Abs(stand.Min(b => b.Cy - b.Sy / 2f) - (p.Cy - p.Sy / 2f)) > 1e-3f) bad ??= $"{id}: the stand's foot off the board";
                    if (Math.Abs(ShownOrient.FitFacing(m.x, m.y, m.z, q.Sx, q.Sy, q.Sz, p.Yaw + q.Yaw).Yaw - p.Yaw) > 1e-3f) bad ??= $"{id}: turned from the room";
                }
            }
        }
        Check(bad == null && shown > 200, $"RULE helmets: each on a stand, its front to the room, no board, lip, side or post before it ({shown} helmets; {bad ?? "ok"})");
        var plan = R13Tests.LivePlan(null, 4, out _, out _); var h = plan.Units.Where(u => WornUnits.IsHelm(u.SpecId)).ToList();
        System.Console.WriteLine($"  HELMETS a level: stands 2 a metre (one a metre over half a metre wide), as the cubbies before; real stock {h.Count} units, {h.Sum(u => u.Cells.Count)} places, {h.SelectMany(u => u.Cells).Select(c => c.Key).Distinct().Count()} kinds");
        string look = Read("Display/ItemLook.cs");
        Check(look.Contains("vis.m_helmet.rotation") && look.Contains("ground.ItemType == \"Helmet\" ? HeadTurn(prefab) : null") && look.Contains("ShownOrient.FitFacing(B.size.x"), "glue: a helmet is measured and drawn as the player's head joint holds it");
        Check(Read("Display/ShelfPresenter.cs").Contains("foreach (var sp in WornUnits.Stand(q, p.Sy, p.Yaw))"), "glue: each helmet's stand is drawn with it");
    }
    static string Read(string f) => System.IO.File.ReadAllText(R4Tests.Src(f));

    // Twin weapons: which kinds are a pair, how many a model holds, and where the second one goes.
    static void Twins(Action<bool, string> Check)
    {
        Check(TwinWeapons.IsPair("TwoHandedWeapon", "Knives", "dual_knives", "dual_knives_secondary", false) && TwinWeapons.IsPair("TwoHandedWeapon", "DualAxes", "dualaxes", "", false) && TwinWeapons.IsPair("TwoHandedWeapon", "TwoHandedClub", "sword_combo", "", true),
            "RULE twins: a dual attack or stance, or a held weapon worn as a mesh bound to the body, is a pair");
        Check(!TwinWeapons.IsPair("TwoHandedWeapon", "Greatsword", "greatsword", "greatsword_secondary", false) && !TwinWeapons.IsPair("OneHandedWeapon", "OneHanded", "swing_longsword", "", false) && !TwinWeapons.IsPair("Chest", "OneHanded", "", "", true) && !TwinWeapons.IsPair("Utility", "OneHanded", null, null, true),
            "RULE twins: a greatsword, a sword, a breastplate and a skinned belt are no pair");
        TwinWeapons.Span S(float a0, float a1, float l0, float l1) => new TwinWeapons.Span { A0 = a0, A1 = a1, L0 = l0, L1 = l1 };
        List<TwinWeapons.Span> Tris(float a0, float a1, float len) { var L = new List<TwinWeapons.Span>(); for (int i = 0; i < 30; i++) L.Add(S(a0, a1, i / 30f * len, (i + 1) / 30f * len)); return L; }
        // The measured twin sword (0.328 x 0.079 x 1.393 m) as one blade in the middle, and as two blades; the measured dagger pair by its two parts.
        var one = Tris(-0.164f, 0.164f, 1.393f); var two = Tris(-0.164f, -0.05f, 1.393f).Concat(Tris(0.05f, 0.164f, 1.393f)).ToList();
        Check(TwinWeapons.Holds(new[] { S(-0.164f, 0.164f, 0f, 1.393f) }, one, 0.328f, 1.393f) == 1 && TwinWeapons.Holds(new[] { S(-0.164f, 0.164f, 0f, 1.393f) }, two, 0.328f, 1.393f) == 2
            && TwinWeapons.Holds(new[] { S(-0.15f, -0.02f, 0f, 0.57f), S(0.02f, 0.15f, 0f, 0.55f) }, null, 0.298f, 0.573f) == 2 && TwinWeapons.Holds(new[] { S(-0.4f, 0.4f, 0f, 0.996f) }, null, 0.808f, 0.996f) == 2,
            "RULE twins: a one-blade model holds one; two blades in one mesh, two like parts, or two axes laid across each other hold two");
        Check(TwinWeapons.Holds(new[] { S(-0.1f, 0.1f, 0f, 1.3f), S(-0.03f, 0.03f, 0f, 0.3f) }, Tris(-0.1f, 0.1f, 1.3f), 0.2f, 1.3f) == 1 && TwinWeapons.Holds(null, null, 0.328f, 1.393f) == 1, "RULE twins: a blade with a separate hilt is one; an unreadable slim model counts as one");
        // Placed: two copies side by side, none through the other, together as long and thick as one; a true turn.
        string bad = null;
        foreach (var sz in new[] { new[] { 0.328f, 0.079f, 1.393f }, new[] { 0.079f, 1.2f, 0.3f }, new[] { 1.3f, 0.3f, 0.06f } })
        {
            var id = new float[] { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0 }; var mid = new[] { 0.3f, -0.2f, 0.5f }; var ax = TwinWeapons.Axes(sz[0], sz[1], sz[2]);
            var b = new[] { 0, 1 }.Select(k => PartPose.From(TwinWeapons.Placed(id, mid, sz, k))).Select(q => (q, b: q.Bounds(mid[0], mid[1], mid[2], sz[0] / 2, sz[1] / 2, sz[2] / 2))).ToArray();
            float[] Lo(int i) => new[] { b[i].b.x0, b[i].b.y0, b[i].b.z0 }; float[] Hi(int i) => new[] { b[i].b.x1, b[i].b.y1, b[i].b.z1 };
            if (b.Any(q => q.q.Sx < 0f)) bad ??= "a mirror";
            if (Math.Abs(Lo(1)[ax.broad] - Hi(0)[ax.broad] - TwinWeapons.Gap) > 1e-3f) bad ??= "not side by side";
            foreach (int k in new[] { ax.len, ax.thin }) if (Math.Abs(Lo(0)[k] - Lo(1)[k]) > 1e-3f || Math.Abs(Hi(0)[k] - Hi(1)[k]) > 1e-3f) bad ??= "one stands off";
            if (Math.Abs((Lo(0)[ax.broad] + Hi(1)[ax.broad]) / 2f - mid[ax.broad]) > 1e-3f) bad ??= "off the middle";
        }
        Check(bad == null, $"RULE twins: a pair hangs side by side, a finger apart, about the one's middle ({bad ?? "ok"})");
        float pw = 0.328f * 2f + TwinWeapons.Gap; string rack = WornUnits.Pick(WornClass.Weapon, pw, 0.079f, 1.393f);
        Check(rack == WornUnits.WideWall && WornUnits.Pick(WornClass.Weapon, 0.328f, 0.079f, 1.393f) == WornUnits.WeaponWall, $"RULE twins: the pair's own size picks its rack (twin swords {pw:F2} m wide: {rack})");
        Check(Read("Display/ItemLook.cs").Contains("two.Add(TwinWeapons.Placed(ms[k], mid, size, w))") && Read("Display/ItemLook.cs").Contains("Pair(prefab), ring); ReadWorn(prefab, l)"), "glue: the look itself holds the pair, on the ground model and the worn one");
    }

    // Every long or deep thing has a place at its own size; nothing worn is a crate on any of the three stocks.
    static void LongThings(Action<bool, string> Check)
    {
        foreach (var n in new[] { "ArmorMinerBag_DO", "BlackForestClub_RtD", "PT_SeekerWard", "SpearSplitner_Lightning", "pov_staff_link_wood" })
        { var s = MeasuredSizes.Of(n).Value; var c = n.Contains("Bag") ? WornClass.Trinket : n.Contains("Ward") ? WornClass.Shield : WornClass.Weapon; System.Console.WriteLine($"  LONG {n} {s.x:F2} x {s.y:F2} x {s.z:F2}: crate -> {WornUnits.Pick(c, s.x, s.y, s.z) ?? "CRATE"}"); }
        Check(WornUnits.Pick(WornClass.Weapon, 0.3f, 0.2f, 3.8f) == WornUnits.LongWall4 && WornUnits.Pick(WornClass.Weapon, 0.3f, 0.2f, 5.8f) == WornUnits.LongWall6 && WornUnits.Pick(WornClass.Weapon, 0.254f, 0.176f, 2.987f) == WornUnits.LongRack, "RULE long: a spear of 2.99 m on the long rack, 3.8 m on four metres of wall, 5.8 m on six");
        foreach (var (name, items) in new[] { ("real stock", LiveStock.Items()), ("Loose", R7Tests.Loose()), ("Storehouse stock", R12Tests.StorehouseStock()) })
        {
            var kinds = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, null, 1, out var grid), R13Tests.Index(items), R13Tests.SizeOf, true);
            var p = SectionPacker.Pack(grid, kinds, 1, WH.top); var worn = kinds.Where(k => k.Worn && k.HasModel).ToList(); var keys = new HashSet<string>(worn.Select(k => k.Key));
            var plain = p.Units.Where(u => !WornUnits.IsType(u.SpecId)).SelectMany(u => u.Cells).Where(c => keys.Contains(c.Key)).Select(c => c.Key).Distinct().ToList();
            System.Console.WriteLine($"  LONG {name}: {worn.Count} worn kinds, no unit {worn.Count(k => k.Cabinet == null)}, on plain shelves {plain.Count} ({string.Join(" ", plain.Take(4))}); not shown {p.NotShownKinds}");
            Check(worn.All(k => k.Cabinet != null) && plain.Count == 0 && p.NotShownKinds == 0, $"RULE long ({name}): no worn kind in a crate, none on a plain shelf, none left out");
            // A new weapon between repacks takes a rack at once; nothing with goods moves.
            var more = items.ToList(); foreach (var n in new[] { "SwordNewA", "SpearNewB" }) more.Add(new ItemFacts { Prefab = n, Token = "$" + n, Type = "OneHandedWeapon", Skill = "None", Ammo = "", Stack = 1, MaxStack = 1, Quality = 1 });
            Func<string, (float, float, float)?> size = x => x == "SwordNewA" ? (0.2f, 0.06f, 1.3f) : x == "SpearNewB" ? (0.2f, 0.2f, 2.8f) : R13Tests.SizeOf(x);
            var q = RestructureRule.Patch(p, SectionPlanBuild.WornRoutes(R13Tests.KindsOf(more, null, 1, out _), R13Tests.Index(more), size, true), 1, WH.top);
            var at = q.Units.Where(u => u.Cells.Any(c => c.Key == "SwordNewA" || c.Key == "SpearNewB")).ToList(); var free = p.Units.Count(u => u.SpecId == SectionCatalogue.Generic && !u.Strip && u.Cells.Count == 0);
            bool kept = p.Units.Where(u => u.Cells.Count > 0).All(u => q.Units.Any(v => v.PlaceKey == u.PlaceKey && v.SpecId == u.SpecId && u.Cells.All(c => v.Cells.Any(d => d.Key == c.Key && d.Cell == c.Cell))));
            var cover = q.Units.Where(u => !u.Strip).SelectMany(u => Enumerable.Range(u.Col, u.Wide).SelectMany(c => Enumerable.Range(u.Row, u.Tall).Select(r => (u.Run, c, r)))).ToList();
            Check(kept && (free < 6 || at.All(u => WornUnits.IsType(u.SpecId))) && cover.Count == grid.Count && cover.Distinct().Count() == grid.Count, $"RULE long ({name}): a new sword and spear hang on a rack at once ({string.Join(" ", at.Select(u => u.SpecId))}), nothing with goods moves, every section covered once");
        }
        var g = Grid(WH); var bs = SectionCatalogue.Get(WornUnits.BigStand);
        Check(Enumerable.Range(0, g.Runs.Count).All(i => bs.MayStandOn(g.Runs[i], 0) == (g.Runs[i].Outside || g.Runs[i].Name == "left" || g.Runs[i].Name == "right")) && !bs.MayStandOn(g.Runs[0], 1), "RULE long: the floor stand only on the floor along the side walls and lean-tos");
        // What stands out leaves the aisle walkable: the widest reach on one side, the ordinary reach on the other.
        foreach (var z in UnitTests.Sizes)
        {
            float aisle = ShelfLayout.NarrowestAisle(ShelfLayout.Racks(z.s, z.w, z.h, z.d)), side = z.s == Size.Shed ? 2.4f : z.s == Size.Storehouse ? 1.7f : 1.45f;
            System.Console.WriteLine($"  LONG {z.s}: narrowest aisle {aisle:F2} m, with a deep thing on both sides {aisle - 2 * WornUnits.Out:F2}; side aisle past a floor stand {side - WornUnits.BigOut - WornUnits.Out:F2}");
            Check(aisle - 2 * WornUnits.Out >= 0.7f && side - WornUnits.BigOut - WornUnits.Out >= 0.7f, $"RULE long ({z.s}): 0.7 m to walk is left past what stands out");
        }
    }

    // One unit of a spec with its bottom-left section at (run, col, row), every cell holding `kind`.
    public static PlacedUnit Unit(SectionGrid g, string id, int run, int col, int row, string kind)
    {
        var s = SectionCatalogue.Get(id); var sec = g.At(run, col, row);
        var u = new PlacedUnit { SpecId = id, GroupId = id, Run = run, Col = col, Row = row, Wide = s.Wide, Tall = s.Tall, Levels = s.Levels, Pitch = s.Pitch, SlotH = s.SlotH, Lift = s.Lift, Base = sec.Cy - sec.Sy / 2f + s.Lift };
        if (kind != null) for (int c = 0; c < u.CellCount(s); c++) u.Cells.Add(new SectionCell { Cell = c, Key = kind, Prefab = kind, Models = 1, Stacks = 1 });
        return u;
    }
    public static SectionGrid Grid((Size s, float w, float h, float d, int top) z) => SectionGrid.Build(ShelfLayout.Runs(z.s, z.w, z.h, z.d), z.w, z.h);

    // The crosshair name: a closed front or a back board hides the goods behind it, as a post does; a unit's own goods stay named over its own low lip.
    static void ClosedFronts(Action<bool, string> Check)
    {
        var g = Grid(WH); int a = g.Runs.FindIndex(r => r.Name == "island1-"), b = g.Runs.FindIndex(r => r.Name == "island1+");
        string Name(SectionPlan p, float y, float ox, float dir)
        {
            var t = PickTableBuild.FromSections(p, null, null, null, null, null, null, WH.s, null, false); var sec = g.At(a, 2, 1); float oy = sec.Cy - 0.5f + y, oz = sec.Cz + 0.21f;
            int i = CellPick.Nearest(t.Boxes, ox, oy, oz, dir, 0f, 0f, 6f, 0f, -9f, 0f, 0f, out float d);
            return i < 0 || CellPick.Blocked(t.Blocks, ox, oy, oz, dir, 0f, 0f, 6f, 0f, -9f, 0f, 0f, d) ? null : t.Boxes[i].Prefab;
        }
        var plan = new SectionPlan { Grid = g }; plan.Units.Add(Unit(g, UnitTypes.Dresser, a, 2, 1, "Chest")); plan.Units.Add(Unit(g, WornUnits.HelmShelf, b, 2, 1, "HelmetCelebration"));
        Check(new[] { 0.12f, 0.25f, 0.40f, 0.50f }.All(y => Name(plan, y, 0f, 1f) == null) && Name(plan, 0.75f, 0f, 1f) == "Chest", "RULE closed front: the dresser's front names nothing behind it (it named the helmet on the island's other face); its top still names the garment");
        // Every unit with goods: looked at squarely over its first cell's middle, it still names its own goods.
        string bad = null; int n = 0;
        foreach (var spec in SectionCatalogue.All)
        {
            var t = UnitTypes.Get(spec.Draw);
            foreach (int run in Enumerable.Range(0, g.Runs.Count))
            {
                if (!g.Fits(run, 1, 0, spec.Wide, spec.Tall)) continue;
                var u = Unit(g, spec.Id, run, 1, 0, "Own"); var p = new SectionPlan { Grid = g }; p.Units.Add(u);
                var tab = PickTableBuild.FromSections(p, null, null, null, null, null, null, WH.s, null, false); var r = g.Runs[run];
                foreach (var box in tab.Boxes)
                {
                    n++; float ox = box.Cx + 3f * r.FaceX, oz = box.Cz + 3f * r.FaceZ;
                    int i = CellPick.Nearest(tab.Boxes, ox, box.Cy, oz, -r.FaceX, 0f, -r.FaceZ, 6f, 0f, 99f, 0f, 0f, out float d);
                    if (i < 0 || CellPick.Blocked(tab.Blocks.Where(q => !q.Prefab.Contains("pole")).ToList(), ox, box.Cy, oz, -r.FaceX, 0f, -r.FaceZ, 6f, 0f, 99f, 0f, 0f, d)) bad ??= $"{spec.Id} on {r.Name}";
                }
            }
        }
        Check(bad == null && n > 1000, $"RULE closed front: no unit hides its own goods ({n} cells; {bad ?? "ok"})");
    }
}
