// Round 26 : what looks unreal in a warehouse: goods off their stands, effect sheets, furniture outside while there is room inside, unlike goods side by side.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static partial class R26Tests
{
    public static void Run(Action<bool, string> Check)
    {
        StandsBefore(); Stands(Check); Carried(Check); Sheets(Check); Inside(Check); Between(Check); LookV(Check); LeanTos(Check); Like(Check); Level(Check); LongRacks(Check); ByHand(Check);
    }

    // The models: the points of a box-like shape round `mid`, so the pivot (the origin) is at the foot, in the middle, above the mesh or off to one side; `slack` = how much larger the box
    // the game gives for the mesh is than the mesh itself, on each side.
    static readonly (string name, float[] mid, float[] size, float slack)[] Shapes =
    {
        ("ball, pivot at the foot", new[] { 0f, 0.15f, 0f }, new[] { 0.3f, 0.3f, 0.3f }, 0f), ("ball, pivot in the middle", new[] { 0f, 0f, 0f }, new[] { 0.3f, 0.3f, 0.3f }, 0f),
        ("ball, pivot above", new[] { 0f, -0.9f, 0f }, new[] { 0.3f, 0.3f, 0.3f }, 0f), ("flour, pivot to one side", new[] { 0.6f, 0.2f, -0.4f }, new[] { 0.386f, 0.695f, 0.627f }, 0f),
        ("flat leaf", new[] { 0.1f, 0.01f, 0f }, new[] { 0.5f, 0.02f, 0.3f }, 0f), ("mushroom", new[] { 0f, 0.18f, 0f }, new[] { 0.357f, 0.368f, 0.33f }, 0f), ("lump askew in its box", new[] { 0.05f, 0.1f, 0.02f }, new[] { 0.25f, 0.2f, 0.25f }, 0.05f),
    };
    // Every stand of every unit that has one: the drawn thing's own lowest point on the top, its middle over the stand, nothing past the rim, nothing over the next board.
    static void Stands(Action<bool, string> Check)
    {
        string air = null, off = null, rim = null, high = null, two = null; int copies = 0, few = 0, stands = 0; float worst = 0f;
        foreach (var id in new[] { CabinetFamilies.TubShelf, CabinetFamilies.QuiverShelf, StoreUnits.Apothecary, StoreUnits.Cooper, StoreUnits.Pantry, StoreUnits.Fletcher })
        {
            var type = UnitTypes.Get(id); var spec = SectionCatalogue.All.First(s => s.Draw == id); bool fam = FamilyShelf.IsFamily(type.Arrange);
            foreach (float yaw in new[] { 0f, 180f, 90f, -90f }) foreach (float dep in new[] { 0.5f, 0.6f }) foreach (var prefab in new[] { "BarleyFlour", "Mushroom", "Honey", "Tar", "ProustitePowder", "Cannonball" }) for (int cell = 0; cell < 6; cell++)
            {
                bool ax = CabinetArrange.RunAlongX(yaw); float k = fam ? ShelfLayout.FillBox : 1f, len = 1f / type.CellsPerLevel * k, sy = spec.SlotH * type.CellFillH * k, sx = ax ? len : dep * k, sz = ax ? dep * k : len; uint seed = ScrollRack.Seed(prefab, cell, 3);
                bool has = fam ? FamilyShelf.StandIn(type.Arrange, sx, sy, sz, yaw, seed, out var st) : StoreUnits.StandIn(id, prefab, sx, sy, sz, yaw, seed, out st); if (!has) continue; stands++;
                var part = (fam ? FamilyShelf.Vessel(type.Arrange, sx, sy, sz, yaw, seed) : StoreUnits.Vessel(id, prefab, sx, sy, sz, yaw, seed))[0]; float top = part.Cy + part.Sy / 2f;
                if (Math.Abs(top - (-sy / 2f + st.H)) > 1e-4f || Math.Abs((ax ? part.Cx : part.Cz) - st.A) > 1e-4f || Math.Abs((ax ? part.Cz : part.Cx) - st.C) > 1e-4f || Math.Abs(part.Sx - st.D) > 1e-4f) off ??= $"{id}: the stand drawn is not the stand asked";
                foreach (int n in new[] { 1, 2, 3, 4, 6 }) foreach (var m in Shapes)
                {
                    var q = fam ? FamilyShelf.Copies(type.Arrange, n, sx, sy, sz, yaw, seed) : StoreUnits.Copies(id, prefab, n, sx, sy, sz, yaw, seed); if (q.Count == 0) { off ??= id + ": no copies"; continue; }
                    float bx = m.size[0] + 2 * m.slack, by = m.size[1] + 2 * m.slack, bz = m.size[2] + 2 * m.slack; if (StandTop.IsLong(bx, by, bz)) continue;
                    var lo = Enumerable.Range(0, 3).Select(i => m.mid[i] - m.size[i] / 2f - m.slack).ToArray(); var hi = Enumerable.Range(0, 3).Select(i => m.mid[i] + m.size[i] / 2f + m.slack).ToArray();
                    var rlo = Enumerable.Range(0, 3).Select(i => m.mid[i] - m.size[i] / 2f).ToArray(); var rhi = Enumerable.Range(0, 3).Select(i => m.mid[i] + m.size[i] / 2f).ToArray();
                    var pose = q.Select(b => ShownOrient.AtPlace(bx, by, bz, b.Sx, b.Sy, b.Sz, yaw + b.Yaw, id + " cell", true)).ToList(); float e = pose.Max(p => (float)Math.Sqrt(m.size[0] * m.size[0] + m.size[2] * m.size[2]) * p.Scale);
                    var on = StandTop.On(q.Count, e / 2f, st, seed);   // round 27: the real top, and a box's corners if (on.Count == 0 || on.Count > n) { two ??= $"{id} n={n}: {on.Count}"; continue; } if (on.Count < Math.Min(q.Count, 4)) few++;
                    for (int i = 0; i < on.Count; i++)
                    {
                        // As ItemLook.Build draws it: the box's middle over the place, its foot on the top, then moved by Off.
                        copies++; var p = pose[i]; var o = StandTop.Off(lo, hi, rlo, rhi, p.Yaw, p.Scale); double r = p.Yaw * Math.PI / 180.0; float c = (float)Math.Cos(r), s = (float)Math.Sin(r), y0 = 9f, y1 = -9f, x0 = 9f, x1 = -9f, z0 = 9f, z1 = -9f;
                        for (int v = 0; v < 8; v++)
                        {
                            float X = ((v & 1) == 0 ? rlo[0] : rhi[0]) - (lo[0] + hi[0]) / 2f, Y = ((v & 2) == 0 ? rlo[1] : rhi[1]) - lo[1], Z = ((v & 4) == 0 ? rlo[2] : rhi[2]) - (lo[2] + hi[2]) / 2f;
                            float x = (c * X + s * Z) * p.Scale + o.x + (ax ? on[i].a : on[i].c), y = Y * p.Scale + o.y - StandTop.Sunk, z = (-s * X + c * Z) * p.Scale + o.z + (ax ? on[i].c : on[i].a);
                            y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); z0 = Math.Min(z0, z); z1 = Math.Max(z1, z);
                        }
                        worst = Math.Max(worst, Math.Abs(y0)); if (Math.Abs(y0) > StandTop.Tolerance) air ??= $"{id} {m.name} n={n}: its lowest point {y0 * 1000:F0} mm from the top";
                        float mx = (x0 + x1) / 2f, mz = (z0 + z1) / 2f; if (Math.Sqrt(mx * mx + mz * mz) > st.D * 0.36f) off ??= $"{id} {m.name} n={n}: its middle {Math.Sqrt(mx * mx + mz * mz) / st.D * 200:F0} % of the way to the rim";
                        if (Math.Max(Math.Max(-x0, x1), Math.Max(-z0, z1)) > st.D / 2f + 1e-3f) rim ??= $"{id} {m.name} n={n}: {(Math.Max(Math.Max(-x0, x1), Math.Max(-z0, z1)) - st.D / 2f) * 1000:F0} mm past the rim";
                        if (top + y1 > sy / 2f / k + 1e-3f) high ??= $"{id} {m.name} n={n}: {(top + y1 - sy / 2f) * 1000:F0} mm over its cell";
                    }
                }
            }
        }
        Check(air == null && copies > 5000, $"RULE stands: the lowest point of every thing on a stand is on its top, within {StandTop.Tolerance * 1000:F0} mm ({copies} copies on {stands} stands, worst {worst * 1000:F1} mm; {air ?? "ok"})");
        Check(off == null, $"RULE stands: its middle is over the stand, no nearer the rim than a quarter of the way ({off ?? "ok"})");
        Check(rim == null, $"RULE stands: no part of it past the rim, so none behind the stand ({rim ?? "ok"})");
        Check(high == null, $"RULE stands: it ends under the next board ({high ?? "ok"})");
        Check(two == null, $"RULE stands: at least one, never more than asked, as many as the real top holds (round 27; fewer than asked, up to four: {few}; {two ?? "ok"})");
        // The arrow stump: an arrow and a turret bolt are stuck in it, all other ammunition stands on it.
        Check(StandTop.IsLong(0.113f, 0.228f, 1.716f) && StandTop.IsLong(0.333f, 0.385f, 2.93f) && StandTop.IsLong(0.176f, 0.302f, 1.839f) && !StandTop.IsLong(0.3f, 0.3f, 0.3f) && !StandTop.IsLong(0.286f, 0.46f, 0.281f) && !StandTop.IsLong(0.386f, 0.695f, 0.627f), "RULE stump: arrows and bolts are long, balls, charges and bags are not");
        string loose = null; int stuck = 0;
        foreach (var id in new[] { CabinetFamilies.QuiverShelf, StoreUnits.Fletcher }) foreach (var b in new[] { (0.113f, 0.228f, 1.716f), (0.333f, 0.385f, 2.93f), (0.1f, 0.12f, 0.31f) }) for (uint seed = 0; seed < 60; seed++)
        {
            var type = UnitTypes.Get(id); var spec = SectionCatalogue.All.First(s => s.Draw == id); bool fam = FamilyShelf.IsFamily(type.Arrange); float k = fam ? 0.9f : 1f, sx = k / type.CellsPerLevel, sy = spec.SlotH * type.CellFillH * k, sz = 0.6f * k; StandAt st;
            if (fam) FamilyShelf.StandIn(type.Arrange, sx, sy, sz, 0f, seed, out st); else StoreUnits.StandIn(id, "ArrowWood", sx, sy, sz, 0f, seed, out st); float top = -sy / 2f + st.H;
            foreach (var q in fam ? FamilyShelf.Copies(type.Arrange, 5, sx, sy, sz, 0f, seed) : StoreUnits.Copies(id, "ArrowWood", 6, sx, sy, sz, 0f, seed))
            {
                var cap = SizeCap.Apply(q.Sx, q.Sy, q.Sz, id + " cell", true); var p = ShownOrient.FitHung(b.Item1, b.Item2, b.Item3, cap.x, cap.y, cap.z, q.Yaw); float at = q.Cy + q.Sy / 2f, tall = p.Height * p.Scale; stuck++;
                float foot = at + StandTop.Lower(at, tall, top) - tall; if (foot > top - StandTop.Stuck + 1e-4f) loose ??= $"{id}: a foot {(foot - top) * 1000:F0} mm over the stump"; if (foot < -sy / 2f - 0.03f) loose ??= id + ": through the floor";
            }
        }
        Check(loose == null && stuck > 500, $"RULE stump: the foot of a long thing is in the stump, whatever its length ({stuck} arrows; {loose ?? "ok"})");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs")), look = System.IO.File.ReadAllText(R4Tests.Src("Display/ItemLook.cs"));
        Check(System.Text.RegularExpressions.Regex.Matches(pres, @"made \+= OnStand\(").Count == 2 && pres.Contains("                    if (FamilyShelf.StandIn(type.Arrange, fb.x, fb.y, fb.z, p.Yaw, seed, out var tub)) { made += OnStand(") && pres.Contains("                    if (StoreUnits.StandIn(type.Id, c.Prefab, fb.x, fb.y, fb.z, p.Yaw, seed, out var log)) { made += OnStand(") && pres.Contains("top - StandTop.Sunk + q.Sy / 2f, ax ? c : a) + look.Off(size, faceYaw + q.Yaw, place);") && pres.IndexOf("StoreUnits.StandIn(type.Id") < pres.IndexOf("bool hangs = StoreUnits.Hangs(type.Id") && look.Contains("Real(look);\n            return look;"), "glue: the presenter sets every kind that has a stand on it by StandTop, before any older way");
    }

    // The figure before (0.9.29): the same boxes as that version drew by: hung by the top in a stump; on a tub or vessel set down one after the other, on any other it overlaps by a sixth.
    static void StandsBefore()
    {
        foreach (var id in new[] { CabinetFamilies.TubShelf, CabinetFamilies.QuiverShelf, StoreUnits.Apothecary, StoreUnits.Cooper, StoreUnits.Pantry, StoreUnits.Fletcher })
        {
            var type = UnitTypes.Get(id); var spec = SectionCatalogue.All.First(s => s.Draw == id); bool fam = FamilyShelf.IsFamily(type.Arrange), hung = id == CabinetFamilies.QuiverShelf || id == StoreUnits.Fletcher; int all = 0, air = 0, past = 0; float most = 0f;
            foreach (var m in Shapes) foreach (int n in new[] { 1, 2, 3 }) for (int cell = 0; cell < 24; cell++)
            {
                float k = fam ? 0.9f : 1f, sx = k / type.CellsPerLevel, sy = spec.SlotH * type.CellFillH * k, sz = 0.6f * k; uint seed = ScrollRack.Seed("BarleyFlour", cell, 3); StandAt st;
                if (fam) FamilyShelf.StandIn(type.Arrange, sx, sy, sz, 0f, seed, out st); else if (!StoreUnits.StandIn(id, "BarleyFlour", sx, sy, sz, 0f, seed, out st)) continue; float top = -sy / 2f + st.H;
                var q = fam ? FamilyShelf.Copies(type.Arrange, n, sx, sy, sz, 0f, seed) : StoreUnits.Copies(id, "BarleyFlour", n, sx, sy, sz, 0f, seed); var y = new List<(float x, float z, float s, float t)>();
                foreach (var b in q)
                {
                    var c = SizeCap.Apply(b.Sx, b.Sy, b.Sz, id + " cell", true); var p = hung ? ShownOrient.FitHung(m.size[0], m.size[1], m.size[2], c.x, c.y, c.z, b.Yaw) : ShownOrient.Fit(m.size[0], m.size[1], m.size[2], c.x, c.y, c.z, b.Yaw, 1f); float h = p.Height * p.Scale, w = Math.Max(p.FootX, p.FootZ) * p.Scale, foot = hung ? b.Cy + b.Sy / 2f - h : top;
                    if (!hung) { foreach (var o in y) if (Math.Abs(o.x - b.Cx) < (o.s + w) / 2f - 0.15f * Math.Min(o.s, w) && Math.Abs(o.z - b.Cz) < (o.s + w) / 2f - 0.15f * Math.Min(o.s, w)) foot = Math.Max(foot, o.t); y.Add((b.Cx, b.Cz, w, foot + h)); }
                    all++; if (foot - top > 0.02f) { air++; most = Math.Max(most, foot - top); } if (Math.Max(Math.Abs(b.Cx - st.A), Math.Abs(b.Cz - st.C)) + w / 2f > st.D / 2f + 0.01f) past++;
                }
            }
            System.Console.WriteLine($"  STANDS 0.9.29 {id}: of {all} copies (one to three a kind) {air} more than 2 cm over the stand, up to {most * 100:F0} cm; {past} reach past its rim");
        }
    }

    // Units that hold goods under a lean-to although as many places are free inside as their family needs (cribs and bins aside), and the families that stand both inside and outside then.
    public static (int units, int split, int free) OutNeedless(SectionPlan p)
    {
        bool Outer(PlacedUnit u) => p.Grid.Runs[u.Run].Outside; var used = p.Units.Where(u => u.Cells.Count > 0 && !u.Strip).ToList();
        int free = p.Units.Where(u => u.SpecId == SectionCatalogue.Generic && !u.Strip && u.Cells.Count == 0 && !Outer(u) && !(p.Middle != MiddleUse.Any && SectionPacker.InMiddle(p.Grid, u.Run))).Sum(u => u.Wide * u.Tall), units = 0, split = 0;
        foreach (var f in used.GroupBy(u => UnitFamilies.Of(u.SpecId) ?? "plain"))
        {
            if (f.Where(u => SectionCatalogue.Get(u.SpecId).Outside).Sum(u => u.Wide * u.Tall) * 2 > f.Sum(u => u.Wide * u.Tall)) continue;
            int need = f.Where(Outer).Sum(u => u.Wide * u.Tall); if (need == 0 || need > free || !SectionPacker.Stands(p.Grid, used.Where(u => !Outer(u)).Concat(f.Where(Outer)), p.Middle)) continue; units += f.Count(Outer); if (f.Any(u => !Outer(u))) split++;
        }
        return (units, split, free);
    }
    static void Inside(Action<bool, string> Check)
    {
        SectionPlan p = null; string bad = null; int i = 0;
        foreach (var s in R24Tests.Deposits()) { p = R24Tests.Sorted(s, p); var o = OutNeedless(p); System.Console.WriteLine($"  INSIDE look stock {i++}: {o.units} units outside that have room inside, {o.split} families split, {o.free} places free inside; outside in all {p.Units.Count(u => u.Cells.Count > 0 && p.Grid.Runs[u.Run].Outside)}"); if (o.units > 0) bad ??= $"step {i}"; }
        Check(bad == null, $"RULE inside: the look's own stock, sort by sort: nothing outside while its family has room inside ({bad ?? "ok"})");
        var pool = LiveStock.Items().GroupBy(x => x.Prefab).Select(x => x.First()).ToList(); var rng = new Random(26); int all = 0, split = 0, plans = 0, sparse = 0, sparseSplit = 0;
        foreach (int size in new[] { 20, 40, 60, 80, 100, 120, 160 })
        {
            int units = 0, sp = 0, first = 0, firstSp = 0, tight = 0; long ms = 0;
            for (int t = 0; t < 30; t++)
            {
                var some = pool.OrderBy(_ => rng.Next()).Take(size).ToList(); var w = System.Diagnostics.Stopwatch.StartNew(); var a = R24Tests.Sorted(some, null); ms = Math.Max(ms, w.ElapsedMilliseconds); var oa = OutNeedless(a); first += oa.units; firstSp += oa.split;
                SectionPlan q = null; foreach (int c in new[] { size / 2, size * 3 / 4, size }) { w.Restart(); q = R24Tests.Sorted(some.Take(c).ToList(), q); ms = Math.Max(ms, w.ElapsedMilliseconds); } var o = OutNeedless(q); units += o.units; sp += o.split; plans += 2; if (o.units > 0 && o.free < 12) tight++;
            }
            all += units + first; split += sp + firstSp; if (size <= 80) { sparse += units + first; sparseSplit += sp + firstSp; }
            System.Console.WriteLine($"  INSIDE {size} kinds, 30 stocks: at a first drawing {first} units ({firstSp} families split), after three sorts {units} ({sp}; under 12 places free in {tight}), slowest {ms} ms");
        }
        System.Console.WriteLine($"  INSIDE all: {all} units, {split} families split in {plans} plans; up to 80 kinds {sparse}, {sparseSplit}");
        Check(sparse == 0 && split == 0 && all <= 8, $"RULE inside: 420 plans of 20 to 160 kinds: up to 120 kinds nothing is outside that has room inside; at 160 at most 8 units, no family split ({all}, {split}; 0.9.29: 397, 18)");
    }

    // As the game does it: things put in one after another, each shown at once (RestructureRule.Patch), a sort only when the timer finds a need. The look's gear, in 40 orders.
    static void Between(Action<bool, string> Check)
    {
        var gear = R24Tests.Deposits()[1]; var rng = new Random(2626); int now = 0, after = 0, split = 0, asked = 0; const int rooms = 40;
        for (int t = 0; t < rooms; t++)
        {
            var g = gear.OrderBy(_ => rng.Next()).ToList(); var p = R24Tests.Sorted(g.Take(26).ToList(), null);
            for (int n = 27; n <= g.Count; n++) p = R24Tests.Patched(g.Take(n).ToList(), p);
            now += OutNeedless(p).units; var clock = new ResortClock(); clock.Look(10.0, 5, 1);
            if (clock.Sort(400.0, 5, 1, p)) { asked++; p = R24Tests.Sorted(g, p); } var o = OutNeedless(p); after += o.units; split += o.split;
        }
        System.Console.WriteLine($"  BETWEEN the look's gear, 16 things put in one by one, {rooms} rooms: {now} units outside with room inside before the sort; the timer sorted {asked}; after it {after} units, {split} families split");
        Check(now == 0 && after == 0 && split == 0, $"RULE inside: a thing put in between two sorts is not hung outside while there is room inside, nor left there ({now}, then {after}, {split} split)");
    }

    // THE LOOK'S OWN BUILDING V, deposit by deposit, from the server's saved copies of it (133 stacks). The second deposit found places at once and was not sorted; every other was.
    static ItemFacts It(string p, string type, int n = 1) => new ItemFacts { Prefab = p, Token = "$" + p, Type = type, Skill = "None", Ammo = "", Stack = n, MaxStack = Math.Max(n, 1), Quality = 1 };
    public static List<(List<ItemFacts> goods, bool sorted)> V()
    {
        var d = R24Tests.Deposits(); var L = new List<(List<ItemFacts>, bool)> { (d[0], true), (d[1], false), (d[2], true), (d[3], true), (d[4], true) }; var s = d[4].ToList();
        void Add(IEnumerable<ItemFacts> x) { s = s.Concat(x).ToList(); L.Add((s, true)); }
        Add("PT_HallRoomU_BlightHall PT_HallRoomU_MarinerTomb PT_HallRoomU_MonolithHall PT_HallRoomU_RuneArchive PoV_TreasureMap_AshLands PoV_TreasureMap_BlackForest PoV_TreasureMap_Mistlands".Split(' ').Select(x => It(x, "Material")));
        Add(d[5].Skip(d[4].Count).Concat("BlackForestToken_RtD MeadowsToken_RtD MountainToken_RtD PlainsToken_RtD SwampToken_RtD".Split(' ').Select(x => It(x, "Material"))));
        Add(new[] { It("ArmorBronzeChest", "Chest"), It("ArmorUnknown", "Legs"), It("AtgeirBronze", "TwoHandedWeapon"), It("AxeBronze", "OneHandedWeapon"), It("CapeDeerHide", "Shoulder"), It("HelmetBronze", "Helmet"), It("TrophyBoar", "Trophy"), It("TrophyDeer", "Trophy"), It("TrophyNeck", "Trophy") });
        return L;
    }
    static string Room(SectionPlan p) => string.Join("\n", Enumerable.Range(0, p.Grid.Runs.Count).Where(r => !SectionPacker.InMiddle(p.Grid, r)).Select(r => "      " + p.Grid.Runs[r].Name.PadRight(11) + string.Join(" | ", Enumerable.Range(0, p.Grid.Rows(r)).Reverse().Select(row => string.Concat(Enumerable.Range(0, p.Grid.Cols(r)).Select(c => { var u = p.CoverOf(r, c, row); return u == null || (u.SpecId == SectionCatalogue.Generic && u.Cells.Count == 0) ? "." : u.SpecId == SectionCatalogue.Generic ? "g" : (UnitFamilies.Of(u.SpecId) ?? "?").Substring(0, 1); }))))));
    static void LookV(Action<bool, string> Check)
    {
        foreach (var (name, map) in new[] { ("ours", (CabinetMap)null), ("lists", R12Tests.Lists()) })
        {
            SectionPlan p = null; int i = 0, worst = 0, split = 0; int Arms() => p.Units.Count(u => u.Cells.Count > 0 && UnitFamilies.Of(u.SpecId) == "weapons" && p.Grid.Runs[u.Run].Outside);
            foreach (var (goods, sorted) in V())
            {
                var was = p; p = p == null || sorted ? R24Tests.Sorted(goods, p, map) : R24Tests.Patched(goods, p, map); var o = OutNeedless(p); worst = Math.Max(worst, o.units); split += o.split;
                var outer = p.Units.Where(u => u.Cells.Count > 0 && p.Grid.Runs[u.Run].Outside).ToList(); System.Console.WriteLine($"  LOOKV {name} {++i}: {goods.Count} stacks, {(sorted ? "sorted" : "shown at once")}: outside {outer.Count} units ({string.Join(" ", outer.Select(u => u.SpecId))}), {o.free} places free inside, {o.units} needless, {o.split} split; {RestructureRule.Counts(SectionPlan.Moves(was, p))}{(p.Fresh ? " FRESH" : "")}");
            }
            var again = R24Tests.Sorted(V().Last().goods, p, map); Check(SectionPlan.Moves(p, again) == (0, 0, 0), $"RULE inside: the same goods sorted once more: nothing moves ({name}: {RestructureRule.Counts(SectionPlan.Moves(p, again))})");
            var tall = p.Units.Where(u => u.Tall > 1 && u.Cells.Count > 0).ToList(); System.Console.WriteLine($"  ROOMV {name}: units two rows high need {tall.Sum(u => u.Wide)} m of wall ({string.Join(" ", tall.GroupBy(u => u.SpecId).Select(g => g.Key + "=" + g.Count()))}), inside there are {Enumerable.Range(0, p.Grid.Runs.Count).Where(r => !p.Grid.Runs[r].Outside && !SectionPacker.InMiddle(p.Grid, r)).Sum(r => p.Grid.Cols(r))} m\n{Room(p)}");
            // With the other mod's lists one cabinet of helmets and one dresser stay out beside five single places: no way in was found.
            Check(worst <= (map == null ? 0 : 2) && split == 0, $"RULE inside: the look's building V, all eight deposits ({name}): nothing outside while its family has room inside, no family split for want of a sort ({worst}, {split}; 0.9.29: {(map == null ? "15, 1" : "8, 1")})");
            // KNOWN LIMIT: its racks two rows high need more metres than the walls inside have, so a few weapons stay outside beside single free places.
            Check(Arms() <= 2, $"KNOWN LIMIT inside: building V at 133 stacks ({name}): {Arms()} weapon racks still outside (0.9.29: {(map == null ? 8 : 1)})");
        }
    }

    // Under a lean-to: a cabinet only where goods stand, no door, no empty shelf, closed ends with a corner post, a roof no longer than what stands under it.
    static void LeanTos(Action<bool, string> Check)
    {
        string bad = null; int cabs = 0, metres = 0, gaps = 0, was = 0; var pool = LiveStock.Items().GroupBy(x => x.Prefab).Select(x => x.First()).ToList(); var rng = new Random(7); var st = Layout.StyleOf(Size.Warehouse); var (sz, w, h, d, _) = UnitTests.Sizes[2];
        for (int t = 0; t < 30; t++)
        {
            var p = R24Tests.Sorted(pool.OrderBy(_ => rng.Next()).Take(60 + 5 * t).ToList(), null); var g = p.Grid;
            foreach (var run in CabinetRuns.Of(p).Where(c => g.Runs[c.Run].Outside).GroupBy(c => c.Run))
            {
                var r = g.Runs[run.Key]; var L = run.OrderBy(c => c.Col).ToList(); var parts = L.SelectMany(c => CabinetRuns.Parts(c, g, st)).ToList(); was += L[^1].Col + L[^1].Wide - L[0].Col;
                float A(PartBox q) => r.Z1 - q.Cz; float SA(PartBox q) => q.Sz; float back = r.FaceX > 0 ? r.X0 : r.X1; float C(PartBox q) => (q.Cx - back) * r.FaceX;
                bool Used(int c, int row) => p.Units.Any(u => u.Run == run.Key && u.Cells.Count > 0 && u.Col <= c && c < u.Col + u.Wide && (u.Strip || (row < 0 ? true : u.Row <= row && row < u.Row + u.Tall)));
                if (parts.Any(q => q.Name == RingBed.Felt)) bad ??= $"stock {t}: a door's line outside";
                foreach (var c in L) { cabs++; metres += c.Wide; for (int k = c.Col; k < c.Col + c.Wide; k++) if (!Used(k, -1)) bad ??= $"stock {t}: a cabinet over metre {k} without goods"; if (c.Units.Any(u => u.Cells.Count == 0)) bad ??= $"stock {t}: an empty shelf is part of a cabinet"; }
                for (int k = 0; k < g.Cols(run.Key); k++) { if (Used(k, -1) != L.Any(c => c.Col <= k && k < c.Col + c.Wide)) bad ??= $"stock {t}: metre {k} has goods and no cabinet"; if (!Used(k, -1) && k > L[0].Col && k < L[^1].Col) { gaps++; if (parts.Any(q => Math.Abs(A(q) - (k + 0.5f)) < SA(q) / 2f)) bad ??= $"stock {t}: a board over the empty metre {k}"; } }
                // A front: a thin upright board at the front of a metre. Only the strip over a unit's own low lid may be one.
                if (parts.Any(q => CabinetRuns.IsFront(q) && q.Sy > 0.45f)) bad ??= $"stock {t}: a front outside";
                foreach (var c in L)
                {
                    float top = r.BaseY + c.Rows; foreach (var (at, free) in new[] { ((float)c.Col, c.First), (c.Col + (float)c.Wide, c.Last) })
                    {
                        if (!parts.Any(q => Math.Abs(A(q) - at) < 0.035f && SA(q) < 0.05f && q.Sx > r.Depth && q.Cy + q.Sy / 2f > top - 1e-3f)) bad ??= $"stock {t}: no end at {at} of {c.Key}";
                        if (free != parts.Any(q => q.Fit == Fit.Post && Math.Abs(A(q) - at) < 0.08f && q.Cy + q.Sy / 2f > top && C(q) > r.Depth - 0.05f)) bad ??= $"stock {t}: a corner post is {(free ? "missing" : "in the way")} at {at}";
                    }
                }
                var err = ShelfLayout.CheckOutside(parts, w + 2f * CabinetRuns.Proud, h, d).Where(e => !e.Contains("parts > budget")).ToList(); if (err.Count > 0) bad ??= $"stock {t}: {err[0]}";
                int side = r.FaceX < 0 ? -1 : 1; var roof = CabinetRuns.Roof(ShelfLayout.OutsideRoof(sz, w, h, d, side), p, side); float z1 = r.Z1 - L[0].Col, z0 = r.Z1 - L[^1].Col - L[^1].Wide;
                if (roof == null || roof.Value.Cz + roof.Value.Sx / 2f < z1 || roof.Value.Cz - roof.Value.Sx / 2f > z0 || roof.Value.Sx > z1 - z0 + 2f * CabinetRuns.RoofOver + 1e-3f) bad ??= $"stock {t}: the roof does not end with its cabinets"; if (CabinetRuns.Roof(roof ?? default, new SectionPlan { Grid = g }, side) != null) bad ??= "a roof over nothing";
            }
        }
        System.Console.WriteLine($"  LEANTOS {cabs} cabinets over {metres} metres in 30 stocks ({was} metres of closed row in 0.9.29's way), {gaps} empty metres between them left open");
        Check(bad == null && cabs > 10, $"RULE lean-tos: cabinets only where goods stand, no door and no front, both ends closed with a corner post, nothing over an empty metre, the roof as long as they are ({cabs} cabinets; {bad ?? "ok"})");
        // By hand: one unit low, two metres of nothing, two units one of them higher.
        var gr = SectionGrid.Build(ShelfLayout.Runs(sz, w, h, d), w, h); int lo = gr.Runs.FindIndex(x => x.Outside); var one = new SectionPlan { Grid = gr, Density = 1 }; var tub = SectionCatalogue.Get(SectionCatalogue.TubStack); int o = 0;
        void U(int c, int row, bool goods) { var q = gr.At(lo, c, row); var u = new PlacedUnit { SpecId = goods ? tub.Id : SectionCatalogue.Generic, GroupId = "x", Ordinal = o++, Run = lo, Col = c, Row = row, Wide = 1, Tall = 1, Levels = tub.Levels, Pitch = tub.Pitch, SlotH = tub.SlotH, Base = q.Cy - q.Sy / 2f }; if (goods) u.Cells.Add(new SectionCell { Key = "a", Prefab = "a", Models = 1, Stacks = 1 }); one.Units.Add(u); }
        U(1, 0, true); U(2, 0, false); U(3, 0, false); U(4, 0, true); U(5, 0, true); U(5, 1, true); var cs = CabinetRuns.Of(one).OrderBy(c => c.Col).ToList();
        Check(cs.Count == 3 && cs[0].Col == 1 && cs[0].Wide == 1 && cs[0].First && cs[0].Last && cs[1].Col == 4 && cs[1].Rows == 1 && cs[1].First && !cs[1].Last && cs[2].Rows == 2 && cs[2].EndRows == 2 && cs[2].Last, $"RULE lean-tos: by hand: a cabinet of one metre, two metres open, a low one and a high one side by side ({string.Join(" ", cs.Select(c => $"{c.Col}+{c.Wide}x{c.Rows}"))})");
    }

    // By hand: each rule alone.
    static void ByHand(Action<bool, string> Check)
    {
int On(int n, float across) => StandTop.On(n, across / 2f, new StandAt { D = 0.20f / StandTop.TopIn, H = 0.1f }, 5).Count;
        Check(On(2, 0.12f) == 1 && On(2, 0.10f) == 2 && On(4, 0.08f) == 4 && On(7, 0.06f) == 7, "RULE stands: as many as find room on the top: two of 12 cm on a top of 20 cm are one, two of 10 cm are two");
        var (sz, w, h, d, _) = UnitTests.Sizes[2]; var g = SectionGrid.Build(ShelfLayout.Runs(sz, w, h, d), w, h); var tub = SectionCatalogue.Get(SectionCatalogue.TubStack); int lean = g.Runs.FindIndex(r => r.Outside);
        PackKind K(string cab, int i) => new PackKind { Key = (cab ?? "plain") + i.ToString("D3"), Prefab = (cab ?? "plain") + i, SectionId = "x", Cabinet = cab, Stacks = 1, Fullness = 1f };
        // One tub cabinet in every metre of the walls inside, free places above each: one plain kind goes over a cabinet inside, not to the empty lean-to.
        var p = new SectionPlan { Grid = g, Density = 1, Middle = MiddleUse.None }; int o = 0;
        for (int run = 0; run < g.Runs.Count; run++) if (!g.Runs[run].Outside && !SectionPacker.InMiddle(g, run)) for (int c = 0; c < g.Cols(run); c++) { var q = g.At(run, c, 0); p.Units.Add(new PlacedUnit { SpecId = tub.Id, GroupId = tub.Id, Ordinal = o++, Run = run, Col = c, Row = 0, Wide = 1, Tall = 1, Levels = tub.Levels, Pitch = tub.Pitch, SlotH = tub.SlotH, Base = q.Cy - q.Sy / 2f + tub.Lift, Lift = tub.Lift }); }
        var n = SectionPacker.PackWallsFirst(g, Enumerable.Range(0, o * tub.Cells).Select(i => K(CabinetFamilies.TubShelf, i)).Concat(new[] { K(null, 0) }).ToList(), 1, 100000, p); var at = n.Units.First(u => u.Cells.Any(c => c.Key == "plain000"));
        Check(!n.Fresh && !g.Runs[at.Run].Outside, $"RULE inside: a plain kind takes a free place over a cabinet inside before a lean-to ({g.Runs[at.Run].Name})");
        // The timer: nothing waits, but a cabinet stands under the lean-to and the room is empty: a sort is due. Inside: none is.
        var one = SectionPacker.PackWallsFirst(g, new List<PackKind> { K(CabinetFamilies.TubShelf, 0) }, 1, 1000); bool Due() { var clock = new ResortClock(); clock.Look(10.0, 5, 1); return clock.Sort(400.0, 5, 1, one); } bool inside = Due();
        var a = one.Units.First(u => u.SpecId == tub.Id); var b = one.Units.First(u => u.Run == lean && u.Row == 0 && !u.Strip); (a.Run, a.Col, a.Row, b.Run, b.Col, b.Row) = (b.Run, b.Col, b.Row, a.Run, a.Col, a.Row);
        Check(!inside && Due() && !one.Waiting, "RULE inside: the timer asks for a sort when a cabinet stands outside and the room has place for it, though nothing waits; not when all is inside");
        // A shelf in use over an empty place under a lean-to: no door below it.
        var s = new SectionPlan { Grid = g, Density = 1 }; foreach (int row in new[] { 0, 1 }) { var q = g.At(lean, 2, row); var u = new PlacedUnit { SpecId = row == 0 ? SectionCatalogue.Generic : tub.Id, GroupId = "x", Ordinal = row, Run = lean, Col = 2, Row = row, Wide = 1, Tall = 1, Levels = tub.Levels, Pitch = tub.Pitch, SlotH = tub.SlotH, Base = q.Cy - q.Sy / 2f }; if (row == 1) u.Cells.Add(new SectionCell { Key = "a", Prefab = "a", Models = 1, Stacks = 1 }); s.Units.Add(u); }
        var parts = CabinetRuns.Of(s).SelectMany(c => CabinetRuns.Parts(c, g, Layout.StyleOf(Size.Warehouse))).ToList(); Check(parts.Count > 0 && !parts.Any(q => q.Name == RingBed.Felt) && !parts.Any(q => CabinetRuns.IsFront(q) && q.Sy > 0.45f), "RULE lean-tos: under a shelf in use an empty place has no door");
    }

    // Like beside like on the plain shelves. Before = the same places filled by name, as 0.9.29 filled them.
    static (int pairs, int unlike, int was) Count(SectionPlan p)
    {
        var at = p.Units.Where(u => u.SpecId == SectionCatalogue.Generic).OrderBy(u => u.Ordinal).SelectMany(u => u.Cells.Where(c => !c.Patched).OrderBy(c => c.Cell)).ToList(); var type = Types; string Sort(SectionCell c) => GoodsSort.Of(type.TryGetValue(c.Prefab, out var t) ? t : null, c.SectionId, c.Prefab);
        var now = GoodsSort.Neighbours(p, Sort); var byName = at.OrderBy(c => c.Key, StringComparer.Ordinal).ToList(); var old = Enumerable.Range(0, at.Count).ToDictionary(i => at[i], i => byName[i]); var was = GoodsSort.Neighbours(p, c => Sort(old[c])); return (now.pairs, now.unlike, was.unlike);
    }
    static readonly Dictionary<string, string> Types = LiveStock.Items().Concat(R7Tests.Loose()).GroupBy(i => i.Prefab ?? "").ToDictionary(g => g.Key, g => g.First().Type);
    static void Like(Action<bool, string> Check)
    {
        var look = new List<ItemFacts>(); foreach (var (prefab, stacks) in LookStock.Entries()) for (int i = 0; i < stacks; i++) look.Add(It(prefab, Types.TryGetValue(prefab, out var t) ? t : "Material"));
        // The look's back wall, by the kinds it names and by like ones: one of each.
        var wall = new[] { ("HelmetHat1", "Helmet"), ("HelmetPointyHat", "Helmet"), ("HelmetStrawHat", "Helmet"), ("ArmorSilentThornHelmet_DO", "Helmet"), ("Fish1", "Fish"), ("Fish4_cave", "Fish"), ("Fish7", "Fish"), ("Item_Sushi_Cod_RtD", "Consumable"), ("Item_Sushi_Squid_RtD", "Consumable"), ("Item_Sushi_Tuna_RtD", "Consumable"), ("Item_Sushi_Urchin_RtD", "Consumable"),
            ("IoV_StoryMap4", "Material"), ("MapFragment", "Material"), ("Book_X", "Material"), ("PT_HallsKey1", "Material"), ("PT_HallsKey2", "Material"), ("CryptKey", "Material"), ("DvergrKey", "Material"), ("Mug", "Material"), ("Horn", "Material"), ("SacrificialBlood", "Material"), ("InfusedBloodbag", "Material"), ("MWL_skillBook_Run_bookTier1", "Material"), ("MWL_skillBook_Swim_bookTier2", "Material") };
        foreach (var (p, t) in wall) Types[p] = t;
        int nowAll = 0, wasAll = 0;
        foreach (var (name, items) in new[] { ("look stock (LookStock)", look), ("back wall", wall.Select(x => It(x.Item1, x.Item2)).ToList()), ("real stock", LiveStock.Items().ToList()) })
        {
            var idx = R13Tests.Index(items); var k = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, null, 1, out var g), idx, R13Tests.SizeOf, false); if (name == "back wall") foreach (var x in k) x.Cabinet = null;
            var p = SectionPacker.PackWallsFirst(g, k, 1, UnitTests.Sizes[2].top); var c = Count(p); System.Console.WriteLine($"  LIKE {name}: {p.Units.Where(u => u.SpecId == SectionCatalogue.Generic).Sum(u => u.Cells.Count)} places on plain shelves, {c.pairs} pairs of neighbours, of different sorts {c.was} -> {c.unlike}");
            if (name == "back wall") { Check(c.unlike < c.was, $"RULE like: the look's back wall, 24 kinds of one each: neighbours of different sorts {c.was} before, {c.unlike} now"); var order = p.Units.Where(u => u.SpecId == SectionCatalogue.Generic).SelectMany(u => u.Cells.Select(x => (u, cell: x.Cell, x))).ToList() is var cs ? GoodsSort.Along(cs.Select(x => (x.u, x.cell)).ToList(), UnitTypes.Get(UnitTypes.Shelf).CellsPerLevel).Select(y => cs.First(z => z.u == y.u && z.cell == y.cell).x).Select(x => GoodsSort.Of(Types[x.Prefab], x.SectionId, x.Prefab)).ToList() : null; var runs = order.Where((x, i) => i == 0 || order[i - 1] != x).ToList(); Check(runs.Distinct().Count() == runs.Count && runs.Select(GoodsSort.Rank).SequenceEqual(runs.Select(GoodsSort.Rank).OrderBy(x => x)), $"RULE like: each sort stands in one stretch, in the fixed order ({string.Join(", ", runs)})"); }
            else Check(c.unlike <= c.was, $"RULE like: {name}: no more unlike neighbours than before ({c.was}, {c.unlike})");
        }
        // A room of 160 kinds that have no cabinet of their own (the other mod's goods as a crowded building leaves them to the plain shelves).
        var pool = LiveStock.Items().GroupBy(x => x.Prefab).Select(x => x.First()).ToList(); var rng = new Random(160); int pairs = 0;
        for (int t = 0; t < 20; t++)
        {
            var some = pool.OrderBy(_ => rng.Next()).Take(160).ToList(); var k = R13Tests.KindsOf(some, null, 1, out var g); foreach (var x in k) x.Cabinet = null; var c = Count(SectionPacker.PackWallsFirst(g, k, 1, UnitTests.Sizes[2].top)); nowAll += c.unlike; wasAll += c.was; pairs += c.pairs;
        }
        System.Console.WriteLine($"  LIKE 20 rooms of 160 kinds without a cabinet: {pairs} pairs, of different sorts {wasAll} -> {nowAll}"); Check(nowAll < wasAll * 0.4f && wasAll > 1000, $"RULE like: rooms of 160 kinds: neighbours of different sorts {wasAll} before, {nowAll} now ({pairs} pairs)");
        // The same goods in any order give the same shelves; a cabinet's own goods stay by name.
        PackKind K(string p, string type, string cab = null) => new PackKind { Key = p, Prefab = p, SectionId = "materials", Type = type, Cabinet = cab, Stacks = 1, Fullness = 1f };
        var gr = SectionGrid.Build(ShelfLayout.Runs(UnitTests.Sizes[2].s, UnitTests.Sizes[2].w, UnitTests.Sizes[2].h, UnitTests.Sizes[2].d), UnitTests.Sizes[2].w, UnitTests.Sizes[2].h); var ks = new List<PackKind> { K("ZHat", "Helmet"), K("AFish", "Fish"), K("AHat", "Helmet"), K("BKey", "Material"), K("ZFish", "Fish"), K("AKey", "Material") };
        string Row(List<PackKind> x) => string.Join(" ", SectionPacker.PackWallsFirst(gr, x, 1, 999).Units.SelectMany(u => u.Cells.Select(c => (u, c))).OrderBy(x => x.u.Row).ThenBy(x => x.c.Cell / 2).ThenBy(x => x.u.Col).ThenBy(x => x.c.Cell % 2).Select(x => x.c.Key)); var tubs = ks.Select(k => K(k.Key, k.Type, CabinetFamilies.TubShelf)).ToList(); ks.Reverse(); string a = Row(ks); ks.Reverse();
        Check(a == Row(ks) && a == "AHat ZHat AKey BKey AFish ZFish" && string.Join(" ", SectionPacker.PackWallsFirst(gr, tubs, 1, 999).Units.SelectMany(u => u.Cells).Select(c => c.Key)) == "AFish AHat AKey BKey ZFish ZHat", $"RULE like: hats, keys, fish, by name inside a sort, whatever order they came in; in a cabinet by name as before ({a})");
        Check(GoodsSort.Of("Material", "modded", "PT_HallsKey1") == "keys and tokens" && GoodsSort.Of("Material", "materials", "MonkeyTail") == "other" && GoodsSort.Of("Consumable", "other", "Item_Sushi_Cod_RtD") == "prepared food" && GoodsSort.Of("Material", "materials", "PT_EnchantScroll") == "papers and books" && GoodsSort.Of("Trophy", "x", "TrophyFish") == "trophies" && GoodsSort.Rank("no such") == GoodsSort.Order.Length, "RULE like: the item type first, then the section, then whole words of the name (a monkey is no key)");
    }

    // A hat set down on a board lies on its brim, however its maker left it.
    static void Level(Action<bool, string> Check)
    {
        // A hat: a brim (a ring at y 0) and a crown; tipped by `deg` about an axis in the ground.
        List<float> Hat(double deg, double about) { var L = new List<float>(); double c = Math.Cos(deg * Math.PI / 180), s = Math.Sin(deg * Math.PI / 180), ca = Math.Cos(about), sa = Math.Sin(about); foreach (var (r, y) in new[] { (0.20, 0.0), (0.12, 0.02), (0.10, 0.12), (0.03, 0.15) }) for (int i = 0; i < 24; i++) { double t = i * Math.PI / 12, X = r * Math.Cos(t), Z = r * Math.Sin(t), u = X * ca + Z * sa, v = -X * sa + Z * ca, y1 = y * c - v * s, v1 = y * s + v * c; L.Add((float)(u * ca - v1 * sa)); L.Add((float)y1); L.Add((float)(u * sa + v1 * ca)); } return L; }
        string bad = null; int n = 0; float worst = 0f;
        foreach (double deg in new[] { 5.0, 15, 25, 40 }) for (int k = 0; k < 8; k++)
        {
            var p = Hat(deg, k * Math.PI / 4 + 0.2); var t = StandTop.Level(p); n++; if (t == null) { bad ??= $"tipped {deg}: left so"; continue; }
            float lo = 9f, brim = -9f; for (int i = 0; i < p.Count / 3; i++) lo = Math.Min(lo, t[3] * p[3 * i] + t[4] * p[3 * i + 1] + t[5] * p[3 * i + 2]); for (int i = 0; i < 24; i++) brim = Math.Max(brim, t[3] * p[3 * i] + t[4] * p[3 * i + 1] + t[5] * p[3 * i + 2]); worst = Math.Max(worst, brim - lo);
            float det = t[0] * (t[4] * t[8] - t[5] * t[7]) - t[1] * (t[3] * t[8] - t[5] * t[6]) + t[2] * (t[3] * t[7] - t[4] * t[6]); if (brim - lo > 0.008f || Math.Abs(det - 1f) > 1e-3f) bad ??= $"tipped {deg}: the brim's far side {(brim - lo) * 1000:F0} mm up, det {det:F3}";
        }
        Check(bad == null, $"RULE headgear: a hat tipped by up to 40 degrees is set down on its brim ({n} hats, the far side at most {worst * 1000:F0} mm up; {bad ?? "ok"})");
        Check(StandTop.Level(Hat(0, 0)) == null && StandTop.Level(null) == null && StandTop.Level(new List<float> { 0f, 0f, 0f }) == null, "RULE headgear: one that lies already, or whose points are not known, is left");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs")); Check(pres.Contains("(look.ItemType == \"Helmet\" ? ItemLook.GetSet(c.Prefab) : null) ?? ItemLook.GetWorn(c.Prefab)"), "glue: headgear on a plain shelf is drawn by that look, on its stand as worn");
    }

    // The lowest arms of a long rack are to be seen.
    static void LongRacks(Action<bool, string> Check)
    {
        var spec = SectionCatalogue.Get(WornUnits.LongRack); var g = SectionGrid.Build(ShelfLayout.Runs(UnitTests.Sizes[2].s, UnitTests.Sizes[2].w, UnitTests.Sizes[2].h, UnitTests.Sizes[2].d), UnitTests.Sizes[2].w, UnitTests.Sizes[2].h); var r = SectionCatalogue.UnitRun(spec, g.Runs[0], g.At(0, 0, 0));
        var arms = UnitTypes.BayParts(UnitTypes.Get(WornUnits.LongRack), r, 0, Layout.StyleOf(Size.Warehouse)).Where(q => q.Fit == Fit.Panel).OrderBy(q => q.Cy).ToList(); float floor = g.Runs[0].BaseY;
        Check(arms.Count == 2 && arms[0].Cy - arms[0].Sy / 2f > floor + 0.05f && Math.Abs(arms[0].Cy + arms[0].Sy / 2f - ShelfLayout.LevelY(r, 0)) < 1e-4f && ShelfLayout.LevelY(r, 1) + r.SlotH < floor + 1f && spec.SlotH >= WornUnits.LongH, $"RULE long rack: the lowest arms stand {(arms[0].Cy - arms[0].Sy / 2f - floor) * 100:F0} cm over the floor, the goods on them (in 0.9.29 they lay inside the floor)");
    }

    // What a shown copy leaves out: by what a part is, not by its name.
    static LookParts.Seen Part(float[] lo, float[] hi, string shader = "Standard", string fault = null, bool blended = false, bool glows = false)
        => new LookParts.Seen { Lo = lo, Hi = hi, Own = Enumerable.Range(0, 3).Select(i => hi[i] - lo[i]).ToArray(), Shader = shader, Fault = fault, Blended = blended, Glows = glows };
    static void Sheets(Action<bool, string> Check)
    {
        string Ask(out string kept, params LookParts.Seen[] p) { var k = p.Select(_ => true).ToArray(); var why = LookParts.Drop(p, k, out _); kept = string.Concat(k.Select(x => x ? "+" : "-")); return why; }
        var vial = Part(new[] { -0.08f, 0f, -0.08f }, new[] { 0.08f, 0.25f, 0.08f }); float[] a = { -0.2f, 0.01f, -0.2f }, b = { 0.2f, 0.012f, 0.2f };
        string Kept(params LookParts.Seen[] p) { var why = Ask(out var k, p); return why == null ? k : "crate: " + why; }
        Check(Kept(vial, Part(a, b, "Custom/LitParticles")) == "+-" && Kept(vial, Part(a, b, "Particles/Standard Unlit")) == "+-" && Kept(vial, Part(a, b, "Legacy Shaders/Particles/Alpha Blended")) == "+-", "RULE sheets: a flat part drawn with a particle shader is left out, the thing itself stays");
        Check(Kept(vial, Part(a, b, "Standard", null, true)) == "+-" && Kept(vial, Part(a, b, "Standard", null, false, true)) == "+-", "RULE sheets: a flat part under the thing, as broad as it, blended or glowing, is a glow on the ground and left out");
        Check(Kept(vial, Part(a, b)) == "++" && Kept(Part(a, b)) == "+" && Kept(Part(a, b, "Standard", null, true, true)) == "+" && Kept(vial, Part(new[] { -0.2f, 0.2f, -0.2f }, new[] { 0.2f, 0.202f, 0.2f }, "Standard", null, true)) == "++", "RULE sheets: a solid plate under it, a map by itself (blended or not) and a flat part at its top stay");
        Check(Kept(vial, Part(a, new[] { 0.2f, 0.2f, 0.2f }, "Custom/LitParticles")) == "++", "RULE sheets: a part that is not flat stays, whatever its shader (a staff's flame, a potion)");
        Check(Kept(vial, Part(new[] { 0f, 0f, 0f }, new[] { 0.02f, 0.02f, 0.02f }, null, "no material")) == "+-", "RULE sheets: a small part that would be drawn magenta is left out");
        Check(Kept(Part(a, b, "Custom/LitParticles")) == "crate: a flat effect sheet and nothing else" && Kept(Part(new[] { 0f, 0f, 0f }, new[] { 1f, 0.1f, 0.2f }, null, "no shader"), vial) == "crate: no shader" && Kept(Part(a, b, "X", "no shader")) == "crate: no shader", "RULE sheets: nothing left, or the largest solid part not drawable: a closed crate with its picture");
        Check(!LookParts.EffectShader("Custom/Creature") && !LookParts.EffectShader("Standard") && !LookParts.EffectShader("Custom/Blob") && !LookParts.EffectShader("Custom/Vegetation") && !LookParts.EffectShader(null), "RULE sheets: the shaders things are drawn with are no effect shaders");
        string look = System.IO.File.ReadAllText(R4Tests.Src("Display/ItemLook.cs")); int at = look.IndexOf("LookParts.Drop(seen, keep, out int faulty)");
        Check(at > look.IndexOf("var keep = LookParts.Keep(chains, true);") && at < look.IndexOf("if (!keep[ci]) { look.Stripped.Add(") && look.Contains("mt.renderQueue >= 3000"), "glue: every look (on the ground, worn, hung) asks this before a part is measured or drawn");
    }

    // A thing set down beside another whose side it overlaps is not on it.
    static void Carried(Action<bool, string> Check)
    {
        RestItem I(float cx, float cz, float bottom, float s, float h) => new RestItem { Cx = cx, Cz = cz, Bottom = bottom, Sx = s, Sy = h, Sz = s };
        var y = Rest.Down(new[] { I(0f, 0f, 0f, 0.10f, 0.08f), I(0.07f, 0f, 0f, 0.10f, 0.08f) }, 0f); Check(y[1] == 0f, $"RULE rest: a third over its neighbour's side it still lies on the board ({y[1]:F2} m up)");
        var z = Rest.Down(new[] { I(-0.05f, 0f, 0f, 0.09f, 0.08f), I(0.05f, 0f, 0f, 0.09f, 0.08f), I(0f, 0f, 0.1f, 0.10f, 0.08f) }, 0f); Check(Math.Abs(z[2] - 0.08f) < 1e-5f, "RULE rest: between two that both carry it, it lies on both");
    }
}
