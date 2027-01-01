// Round 27 : shot on the stump's real top, a sort after goods leave, no doors over bare stone, arms under a long thing on a wall.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static partial class R27Tests
{
    public static void Run(Action<bool, string> Check) { Tops(Check); Leaving(Check); Fronts(Check); Arms(Check); }

    // THE LOG ITSELF, read from the game's own model of wood_pole_log: its top is eight-sided, its corners 0.829 of the half width of the box it is fitted by (its belly is wider than its ends),
    // so its flats lie 0.72 of it from the middle. Round 26's test took the top for a SQUARE as wide as the box: a third piece had its middle on the rim and passed.
    static readonly (float x, float z)[] Rim = { (-0.491f, -0.603f), (0f, -0.829f), (0.491f, -0.603f), (0.829f, 0f), (0.491f, 0.603f), (0f, 0.829f), (-0.491f, 0.603f), (-0.829f, 0f) };
    // How far a point lies inside the top of a log `d` across (below 0: past the rim).
    static float In(float x, float z, float d)
    {
        float least = 9f; for (int i = 0; i < 8; i++) { var (ax, az) = Rim[i]; var (bx, bz) = Rim[(i + 1) % 8]; ax *= d / 2f; az *= d / 2f; bx *= d / 2f; bz *= d / 2f; float ex = bx - ax, ez = bz - az, l = (float)Math.Sqrt(ex * ex + ez * ez); least = Math.Min(least, (ex * (z - az) - ez * (x - ax)) / l); }
        return least;
    }
    // How high the log's top is at a point of it: a low cone, its rim ring at z 1.027 of 1.109 (half the log's length), both ends alike.
    static float Height(float x, float z, StandAt st) { float k = 1f; for (int i = 0; i < 8; i++) { var (ax, az) = Rim[i]; var (bx, bz) = Rim[(i + 1) % 8]; float d = st.D / 2f, nx = (bz - az) * d, nz = (ax - bx) * d, at = nx * ax * d + nz * az * d; k = Math.Min(k, 1f - (nx * x + nz * z) / at); } return st.H * (1f - (1.1075f - 1.027f) / 2.218f * (1f - k)); }
    // Sizes from a client's size log and the models: cannonball, charge, bait (four fangs), pellet, mushroom, flour.
    static readonly (string name, float x, float y, float z)[] Kinds = { ("cannonball", 0.311f, 0.311f, 0.311f), ("charge", 0.283f, 0.374f, 0.282f), ("bait", 0.514f, 0.268f, 0.599f), ("pellet", 0.077f, 0.072f, 0.078f), ("mushroom", 0.357f, 0.368f, 0.33f), ("flour", 0.386f, 0.695f, 0.627f) };
    static void Tops(Action<bool, string> Check)
    {
        string past = null, rim = null, air = null; int copies = 0, stands = 0; var shown = new SortedDictionary<string, int[]>();
        foreach (var id in new[] { CabinetFamilies.TubShelf, CabinetFamilies.QuiverShelf, StoreUnits.Apothecary, StoreUnits.Cooper, StoreUnits.Pantry, StoreUnits.Fletcher })
        {
            var type = UnitTypes.Get(id); var spec = SectionCatalogue.All.First(s => s.Draw == id); bool fam = FamilyShelf.IsFamily(type.Arrange); var count = shown[id] = new int[8];
            foreach (float yaw in new[] { 0f, 90f }) foreach (var k in Kinds) for (int cell = 0; cell < 12; cell++)
            {
                bool ax = CabinetArrange.RunAlongX(yaw); float f = fam ? ShelfLayout.FillBox : 1f, len = 1f / type.CellsPerLevel * f, sy = spec.SlotH * type.CellFillH * f, sx = ax ? len : 0.6f * f, sz = ax ? 0.6f * f : len; uint seed = ScrollRack.Seed(k.name, cell, 3);
                if (!(fam ? FamilyShelf.StandIn(type.Arrange, sx, sy, sz, yaw, seed, out var st) : StoreUnits.StandIn(id, "BarleyFlour", sx, sy, sz, yaw, seed, out st))) continue; stands++;
                var q = fam ? FamilyShelf.Copies(type.Arrange, 3, sx, sy, sz, yaw, seed) : StoreUnits.Copies(id, "BarleyFlour", 3, sx, sy, sz, yaw, seed);
                var pose = q.Select(b => ShownOrient.AtPlace(k.x, k.y, k.z, b.Sx, b.Sy, b.Sz, yaw + b.Yaw, id + " cell", true)).ToList();
                // The round of each copy: its footprint is an ellipse in its box (a ball, a heap of fangs, a cap).
                float r = pose.Max(p => (k.name == "flour" ? (float)Math.Sqrt(k.x * k.x + k.z * k.z) : Math.Max(k.x, k.z)) * p.Scale) / 2f; var on = StandTop.On(q.Count, r, st, seed); count[on.Count]++;
                foreach (var (a, c) in on) { copies++; float d = In(a, c, st.D); if (d < 0f) past ??= $"{id} {k.name}: its middle {-d * 1000:F0} mm past the rim"; if (d < r - 5e-4f) rim ??= $"{id} {k.name}, {on.Count} shown: {(r - d) * 1000:F0} mm of it past the rim"; float y = Height(a, c, st) - (st.H - StandTop.Fall(st, a, c)); if (Math.Abs(y) > 0.004f) air ??= $"{id} {k.name}: {y * 1000:F0} mm"; for (int j = 0; j < on.Count; j++) if ((on[j].a, on[j].c) != (a, c) && Math.Sqrt((on[j].a - a) * (on[j].a - a) + (on[j].c - c) * (on[j].c - c)) < 2f * r - 1e-4f) rim ??= $"{id} {k.name}: one in another"; }
            }
        }
        foreach (var s in shown) System.Console.WriteLine($"  TOPS {s.Key}: of three asked, shown 1 / 2 / 3: {s.Value[1]} / {s.Value[2]} / {s.Value[3]}");
        Check(copies > 500 && past == null, $"RULE tops: on the log's own eight-sided top every thing has its middle on it ({copies} copies on {stands} stands; {past ?? "ok"})");
        Check(rim == null, $"RULE tops: and no part of it is past the rim nor in another ({rim ?? "ok"})");
        Check(air == null, $"RULE tops: its foot is on the top where it stands, not at the height of the top's middle ({air ?? "within 4 mm"})");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs")); int at = pres.IndexOf("static int OnStand("); string body = pres.Substring(at, pres.IndexOf("// A small closed crate on the place", at) - at);
        Check(body.Contains("foreach (Transform part in cell) Still(part);") && body.Contains("var on = StandTop.On(boxes.Count, round, st, seed);") && body.Contains("top = crown - StandTop.Fall(st, on[k].a, on[k].c);") && !body.Contains("StandTop.Places("), "glue: the presenter asks for these places, and the log under them is drawn standing still");
    }

    // AS IN THE LOOK: building V with its 133 stacks, 20 weapons taken out one by one, then the re-sort timer's own question at the end of the interval.
    static List<ItemFacts> Out(List<ItemFacts> all, int n, int from) { var arms = all.Where(x => WornUnits.ClassOf(x.Type, null, x.Prefab) == WornClass.Weapon).Skip(from).Take(n).ToList(); return all.Where(x => !arms.Contains(x)).ToList(); }
    static SectionPlan V(CabinetMap map) { SectionPlan p = null; foreach (var (goods, sorted) in R26Tests.V()) p = p == null || sorted ? R24Tests.Sorted(goods, p, map) : R24Tests.Patched(goods, p, map); return p; }
    static int Outer(SectionPlan p) => p.Units.Count(u => u.Cells.Count > 0 && p.Grid.Runs[u.Run].Outside);
    static bool Asks(SectionPlan p) { var c = new ResortClock(); c.Done(10, 1); bool early = c.Sort(200, 5, 2, p); return !early && c.Sort(310, 5, 2, p); }
    static void Leaving(Action<bool, string> Check)
    {
        var all = R26Tests.V().Last().goods;
        // First as the deposits built it up, then as a player finds it who has just joined (the look's own case: no plan before, packed from the goods alone).
        foreach (var (name, map, joined) in new[] { ("ours, as it grew", (CabinetMap)null, false), ("lists, as it grew", R12Tests.Lists(), false), ("ours, after a join", null, true), ("lists, after a join", R12Tests.Lists(), true) })
        {
            var full = joined ? R24Tests.Sorted(all, null, map) : V(map); var left = Out(all, 20, 0); var p = full;
            for (int n = 1; n <= 20; n++) p = R24Tests.Patched(Out(all, n, 0), p, map);
            int empty = p.Units.Count(u => u.SpecId != SectionCatalogue.Generic && u.Cells.Count == 0), was = Outer(p); bool asks = Asks(p); var q = asks ? R24Tests.Sorted(left, p, map) : p;
            System.Console.WriteLine($"  WHY {name}: waiting {p.Waiting}, scattered {ResortClock.Scattered(p)}, needless outside {SectionPacker.OutNeedless(p)}, middle {p.Middle} {p.SectionsUsed(true)}, free inside {SectionPacker.FreeInside(p)}; outside: {string.Join(" ", p.Units.Where(u => u.Cells.Count > 0 && p.Grid.Runs[u.Run].Outside).Select(u => u.SpecId))}");
            System.Console.WriteLine($"  LEAVING V ({name}): {all.Count} stacks, {left.Count} left, {empty} racks empty; the timer {(asks ? "sorts" : "does NOT sort")}; cabinets outside {was} -> {Outer(q)}, racks empty {q.Units.Count(u => u.SpecId != SectionCatalogue.Generic && u.Cells.Count == 0)}");
            Check(all.Count - left.Count == 20 && asks, $"RULE leaving: 20 weapons taken out of V: the next slot of the timer sorts ({name}: {asks})");
            Check(Outer(q) < was || was == 0, $"RULE leaving: and what stood outside comes in ({name}: {was} -> {Outer(q)})");
            Check(!Asks(q) || SectionPacker.OutNeedless(q), $"RULE leaving: sorted, it asks for no further sort ({name})");
        }
        // Each rack half empty: fewer would do. And what a sort has just set up is never too much, in rooms of 20 to 160 kinds, sparse and full.
        var pool = LiveStock.Items().GroupBy(x => x.Prefab).Select(x => x.First()).ToList(); var rng = new Random(27); int plans = 0, spare = 0, half = 0, halves = 0, after = 0;
        foreach (int size in new[] { 20, 60, 100, 160 }) for (int t = 0; t < 12; t++)
        {
            var some = pool.OrderBy(_ => rng.Next()).Take(size).ToList(); var p = R24Tests.Sorted(some, null); plans++; if (ResortClock.Spare(p)) spare++;
            var two = p.Units.Where(u => u.SpecId != SectionCatalogue.Generic && !u.Strip && u.Cells.Count > 1).ToList(); var go = new HashSet<string>(two.SelectMany(u => u.Cells.Take(u.Cells.Count / 2)).Select(c => c.Prefab)); var rest = some.Where(x => !go.Contains(x.Prefab)).ToList();
            var h = R24Tests.Patched(rest, p); if (two.GroupBy(u => u.SpecId).Any(g => g.Count() > 2)) { halves++; if (Asks(h)) half++; } var q = R24Tests.Sorted(rest, h); if (ResortClock.Spare(q)) after++;
        }
        System.Console.WriteLine($"  LEAVING rooms: {plans} first plans, {spare} with a rack too many; racks half emptied: {half} of {halves} rooms ask; {after} ask again after that sort");
        Check(spare == 0 && after == 0, $"RULE leaving: what was just sorted never asks for a sort for its racks ({spare}, {after} of {plans})");
        Check(halves > 20 && half == halves, $"RULE leaving: every rack half emptied: a sort, though no rack is empty ({half} of {halves})");
        // One stack out of many changes no rack: no sort for it.
        var bars = Enumerable.Range(0, 6).Select(i => new PackKind { Key = "Bar" + i, Prefab = "Bar" + i, SectionId = "x", Cabinet = CabinetFamilies.BarPile, Stacks = 2, Fullness = 1f }).ToList(); var gr = SectionGrid.Build(ShelfLayout.Runs(Size.Warehouse, 10, 6, 12), 10, 6); var b0 = SectionPacker.PackWallsFirst(gr, bars, 1, 2400); bars[0].Stacks = 1;
        Check(!Asks(RestructureRule.Patch(b0, bars, 1, 2400)), "RULE leaving: one stack taken that leaves every rack needed: no sort");
    }

    // Every place of a cabinet inside: goods with their own back or the cabinet's, a closed front, or an open bay with a back. Never the bare wall; a front never on a rack that was emptied, and
    // never over an open bay.
    static (string bad, int fronts, int emptied, int wide) Walls(SectionPlan p)
    {
        string bad = null; int fronts = 0, emptied = 0, wide = 0; var st = Layout.StyleOf(Size.Warehouse);
        foreach (var cab in CabinetRuns.Of(p).Where(c => !p.Grid.Runs[c.Run].Outside))
        {
            var r = p.Grid.Runs[cab.Run]; var parts = CabinetRuns.Parts(cab, p.Grid, st); float back = r.AlongZ ? (r.FaceX > 0 ? r.X0 : r.X1) : (r.FaceZ > 0 ? r.Z0 : r.Z1), sign = r.AlongZ ? r.FaceX : r.FaceZ;
            float A(PartBox q) => r.AlongZ ? r.Z1 - q.Cz : q.Cx - r.X0; float SA(PartBox q) => r.AlongZ ? q.Sz : q.Sx; float C(PartBox q) => ((r.AlongZ ? q.Cx : q.Cz) - back) * sign; float SC(PartBox q) => r.AlongZ ? q.Sx : q.Sz;
            for (int c = cab.Col; c < cab.Col + cab.Wide; c++)
            {
                bool open = false;
                for (int row = 0; row < cab.Rows; row++)
                {
                    float y = r.BaseY + row + 0.5f, a = c + 0.37f; bool At(PartBox q) => Math.Abs(A(q) - a) < SA(q) / 2f && Math.Abs(q.Cy - y) < q.Sy / 2f && SC(q) < 0.06f;
                    var u = p.CoverOf(cab.Run, c, row); bool goods = u != null && u.Cells.Count > 0, front = parts.Any(q => CabinetRuns.IsFront(q) && At(q)), board = parts.Any(q => !CabinetRuns.IsFront(q) && At(q) && C(q) < 0.1f); string at = $"{r.Name} metre {c} row {row}";
                    if (front) fronts++; bool left = u != null && !goods && u.SpecId != SectionCatalogue.Generic; if (left) { emptied++; if (u.Col < cab.Col || u.Col + u.Wide > cab.Col + cab.Wide) wide++; }
                    if (!goods && !front && !board) bad ??= at + ": the bare wall"; if (front && left) bad ??= at + ": a front on an emptied rack"; if (front && open) bad ??= at + ": a front over an open bay"; if (!goods && !front) open = true;
                }
            }
        }
        return (bad, fronts, emptied, wide);
    }
    static void Fronts(Action<bool, string> Check)
    {
        var all = R26Tests.V().Last().goods; string bad = null, sorted = null; int fronts = 0, emptied = 0, wide = 0, before = 0, after = 0;
        foreach (var full in new[] { R24Tests.Sorted(all, null), V(null) }) for (int from = 0; from < 20; from += 4)
        {
            var s = Walls(full); before += s.fronts; sorted ??= s.bad;
            var p = R24Tests.Patched(Out(all, 20, from), full); var w = Walls(p); if (w.bad != null) bad ??= $"weapons {from} to {from + 20} out: {w.bad}"; fronts += w.fronts; emptied += w.emptied; wide += w.wide;
            var t = Walls(R24Tests.Sorted(Out(all, 20, from), p)); after += t.fronts; sorted ??= t.bad; if (t.emptied > 0) sorted ??= "an emptied rack is left";
        }
        System.Console.WriteLine($"  FRONTS V, 10 times 20 weapons out: {emptied} places of emptied racks, {wide} of racks that lie over two cabinets; closed fronts {before} before, {fronts} while they are out, {after} after the sort");
        Check(emptied > 20 && wide > 0 && bad == null, $"RULE fronts: weapons out of V: no bare wall in a cabinet, no closed front on an emptied rack or over an open bay ({bad ?? "ok"})");
        Check(sorted == null, $"RULE fronts: the same before they went and after the sort ({sorted ?? "ok"})");
        // Every last thing out: no cabinet, so no front.
        Check(CabinetRuns.Of(R24Tests.Patched(new List<ItemFacts>(), R24Tests.Sorted(all, null))).Count == 0, "RULE fronts: a wall without goods has no cabinet and no front");
    }

    // A long thing flat on a long wall lies on two arms under its shaft.
    static void Arms(Action<bool, string> Check)
    {
        string bad = null; int n = 0;
        foreach (var (id, x, y, z, grip) in new[] { (WornUnits.LongWall, 0.62f, 0.12f, 2.4f, new[] { 0.20f, 0f, -0.3f }), (WornUnits.LongWall, 2.5f, 0.10f, 0.7f, new[] { 0.4f, 0f, 0.25f }), (WornUnits.LongWall4, 0.5f, 0.1f, 3.4f, (float[])null), (WornUnits.GreatWall, 1.3f, 0.2f, 2.6f, new[] { -0.4f, 0f, 0f }) })
            foreach (float yaw in new[] { 0f, 180f, 90f, -90f })
            {
                float len = id == WornUnits.LongWall4 ? 4f : 3f, h = id == WornUnits.GreatWall ? 1.95f : 0.95f; bool ax = CabinetArrange.RunAlongX(yaw);
                foreach (var q in WornUnits.Copies(id, 2, x, y, z, ax ? len : 0.6f, h, ax ? 0.6f : len, yaw, 5))
                {
                    var pose = ShownOrient.FitAlongWall(x, y, z, 99f, 99f, 99f, 0f); var g = grip == null ? ((float, float, float)?)null : ShownOrient.Posed(pose, grip[0], grip[1], grip[2]);
                    float L = ax ? q.Box.Sx : q.Box.Sz, D = ax ? q.Box.Sz : q.Box.Sx, foot = -h / 2f - q.Box.Cy; var arms = WornUnits.Arms(L, q.Box.Sy, D, g?.Item1, g?.Item2, 0f, foot); n++;
                    if (arms.Count != 2 || arms[0].Cx >= arms[1].Cx || arms.Any(b => Math.Abs(b.Cx) > L / 2f)) { bad ??= id + ": not two arms under it"; continue; }
                    float want = g == null ? -q.Box.Sy / 2f : Math.Max(-q.Box.Sy / 2f, g.Value.Item2 - WornUnits.Shaft);
                    foreach (var b in arms) { float top = b.Cy + b.Sy / 2f; if (Math.Abs(top - want) > 1e-3f && Math.Abs(top - (foot + b.Sy)) > 1e-3f) bad ??= $"{id}: an arm {(want - top) * 100:F0} cm under the shaft"; if (b.Cy - b.Sy / 2f < foot - 1e-4f) bad ??= id + ": an arm in the floor"; if (b.Cz - b.Sz / 2f > -D / 2f + 1e-3f || b.Cz + b.Sz / 2f < D / 2f - 1e-3f) bad ??= id + ": an arm too short"; }
                }
            }
        Check(bad == null && n >= 16, $"RULE arms: a long thing flat on a long wall lies on two arms, under its shaft where the hand holds it, else under its lowest point; none in the floor ({n} things; {bad ?? "ok"})");
        var low = WornUnits.Arms(2.4f, 0.6f, 0.1f, null, null, 0f, -0.29f); Check(low.All(b => b.Cy - b.Sy / 2f >= -0.29f - 1e-4f && b.Cy + b.Sy / 2f <= -0.24f), $"RULE arms: a thing whose lowest point is a centimetre under the place's floor: the arms lie on the floor, not in it ({low[0].Cy - low[0].Sy / 2f + 0.29f:F3} m over it)");
        // The turn by hand (Unity: roll, then pitch, then yaw): pitch 90 takes z to -y and y to z; roll 90 takes x to y; yaw 90 takes z to x.
        bool Is((float x, float y, float z) a, float x, float y, float z) => Math.Abs(a.x - x) + Math.Abs(a.y - y) + Math.Abs(a.z - z) < 1e-4f;
        Check(Is(ShownOrient.Posed(new ShownPose { Pitch = 90f }, 1f, 2f, 3f), 1f, -3f, 2f) && Is(ShownOrient.Posed(new ShownPose { Roll = 90f }, 1f, 2f, 3f), -2f, 1f, 3f) && Is(ShownOrient.Posed(new ShownPose { Yaw = 90f }, 1f, 2f, 3f), 3f, 2f, -1f), "RULE arms: where the hand is once the thing is turned: pitch, roll and yaw as the game turns");
        var bow = WornUnits.Arms(2.4f, 0.6f, 0.1f, 0f, 0.2f, WornUnits.BowHold, -0.4f); Check(bow.Count == 2 && bow[1].Cx - bow[0].Cx < 0.3f, "RULE arms: a bow is held close beside its grip: its limbs bend away");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs")); Check(pres.Contains("if (WornUnits.IsLongWall(type.Id)) LongArms(at.transform, wl, q, p.Sy, p.Yaw, type.Id + \" cell\");"), "glue: every thing drawn on a long wall gets its arms");
    }
}
