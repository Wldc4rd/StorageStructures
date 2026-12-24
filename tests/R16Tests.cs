// Round 16: the faults of the round 15 game look. Stone that stands out of its wall, the casket's lid, small valuables, ember cubbies, hoods, the table.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class R16Tests
{
    static string Read(string f) => System.IO.File.ReadAllText(R4Tests.Src(f));
    // How far the stone was seen in front of the wall's plane, thirteen places of one picture (cm 11.7 11.2 7.8 7.9 10.9 7.5 9.8 5.3 7.2 6.8 8.3 12.0 6.6).
    const float Seen = 0.12f, SeenLeast = 0.053f;

    public static void Run(Action<bool, string> Check)
    {
        Stone(Check);
        Lid(Check);
        Valuables(Check);
        Ember(Check);
        Hoods(Check);
        Table(Check);
    }

    // Every corner of every piece, worked out here from the piece's own turns, stays over the table's top and above it.
    static void Table(Action<bool, string> Check)
    {
        string bad = null; int pieces = 0, lng = 0;
        foreach (var z in UnitTests.Sizes)
        {
            var t = HoldingSites.For(UnsortedMode.Table, z.s, z.w, z.h, z.d); var top = HoldingSites.Parts(t, Layout.StyleOf(z.s))[0];
            foreach (var items in new[] { LiveStock.Items(), R7Tests.Loose(), R12Tests.StorehouseStock() })
            {
                var pool = items.Select(f => f.Prefab).Distinct().OrderBy(p => p, StringComparer.Ordinal).ToList();
                for (int run = 0; run < 10; run++)
                {
                    var rng = new Random(run * 71 + 5); var ps = new List<(int, float, float, float, uint)>();
                    // A great bow and an atgeir among them each time (they wait on a rack where the table is too short for them).
                    var sizes = Enumerable.Range(0, 24).Select(k => R13Tests.SizeOf(pool[rng.Next(pool.Count)]).Value).Append((0.650f, 0.272f, 2.236f)).Append((0.270f, 0.102f, 1.72f)).ToList();
                    for (int k = 0; k < sizes.Count; k++) if (HoldingPile.Fits(t, sizes[k].Item1, sizes[k].Item2, sizes[k].Item3)) ps.Add((k, sizes[k].Item1, sizes[k].Item2, sizes[k].Item3, (uint)(k * 131 + run)));
                    foreach (var p in HoldingPile.Settle(t, ps))
                    {
                        pieces++; if (p.L > 1.6f) lng++; var q = HoldingPile.At(t, p); double y = q.yaw * Math.PI / 180, l = q.lean * Math.PI / 180;
                        for (int c = 0; c < 8; c++)
                        {
                            double u = ((c & 1) == 0 ? -0.5 : 0.5) * p.L, n = ((c & 2) == 0 ? -0.5 : 0.5) * p.T, v = ((c & 4) == 0 ? -0.5 : 0.5) * p.B, h = u * Math.Cos(l) - n * Math.Sin(l), up = u * Math.Sin(l) + n * Math.Cos(l);
                            double x = q.x + h * Math.Cos(y) + v * Math.Sin(y), zz = q.z - h * Math.Sin(y) + v * Math.Cos(y);
                            if (Math.Abs(x - top.Cx) > top.Sx / 2f || Math.Abs(zz - top.Cz) > top.Sz / 2f) bad ??= $"{z.s}: a piece {p.L:F2} m long past the edge by {Math.Max(Math.Abs(x - top.Cx) - top.Sx / 2f, Math.Abs(zz - top.Cz) - top.Sz / 2f):F2} m";
                            if (q.y + up < top.Cy + top.Sy / 2f - 0.004f) bad ??= $"{z.s}: a piece {top.Cy + top.Sy / 2f - q.y - up:F3} m into the top";
                        }
                    }
                }
            }
        }
        Check(bad == null && pieces > 500 && lng > 20, $"RULE table: everything lies inside the outline of the table's top and nothing goes through it ({pieces} pieces, {lng} longer than 1.6 m; {bad ?? "ok"})");
        var w = HoldingSites.For(UnsortedMode.Table, UnitTests.Sizes[2].s, UnitTests.Sizes[2].w, UnitTests.Sizes[2].h, UnitTests.Sizes[2].d); Check(HoldingPile.Fits(w, 0.650f, 0.272f, 2.236f) && !HoldingPile.Fits(w, 0.3f, 0.1f, 2.763f), "RULE table: the warehouse's holds a great bow whole; what is longer waits on a rack or shelf");
    }

    static void Hoods(Action<bool, string> Check)
    {
        string bad = null; int n = 0;
        foreach (float yaw in new[] { 0f, 90f, 180f, -90f }) foreach (var m in new (float x, float y, float z)[] { (0.303f, 0.373f, 0.393f), (0.355f, 0.116f, 0.367f), (0.515f, 0.304f, 0.498f), (0.506f, 0.137f, 0.160f) })
        {
            bool ax = yaw == 0f || yaw == 180f; float f = yaw == 0f || yaw == 90f ? 1f : -1f, len = m.x > 0.46f ? 1f : 0.5f; n++; string id = m.x > 0.46f ? WornUnits.HelmWide : WornUnits.HelmShelf;
            var q = WornUnits.Copies(id, 1, m.x, m.y, m.z, ax ? len : 0.5f, 0.58f, ax ? 0.5f : len, yaw, 3)[0].Box; float rim = q.Cy - q.Sy / 2f, mid = f * (ax ? q.Cz : q.Cx), dep = ax ? q.Sz : q.Sx;
            var inside = WornUnits.Stand(q, 0.58f, yaw).Where(p => p.Cy + p.Sy / 2f > rim + 1e-3f).ToList();
            if (inside.Count != 1) { bad ??= $"{inside.Count} parts inside the helmet"; continue; }
            var h = inside[0]; float c = f * (ax ? h.Cz : h.Cx), half = (ax ? h.Sz : h.Sx) / 2f;
            if (h.Name != RingBed.Felt) bad ??= "what stands in the opening is " + h.Name; if (c + half > mid - 0.02f) bad ??= "the head form reaches into the helmet's front half"; if (c - half < mid - dep / 2f) bad ??= "the head form shows behind the helmet"; if (h.Cy + h.Sy / 2f > q.Cy) bad ??= "higher than the helmet's middle";
        }
        Check(bad == null, $"RULE hoods: nothing pale stands in the opening: the head form is dark felt in the helmet's back half ({n} cases; {bad ?? "ok"})");
        Check(Read("Display/ShelfPresenter.cs").Contains("if (sp.Name == RingBed.Felt) made += FeltBed(cell.transform, new List<PartBox> { sp });"), "glue: the head form is drawn in the ring tray's felt");
    }

    static void EmberLines()
    {
        foreach (var (name, items) in new[] { ("real stock", LiveStock.Items()), ("Loose", R7Tests.Loose()), ("Storehouse stock", R12Tests.StorehouseStock()) }) foreach (int mps in new[] { 1, 4 })
        {
            var worn = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, null, mps, out var g), R13Tests.Index(items), R13Tests.SizeOf, true); var with = SectionPlanBuild.WornRoutes(R13Tests.KindsOf(items, null, mps, out _), R13Tests.Index(items), R13Tests.SizeOf, false);
            var p = SectionPlanBuild.Guarded(g, worn, with, null, mps, UnitTests.Sizes[2].top * mps, null); var u = p.OfSpec(StoreUnits.Ember).ToList(); var cells = u.SelectMany(x => x.Cells).ToList(); var c = R11Tests.SectionCountsOf(p, UnitTests.Sizes[2].s);
            System.Console.WriteLine($"  EMBER {name}, {mps} a slot: {worn.Count(k => k.Cabinet == StoreUnits.Ember)} kinds, {u.Count} cabinet(s), {cells.Count} of {u.Count * 12} cubbies filled, {cells.Sum(x => x.Models)} copies: {string.Join(" ", cells.GroupBy(x => x.Key).Select(q => q.Key + "=" + q.Count() + "x" + q.Max(x => x.Models)))}; whole building drawn {c.parts + c.cellParts + c.copies}");
        }
    }
    static void Ember(Action<bool, string> Check)
    {
        EmberLines();
        string bad = null; int n = 0;
        foreach (float yaw in new[] { 0f, 90f, 180f, -90f }) foreach (float dep in new[] { 0.5f, 0.6f }) foreach (int k in new[] { 1, 3, 4, 6, 8 }) for (uint s = 0; s < 12; s++)
        {
            bool ax = yaw == 0f || yaw == 180f; float f = yaw == 0f || yaw == 90f ? 1f : -1f, len = 1f / 3f, sy = 0.36f; n++;
            StoreUnits.PileIn(StoreUnits.Ember, ax ? len : dep, sy, ax ? dep : len, yaw, s, out var r, k); const float d = 0.12f;
            var L = Settle.Pile(k, d, d, d, ax ? r.W : r.D, ax ? r.D : r.W, 0f, r.High, s * 2654435761u + 7u);
            if (L.Count != k) bad ??= $"{L.Count} of {k} lie";
            float front = L.Max(q => f * (r.C + (ax ? q.Z : q.X))) + d / 2f, back = L.Min(q => f * (r.C + (ax ? q.Z : q.X))) - d / 2f;
            if (front > dep / 2f + 1e-3f) bad ??= "out of the cubby"; if (dep / 2f - front > 0.09f) bad ??= $"the nearest lies {dep / 2f - front:F2} m behind the edge"; if (back < dep / 2f - 0.33f) bad ??= "at the back of the cubby";
        }
        Check(bad == null, $"RULE ember: the goods lie at the front edge of their cubby, all of them, none out of it ({n} heaps; {bad ?? "ok"})");
        var t = UnitTypes.Get(StoreUnits.Ember); int C(long u) => UnitTypes.CopiesOf(t, 1, 2, 3, 1f, "SurtlingCore", u, false);
        Check(C(1) == 1 && C(2) == 2 && C(10) > 2 && C(60) > C(10) && C(300) == 8 && C(5000) == 8 && UnitTypes.MostCopies(t, "SurtlingCore") == 8, $"RULE ember: quantity reads: 1, 2, 10, 60, 300 of a kind are {C(1)}, {C(2)}, {C(10)}, {C(60)}, {C(300)} things");
    }

    static void Valuables(Action<bool, string> Check)
    {
        // Measured in games: the worn model where there is one, else the ground model; the ground model again for the heap.
        var size = new Dictionary<string, ((float x, float y, float z) worn, (float x, float y, float z) ground)>
        {
            ["TrinketBronzeStamina"] = ((0.228f, 0.021f, 0.324f), (0.359f, 0.021f, 0.394f)), ["TrinketBronzeHealth"] = ((0.155f, 0.025f, 0.120f), (0.155f, 0.025f, 0.120f)),
            ["ArmorInspirationTrinketBlackforest_DO"] = ((0.061f, 0.052f, 0.041f), (0.074f, 0.068f, 0.049f)), ["SilverNecklace"] = ((0.366f, 0.063f, 0.709f), (0.366f, 0.063f, 0.709f)), ["Coins"] = ((0.318f, 0.108f, 0.362f), (0.318f, 0.108f, 0.362f)),
        };
        float Longest((float x, float y, float z) b) => Math.Max(b.x, Math.Max(b.y, b.z));
        float Now(string p, string type, string place, (float x, float y, float z) b) => Longest(b) * RealSize.Scale(p, type, place, b.x, b.y, b.z);
        foreach (var (name, items) in new[] { ("real stock", LiveStock.Items()), ("Loose", R7Tests.Loose()), ("Storehouse stock", R12Tests.StorehouseStock()) })
        {
            var changed = new List<string>();
            foreach (var f in items.GroupBy(i => i.Prefab).Select(g => g.First()))
            {
                bool coin = f.Prefab.Contains("Coin"); if (!coin && (WornUnits.IsRing(f.Prefab) || !RealSize.IsKeepsake(f.Prefab, f.Type))) continue;
                if (!size.TryGetValue(f.Prefab, out var b)) { changed.Add($"{f.Prefab} (size never measured): at most {(coin ? RealSize.CoinPile : RealSize.HandLong) * 100f:F0} cm"); continue; }
                changed.Add($"{f.Prefab}: board or shelf {Math.Min(Longest(b.worn), f.Type == "Trinket" ? 9f : 0.28f) * 100f:F0} -> {Now(f.Prefab, f.Type, "shelf cell", b.worn) * 100f:F0} cm, unsorted heap {Longest(b.ground) * 100f:F0} -> {Now(f.Prefab, f.Type, null, b.ground) * 100f:F0} cm");
            }
            System.Console.WriteLine($"  VALUABLES {name}: {(changed.Count == 0 ? "none" : string.Join("; ", changed))}");
        }
        var places = new[] { "worntrinkets cell", "shelf cell", "casket cell", "trayshelf cell", null };
        var small = new[] { ("TrinketBronzeStamina", "Trinket"), ("SilverNecklace", "Material"), ("SomeMod_Pendant", "Utility"), ("AmuletOfX_DO", "Utility"), ("ArmorAshenExileTrinket_DO", "Trinket"), ("XY_LuckyCharm", "Utility") };
        Check(small.All(k => places.All(p => new[] { (0.228f, 0.021f, 0.324f), (0.366f, 0.063f, 0.709f), (0.2f, 0.2f, 0.2f) }.All(b => Now(k.Item1, k.Item2, p, b) <= 0.1801f))) && Now("ArmorBloodcallerTrinket_DO", "Trinket", null, (0.058f, 0.046f, 0.038f)) > 0.0579f,
            "RULE valuables: a pendant, necklace, amulet or trinket is a hand long at most wherever it lies; a smaller one keeps its size");
        var other = new[] { ("BeltStrength", "Utility"), ("ArmorDeathcallerTome_DO", "Trinket"), ("ArmorMinerBag_DO", "Utility"), ("Wishbone", "Utility"), ("SwordCharmed", "OneHandedWeapon"), ("PT_HallRoom_Charm", "Material"), ("TrophyDeer", "Trophy"), ("CharmingThing", "Material"), ("Charcoal", "Material") };
        Check(other.All(k => RealSize.Scale(k.Item1, k.Item2, "shelf cell", 0.5f, 0.3f, 0.5f) == 1f), "RULE valuables: belts, books, bags, weapons and words inside other words are left alone");
        Check(new[] { "shelf cell", "trayshelf cell", null }.All(p => Math.Abs(Now("Coins", "Material", p, (0.318f, 0.108f, 0.362f)) - 0.10f) < 1e-3f) && RealSize.Scale("Coins", "Material", "hoard cell", 0.318f, 0.108f, 0.362f) == 1f && SizeCap.Apply(1f, 1f, 1f, "hoard cell", true).x <= 0.1001f, "RULE coins: a handful, 10 cm, in the coffer, on a shelf and in the unsorted heap");
        string look = Read("Display/ItemLook.cs"), pres = Read("Display/ShelfPresenter.cs");
        Check(pres.Contains("var ws0 = wl.B.size * wl.MostScale(type.Id + \" cell\");") && pres.Contains("var lb = wl.B.size * wl.MostScale(null);") && look.Contains("var b = l.B.size * l.MostScale(null); return (b.x, b.y, b.z);"), "glue: the board, the plain shelf and the choice of the unit all go by the size as drawn");
        // On the trinket board a drawn pendant lies in its place, several side by side.
        var L = WornUnits.Copies(WornUnits.TrinketBoard, 4, 0.127f, 0.012f, 0.18f, 0.5f, 0.26f, 0.6f, 0f, 5); Check(L.Count == 4 && L.All(q => Math.Max(q.Box.Sx, q.Box.Sz) <= 0.181f), $"RULE valuables: four pendants are four pendants on the board ({L.Count})");
    }

    static void Lid(Action<bool, string> Check)
    {
        // Every part of a casket holds on to another, down to the posts; nothing above the trays hangs alone.
        string bad = null; var spec = SectionCatalogue.Get(StoreUnits.Casket); var z = UnitTests.Sizes[2]; var g = SectionGrid.Build(ShelfLayout.Runs(z.s, z.w, z.h, z.d), z.w, z.h);
        for (int run = 0; run < g.Runs.Count; run++) for (int row = 0; row < g.Rows(run); row++)
        {
            var u = new PlacedUnit { SpecId = spec.Id, Run = run, Col = 0, Row = row, Wide = 1, Tall = 1, Levels = spec.Levels, Pitch = spec.Pitch, SlotH = spec.SlotH, Base = g.Runs[run].BaseY + row + spec.Lift, Lift = spec.Lift };
            var rack = u.UnitRun(g); var L = UnitTypes.BayParts(UnitTypes.Get(StoreUnits.Casket), rack, 0, Layout.StyleOf(z.s)); float trays = StoreUnits.TopY(rack);
            const float e = 2e-3f; bool Touch(PartBox a, PartBox b) => Math.Abs(a.Cx - b.Cx) <= (a.Sx + b.Sx) / 2f + e && Math.Abs(a.Cy - b.Cy) <= (a.Sy + b.Sy) / 2f + e && Math.Abs(a.Cz - b.Cz) <= (a.Sz + b.Sz) / 2f + e;
            var held = new HashSet<int>(L.Select((p, i) => (p, i)).Where(x => x.p.Fit == Fit.Post).Select(x => x.i)); for (bool more = true; more;) { more = false; for (int i = 0; i < L.Count; i++) if (!held.Contains(i) && held.Any(j => Touch(L[i], L[j]))) { held.Add(i); more = true; } }
            if (held.Count != L.Count) bad ??= $"a part of the casket on {g.Runs[run].Name} row {row} hangs alone";
            foreach (var p in L.Where(p => p.Cy + p.Sy / 2f > trays + e)) if (p.Cy - p.Sy / 2f > trays - 0.2f) bad ??= $"a board begins {p.Cy - p.Sy / 2f - trays:F2} m over the trays with nothing under it";
        }
        Check(bad == null, $"RULE casket: back and lid are one board from the trays up; no plank stands loose above them ({bad ?? "ok"})");
    }

    static void Stone(Action<bool, string> Check)
    {
        foreach (var (s, w, h, d, _) in UnitTests.Sizes)
        {
            float lid = ShelfLayout.LevelY(ShelfLayout.Levels(w, h) - 1) + ShelfLayout.SlotH, inner = -d / 2f + Layout.Inset + Layout.WallT, outer = d / 2f - Layout.Inset;
            bool stone = Layout.StyleOf(s).Wall.StartsWith("stone"); string bad = null; int n = 0;
            foreach (var m in GableMounts.For(s, w, h, d, lid))
            {
                n++; var b = GableMounts.Board(m); float plane = m.Outside ? outer : inner, back = b.Cz - b.Sz / 2f - plane, nose = m.Cz + m.Sz / 2f - plane;
                if (stone && back < Seen + 0.02f) bad ??= $"a board begins {back:F3} m from the wall's plane";
                if (back > 0.16f || (!stone && Math.Abs(back) > 1e-3f)) bad ??= $"a board stands {back:F3} m off its wall";
                var c = GableMounts.Cleat(s, m);
                if (stone != (c != null)) { bad ??= "a block where there is no gap, or none where there is"; continue; }
                if (c is PartBox q && (q.Cz - q.Sz / 2f > plane || Math.Abs(q.Cz + q.Sz / 2f - (b.Cz - b.Sz / 2f)) > 1e-3f || q.Sx > b.Sx - 0.1f || q.Sy > b.Sy - 0.1f || q.Cx != b.Cx || q.Cy != b.Cy)) bad ??= "a board not carried by its block, or the block showing past it";
                var it = GableMounts.ItemBox(m); if (it.Cz - it.Sz / 2f < b.Cz + b.Sz / 2f - 1e-3f) bad ??= "a head's place inside its board";
                if (m.Outside && nose - Layout.Inset > Layout.Overhang + GableMounts.NoseOut + 1e-3f) bad ??= "a head past the roof's edge by more than its nose";
            }
            Check(bad == null, $"RULE stone {s}: every gable board stands wholly in front of the outermost stone, both faces, on a block that reaches the wall ({n} boards; {bad ?? "ok"})");
            // The bundles on the ties end before the heads begin.
            float reach = GableMounts.For(s, w, h, d, lid).Where(m => !m.Outside).Select(m => m.Cz + m.Sz / 2f).DefaultIfEmpty(-99f).Max();
            Check(RafterPlan.Segments(s, w, h, d, lid).All(g => g.Cz - g.Sz / 2f >= reach - 1e-3f), $"RULE stone {s}: no bundle of lumber lies through a head on the gable");
            // Racks: their backs, inside and under the lean-tos, begin in front of the stone of the walls; as many places as ever, same depth.
            string rb = null; float wx = w / 2f - Layout.Inset, wz = d / 2f - Layout.Inset;
            foreach (var r in ShelfLayout.Runs(s, w, h, d))
            {
                if (r.Name.StartsWith("island")) continue;
                float off = r.Outside ? Math.Min(Math.Abs(r.X0), Math.Abs(r.X1)) - wx : r.AlongZ ? wx - Layout.WallT - Math.Max(Math.Abs(r.X0), Math.Abs(r.X1)) : wz - Layout.WallT - Math.Abs(r.Z0);
                if (stone && off < Seen + 0.02f) rb ??= $"{r.Name} begins {off:F3} m from the wall's plane";
                if (off > 0.16f) rb ??= $"{r.Name} stands {off:F3} m off its wall";
            }
            int slots = ShelfLayout.Slots(ShelfLayout.Runs(s, w, h, d)); int want = s == Size.Shed ? SlotsShed : s == Size.Storehouse ? SlotsStore : SlotsWare;
            Check(rb == null && slots == want, $"RULE stone {s}: the racks' backs are clear of the stone inside and out, and no place is lost by it ({slots} slots; {rb ?? "ok"})");
        }
        // The plaque of a trophy board lies on the front of the unit's back board, the head on the plaque.
        string pb = null; var spec = SectionCatalogue.Get(StoreUnits.TrophyBoard);
        foreach (float yaw in new[] { 0f, 90f, 180f, -90f }) foreach (float dep in new[] { 0.5f, 0.6f }) for (uint seed = 1; seed < 20; seed++)
        {
            bool ax = yaw == 0f || yaw == 180f; float f = yaw == 0f || yaw == 90f ? 1f : -1f, sy = spec.SlotH * 0.9f;
            var v = StoreUnits.Vessel(StoreUnits.TrophyBoard, "TrophyDeer", ax ? 0.5f : dep, sy, ax ? dep : 0.5f, yaw, seed)[0]; var c = StoreUnits.Copies(StoreUnits.TrophyBoard, "TrophyDeer", 1, ax ? 0.5f : dep, sy, ax ? dep : 0.5f, yaw, seed)[0];
            float vb = f * (ax ? v.Cz : v.Cx) - (ax ? v.Sz : v.Sx) / 2f + dep / 2f, vf = vb + (ax ? v.Sz : v.Sx), cb = f * (ax ? c.Cz : c.Cx) - (ax ? c.Sz : c.Sx) / 2f + dep / 2f;
            if (Math.Abs(vb - ShelfLayout.BoardT) > 1e-3f) pb ??= $"plaque {vb:F3} m from the back, the board is {ShelfLayout.BoardT} thick"; if (Math.Abs(cb - vf) > 1e-3f) pb ??= "head off its plaque";
        }
        Check(pb == null, $"RULE trophy board: the plaque lies on the front of the back board, not inside it, and the head on the plaque ({pb ?? "ok"})");
        Check(Read("Display/ShelfPresenter.cs").Contains("if (GableMounts.Cleat(def.Size, m) is PartBox cleat) StorageStructures.Models.PlacePart(mountsRoot, i++, cleat);") && Read("Models.cs").Contains("mt.GetFloat(\"_RippleDistance\")"), "glue: each board's block is drawn; the log says how far the game lets each part's points move");
    }
    const int SlotsShed = 84, SlotsStore = 276, SlotsWare = 916;   // as round 15
}
