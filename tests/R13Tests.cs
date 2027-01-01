// Round 13: the warehouse look as seen on a live server. Step 1: goods rest on what is under them, and a plan at rest stays at rest (the real
// stock of LiveStock patched again and again spreads nothing over the plain shelves).
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class R13Tests
{
    public static void Run(Action<bool, string> Check)
    {
        PatchAtRest(Check);
        Boards(Check);
        Resting(Check);
        HeadDown(Check);
        Squared(Check);
        Worn(Check);
        WornStock(Check);
        Grouped(Check);
        Piles(Check);
        Rings(Check);
        Maps(Check);
        Cost(Check);
    }

    // What the full real warehouse draws: the published plan as it stood after a few minutes in view (its patches spread), and now.
    static void Cost(Action<bool, string> Check)
    {
        foreach (int mps in new[] { 1, 4 })
        {
            var p = LivePlan(null, mps, out _, out _); var c = R11Tests.SectionCountsOf(p, WH.s);
            var g = KindsGrid(null, out var k); if (mps == 1) k = KindsOf(LiveStock.Items(), null, 1, out g);
            var old = SectionPacker.Pack(g, k, mps, WH.top * mps); var o = R11Tests.SectionCountsOf(old, WH.s);
            System.Console.WriteLine($"  COST real stock, {mps} a slot: furniture {o.parts} -> {c.parts}, cell parts {o.cellParts} -> {c.cellParts}, copies {o.copies} -> {c.copies}, together {o.parts + o.cellParts + o.copies} -> {c.parts + c.cellParts + c.copies} (left: this build without the worn units, at rest)");
            Check(c.parts + c.cellParts + c.copies <= (o.parts + o.cellParts + o.copies) * 1.25f, $"RULE frame cost (real stock, {mps} a slot): the worn units draw at most a quarter more");
        }
    }

    static void Rings(Action<bool, string> Check)
    {
        string[] yes = { "PT_Ring_Physical", "PT_Unique_RingFirstSwarm", "GoldRing", "SomeMod_Rings", "Ring1" }, no = { "MechanicalSpring", "BowString", "Ringmail", "PT_BeltRiding", "Wishbone", null };
        Check(yes.All(WornUnits.IsRing) && !no.Any(WornUnits.IsRing), $"RULE rings: the word Ring in the name ({string.Join(" ", yes.Where(x => !WornUnits.IsRing(x)).Concat(no.Where(WornUnits.IsRing)).DefaultIfEmpty("all right"))})");
        Check(WornUnits.ClassOf("Utility", "utility", "PT_Ring_Frost") == WornClass.Ring && WornUnits.ClassOf("Material", "metal", "BarrelRings") == WornClass.None && WornUnits.ClassOf("Trinket", "utility", "TrinketBronzeHealth") == WornClass.Trinket && WornUnits.Pick(WornClass.Ring, 0.16f, 0.094f, 0.16f) == WornUnits.RingTray,
            "RULE rings: the item type first (a utility or trinket slot), then the name; barrel hoops are no rings; a ring takes the ring tray");
        var plan = LivePlan(null, 4, out _, out _);
        var held = plan.Units.Where(u => u.SpecId == WornUnits.RingTray).SelectMany(u => u.Cells).ToList();
        System.Console.WriteLine($"  RINGS real stock: {plan.Units.Count(u => u.SpecId == WornUnits.RingTray)} tray(s), {held.Select(c => c.Key).Distinct().Count()} kinds, {held.Sum(c => c.Stacks)} rings stored, {held.Sum(c => c.Models)} shown");
        Check(held.Select(c => c.Key).Distinct().OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(new[] { "PT_Ring_Frost", "PT_Ring_Lightning", "PT_Ring_Physical", "PT_Unique_RingFirstSwarm" }) && plan.Units.Count(u => u.SpecId == WornUnits.RingTray) == 1, "RULE rings: the real stock's four ring kinds share one tray, one section");
    }

    static void Maps(Action<bool, string> Check)
    {
        foreach (var n in new[] { "PoV_TreasureMap_Swamp", "PoV_TreasureMapRead", "PT_EnchantScroll", "PT_EnchantScrollBoss", "PageArcane_DO" }) Check(CombinedKinds.IsScroll("materials", n) && CombinedKinds.IsScroll("modded", n), $"RULE scrolls: {n} goes rolled in the scroll rack");
        var p = LivePlan(null, 4, out var kinds, out _); for (int i = 0; i < 100; i++) p = RestructureRule.Patch(p, kinds, 4, WH.top * 4);
        var with = p.Units.Where(u => u.Cells.Any(c => c.Key.Contains("TreasureMap"))).ToList();
        System.Console.WriteLine($"  MAPS real stock: {kinds.Where(k => k.Key.Contains("TreasureMap")).Sum(k => k.Stacks)} maps of {kinds.Count(k => k.Key.Contains("TreasureMap"))} kinds in {with.Count} section(s) ({string.Join(" ", with.Select(u => u.SpecId).Distinct())}), {with.Sum(u => u.Cells.Count(c => c.Key.Contains("TreasureMap")))} places; all papers {p.Units.Count(u => u.SpecId == SectionCatalogue.ScrollRack)} racks");
        Check(with.Count <= 3 && with.All(u => u.SpecId == SectionCatalogue.ScrollRack), $"RULE maps: 195 stored maps stand in a few sections of scroll rack, none on a plain shelf ({with.Count})");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs"));
        Check(pres.Contains("type.Arrange == null && CombinedKinds.IsScroll(c.Sec, c.Prefab)") && pres.Contains("ScrollRack.RollParts(ScrollRack.RollsVaried(c.Stacks, ps), box.x, box.y, box.z, p.Yaw, ps)"), "glue: a map waiting on a plain shelf is drawn rolled");
    }

    // Settled piles: nothing in the air, nothing through the floor or out of the tray, a heap and not a lattice, the same every time, and cheap.
    static void Piles(Action<bool, string> Check)
    {
        // The measured jewel (0.229 x 0.107 x 0.364 m) as a tray draws it, a coin, a pearl, a lump of coal, a nail.
        var pieces = new (string n, float x, float y, float z)[] { ("jewel", 0.16f, 0.047f, 0.101f), ("coin", 0.10f, 0.015f, 0.098f), ("pearl", 0.10f, 0.09f, 0.10f), ("coal", 0.24f, 0.18f, 0.20f), ("nail", 0.10f, 0.012f, 0.02f) };
        string bad = null; int piles = 0, copies = 0, layered = 0, big = 0, leaning = 0;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        foreach (var id in new[] { StoreUnits.Casket, StoreUnits.Hoard, StoreUnits.BombCrate, StoreUnits.Ossuary, StoreUnits.Bunker, StoreUnits.Ember, StoreUnits.Smith })
        {
            var spec = SectionCatalogue.Get(id); var t = UnitTypes.Get(id);
            foreach (float yaw in new[] { 0f, 90f }) foreach (var pc in pieces) foreach (int n in new[] { 1, 3, 8 }) for (uint s = 0; s < 6; s++)
            {
                bool ax = yaw == 0f; float len = 1f / t.CellsPerLevel, dep = 0.6f, sy = spec.SlotH * t.CellFillH, sx = ax ? len : dep, sz = ax ? dep : len;
                if (!StoreUnits.PileIn(id, sx, sy, sz, yaw, s * 977 + 5, out var r)) { bad ??= id + " has no pile room"; continue; }
                float k = Math.Min(1f, r.Piece / Math.Max(pc.x, Math.Max(pc.y, pc.z))), px = pc.x * k, py = pc.y * k, pz = pc.z * k, w = ax ? r.W : r.D, d = ax ? r.D : r.W;
                var L = Settle.Pile(n, px, py, pz, w, d, 0f, r.High, s * 2654435761u + 7u); piles++; copies += L.Count;
                if (L.Count < 1 || L.Count > n) bad ??= $"{id} {pc.n}: {L.Count} of {n}";
                for (int i = 0; i < L.Count; i++)
                {
                    var q = L[i];
                    // On the floor (its middle half its thickness up), or on a piece dropped before it that is near and below; never lower, never higher.
                    bool floor = q.Y <= py / 2f + 0.35f * Math.Max(px, pz) * (float)Math.Sin((Math.Abs(q.LeanX) + Math.Abs(q.LeanZ)) * Math.PI / 180.0) + 2e-3f;
                    bool on = floor || Enumerable.Range(0, i).Any(j => Math.Abs(L[j].X - q.X) < Math.Max(px, pz) && Math.Abs(L[j].Z - q.Z) < Math.Max(px, pz) && q.Y - L[j].Y > 0f && q.Y - L[j].Y <= py * 1.05f + 0.5f * Math.Max(px, pz) * (float)Math.Tan(Settle.MaxLean * Math.PI / 180.0));
                    if (!on) bad ??= $"{id} {pc.n} n={n}: piece {i} in the air at {q.Y:F3}";
                    if (q.Y < py / 2f - 1e-3f) bad ??= $"{id} {pc.n}: piece {i} through the floor";
                    if (Math.Abs(q.X) > w / 2f + 1e-3f || Math.Abs(q.Z) > d / 2f + 1e-3f || (i > 0 && q.Y + py / 2f > r.High + 1e-3f)) bad ??= $"{id} {pc.n}: piece {i} out of the tray";
                    if (Math.Abs(q.LeanX) > Settle.MaxLean + 1e-3f || Math.Abs(q.LeanZ) > Settle.MaxLean + 1e-3f) bad ??= $"{id} {pc.n}: leans too far";
                    if (Math.Abs(q.LeanX) + Math.Abs(q.LeanZ) > 2f) leaning++;
                }
                if (L.Count == 8 && id == StoreUnits.Casket && pc.n == "jewel") { big++; if (L.Select(q => (int)Math.Round(q.Y / 0.01f)).Distinct().Count() >= 3) layered++; }
            }
        }
        sw.Stop();
        System.Console.WriteLine($"  PILES {piles} settled, {copies} pieces, {sw.Elapsed.TotalMilliseconds / piles:F2} ms a pile on this box (.NET, not the game's runtime); leaning {leaning}; eight jewels at three or more heights {layered} of {big}");
        Check(bad == null, $"RULE piles: every piece on the floor or on another piece, inside its tray, never through the floor ({piles} piles, {copies} pieces; {bad ?? "ok"})");
        Check(layered == big && big > 0 && leaning > copies / 6, $"RULE piles: a heap, not a lattice: eight jewels lie at three heights or more ({layered} of {big}), many leaning ({leaning} of {copies})");
        var a = Settle.Pile(8, 0.16f, 0.047f, 0.101f, 0.29f, 0.34f, 0f, 0.2f, 5); var b = Settle.Pile(8, 0.16f, 0.047f, 0.101f, 0.29f, 0.34f, 0f, 0.2f, 5); var c = Settle.Pile(8, 0.16f, 0.047f, 0.101f, 0.29f, 0.34f, 0f, 0.2f, 6);
        Check(a.SequenceEqual(b) && !a.SequenceEqual(c), "RULE piles: the same tray settles the same way on every load; another tray differs");
        int w0 = Settle.Worked; for (uint s = 0; s < 400; s++) Settle.Shared(8, 0.16f, 0.047f, 0.101f, 0.29f, 0.34f, 0.2f, s);
        Check(Settle.Worked - w0 == Settle.Variants, $"RULE piles: 400 like trays need {Settle.Variants} piles worked out ({Settle.Worked - w0})");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs"));
        Check(pres.Contains("Settle.Shared(n, d.x, d.y, d.z,") && !System.IO.Directory.GetFiles(R4Tests.Src("Display"), "*.cs").Any(f => System.IO.File.ReadAllText(f).Contains("AddComponent<Rigidbody") || System.IO.File.ReadAllText(f).Contains("Physics.Simulate")), "glue: piles are stamped from the pure settle; no body and no physics step anywhere in the display");
    }

    // Grouping: the separate groups per family on the three test stocks; a deposit does not re-shuffle; a scattered plan is brought together.
    public static readonly Dictionary<string, int> RunsBefore = new Dictionary<string, int>();
    static void Grouped(Action<bool, string> Check)
    {
        foreach (var (name, items) in new[] { ("real stock", LiveStock.Items()), ("Loose", R7Tests.Loose()), ("Storehouse stock", R12Tests.StorehouseStock()) })
        {
            var kinds = SectionPlanBuild.WornRoutes(KindsOf(items, null, 1, out var grid), Index(items), SizeOf, true);
            var p = SectionPacker.Pack(grid, kinds, 1, WH.top);
            var runs = UnitFamilies.Runs(p); int total = runs.Values.Sum();
            System.Console.WriteLine($"  GROUPS {name}: {total} separate groups for {runs.Count} families ({string.Join(" ", runs.Select(r => r.Key.Replace(' ', '-') + "=" + r.Value))}); not shown {p.NotShownKinds}, plain cells {GenericCells(p).Values.Sum()}");
            Check(total <= runs.Count + 3 && runs.Where(r => r.Key != "weapons").All(r => r.Value <= 2) && runs.Values.Max() <= 4, $"RULE grouping ({name}): every family stands together but the weapons, too many for one rack; at most three families' worth of splits ({total} groups for {runs.Count} families)");
            Check(p.NotShownKinds == 0, $"RULE grouping ({name}): no kind left out");
            // One deposit moves nothing: 20 seeded deposits of 12 stacks over the grouped plan.
            var pool = R12Tests.Pool(); int worst = 0, fresh = 0;
            for (int t = 0; t < 20; t++)
            {
                var rng = new Random(900 + t); var dep = items.ToList(); for (int k = 0; k < 12; k++) dep.Add(pool[rng.Next(pool.Count)]);
                var q = SectionPacker.Pack(grid, SectionPlanBuild.WornRoutes(KindsOf(dep, null, 1, out _), Index(dep), SizeOf, true), 1, WH.top, p);
                worst = Math.Max(worst, R21Tests.MovedElse(p, q)); if (q.Fresh) fresh++;
            }
            Check(worst == 0 && fresh <= (name == "real stock" ? 2 : 0), $"RULE grouping ({name}): a 12-stack deposit packs nothing afresh (the full real stock: at most 2 of 20, where no lifting keeps a family whole) and moves no placed unit, but for a family that would else stand in two places, with at most one other ({worst} moved, {fresh} regrouped, of 20)");
        }
        // A plan that grew scattered (many small deposits, every family by turns) is brought together by a due repack, then rests.
        var fam = new[] { CabinetFamilies.BarPile, CabinetFamilies.ScrollRack, StoreUnits.Ember, CabinetFamilies.TubShelf, CabinetFamilies.FoodBoard, StoreUnits.Brewer };
        PackKind K(string cab, int i) => new PackKind { Key = cab + i.ToString("D3"), Prefab = cab + i, SectionId = "x", Cabinet = cab, Stacks = 4, Fullness = 1f };
        var g2 = SectionGrid.Build(ShelfLayout.Runs(WH.s, WH.w, WH.h, WH.d), WH.w, WH.h); var stock = new List<PackKind>(); SectionPlan prev = null; int most = 0, regroups = 0, bound = 0;
        for (int round = 0; round < 60; round++)
        {
            for (int i = 0; i < 3; i++) stock.Add(K(fam[round % fam.Length], stock.Count));
            var next = SectionPacker.Pack(g2, stock, 1, 2400, prev);
            int now = UnitFamilies.Total(next), best = UnitFamilies.Total(SectionPacker.Pack(g2, stock, 1, 2400));
            most = Math.Max(most, now); bound = Math.Max(bound, now - best); if (prev != null && next.Fresh) regroups++;
            prev = next;
        }
        var again = SectionPacker.Pack(g2, stock, 1, 2400, prev);
        System.Console.WriteLine($"  REGROUP 60 growing repacks: at most {most} groups, {regroups} regroups, never more than {bound} over a fresh pack");
        Check(bound <= SectionPacker.RegroupOver && !again.Fresh && SectionPlan.UnitsMoved(prev, again) == 0, $"RULE regroup: a plan that grew scattered never stands more than {SectionPacker.RegroupOver} groups over a fresh one, and rests when nothing changes ({bound} over)");
        // Scattered on purpose: the units of a fresh plan dealt out one section apart; one repack brings them together.
        var fp = SectionPacker.Pack(g2, stock, 1, 2400); var sc = new SectionPlan { Grid = g2, Density = fp.Density };
        var ones = fp.Units.Where(u => u.SpecId != SectionCatalogue.Generic && u.Wide == 1 && u.Tall == 1).ToList(); int at = 0;
        foreach (var u in ones.OrderBy(u => u.Ordinal).ThenBy(u => u.SpecId, StringComparer.Ordinal)) { while (g2.Sections[at].Outside || (g2.Sections[at].Col + g2.Sections[at].Row) % 2 == 1) at++; var s0 = g2.Sections[at++]; sc.Units.Add(new PlacedUnit { SpecId = u.SpecId, GroupId = u.GroupId, Ordinal = u.Ordinal, Run = s0.RunIndex, Col = s0.Col, Row = s0.Row, Wide = 1, Tall = 1, Levels = u.Levels, Pitch = u.Pitch, SlotH = u.SlotH, Base = s0.Cy - 0.5f + u.Lift, Lift = u.Lift }); }
        int apart = UnitFamilies.Total(sc); var together = SectionPacker.Pack(g2, stock, 1, 2400, sc);
        Check(apart > 12 && together.Fresh && UnitFamilies.Total(together) <= UnitFamilies.Total(fp) + 1, $"RULE regroup: a scattered plan ({apart} groups) is brought together by the next repack ({UnitFamilies.Total(together)})");
    }

    // Worn things: every measured weapon, tool, shield, helmet and trinket gets a unit that holds it at scale 1, or a crate; never a smaller copy.
    static void Worn(Action<bool, string> Check)
    {
        string C(string n) { foreach (var f in LiveStock.Items()) if (f.Prefab == n) return f.Type; return n.Contains("Shield") || n.EndsWith("Ward") ? "Shield" : n.Contains("Helmet") ? "Helmet" : n.StartsWith("Trinket") || n.Contains("Ring") ? "Trinket" : n.StartsWith("Bow") ? "Bow" : "TwoHandedWeapon"; }
        int kinds = 0, copies = 0; string bad = null; var by = new SortedDictionary<string, int>(StringComparer.Ordinal); var none = new List<string>();
        foreach (var name in MeasuredSizes.Names)
        {
            var cls = WornUnits.ClassOf(C(name), "x", name); if (cls == WornClass.None || cls == WornClass.Ring) continue;   // rings: their own rule (Rings)
            var (x, y, z) = MeasuredSizes.Of(name).Value; kinds++;
            string id = WornUnits.Pick(cls, x, y, z);
            if (id == null) { none.Add(name); continue; }
            by.TryGetValue(id, out int c0); by[id] = c0 + 1;
            var spec = SectionCatalogue.Get(id); var t = UnitTypes.Get(id);
            foreach (float dep in new[] { 0.5f, 0.6f })
                foreach (float yaw in new[] { 0f, 180f, 90f, -90f })
                    foreach (int n in new[] { 1, 2, 5, 8 })
                    {
                        bool ax = CabinetArrange.RunAlongX(yaw); float len = t.Span > 0 ? t.Span : 1f / t.CellsPerLevel, sy = spec.SlotH; float sx = ax ? len : dep, sz = ax ? dep : len;
                        var L = WornUnits.Copies(id, n, x, y, z, sx, sy, sz, yaw, ScrollRack.Seed(name, n, 1));
                        if (L.Count < 1 || L.Count > n) bad ??= $"{name} on {id}: {L.Count} copies for {n}";
                        for (int i = 0; i < L.Count; i++)
                        {
                            var q = L[i].Box; copies++;
                            var p = L[i].Helm ? ShownOrient.FitFacing(x, y, z, q.Sx, q.Sy, q.Sz, yaw + q.Yaw) : WornUnits.IsLongWall(id) ? ShownOrient.FitAlongWall(x, y, z, q.Sx, q.Sy, q.Sz, yaw + q.Yaw) : L[i].Hang ? ShownOrient.FitHungFace(x, y, z, q.Sx, q.Sy, q.Sz, yaw + q.Yaw) : ShownOrient.Fit(x, y, z, q.Sx, q.Sy, q.Sz, yaw + q.Yaw, 1f);
                            if (p.Scale < 0.9999f) bad ??= $"{name} on {id} n={n} yaw {yaw}: drawn at {p.Scale:F3}";
                            // A deep thing may stand out into the aisle by the unit's own reach, never into the wall behind it.
                            float front = (float)Math.Round(ax ? Math.Cos(yaw * Math.PI / 180) : Math.Sin(yaw * Math.PI / 180)), ac = (ax ? q.Cz : q.Cx) * front, ah = (ax ? q.Sz : q.Sx) / 2f, al = Math.Abs(ax ? q.Cx : q.Cz) + (ax ? q.Sx : q.Sz) / 2f;
                            if (al > len / 2f + 3e-3f || ac + ah > dep / 2f + WornUnits.OutOf(id) + 3e-3f || ac - ah < -dep / 2f - 3e-3f || Math.Abs(q.Cy) + q.Sy / 2f > sy / 2f + 3e-3f) bad ??= $"{name} on {id} n={n} yaw {yaw}: out of its place";
                            if (!L[i].Hang && Math.Abs(q.Cy - q.Sy / 2f + sy / 2f - (L[i].Helm ? WornUnits.StandH : 0f)) > 1e-3f) bad ??= $"{name} on {id}: not on its shelf";
                            for (int j = 0; j < i; j++) { var o = L[j].Box; if (Math.Abs(q.Cx - o.Cx) < (q.Sx + o.Sx) / 2f - 1e-3f && Math.Abs(q.Cz - o.Cz) < (q.Sz + o.Sz) / 2f - 1e-3f && Math.Abs(q.Cy - o.Cy) < (q.Sy + o.Sy) / 2f - 1e-3f) bad ??= $"{name} on {id} n={n}: two copies through each other"; }
                        }
                    }
        }
        System.Console.WriteLine($"  WORN SIZE {kinds} measured kinds: {string.Join(" ", by.Select(k => k.Key + "=" + k.Value))}; as a crate with its picture {none.Count}: {string.Join(" ", none)}");
        Check(bad == null && kinds > 60 && copies > 2000, $"RULE worn size: every copy at scale 1, inside its place, none through another, never more copies than stacks ({kinds} kinds, {copies} copies; {bad ?? "ok"})");
        Check(none.Count == 0, $"RULE worn size: every measured kind has a unit at its own size, none is a crate ({none.Count} of {kinds}: {string.Join(" ", none)})");
        Check(WornUnits.Pick(WornClass.Weapon, 0.274f, 0.132f, 0.471f) == WornUnits.ToolWall && WornUnits.Pick(WornClass.Weapon, 0.204f, 0.054f, 1.294f) == WornUnits.WeaponWall && WornUnits.Pick(WornClass.Weapon, 0.270f, 0.102f, 2.763f) == WornUnits.LongRack
            && WornUnits.Pick(WornClass.Shield, 0.722f, 0.221f, 0.779f) == WornUnits.ShieldRack && WornUnits.Pick(WornClass.Helmet, 0.303f, 0.373f, 0.393f) == WornUnits.HelmShelf && WornUnits.Pick(WornClass.Trinket, 0.359f, 0.021f, 0.394f) == WornUnits.TrinketBoard && WornUnits.Pick(WornClass.Weapon, 1f, 1f, 7f) == null,
            "RULE worn size: the unit follows the measured size (hammer on pegs, sword on the wall, atgeir on the long rack, shield, helmet, trinket each on its own); a seven metre thing on none");
        Check(WornUnits.ClassOf("OneHandedWeapon", "bombs", "BombOoze") == WornClass.None && WornUnits.ClassOf("Utility", "utility", "SaddleLox") == WornClass.None && WornUnits.ClassOf("Chest", "armour", "ArmorIronChest") == WornClass.None && WornUnits.ClassOf("Material", "wood", "Wood") == WornClass.None && WornUnits.ClassOf("Tool", "tools", "SomeMod_Rake") == WornClass.Weapon,
            "RULE worn size: by the game's item type; bombs, saddles, materials and skinned garments are not in it");
        string look = System.IO.File.ReadAllText(R4Tests.Src("Display/ItemLook.cs")), pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs"));
        Check(look.Contains("prefab.transform.Find(\"attach\")") && look.Contains("c.name != \"attach_skin\" && c.name != \"attach_back\"") && pres.Contains("WornUnits.Copies(type.Id, n, ws0.x, ws0.y, ws0.z, p.Sx, p.Sy, p.Sz") && pres.Contains("SectionPlanBuild.WornRoutes(SectionPlanBuild.Kinds(idx, lookup, bayPlan, storeUnits, storeOf), idx, ItemLook.WornSize, true)"),
            "glue: the worn model is the prefab's attach child, as the game equips it; its measured size picks the unit");
    }

    public static SectionPlan LivePlan(CabinetMap map, int mps, out List<PackKind> worn, out SectionGrid grid)
    {
        var idx = Index(LiveStock.Items());
        worn = SectionPlanBuild.WornRoutes(KindsOf(LiveStock.Items(), map, mps, out grid), idx, SizeOf, true);
        var crates = SectionPlanBuild.WornRoutes(KindsOf(LiveStock.Items(), map, mps, out _), idx, SizeOf, false);
        return SectionPlanBuild.Guarded(grid, worn, crates, null, mps, WH.top * mps, null);
    }
    // A live kind without a measurement takes its class's usual size (said in RESULTS).
    public static (float x, float y, float z)? SizeOf(string p)
        => MeasuredSizes.Of(p) ?? (p.Contains("Helmet") || p.Contains("Hood") || p.Contains("Visage") ? (0.5f, 0.3f, 0.5f) : p.Contains("Trinket") || p.Contains("Bag") || p == "Wishbone" ? (0.3f, 0.1f, 0.3f) : (0.3f, 0.1f, 1.3f));
    static void WornStock(Action<bool, string> Check)
    {
        foreach (var (name, map) in new[] { ("our sections", (CabinetMap)null), ("Storehouse lists", R12Tests.Lists()) })
        {
            var before = SectionPacker.Pack(KindsGrid(map, out var k0), k0, 4, WH.top * 4);
            var p = LivePlan(map, 4, out var worn, out var grid);
            var units = p.Units.Where(u => WornUnits.IsType(u.SpecId) && u.Cells.Count > 0).ToList();
            System.Console.WriteLine($"  WORN real stock ({name}): not shown {before.NotShownKinds} -> {p.NotShownKinds}, plain cells {GenericCells(before).Values.Sum()} -> {GenericCells(p).Values.Sum()}, sections of worn units {units.Sum(u => u.Wide * u.Tall)} of {grid.Count}: {string.Join(" ", units.GroupBy(u => u.SpecId).Select(g => g.Key + "=" + g.Count()))}; crates {worn.Count(k => k.Worn && k.Cabinet == null)}");
            Check(p.NotShownKinds <= before.NotShownKinds && p.Variant == 0, $"RULE worn size ({name}): the real stock still shows every kind ({p.NotShownKinds} not shown)");
            // Never more copies than there are stacks; a worn kind stands on a worn unit, or on a plain shelf as a crate: on no unit that would shrink it.
            var over = p.Units.Where(u => WornUnits.IsType(u.SpecId)).SelectMany(u => u.Cells).Where(c => c.Models > c.Stacks).Select(c => c.Prefab).ToList();
            var wornKeys = new HashSet<string>(worn.Where(k => k.Worn).Select(k => k.Key));
            var wrong = p.Units.Where(u => !WornUnits.IsType(u.SpecId) && u.SpecId != SectionCatalogue.Generic).SelectMany(u => u.Cells.Where(c => wornKeys.Contains(c.Key)).Select(c => c.Prefab + "@" + u.SpecId)).ToList();
            Check(over.Count == 0 && wornKeys.Count > 50, $"RULE worn size ({name}): one copy a stack, never more ({over.Count} over)");
            Check(wrong.Count == 0, $"RULE worn size ({name}): a worn kind is on a worn unit or a crate on a plain shelf, never on a unit that shrinks it ({string.Join(" ", wrong.Take(3))})");
            var q = p; for (int i = 0; i < 30; i++) q = RestructureRule.Patch(q, worn, 4, WH.top * 4);
            Check(SectionPlan.ChangedUnits(p, q).draw.Count == 0, $"RULE worn size ({name}): at rest it stays at rest");
        }
    }
    static SectionGrid KindsGrid(CabinetMap map, out List<PackKind> k) { k = KindsOf(LiveStock.Items(), map, 4, out var g); return g; }

    // Every unit of the catalogue on every section where it fits: each level whose goods STAND has something under it: the floor slab, or a
    // furniture part whose top is at the level's height and reaches under every cell's middle.
    static void Boards(Action<bool, string> Check)
    {
        int levels = 0; string why = null; var bare = new HashSet<string>();
        foreach (var sz in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(sz.s, sz.w, sz.h, sz.d); var g = SectionGrid.Build(runs, sz.w, sz.h); var st = Layout.StyleOf(sz.s);
            foreach (var spec in SectionCatalogue.All)
            {
                var t = UnitTypes.Get(spec.Draw);
                if (!t.Upright || t.Arrange == StoreUnits.AMount) continue;   // hung or mounted goods need no board
                foreach (var sec in g.Sections.Where(x => g.Fits(x.RunIndex, x.Col, x.Row, spec.Wide, spec.Tall) && (!spec.FloorOnly || x.Floor)))
                {
                    var u = SectionCatalogue.UnitRun(spec, runs[sec.RunIndex], sec);
                    for (int bay = 0; bay < spec.Wide; bay++)
                    {
                        var parts = UnitTypes.BayParts(t, u, bay, st);
                        var rl = new List<Rack> { u }; var places = ShelfLayout.Places(rl); var info = ShelfLayout.BayInfos(rl)[bay];
                        for (int lv = 0; lv < u.Levels; lv++)
                        {
                            levels++;
                            float y = ShelfLayout.LevelY(u, lv);
                            if (!u.Outside && y <= Layout.FloorT + 0.03f) continue;   // the floor slab
                            var c = ShelfLayout.CellPlace(places, info, t.CellsPerLevel, lv * t.CellsPerLevel, t.CellFillH);
                            bool under = parts.Any(p => p.Cy + p.Sy / 2f <= y + 0.16f && p.Cy + p.Sy / 2f >= y - 0.02f && Math.Abs(p.Cx - c.Cx) <= p.Sx / 2f + 0.25f && Math.Abs(p.Cz - c.Cz) <= p.Sz / 2f + 0.25f && Math.Max(p.Sx, p.Sz) >= 0.4f);
                            if (!under) { bare.Add(spec.Id); why ??= $"{sz.s} {spec.Id} run {sec.RunIndex} row {sec.Row} level {lv}"; }
                        }
                    }
                }
            }
        }
        Check(bare.Count == 0, $"RULE boards: every level whose goods stand has a board, a deck, a pole or the floor under it ({levels} levels; bare: {(bare.Count == 0 ? "none" : string.Join(" ", bare) + "; first " + why)})");
        var up = new Rack { Base = 1.1f }; var low = new Rack { Base = Layout.FloorT };
        Check(UnitTypes.NeedsBoard(up, 1.1f) && !UnitTypes.NeedsBoard(low, Layout.FloorT) && UnitTypes.NeedsBoard(new Rack { Outside = true }, 0.05f), "RULE boards: a unit on a higher section has a board under its lowest level; on the floor slab none; outside always");
    }

    // The resting rule on awkward copies: whatever box each was given, its lowest point is on the board or on a copy it overlaps.
    static void Resting(Action<bool, string> Check)
    {
        RestItem I(float cx, float cz, float bottom, float sx, float sy, float sz) => new RestItem { Cx = cx, Cz = cz, Bottom = bottom, Sx = sx, Sy = sy, Sz = sz };
        var y = Rest.Down(new[] { I(0, 0, 0f, 0.3f, 0.05f, 0.2f), I(0, 0, 0.2f, 0.3f, 0.05f, 0.2f), I(0.5f, 0, 0.4f, 0.1f, 0.3f, 0.1f) }, -0.2f);
        Check(Near(y[0], -0.2f) && Near(y[1], -0.15f) && Near(y[2], -0.2f), "RULE rest: the first on the board, the next on the first (not at its box's height), one beside them on the board");
        Check(Near(Rest.Down(new[] { I(0, 0, 0.2f, 0.3f, 0.05f, 0.2f), I(0, 0, 0f, 0.3f, 0.05f, 0.2f) }, 0f)[0], 0.05f), "RULE rest: set down from the lowest box up, whatever the order of the list");
        Check(Near(Rest.Down(new[] { I(0, 0, 0f, 0.2f, 0.1f, 0.2f), I(0.19f, 0, 0.1f, 0.2f, 0.1f, 0.2f) }, 0f)[1], 0f), "RULE rest: a corner that only grazes a neighbour is not carried by it");
        var t = Rest.Tipped(0.2f, 0.1f, 0.3f, 90f, true); var t0 = Rest.Tipped(0.2f, 0.1f, 0.3f, 0f, false);
        Check(Near(t.x, 0.2f) && Near(t.y, 0.3f) && Near(t.z, 0.1f) && Near(t0.x, 0.2f) && Near(t0.y, 0.1f) && Near(t0.z, 0.3f), "RULE rest: a tipped copy's size is its upright extent (a quarter turn swaps height and depth)");
        // Every standing arrangement of every unit, with models that are flat, tall, long and small: nothing in the air, nothing sunk.
        int copies = 0; string bad = null;
        var models = new (float x, float y, float z)[] { (0.62f, 0.12f, 0.30f), (0.10f, 0.45f, 0.10f), (0.23f, 0.02f, 0.23f), (0.05f, 0.05f, 0.05f), (0.9f, 0.6f, 0.8f), (0.02f, 0.3f, 0.5f) };
        foreach (var spec in SectionCatalogue.All)
        {
            var type = UnitTypes.Get(spec.Draw); if (!type.Upright) continue;
            foreach (float yaw in new[] { 0f, 90f, -90f })
                foreach (int n in new[] { 1, 3, 8 })
                    foreach (var m in models)
                    {
                        bool ax = CabinetArrange.RunAlongX(yaw); float len = 1f / type.CellsPerLevel, dep = 0.6f, sy = spec.SlotH * type.CellFillH, sx = ax ? len : dep, sz = ax ? dep : len; uint seed = ScrollRack.Seed(spec.Id, n, 3);
                        List<CopyBox> b; float surf = -sy / 2f;
                        if (StoreUnits.IsArrange(type.Arrange)) { if (StoreUnits.Hangs(type.Id, "Chitin") || StoreUnits.Faces(type.Id)) continue; b = StoreUnits.Copies(type.Id, "Chitin", n, sx, sy, sz, yaw, seed); surf = StoreUnits.SurfaceOf(type.Id, "Chitin", sx, sy, sz, yaw, seed); }
                        else if (FamilyShelf.IsFamily(type.Arrange)) { b = FamilyShelf.Copies(type.Arrange, n, sx, sy, sz, yaw, seed); surf = FamilyShelf.SurfaceOf(type.Arrange, sx, sy, sz, yaw, seed); }
                        else if (type.Id == CabinetFamilies.BarPile) { b = BarStack.Bars(n, sx, sy, sz, yaw, seed); surf += BarStack.BattenH; }
                        else b = CabinetArrange.Boxes(type.Arrange, n, sx, sy, sz, ax);
                        if (b.Count == 0) continue;
                        var items = b.Select(q => { var p = ShownOrient.Fit(m.x, m.y, m.z, q.Sx, q.Sy, q.Sz, yaw + q.Yaw, 1f); var d = Rest.Tipped(p.FootX * p.Scale, p.Height * p.Scale, p.FootZ * p.Scale, q.Tilt, ax); return I(q.Cx, q.Cz, q.Cy - q.Sy / 2f, d.x, d.y, d.z); }).ToList();
                        var r = Rest.Down(items, surf);
                        for (int i = 0; i < r.Length; i++)
                        {
                            copies++;
                            bool on = Near(r[i], surf) || Enumerable.Range(0, r.Length).Any(j => j != i && Near(r[i], r[j] + items[j].Sy));
                            if (!on || r[i] < surf - 1e-4f || surf < -sy / 2f - 1e-4f) bad ??= $"{spec.Id} n={n} copy {i} at {r[i]:F3} over {surf:F3}";
                        }
                    }
        }
        Check(bad == null && copies > 3000, $"RULE rest: every standing copy of every unit lies on its board, its vessel or another copy ({copies} copies of six awkward shapes; {bad ?? "none in the air"})");
        // The shrunk cell box stands on the cell's floor.
        Check(Near(-ShelfLayout.RestDrop(true, false, 0.4f) - 0.4f * ShelfLayout.FillBox / 2f, -0.2f) && ShelfLayout.RestDrop(false, false, 0.4f) == 0f && ShelfLayout.RestDrop(true, true, 0.4f) == 0f, "RULE rest: the goods' box (0.9 of the cell) stands on the cell's floor; hung goods and whole-cell arrangements are not lowered");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs")), look = System.IO.File.ReadAllText(R4Tests.Src("Display/ItemLook.cs"));
        Check(pres.Contains("p.Cy - ShelfLayout.RestDrop(stands, whole, p.Sy)") && System.Text.RegularExpressions.Regex.Matches(pres, @"made \+= SetDown\(").Count >= 5 && pres.Contains("var y = Rest.Down(items, surface);"), "glue: the presenter lowers the goods' box to the board and sets every standing arrangement down by Rest");
        Check(look.Contains("look.HeadDown = hung == null && ShownOrient.HeadDown(look.points);") && look.Contains("ShownOrient.MayTurnOver(place)) pose.Pitch = 180f;") && look.Contains("if (PartPose.Tighter("), "glue: the look is squared up when tighter, and turned over when it stands on its tip");
    }
    static bool Near(float a, float b) => Math.Abs(a - b) < 2e-4f;

    static List<float> Tower(Func<float, (float w, float d)> at, bool upsideDown)
    {
        var p = new List<float>();
        for (int i = 0; i <= 50; i++) { float h = i / 50f; var (w, d) = at(h); foreach (float a in new[] { -1f, 1f }) foreach (float c in new[] { -1f, 1f }) { p.Add(a * w / 2f); p.Add((upsideDown ? 1f - h : h) * 0.8f); p.Add(c * d / 2f); } }
        return p;
    }
    static void HeadDown(Action<bool, string> Check)
    {
        // The looking-glass totem's outline, read from its mesh: a broad flat base (0.45 x 0.42), a waist, a narrow tip to one side.
        Func<float, (float, float)> totem = h => h < 0.2f ? (0.45f, 0.42f) : h < 0.8f ? (0.42f, 0.18f) : (0.2f, 0.12f);
        Check(ShownOrient.HeadDown(Tower(totem, true)) && !ShownOrient.HeadDown(Tower(totem, false)), "RULE upside down: a totem standing on its tip, its broad flat base in the air, is turned over; the right way up it is left");
        Check(!ShownOrient.HeadDown(Tower(h => h < 0.6f ? (0.1f, 0.1f) : (0.5f * (float)Math.Sqrt(Math.Max(0, 1 - Math.Pow((h - 0.6f) / 0.4f, 2))) + 0.01f, 0.5f * (float)Math.Sqrt(Math.Max(0, 1 - Math.Pow((h - 0.6f) / 0.4f, 2))) + 0.01f), false)), "RULE upside down: a mushroom (a thin stalk, a round cap) stays as it grows");
        Check(!ShownOrient.HeadDown(Tower(h => (0.3f, 0.3f), false)) && !ShownOrient.HeadDown(Tower(h => h < 0.7f ? (0.3f, 0.3f) : (0.1f, 0.1f), false)) && !ShownOrient.HeadDown(null) && !ShownOrient.HeadDown(new List<float>()), "RULE upside down: a block, a bottle and a model whose points cannot be read are left");
        Check(!ShownOrient.HeadDown(Tower(h => h < 0.5f ? (0.4f, 0.4f) : (2.5f, 2.5f), false)), "RULE upside down: a thing wider than it is tall is left");
        Check(ShownOrient.MayTurnOver("shelf cell") && !ShownOrient.MayTurnOver("trophyboard cell") && !ShownOrient.MayTurnOver("weaponwall cell"), "RULE upside down: only where a thing stands as itself, never a mounted, hung or worn one");
    }

    static float[] Mat(float[] r, float sx, float sy, float sz) => new[] { r[0] * sx, r[1] * sy, r[2] * sz, 0f, r[3] * sx, r[4] * sy, r[5] * sz, 0f, r[6] * sx, r[7] * sy, r[8] * sz, 0f };
    static void Squared(Action<bool, string> Check)
    {
        // A 1.0 x 0.1 x 0.1 bar authored 30 degrees off its root (about y, then tipped 15 about z): the root's box is far too big and its lowest
        // corner lies under the bar; squared up, the box is the bar's own.
        bool ok = true, proper = true; string why = null;
        foreach (var (a, b) in new[] { (30.0, 15.0), (44.0, 0.0), (-20.0, 40.0), (130.0, -25.0), (0.0, 0.0), (90.0, 0.0) })
        {
            double ra = a * Math.PI / 180, rb = b * Math.PI / 180; float ca = (float)Math.Cos(ra), sa = (float)Math.Sin(ra), cb = (float)Math.Cos(rb), sb = (float)Math.Sin(rb);
            float[] r = { ca * cb, -ca * sb, sa, sb, cb, 0f, -sa * cb, sa * sb, ca };
            var m = Mat(r, 1f, 0.1f, 0.1f); var turn = PartPose.From(m).Square(); var q = PartPose.Turned(turn, m);
            var bb = PartPose.From(q).Bounds(0f, 0f, 0f, 0.5f, 0.5f, 0.5f); var e = new[] { bb.x1 - bb.x0, bb.y1 - bb.y0, bb.z1 - bb.z0 }.OrderBy(v => v).ToArray();
            if (Math.Abs(e[2] - 1f) > 1e-3f || Math.Abs(e[1] - 0.1f) > 1e-3f || Math.Abs(e[0] - 0.1f) > 1e-3f) { ok = false; why ??= $"{a}/{b}: {e[0]:F3} {e[1]:F3} {e[2]:F3}"; }
            float det = turn[0] * (turn[4] * turn[8] - turn[5] * turn[7]) - turn[1] * (turn[3] * turn[8] - turn[5] * turn[6]) + turn[2] * (turn[3] * turn[7] - turn[4] * turn[6]);
            if (Math.Abs(det - 1f) > 1e-3f) proper = false;
        }
        Check(ok && proper, $"RULE squared up: a model authored at any angle is measured by its own box, by a true turn (never a mirror) ({why ?? "ok"})");
        Check(PartPose.Tighter(1f, 0.5f, 0.6f, 1f, 0.1f, 0.1f) && !PartPose.Tighter(1f, 0.1f, 0.1f, 1f, 0.099f, 0.1f), "RULE squared up: only when the box is clearly smaller; a model already square keeps its root's frame");
    }

    public static DisplayIndex Index(IEnumerable<ItemFacts> items) { var i = new DisplayIndex(SectionTable.Default()); i.Rebuild(items); return i; }
    static readonly (Size s, float w, float h, float d, int top) WH = UnitTests.Sizes[2];

    public static List<PackKind> KindsOf(List<ItemFacts> items, CabinetMap map, int mps, out SectionGrid grid, (Size s, float w, float h, float d, int top)? size = null)
    {
        var (s, w, h, d, top) = size ?? WH;
        var runs = ShelfLayout.Runs(s, w, h, d); var idx = Index(items);
        float lid = ShelfLayout.LevelY(ShelfLayout.Levels(w, h) - 1) + ShelfLayout.SlotH;
        var extras = ShownRules.ExtrasFor(true, true, GableMounts.For(s, w, h, d, lid).Count, true, RafterPlan.Segments(s, w, h, d, lid).Count, true, HookPlan.Hooks(s, w, h, d, lid).Count, true, true);
        var look = ShownRules.CabinetLookup(true, map, true, true, true, true, R11Tests.AllOn);
        var bay = UnitPlanner.Plan(idx, runs, top, mps, top * mps, look, extras);
        grid = SectionGrid.Build(runs, w, h);
        return SectionPlanBuild.Kinds(idx, look, bay, true, map == null ? null : (Func<string, string>)map.For);
    }

    static Dictionary<string, int> GenericCells(SectionPlan p)
        => p.Units.Where(u => u.SpecId == SectionCatalogue.Generic).SelectMany(u => u.Cells).GroupBy(c => c.Key).ToDictionary(g => g.Key, g => g.Count());

    // A plan patched with the SAME stock changes nothing, however often (each pass used to add one more plain-shelf cell for every kind
    // with more stacks than its cells' nominal room: maps, bars and scrolls spread over the shelves, one cell a second).
    static void PatchAtRest(Action<bool, string> Check)
    {
        foreach (var (name, map) in new[] { ("our sections", (CabinetMap)null), ("Storehouse lists", R12Tests.Lists()) })
            foreach (int mps in new[] { 1, 4 })
            {
                var kinds = KindsOf(LiveStock.Items(), map, mps, out var grid);
                var p0 = SectionPacker.Pack(grid, kinds, mps, WH.top * mps);
                var p = p0; for (int i = 0; i < 200; i++) p = RestructureRule.Patch(p, kinds, mps, WH.top * mps);
                int maps0 = GenericCells(p0).Where(k => k.Key.Contains("Map")).Sum(k => k.Value), maps = GenericCells(p).Where(k => k.Key.Contains("Map")).Sum(k => k.Value);
                int g0 = GenericCells(p0).Values.Sum(), g = GenericCells(p).Values.Sum();
                System.Console.WriteLine($"  PATCH AT REST real stock ({name}, {mps} a slot): plain-shelf cells {g0} -> {g} after 200 passes (maps {maps0} -> {maps}); models {p0.ModelCount} -> {p.ModelCount}");
                Check(g == g0 && maps == maps0 && p.ModelCount == p0.ModelCount && SectionPlan.ChangedUnits(p0, p).draw.Count == 0, $"RULE patch at rest ({name}, {mps} a slot): 200 passes over unchanged contents change nothing (plain cells {g0} -> {g}, maps {maps0} -> {maps})");
                // Overflow is what ARRIVED since the repack: 30 more map stacks take one waiting cell, however many passes; taken away again, none.
                var more = LiveStock.Items(); for (int i = 0; i < 30; i++) more.Add(new ItemFacts { Prefab = "PoV_TreasureMap_Swamp", Token = "$m", Type = "Material", Skill = "None", Ammo = "", Stack = 1, MaxStack = 1, Quality = 1 });
                var k2 = KindsOf(more, map, mps, out _);
                var q = p0; for (int i = 0; i < 50; i++) q = RestructureRule.Patch(q, k2, mps, WH.top * mps);
                GenericCells(q).TryGetValue("PoV_TreasureMap_Swamp", out int waiting);
                Check(waiting == 1 && q.Units.SelectMany(u => u.Cells).Where(c => c.Key == "PoV_TreasureMap_Swamp").Sum(c => c.Stacks) == 69, $"RULE patch overflow ({name}, {mps} a slot): 30 maps more wait in ONE plain cell after 50 passes ({waiting}), every stack counted");
                var back = q; for (int i = 0; i < 5; i++) back = RestructureRule.Patch(back, kinds, mps, WH.top * mps);
                Check(GenericCells(back).Values.Sum() == g0, $"RULE patch overflow ({name}, {mps} a slot): the waiting cell goes when the stacks go");
            }
        // The pass gate: the same revision, settings and lists = no work at all, except the one repack that is owed.
        Check(!RestructureRule.PassNeeded(true, true, true) && RestructureRule.PassNeeded(false, true, false) && RestructureRule.PassNeeded(true, false, false) && RestructureRule.PassNeeded(true, true, false), "RULE pass: nothing moved and no repack owed = no pass; a change, a flip of a setting or an owed repack = a pass");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs"));
        // Every drawing-only setting is in the key too (a flip of one was only ever noticed because a pass ran every second for nothing).
        int k0 = pres.IndexOf("key = unchecked(key * 31 + DrawKey());");
        Check(k0 > 0 && k0 < pres.IndexOf("RestructureRule.PassNeeded(") && new[] { "sheets", "lidOnlyDifferent", "irregular", "ItemLook.FoldOn", "DisplayConfig.EmissionCap", "DisplayConfig.BrightnessCap" }.All(x => pres.Substring(pres.IndexOf("int DrawKey()"), 700).Contains(x)), "glue: a flip of any drawing-only setting (sheets, lid samples, irregular crates, folded garments, emission, brightness) is a pass");
        int cmp = pres.IndexOf("RestructureRule.PassNeeded("), last = pres.LastIndexOf("key = unchecked(key * 31");
        Check(cmp > 0 && last > 0 && last < cmp && pres.Contains("shownKey = key;"), "glue: the settings key is whole BEFORE it is compared with the shown one (it was compared in part and stored whole: a full pass every second)");
    }
}
