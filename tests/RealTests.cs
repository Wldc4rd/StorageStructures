// real-r1 step 2: how kinds are really stored. The class of a kind from its section and name (StoreKinds), the produce crate unit
// and its heap (UnitTypes, CabinetArrange.Crate), bunches on hooks (BunchArrange, BunchCopies), the hook rules (head height, off the
// aisle centre), the planner's route (crates first; only bunches hang), never worse, switches off = wow-r2's plan, and the crosshair
// label naming every crate cell and hook.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class RealTests
{
    static ItemFacts F(string prefab, string type, int stack = 1, int max = 1, params string[] tags)
    {
        var f = new ItemFacts { Prefab = prefab, Token = "$item_" + (prefab ?? "x").ToLowerInvariant(), Type = type, Stack = stack, MaxStack = max };
        foreach (var t in tags) f.Tags.Add(t);
        return f;
    }
    static DisplayIndex Index(IEnumerable<ItemFacts> items) { var i = new DisplayIndex(SectionTable.Default()); i.Rebuild(items); return i; }
    static float Lid(float w, float h) => ShelfLayout.LevelY(ShelfLayout.Levels(w, h) - 1) + ShelfLayout.SlotH;

    // A produce-heavy index: the live storehouse's bulk plus berries, mushrooms, eggs and modded names.
    public static List<ItemFacts> Produce(int scale)
    {
        var L = new List<ItemFacts>();
        void Add(string p, int units, params string[] tags) { for (int left = units; left > 0; left -= 50) L.Add(F(p, "Material", Math.Min(50, left), 50, tags)); }
        Add("Barley", 18 * scale, "produce"); Add("Carrot", 10 * scale, "produce"); Add("Flax", 10 * scale, "produce"); Add("Turnip", 3 * scale, "produce"); Add("Onion", 2 * scale, "produce");
        Add("TurnipSeeds", 9 * scale); Add("OnionSeeds", 7 * scale); Add("CarrotSeeds", scale);
        Add("Raspberry", scale, "produce"); Add("Blueberries", scale, "produce"); Add("Cloudberry", scale, "produce"); Add("Mushroom", scale, "produce"); Add("MushroomYellow", scale, "produce");
        Add("ChickenEgg", 10, "produce"); Add("PT_Snowberries", 40, "produce", "modded"); Add("Carrot_Golden", 30, "produce", "modded"); Add("Acorn", 20);
        return L;
    }

    public static void Run(Action<bool, string> Check)
    {
        Classes(Check);
        CrateUnit(Check);
        Bunches(Check);
        HookRules(Check);
        Planner(Check);
        Lights(Check);
        Trays(Check);
    }

    // The second kind built this round: valuables (coins, gold, gems) in a low open tray (the crate's furniture and heap) instead of the
    // ore bin's bunker heap; its own switch; off = the route as before; never worse on a valuables-heavy index; the label names the cells.
    static void Trays(Action<bool, string> Check)
    {
        var t = UnitTypes.Get(CabinetFamilies.Tray);
        Check(t.Id == CabinetFamilies.Tray && t.Cabinet && t.Arrange == CabinetArrange.Crate && t.CellsPerLevel == 1 && t.ModelsFull == 4, "RULE tray unit: a cabinet, one tray per level, heap of up to 4 copies");
        Check(CabinetFamilies.For("Ruby", "valuables", null, false, true, true, true) == CabinetFamilies.Tray && CabinetFamilies.For("Ruby", "valuables", null, false, true, true, false) == CabinetFamilies.OreBin
            && CabinetFamilies.For("Ruby", "valuables", p => "Treasure Hoard", true, true, true, true) == CabinetFamilies.Tray && CabinetFamilies.For("Ruby", "valuables", p => "Treasure Hoard", true, true, true, false) == CabinetFamilies.OreBin
            && CabinetFamilies.For("Raspberry", "produce", null, false, true, true, true) == CabinetFamilies.ProduceCrate && CabinetFamilies.For("Bronze", "metal", null, false, true, true, true) == CabinetFamilies.MetalRack,
            "RULE tray route: with trays on, a valuables kind takes the tray before the store or section route; off = the ore bin as before; crates and other sections untouched");
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d); var infos = ShelfLayout.BayInfos(runs); var st = Layout.StyleOf(s);
            bool same = true;
            foreach (var bi in infos)
            {
                int bay = bi.Bay - infos.First(x => x.RackIndex == bi.RackIndex).Bay;
                var a = UnitTypes.BayParts(t, runs[bi.RackIndex], bay, st); var b = UnitTypes.BayParts(UnitTypes.Get(CabinetFamilies.ProduceCrate), runs[bi.RackIndex], bay, st);
                if (a.Count != b.Count || !a.Select(q => q.ToString()).SequenceEqual(b.Select(q => q.ToString()))) same = false;
            }
            Check(same, $"RULE tray unit {s}: the tray's furniture is the crate's (board, low front side, cheek), so every crate check covers it");
            var items = UnitTests.Mixed(top).ToList();
            foreach (var (p, u) in new[] { ("Amber", 434), ("Ruby", 308), ("AmberPearl", 179), ("Coins", 999) }) for (int left = u; left > 0; left -= 50) items.Add(F(p, "Material", Math.Min(50, left), 50));
            var idx = Index(items);
            var with = UnitPlanner.Plan(idx, runs, top, 1, top, ShownRules.CabinetLookup(true, null, true, true), null);
            var without = UnitPlanner.Plan(idx, runs, top, 1, top, ShownRules.CabinetLookup(true, null, true, false), null);
            var b97 = UnitPlanner.Plan(idx, runs, top, 1, top, ShownRules.CabinetLookup(true, null), null);
            var trayCells = with.Bays.Where(b => b.SectionId != null && b.SectionId.EndsWith("/" + CabinetFamilies.Tray)).SelectMany(b => b.Cells).ToList();
            Check(trayCells.Select(c => c.Prefab).Distinct().Count() == 4 && trayCells.All(c => c.Models >= 1 && c.Models <= 4) && !without.Bays.Any(b => b.SectionId != null && b.SectionId.Contains(CabinetFamilies.Tray)),
                $"RULE trays {s}: amber, ruby, pearls and coins are in tray cells with 1..4 copies ({trayCells.Count} cells); trays off = none");
            Check(with.NotShownKinds <= without.NotShownKinds && with.Sections.Sum(g => g.Shown) + with.NotShownKinds == idx.Models, $"RULE trays {s}: never worse and no count lost ({with.NotShownKinds} <= {without.NotShownKinds})");
            var tbl = PickTableBuild.From(with, infos, ShelfLayout.Places(runs), idx);
            Check(trayCells.All(c => tbl.Boxes.Any(b => b.Prefab == c.Prefab && b.Token != null)), $"RULE label {s}: every tray cell is named under the crosshair");
        }
        int diff = 0, n = 0;
        foreach (var (name, idx, runs, top, mps) in CabinetPlanTests.Fixtures())
        {
            n++;
            var a = UnitPlanner.Plan(idx, runs, top, mps, top, ShownRules.CabinetLookup(true, null), null);
            var b = UnitPlanner.Plan(idx, runs, top, mps, top, ShownRules.CabinetLookup(true, null, false, false), null);
            if (CabinetPlanTests.Digest(a) != CabinetPlanTests.Digest(b)) diff++;
        }
        Check(diff == 0, $"RULE switches off: Produce crates and Gem trays off -> wow-r2's plan field for field on {n} fixtures ({diff} differ)");
    }

    // Step 4: interior lights. Count per size (2 / 3 / 4), every lantern inside the shell, above head clearance, on an aisle centre
    // (hung) or inside the front wall beside the door (wall lamps), its peg a vanilla beam; the on/off rule with hysteresis; off with
    // the switch; the constants as designed.
    static void Lights(Action<bool, string> Check)
    {
        Check(LightPlan.Count(Size.Shed) == 2 && LightPlan.Count(Size.Storehouse) == 3 && LightPlan.Count(Size.Warehouse) == 4, "RULE lights: round 2's counts (2 shed, 3 storehouse, 4 warehouse) are the floor; real-r3 adds per aisle (LightTests)");
        // real-r2 step 3 (second look, from the pictures: dim away from the lanterns): range 6 -> 7.5 m, intensity 1.2 -> 1.4; count unchanged.
        // real-r3 step 4: a lantern in every aisle; range back to 6 m, intensity 1.6.
        Check(Math.Abs(LightPlan.Range - 6f) < 1e-6f && Math.Abs(LightPlan.Intensity - 1.6f) < 1e-6f && LightPlan.OnDistance < LightPlan.OffDistance && LightPlan.OnDistance == 20f && LightPlan.OffDistance == 25f,
            "RULE lights: range 6 m, intensity 1.6 (real-r3), on within 20 m, off past 25 m");
        Check(LightPlan.Range < LightPlan.OnDistance / 2f && LightPlan.Intensity < 2f, "RULE lights: range stays under half the on-distance (no light reaches a player it is switched off for); intensity below a vanilla fireplace's order");
        Check(!LightPlan.Lit(false, 21f, true) && LightPlan.Lit(false, 20f, true) && LightPlan.Lit(true, 24f, true) && !LightPlan.Lit(true, 25.1f, true) && !LightPlan.Lit(true, 1f, false) && !LightPlan.Lit(false, 1f, false),
            "RULE lights on/off: unlit lights within 20 m, lit stays lit to 25 m, off past it; the switch off = off at any distance");
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            float lid = Lid(w, h);
            var L = LightPlan.For(s, w, h, d, lid);
            Check(L.Count >= LightPlan.Count(s) && L.Count <= LightPlan.MaxLamps, $"RULE lights {s}: at least round 2's {LightPlan.Count(s)} lanterns, at most {LightPlan.MaxLamps} (got {L.Count})");
            // real-r2 step 3: every point of the floor (at 1 m, a player's chest) within Range of some lantern: no dark end.
            float worst = 0f;
            for (int gi = 0; gi <= 40; gi++) for (int gj = 0; gj <= 40; gj++)
            {
                float x = -w / 2f + w * gi / 40f, z = -d / 2f + d * gj / 40f, best = float.MaxValue;
                foreach (var q in L) best = Math.Min(best, (float)Math.Sqrt((x - q.Cx) * (x - q.Cx) + (1f - q.Cy) * (1f - q.Cy) + (z - q.Cz) * (z - q.Cz)));
                worst = Math.Max(worst, best);
            }
            Check(worst <= LightPlan.Range + 1e-3f, $"RULE lights reach {s}: the farthest floor point is {worst:F2} m from its nearest lantern, within the range {LightPlan.Range} m");
            var racks = ShelfLayout.Racks(s, w, h, d);
            var st = Layout.StyleOf(s);
            bool high = true, inside = true, placed = true, apart = true; string why = null;
            for (int i = 0; i < L.Count; i++)
            {
                var p = L[i];
                if (p.Cy - p.Sy / 2f < Layout.FloorT + HookPlan.HeadClear - 1e-3f) { high = false; why = $"lamp {i} bottom {p.Cy - p.Sy / 2f:F2}"; }
                if (Math.Abs(p.Cx) + p.Sx / 2f > w / 2f - Layout.Inset - Layout.WallT + 1e-3f || Math.Abs(p.Cz) + p.Sz / 2f > d / 2f - Layout.Inset - Layout.WallT + 1e-3f || p.Cy + p.Sy / 2f > h) { inside = false; why = $"lamp {i} outside the shell"; }
                foreach (var r in racks) if (p.Cx + p.Sx / 2f > r.X0 + 1e-3f && p.Cx - p.Sx / 2f < r.X1 - 1e-3f && p.Cz + p.Sz / 2f > r.Z0 + 1e-3f && p.Cz - p.Sz / 2f < r.Z1 - 1e-3f && p.Cy - p.Sy / 2f < lid) { placed = false; why = $"lamp {i} in rack {r.Name}"; }
                if (!p.Wall)
                {
                    var centres = LightPlan.AisleCentres(racks, p.Cz, w);
                    if (!centres.Any(c => Math.Abs(c - p.Cx) < 1e-3f)) { placed = false; why = $"lamp {i} at x {p.Cx:F2} not on an aisle centre ({string.Join(",", centres.Select(c => c.ToString("F2")))})"; }
                    if (!RafterPlan.TieZs(d).Any(z => Math.Abs(z - p.Cz) < 1e-3f)) { placed = false; why = $"lamp {i} not under a tie"; }
                }
                else if (Math.Abs(p.Cx) < st.DoorW / 2f + 1e-3f) { placed = false; why = $"wall lamp {i} over the doorway"; }
                for (int j = 0; j < i; j++) if (Math.Abs(L[j].Cx - p.Cx) < 1e-3f && Math.Abs(L[j].Cz - p.Cz) < 1e-3f) apart = false;
            }
            Check(high && inside, $"RULE lights {s}: every lantern inside the shell with its bottom at least {HookPlan.HeadClear} m above the floor top" + (high && inside ? "" : " [" + why + "]"));
            Check(placed && apart, $"RULE lights {s}: hung lanterns on an aisle centre under a tie; wall lamps beside the door, never over it; no two in one place" + (placed && apart ? "" : " [" + why + "]"));
            var pegs = L.Select(p => LightPlan.Peg(p, st)).ToList();
            Check(Layout.Check(pegs, w, h, d).Count(e => !e.StartsWith("duplicate")) == 0 && pegs.All(q => q.Name == st.Beam), $"RULE lights {s}: pegs and brackets are the style's vanilla beam inside the footprint");
            System.Console.WriteLine($"  lights {s}: {string.Join("; ", L.Select(p => $"({p.Cx:F2}, {p.Cy:F2}, {p.Cz:F2}){(p.Wall ? " wall" : "")}"))}");
        }
        Check(LightPlan.For(Size.Shed, 4, 3, 4, Lid(4, 3)).All(p => p.Wall) && LightPlan.For(Size.Warehouse, 10, 6, 12, Lid(10, 6)).All(p => !p.Wall), "lights: the shed's are wall lamps (its ties are too low to hang from); the warehouse's hang from the ties");
        // The aisle centres on their own: the warehouse at mid-length has 3 aisles (wall-island, island-island, island-wall); the middle one first.
        var wr = ShelfLayout.Racks(Size.Warehouse, 10, 6, 12);
        var cs = LightPlan.AisleCentres(wr, 0f, 10);
        Check(cs.Count == 3 && Math.Abs(cs[0]) < 1e-3f && Math.Abs(cs[1] + cs[2]) < 1e-3f, $"RULE lights aisles: the warehouse's three aisle centres at z = 0, middle first ({string.Join(",", cs.Select(c => c.ToString("F2")))})");
    }

    static void Classes(Action<bool, string> Check)
    {
        Check(StoreKinds.Classify("produce", "Raspberry") == StoreClass.Crate && StoreKinds.Classify("produce", "Blueberries") == StoreClass.Crate && StoreKinds.Classify("produce", "Cloudberry") == StoreClass.Crate,
            "RULE class: berries are crate kinds (never hung)");
        Check(StoreKinds.Classify("produce", "PT_Snowberries") == StoreClass.Crate && StoreKinds.Classify("produce", "VC_Gooseberry") == StoreClass.Crate, "RULE class: a modded *berr* name in produce is a crate kind");
        Check(StoreKinds.Classify("produce", "Mushroom") == StoreClass.Crate && StoreKinds.Classify("produce", "MushroomYellow") == StoreClass.Crate && StoreKinds.Classify("produce", "ChickenEgg") == StoreClass.Crate,
            "RULE class: mushrooms and eggs are crate kinds (a string of mushrooms is not attempted)");
        Check(StoreKinds.Classify("seeds", "TurnipSeeds") == StoreClass.Crate && StoreKinds.Classify("seeds", "Acorn") == StoreClass.Crate && StoreKinds.Classify("seeds", "FirCone") == StoreClass.Crate && StoreKinds.Classify("seeds", "Onion") == StoreClass.Crate,
            "RULE class: every seeds-section kind is a crate kind, whatever its name");
        Check(StoreKinds.Classify("produce", "Onion") == StoreClass.Bunch && StoreKinds.Classify("produce", "Carrot") == StoreClass.Bunch && StoreKinds.Classify("produce", "Turnip") == StoreClass.Bunch
            && StoreKinds.Classify("produce", "Flax") == StoreClass.Bunch && StoreKinds.Classify("produce", "Barley") == StoreClass.Bunch && StoreKinds.Classify("produce", "Thistle") == StoreClass.Bunch,
            "RULE class: onions, carrots, turnips, flax, barley and thistle are bunch kinds (hung)");
        Check(StoreKinds.Classify("produce", "Carrot_Golden") == StoreClass.Bunch && StoreKinds.Classify("produce", "PT_WildGarlic") == StoreClass.Bunch && StoreKinds.Classify("produce", "carrot") == StoreClass.Bunch,
            "RULE class: a modded Carrot_* / *Garlic* name is a bunch kind; the match ignores case");
        Check(StoreKinds.Classify("materials", "Raspberry") == StoreClass.Other && StoreKinds.Classify("trophies", "Onion") == StoreClass.Other && StoreKinds.Classify(null, "Carrot") == StoreClass.Other && StoreKinds.Classify("produce", null) == StoreClass.Crate,
            "RULE class: outside produce and seeds a kind is 'other' (today's units); a produce kind with no name is a crate kind");
        Check(StoreKinds.BunchCopies(0) == 2 && StoreKinds.BunchCopies(199) == 2 && StoreKinds.BunchCopies(200) == 3 && StoreKinds.BunchCopies(799) == 5 && StoreKinds.BunchCopies(800) == 6 && StoreKinds.BunchCopies(18471) == 6 && StoreKinds.BunchCopies(-5) == 2,
            "RULE bunch copies: 2 + units / 200, never under 2 (never one alone), never above 6 (0 -> 2, 200 -> 3, 800+ -> 6)");
    }

    // The produce crate unit: vanilla parts only, every part inside its bay, exact parts (posts + board where no floor slab + front side
    // + two cheeks), low sides; the heap: n boxes inside the cell, none overlapping, up to two layers, each copy turned a little.
    static void CrateUnit(Action<bool, string> Check)
    {
        var t = UnitTypes.Get(CabinetFamilies.ProduceCrate);
        Check(t.Id == CabinetFamilies.ProduceCrate && t.Cabinet && t.Arrange == CabinetArrange.Crate && t.CellsPerLevel == 1 && t.ModelsFull == 6 && t.StacksPerCell == 8 && !t.PreferOutside,
            "RULE crate unit: a cabinet, one crate per level, heap of up to 6 copies, 8 stacks a crate, inside");
        Check(UnitTypes.CrateSideH > 0.1f && UnitTypes.CrateSideH < ShelfLayout.SlotH / 2f, $"RULE crate unit: low open sides ({UnitTypes.CrateSideH} m, under half a slot)");
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d);
            var infos = ShelfLayout.BayInfos(runs);
            var st = Layout.StyleOf(s);
            var inParts = new List<PartBox>(); var outParts = new List<PartBox>();
            bool exact = true, inBay = true, names = true; string why = null;
            foreach (var bi in infos)
            {
                var run = runs[bi.RackIndex];
                int bay = bi.Bay - infos.First(x => x.RackIndex == bi.RackIndex).Bay;
                var parts = UnitTypes.BayParts(t, run, bay, st);
                (bi.Outside ? outParts : inParts).AddRange(parts);
                int boards = run.Outside ? run.Levels : run.Levels - 1;
                if (parts.Count != 2 + boards + 2 * run.Levels) { exact = false; why = $"{parts.Count} parts, want {2 + boards + 2 * run.Levels}"; }
                float used = ShelfLayout.ColsPerBay * ShelfLayout.SlotW;
                float a0 = run.AlongZ ? run.Z1 - (bay + 1) * used : run.X0 + bay * used, a1 = a0 + used;
                foreach (var q in parts)
                {
                    float c = run.AlongZ ? q.Cz : q.Cx, half = (run.AlongZ ? q.Sz : q.Sx) / 2f;
                    if (c - half < a0 - 1e-3f || c + half > a1 + 1e-3f) { inBay = false; why = q.ToString(); }
                    if (q.Fit == Fit.Panel && q.Sy > UnitTypes.CrateSideH + 1e-3f && q.Sy > ShelfLayout.BoardT + 1e-3f) { names = false; why = "a tall panel " + q; }
                }
            }
            var errs = Layout.Check(inParts, w, h, d).Concat(ShelfLayout.CheckOutside(outParts, w, h, d)).Where(e => !e.StartsWith("duplicate") && !e.Contains("parts > budget")).ToList();
            Check(errs.Count == 0, $"RULE crate unit {s}: vanilla part names only, inside the footprint / lean-to" + (errs.Count > 0 ? " [" + errs[0] + "]" : ""));
            Check(exact && inBay && names, $"RULE crate unit {s}: per bay 2 posts + a board a level (none on the inside floor) + front side + 1 cheek, all low, all within the bay" + (exact && inBay && names ? "" : " [" + why + "]"));
        }
        // The heap.
        bool allIn = true, apart = true, turned = true, layered = true, counts = true;
        foreach (var (sx, sy, sz, ax) in new[] { (1.0f, 0.385f, 0.5f, true), (0.5f, 0.385f, 1.0f, false), (1.0f, 0.3f, 0.6f, true) })
            for (int n = 1; n <= 8; n++)
            {
                var B = CabinetArrange.Boxes(CabinetArrange.Crate, n, sx, sy, sz, ax);
                if (B.Count != n) counts = false;
                for (int i = 0; i < B.Count; i++)
                {
                    var b = B[i];
                    if (Math.Abs(b.Cx) + b.Sx / 2f > sx / 2f + 1e-3f || Math.Abs(b.Cz) + b.Sz / 2f > sz / 2f + 1e-3f || Math.Abs(b.Cy) + b.Sy / 2f > sy / 2f + 1e-3f) allIn = false;
                    for (int j = 0; j < i; j++)
                    {
                        var o = B[j];
                        if (Math.Abs(b.Cx - o.Cx) < (b.Sx + o.Sx) / 2f - 1e-3f && Math.Abs(b.Cz - o.Cz) < (b.Sz + o.Sz) / 2f - 1e-3f && Math.Abs(b.Cy - o.Cy) < (b.Sy + o.Sy) / 2f - 1e-3f) apart = false;
                        if (Math.Abs(b.Yaw - o.Yaw) < 1e-3f && i < CabinetArrange.CrateYaws.Length) turned = false;
                    }
                    if (n > 4 && i >= 4 && b.Cy <= B[0].Cy + 1e-3f) layered = false;
                }
            }
        Check(counts && allIn && apart, "RULE crate heap: n copies -> n boxes inside the crate's room, none overlapping (1..8, both runs)");
        Check(turned && layered, "RULE crate heap: every copy turned differently from the others; a fifth and later copy lies on the first layer");
        Check(CabinetArrange.Boxes(CabinetArrange.Lie, 2, 1f, 0.4f, 0.5f, true).All(b => b.Yaw == 0f), "crate heap: the other arrangements keep yaw 0 (unchanged look)");
        Check(CabinetFamilies.For("Raspberry", "produce", null, false, true, true) == CabinetFamilies.ProduceCrate && CabinetFamilies.For("Raspberry", "produce", null, false, true, false) == CabinetFamilies.Larder
            && CabinetFamilies.For("TurnipSeeds", "seeds", null, false, true, true) == CabinetFamilies.ProduceCrate && CabinetFamilies.For("TurnipSeeds", "seeds", null, false, true, false) == null
            && CabinetFamilies.For("Onion", "produce", null, false, true, true) == CabinetFamilies.Larder && CabinetFamilies.For("Raspberry", "produce", p => "Produce Crates", true, true, true) == CabinetFamilies.ProduceCrate
            && CabinetFamilies.For("Raspberry", "produce", p => "Produce Crates", true, true, false) == CabinetFamilies.Larder && CabinetFamilies.For("Bronze", "metal", null, false, true, true) == CabinetFamilies.MetalRack,
            "RULE crate route: with crates on, a crate kind takes the produce crate before the section or store route; bunch kinds and other sections as before; crates off = the old route");
    }

    // Bunches: n sub-boxes inside the hook box, full height (hung from the top), each a Share of the width, on a ring, facing outward.
    static void Bunches(Action<bool, string> Check)
    {
        bool allIn = true, full = true, counts = true, ring = true, faces = true;
        foreach (int n in new[] { 1, 2, 3, 4, 5, 6, 9 })
        {
            var B = BunchArrange.Boxes(n, HookPlan.HookW, HookPlan.HookH, HookPlan.HookW);
            int want = Math.Max(StoreKinds.BunchMin, Math.Min(StoreKinds.BunchMax, n));
            if (B.Count != want) counts = false;
            foreach (var b in B)
            {
                if (Math.Abs(b.Cx) + b.Sx / 2f > HookPlan.HookW / 2f + 1e-3f || Math.Abs(b.Cz) + b.Sz / 2f > HookPlan.HookW / 2f + 1e-3f) allIn = false;
                if (Math.Abs(b.Sy - HookPlan.HookH) > 1e-4f || Math.Abs(b.Cy) > 1e-4f) full = false;
                float r = (float)Math.Sqrt(b.Cx * b.Cx + b.Cz * b.Cz);
                if (Math.Abs(r - BunchArrange.Ring * HookPlan.HookW / 2f) > 1e-3f) ring = false;
                float ang = (float)(Math.Atan2(b.Cx, b.Cz) * 180 / Math.PI);
                if (Math.Abs(Math.IEEERemainder(ang - b.Yaw, 360.0)) > 1e-2) faces = false;
            }
        }
        Check(counts, "RULE bunch: n copies clamped to 2..6 sub-boxes (1 -> 2: never one alone; 9 -> 6)");
        Check(allIn && full, "RULE bunch: every copy inside the hook's box, the box's full height (hung from the peg)");
        Check(ring && faces, "RULE bunch: copies on a tight ring (Ring x half-width) facing outward, so they overlap like a tied bunch");
        Check(BunchArrange.Boxes(3, 0f, 1f, 1f).Count == 0, "bunch: an empty box gives no copies");
    }

    // Hook rules: bottom at least HeadClear (1.9 m) above the floor top in every size that has hooks; no hook within AisleCentreClear of
    // its aisle's centre line; the storehouse keeps hooks; the counts of this round.
    static void HookRules(Action<bool, string> Check)
    {
        Check(Math.Abs(HookPlan.HeadClear - 1.9f) < 1e-6f && Math.Abs(HookPlan.AisleCentreClear - 0.25f) < 1e-6f, "RULE hooks: head clearance 1.9 m above the floor top; 0.25 m clear of an aisle's centre line");
        Check(!HookPlan.HeadRoom(1.99f) && HookPlan.HeadRoom(2.0f), "RULE hooks head room: a bottom of 1.99 m above the base (1.89 above the floor top) is refused; 2.00 (1.90) passes");
        var counts = new Dictionary<Size, int>();
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var H = HookPlan.Hooks(s, w, h, d, Lid(w, h));
            counts[s] = H.Count;
            var racks = ShelfLayout.Racks(s, w, h, d);
            bool high = true, offCentre = true, side = true; string why = null;
            foreach (var k in H)
            {
                if (k.Cy - k.Sy / 2f < Layout.FloorT + HookPlan.HeadClear - 1e-3f) { high = false; why = $"bottom {k.Cy - k.Sy / 2f:F2}"; }
                if (HookPlan.OverAisleCentre(racks, k.Cx, k.Cz, w)) { offCentre = false; why = $"hook at x {k.Cx:F2} z {k.Cz:F2} over the aisle centre"; }
                // The aisle the hook is over: its centre is at least AisleCentreClear away.
                float wall = w / 2f - Layout.ColT, left = -wall, right = wall;
                foreach (var r in racks) { if (!r.AlongZ || k.Cz < r.Z0 || k.Cz > r.Z1) continue; if (r.X1 <= k.Cx + 1e-4f) left = Math.Max(left, r.X1); if (r.X0 >= k.Cx - 1e-4f) right = Math.Min(right, r.X0); }
                if (Math.Abs(k.Cx - (left + right) / 2f) < HookPlan.AisleCentreClear - 1e-3f) { side = false; why = $"hook at x {k.Cx:F2} is {Math.Abs(k.Cx - (left + right) / 2f):F2} from its aisle centre {(left + right) / 2f:F2}"; }
            }
            Check(high, $"RULE hooks {s}: every bunch's bottom at least {HookPlan.HeadClear} m above the floor top" + (high ? "" : " [" + why + "]"));
            Check(offCentre && side, $"RULE hooks {s}: no hook within {HookPlan.AisleCentreClear} m of the centre line of the aisle it hangs over" + (offCentre && side ? "" : " [" + why + "]"));
            if (H.Count > 0) System.Console.WriteLine($"  hooks {s}: {H.Count} at x = {string.Join(" ", H.Select(k => k.Cx).Distinct().OrderBy(x => x).Select(x => x.ToString("F2")))}; bottom {H[0].Cy - H[0].Sy / 2f:F2} m; racks at x = {string.Join(" ", racks.Where(r => r.AlongZ).Select(r => $"[{r.X0:F2},{r.X1:F2}]"))}");
        }
        Check(counts[Size.Shed] == 0 && counts[Size.Storehouse] > 0 && counts[Size.Warehouse] > 0, $"RULE hooks: the shed has none, the storehouse and warehouse keep hooks (got {counts[Size.Shed]} / {counts[Size.Storehouse]} / {counts[Size.Warehouse]})");
        Check(counts[Size.Storehouse] == 8 && counts[Size.Warehouse] == 24, $"hooks this round: Storehouse 8, Warehouse 24 (got {counts[Size.Storehouse]} / {counts[Size.Warehouse]}; wow-r2 had 12 / 40 incl. the aisle centres)");
        // The storehouse's hooks: bottom 1.92 m above the base (1.82 above the 0.1 floor top: refused) -> the rule needs 2.0; check the real number.
        var sh = HookPlan.Hooks(Size.Storehouse, 6, 4, 8, Lid(6, 4));
        Check(sh.Count == 0 || sh[0].Cy - sh[0].Sy / 2f >= Layout.FloorT + HookPlan.HeadClear - 1e-3f, $"hooks Storehouse: bottom at {(sh.Count > 0 ? sh[0].Cy - sh[0].Sy / 2f : 0):F2} m above the base");
        // The aisle rule on its own, on the warehouse's racks: the centre of the left aisle is refused, a point by the left rack passes;
        // a point over the back rack's zone with no z-overlapping side racks uses the walls.
        var wr = ShelfLayout.Racks(Size.Warehouse, 10, 6, 12);
        var leftRack = wr.First(r => r.Name == "left"); var island = wr.First(r => r.Name == "island0-");
        float mid = (leftRack.X1 + island.X0) / 2f, zc = (island.Z0 + island.Z1) / 2f;
        Check(HookPlan.OverAisleCentre(wr, mid, zc, 10) && !HookPlan.OverAisleCentre(wr, leftRack.X1 + 0.2f, zc, 10) && !HookPlan.OverAisleCentre(wr, mid + HookPlan.AisleCentreClear + 0.01f, zc, 10),
            "RULE hooks aisle: the middle of the aisle between the left rack and the first island is refused; by the rack, or past the clearance, passes");
    }

    // The planner: crates first for crate kinds (berries, seeds), only bunch kinds hang, bunches never fewer than two copies in the plan's
    // signature, no kind unshown that was shown before (never worse), every count kept, both switches off = wow-r2's plan exactly on the
    // 24 fixtures and on the produce-heavy indexes; the crosshair table names every crate cell and every hook.
    static void Planner(Action<bool, string> Check)
    {
        int worse = 0, cases = 0, lost = 0; string first = null;
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d);
            var H = HookPlan.Hooks(s, w, h, d, Lid(w, h));
            foreach (int scale in new[] { 50, 500, 5000 })
            {
                var items = UnitTests.Mixed(top).ToList(); items.AddRange(Produce(scale));
                var idx = Index(items);
                foreach (bool lists in new[] { false, true })
                {
                    CabinetMap map = null;
                    var routeNew = ShownRules.CabinetLookup(true, map, true); var routeOld = ShownRules.CabinetLookup(true, map, false);
                    var exNew = ShownRules.ExtrasFor(true, true, 29, true, 70, true, H.Count, true); var exOld = ShownRules.ExtrasFor(true, true, 29, true, 70, true, H.Count, false);
                    var plan = UnitPlanner.Plan(idx, runs, top, 1, top, routeNew, exNew);
                    var old = UnitPlanner.Plan(idx, runs, top, 1, top, routeOld, exOld);
                    var b97 = UnitPlanner.Plan(idx, runs, top, 1, top, ShownRules.CabinetLookup(true, map), ShownRules.ExtrasFor(true, true, 29, true, 70, true, H.Count));
                    cases++;
                    if (plan.NotShownKinds > old.NotShownKinds) { worse++; first ??= $"{s} scale {scale}: {plan.NotShownKinds} > {old.NotShownKinds}"; }
                    if (plan.Sections.Sum(g => g.Shown) + plan.NotShownKinds != idx.Models) lost++;
                    if (scale == 500 && !lists)
                    {
                        // Crate kinds are in produce crates, never on hooks; bunch kinds hang (while hooks last) or stay in the larder.
                        var hung = plan.Hooks.Select(x => x.Prefab).ToList();
                        Check(hung.All(p => StoreKinds.Classify("produce", p) == StoreClass.Bunch) && !hung.Contains("Raspberry") && !hung.Contains("TurnipSeeds") && !hung.Contains("Mushroom"), $"RULE planner {s}: nothing but bunch kinds hangs (hung: {string.Join(",", hung)})");
                        // The crate GROUP ("<section>/producecrate"): in the shed its bays may fall back to a shelf (fewer bays); in the
                        // storehouse and warehouse they are drawn as crates.
                        var crateCells = plan.Bays.Where(b => b.SectionId != null && b.SectionId.EndsWith("/" + CabinetFamilies.ProduceCrate)).SelectMany(b => b.Cells).ToList();
                        var crated = crateCells.Select(c => c.Prefab).Distinct().ToList();
                        if (s != Size.Shed) Check(plan.Bays.Any(b => b.Type == CabinetFamilies.ProduceCrate) && plan.Bays.Where(b => b.SectionId != null && b.SectionId.EndsWith("/" + CabinetFamilies.ProduceCrate)).All(b => b.Type == CabinetFamilies.ProduceCrate), $"RULE planner {s}: the crate groups are drawn as produce crates");
                        Check(H.Count == 0 || (plan.Hooks.Count > 0 && hung.Contains("Barley")), $"RULE planner {s}: barley (most plentiful bunch kind) hangs where there are hooks ({plan.Hooks.Count} hooks)");
                        Check(crated.Contains("Raspberry") && crated.Contains("TurnipSeeds") && crated.Contains("PT_Snowberries") && crated.Contains("Mushroom") && !crated.Contains("Barley"),
                            $"RULE planner {s}: berries (incl. a modded one), seeds and mushrooms are in produce crates, bunch kinds are not (crated: {crated.Count} kinds)");
                        Check(crateCells.All(c => c.Models >= 1 && c.Models <= 6), $"RULE planner {s}: a crate draws 1..6 copies");
                        Check(plan.BunchesOnly && !old.BunchesOnly, $"planner {s}: the plan carries the bunch switch");
                        // The off state pinned by what it draws, not only by a digest both sides share: no produce crate anywhere, and
                        // (where there are hooks) wow-r2's rule hangs the most plentiful seed kind too.
                        Check(!old.Bays.Any(b => b.Type == CabinetFamilies.ProduceCrate) && !old.Bays.Any(b => b.SectionId != null && b.SectionId.Contains(CabinetFamilies.ProduceCrate)) && (H.Count == 0 || old.Hooks.Any(x => x.Prefab == "TurnipSeeds")),
                            $"RULE switches off {s}: no produce crate is planned and seeds hang as in wow-r2 (hung: {string.Join(",", old.Hooks.Select(x => x.Prefab))})");
                        // Crosshair table: every crate cell and every hook has a named box.
                        var infos = ShelfLayout.BayInfos(runs); var places = ShelfLayout.Places(runs);
                        var tbl = PickTableBuild.From(plan, infos, places, idx, null, GableMounts.For(s, w, h, d, Lid(w, h)), RafterPlan.Segments(s, w, h, d, Lid(w, h)), H);
                        int named = tbl.Boxes.Count(b => b.Token != null && b.Token.Length > 0);
                        Check(tbl.Boxes.Count >= crateCells.Count + plan.Hooks.Count && named == tbl.Boxes.Count && crated.All(p => tbl.Boxes.Any(b => b.Prefab == p)) && hung.All(p => tbl.Boxes.Any(b => b.Prefab == p)),
                            $"RULE label {s}: the crosshair table names every crate cell and every hung bunch ({tbl.Boxes.Count} boxes, {named} with a name)");
                    }
                    // Switches off = wow-r2's calls (the 6/7-argument overloads) give the same digest.
                    if (CabinetPlanTests.Digest(old) != CabinetPlanTests.Digest(b97)) { worse += 1000; first ??= $"{s} scale {scale}: off-switch digest differs"; }
                    break;   // `lists` true needs a CabinetMap with stores; the route with a store is covered in CrateUnit
                }
            }
        }
        Check(worse == 0, $"RULE never worse ({cases} produce-heavy cases, 3 sizes x 3 scales): never more kinds not shown than with wow-r2's hooks and routes, and both switches off = wow-r2's plan (bad {worse}{(first == null ? "" : ", first " + first)})");
        Check(lost == 0, $"RULE no count lost ({cases} cases): shown + not shown = kinds");
        // All new switches off on the 24 fixtures: digest-equal to the 7-argument calls.
        int diff = 0, n = 0;
        foreach (var (name, idx, runs, top, mps) in CabinetPlanTests.Fixtures())
        {
            n++;
            var a = UnitPlanner.Plan(idx, runs, top, mps, top, ShownRules.CabinetLookup(true, null), ShownRules.ExtrasFor(true, true, 29, true, 70, true, 40));
            var b = UnitPlanner.Plan(idx, runs, top, mps, top, ShownRules.CabinetLookup(true, null, false), ShownRules.ExtrasFor(true, true, 29, true, 70, true, 40, false));
            if (CabinetPlanTests.Digest(a) != CabinetPlanTests.Digest(b) || a.ExtrasSignature != b.ExtrasSignature) diff++;
        }
        Check(diff == 0, $"RULE switches off: Produce crates and Bunches on hooks off -> wow-r2's plan field for field on {n} fixtures ({diff} differ)");
        // The bunch signature: more units of a hung kind (a copy more in the bunch) moves the extras signature; the same units do not.
        var sh = ShelfLayout.Runs(Size.Storehouse, 6, 4, 8); var hooks = HookPlan.Hooks(Size.Storehouse, 6, 4, 8, Lid(6, 4));
        var i1 = Index(new[] { F("Onion", "Material", 50, 50, "produce"), F("Onion", "Material", 50, 50, "produce") });
        var i2 = Index(new[] { F("Onion", "Material", 50, 50, "produce"), F("Onion", "Material", 50, 50, "produce"), F("Onion", "Material", 50, 50, "produce"), F("Onion", "Material", 50, 50, "produce"), F("Onion", "Material", 10, 50, "produce") });
        var p1 = UnitPlanner.Plan(i1, sh, 1200, 1, 1200, ShownRules.CabinetLookup(true, null, true), ShownRules.ExtrasFor(true, false, 0, false, 0, true, hooks.Count, true));
        var p2 = UnitPlanner.Plan(i2, sh, 1200, 1, 1200, ShownRules.CabinetLookup(true, null, true), ShownRules.ExtrasFor(true, false, 0, false, 0, true, hooks.Count, true));
        Check(p1.Hooks.Count == 1 && p2.Hooks.Count == 1 && p1.ExtrasSignature != p2.ExtrasSignature && StoreKinds.BunchCopies(p1.Hooks[0].Total) == 2 && StoreKinds.BunchCopies(p2.Hooks[0].Total) == 3,
            "RULE bunch signature: 100 onions hang as 2 copies, 210 as 3; the extras signature moves with the copy count (so the hooks are redrawn)");
    }
}
