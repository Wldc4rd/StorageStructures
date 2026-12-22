// Section units (round 11): the racks divided into 1 m x 1 m sections, a catalogue of modular units of whole sections, a packer from
// the stock to placed units, deposits to generic shelving with periodic restructuring, drawing and picking per unit. OFF = round 10's
// plan and drawing exactly.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class R11Tests
{
    public static void Run(Action<bool, string> Check)
    {
        Switch(Check);
        Grid(Check);
        FurniturePin(Check);
        Catalogue(Check);
        Poses(Check);
        Packer(Check);
        Restructure(Check);
        Picking(Check);
        Counts(Check);
        Glue(Check);
        ShieldReach(Check);
        BrightForced(Check);
    }

    // Step 6: the test owed from round 10 (a reviewer's mutant dropped the lean's reach from a leaning shield's depth offset and every
    // test passed). A shield leaning `tilt` degrees with its top on the board has its FOOT forward of the board by its height's sine:
    // the gap between the cell's back face and the shield box's back face equals hFull x sin(tilt), over every weapon-rack cell of every
    // size, alone and paired; a shield whose lean was cut to zero stands at the board.
    static void ShieldReach(Action<bool, string> Check)
    {
        var t = UnitTypes.Get(CabinetFamilies.WeaponRack);
        bool reachOk = true, anyLean = false; string why = null; int poses = 0;
        foreach (var (s, w, h, d, _) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d); var infos = ShelfLayout.BayInfos(runs); var pls = ShelfLayout.Places(runs);
            foreach (var bi in infos)
            {
                var run = runs[bi.RackIndex];
                for (int cell = 0; cell < UnitTypes.CellsPerBay(t, run.Levels); cell++)
                {
                    var p = ShelfLayout.CellPlace(pls, bi, t.CellsPerLevel, cell, t.CellFillH);
                    float sx = p.Sx * 0.9f, sy = p.Sy * 0.9f, sz = p.Sz * 0.9f;
                    bool ax = CabinetArrange.RunAlongX(p.Yaw);
                    double r = p.Yaw * Math.PI / 180.0; float f = ax ? (float)Math.Round(Math.Cos(r)) : (float)Math.Round(Math.Sin(r)); if (f == 0f) f = 1f;
                    float dep = ax ? sz : sx, len = ax ? sx : sz;
                    foreach (int side in new[] { 0, 1, -1 })
                        foreach (bool second in new[] { false, true })
                        {
                            var L = WeaponPose.ShieldLean(1, sx, sy, sz, p.Yaw, ScrollRack.Seed("ShieldTest", bi.Bay, cell), side, second);
                            if (L.Count != 1) { reachOk = false; why = why ?? "no box"; continue; }
                            var q = L[0]; poses++;
                            float thick = ax ? q.Sz : q.Sx, c = ax ? q.Cz : q.Cx;
                            float backGap = (dep / 2f) - (-f * c) - thick / 2f;   // from the cell's back face to the box's back face
                            float wdt = Math.Min(WeaponPose.ShieldMaxW, len * 0.8f), hFull = Math.Min(sy * WeaponPose.ShieldH, wdt);
                            float lean = Math.Abs(q.Tilt), reach = hFull * (float)Math.Sin(lean * Math.PI / 180.0);
                            if (lean > 1f) anyLean = true;
                            if (Math.Abs(backGap - reach) > 1e-3f) { reachOk = false; why = why ?? $"{s} cell {cell} side {side}: gap {backGap:F3} vs reach {reach:F3} at lean {lean:F1}"; }
                        }
                }
            }
        }
        Check(reachOk && anyLean && poses > 1000, $"RULE shield reach: a leaning shield's foot stands forward of the board by hFull x sin(lean) over {poses} poses (its top on the board, not its foot) ({why ?? "ok"})");
    }

    // Step 6: the bright-detail line forced whatever the trigger says, for a kind whose shown copy's FINAL colour (after the cap) times its
    // texture average is still over the threshold, whose material has no main colour the cap can reach, or whose texture could not be
    // measured while its main colour is bright; the line now carries the float properties named like metal or gloss (a reflective surface
    // reads bright under the sky with a dark albedo, which no colour cap reaches).
    static void BrightForced(Action<bool, string> Check)
    {
        Check(BrightCap.ForceDetail(true, 0.5f, 0.6f, 0.6f) == false && BrightCap.ForceDetail(true, 0.5f, 0.7f, 0.6f) && BrightCap.ForceDetail(false, 0.5f, 0.3f, 0.6f) && BrightCap.ForceDetail(true, null, 0.9f, 0.6f) && !BrightCap.ForceDetail(true, null, 0.4f, 0.6f) && !BrightCap.ForceDetail(true, 0.9f, 0.9f, 1f),
            "RULE bright forced: the line is forced when the final brightness is over the cap, when the material has no main colour, or when the texture is unmeasured and the main colour is bright; never with the cap off");
        Check(BrightCap.IsReflectProp("_Metallic") && BrightCap.IsReflectProp("_Glossiness") && BrightCap.IsReflectProp("_Smoothness") && BrightCap.IsReflectProp("_MetalGloss") && !BrightCap.IsReflectProp("_Cutoff") && !BrightCap.IsReflectProp(null),
            "RULE bright line: float properties named like metal, gloss or smooth are listed");
        string line = BrightCap.DetailLine("QuickSilver", "model", "Standard", 1, new List<(string, float, float, float, float)> { ("_Color", 0.9f, 0.9f, 0.9f, 1f) }, new[] { "_NORMALMAP" }, 0.8f, 0.72f, 0.6f, new List<(string, float)> { ("_Metallic", 1f), ("_Glossiness", 0.95f) }, true);
        Check(line.StartsWith("Shown bright detail: 'QuickSilver'") && line.Contains("_Metallic=1.00") && line.Contains("_Glossiness=0.95") && line.Contains("FORCED"), "RULE bright line: carries the metal and gloss values and says FORCED [" + line + "]");
        string look = System.IO.File.ReadAllText(R4Tests.Src("Display/ItemLook.cs"));
        Check(look.Contains("BrightCap.ForceDetail(") && look.Contains("BrightCap.IsReflectProp(") && look.Contains("brightForce.Add(Prefab)"), "glue: the presenter forces the line from the cap pass (the final colour) and lists the reflect properties");
    }

    // Step 5: picking. In section mode every shown kind (every cell of every unit) has a pick box; the box lies inside the unit's
    // rectangle and the footprint; no two boxes of different kinds overlap; every extra place is named as before.
    static void Picking(Action<bool, string> Check)
    {
        foreach (var fixture in new[] { ("Loose", R7Tests.Loose()), ("Variety", UnitTests.Variety(2400)) })
        {
            var sz = UnitTests.Sizes[2];
            var (plan, bay, grid, idx) = Both(fixture.Item2, sz);
            float lid = ShelfLayout.LevelY(ShelfLayout.Levels(sz.w, sz.h) - 1) + ShelfLayout.SlotH;
            var mounts = GableMounts.For(sz.s, sz.w, sz.h, sz.d, lid); var segs = RafterPlan.Segments(sz.s, sz.w, sz.h, sz.d, lid); var hooks = HookPlan.Hooks(sz.s, sz.w, sz.h, sz.d, lid);
            var t = PickTableBuild.FromSections(plan, bay, idx, null, mounts, segs, hooks, sz.s, null, true);
            var shownKeys = plan.Units.SelectMany(u => u.Cells).Select(c => c.Key).Distinct().ToList();
            var named = new HashSet<string>(t.Boxes.Select(b => b.Key));
            Check(shownKeys.All(k => named.Contains(k)) && t.Boxes.Count == plan.CellCount + bay.Mounts.Count + bay.Rafters.Count + bay.Hooks.Count,
                $"RULE picking ({fixture.Item1}): every shown kind is named ({shownKeys.Count} kinds, {t.Boxes.Count} boxes = {plan.CellCount} cells + {bay.Mounts.Count + bay.Rafters.Count + bay.Hooks.Count} extra places)");
            bool inside = true, inUnit = true; string why = null;
            var cellBoxes = t.Boxes.Take(plan.CellCount).ToList();
            int bi = 0;
            foreach (var u in plan.Units)
                foreach (var c in u.Cells)
                {
                    var b = cellBoxes[bi++];
                    var r = grid.Runs[u.Run];
                    float lim = sz.w / 2f + (r.Outside ? ShelfLayout.LeanDepth : 0f);
                    if (Math.Abs(b.Cx) + b.Sx / 2f > lim + 1e-3f || Math.Abs(b.Cz) + b.Sz / 2f > sz.d / 2f + 1e-3f || b.Cy + b.Sy / 2f > SectionGrid.TopOf(r, sz.w, sz.h) + 1e-3f) { inside = false; why = why ?? $"{u.SpecId} at {u.PlaceKey}: {b.Cx:F2},{b.Cy:F2},{b.Cz:F2}"; }
                    // Inside the unit's rectangle along the run and up (a strip board: within the strip).
                    float a = r.AlongZ ? b.Cz : b.Cx, ah = (r.AlongZ ? b.Sz : b.Sx) / 2f;
                    float a0 = r.AlongZ ? r.Z1 - (u.Col + u.Wide) * SectionGrid.SectionW : r.X0 + u.Col * SectionGrid.SectionW, a1 = a0 + u.Wide * SectionGrid.SectionW;
                    float y0 = u.Strip ? grid.Strips[u.Run].Y0 : r.BaseY + u.Row * SectionGrid.SectionH, y1 = u.Strip ? y0 + grid.Strips[u.Run].H : y0 + u.Tall * SectionGrid.SectionH;
                    if (a - ah < a0 - 1e-3f || a + ah > a1 + 1e-3f || b.Cy - b.Sy / 2f < y0 - 1e-3f || b.Cy + b.Sy / 2f > y1 + 1e-3f) { inUnit = false; why = why ?? $"{u.SpecId} at {u.PlaceKey}: box {a - ah:F2}..{a + ah:F2} x {b.Cy - b.Sy / 2f:F2}..{b.Cy + b.Sy / 2f:F2} vs {a0:F2}..{a1:F2} x {y0:F2}..{y1:F2}"; }
                }
            Check(inside && inUnit, $"RULE picking ({fixture.Item1}): every cell's pick box inside the footprint and its unit's own rectangle ({why ?? "ok"})");
            int overlaps = 0;
            for (int i = 0; i < cellBoxes.Count; i++) for (int j = i + 1; j < cellBoxes.Count; j++)
                {
                    var a = cellBoxes[i]; var b = cellBoxes[j];
                    if (a.Key == b.Key) continue;
                    if (Math.Abs(a.Cx - b.Cx) < (a.Sx + b.Sx) / 2f - 1e-3f && Math.Abs(a.Cy - b.Cy) < (a.Sy + b.Sy) / 2f - 1e-3f && Math.Abs(a.Cz - b.Cz) < (a.Sz + b.Sz) / 2f - 1e-3f) overlaps++;
                }
            Check(overlaps == 0, $"RULE picking ({fixture.Item1}): no two kinds' pick boxes overlap ({overlaps})");
        }
    }

    // Renderer and material counts for a full warehouse before (bays, round 10) and after (sections), as R7Tests.CountsOf counts:
    // furniture parts, per-cell parts, one renderer per copy, lamps. Section units draw the racks' modular furniture per unit, so the
    // furniture count rises where a 6-level bay becomes three 2-level units; stated, bounded.
    public static (int parts, int cellParts, int copies) SectionCountsOf(SectionPlan plan, Size s)
    {
        var st = Layout.StyleOf(s); int parts = 0, cellParts = 0, copies = 0;
        foreach (var u in plan.Units)
        {
            if (u.Cells.Count == 0) continue;
            var spec = SectionCatalogue.Get(u.SpecId); var t = UnitTypes.Get(spec.Draw);
            var run = u.UnitRun(plan.Grid); var runs1 = new List<Rack> { run };
            var places = ShelfLayout.Places(runs1); var infos = ShelfLayout.BayInfos(runs1);
            int perBay = run.Levels * t.CellsPerLevel;
            for (int bi = 0; bi < infos.Count; bi++) if (bi == 0 || u.Cells.Any(c => c.Cell / perBay == bi)) parts += UnitTypes.BayParts(t, run, bi, st).Count;
            foreach (var c in u.Cells)
            {
                int bi = c.Cell / perBay, inBay = c.Cell % perBay;
                var p = ShelfLayout.CellPlace(places, infos[bi], t.CellsPerLevel, inBay, t.CellFillH);
                uint seed = ScrollRack.Seed(c.Prefab, PickTableBuild.UnitSeed(u, bi), inBay);
                if (t.Arrange == CabinetArrange.Scroll) { cellParts += ScrollRack.RollParts(ScrollRack.RollsVaried(c.Stacks, seed), p.Sx, p.Sy, p.Sz, p.Yaw, seed).Count + 2; continue; }
                if (FamilyShelf.IsFamily(t.Arrange)) cellParts += FamilyShelf.Vessel(t.Arrange, p.Sx * 0.9f, p.Sy * 0.9f, p.Sz * 0.9f, p.Yaw, seed).Count;
                if (t.Arrange == SectionArrange.Rolled) { cellParts += SectionPose.Rolls(c.Models); continue; }
                if (StoreUnits.IsArrange(t.Arrange)) { cellParts += StoreUnits.Vessel(t.Id, c.Prefab, p.Sx, p.Sy, p.Sz, p.Yaw, seed).Count; copies += StoreUnits.Copies(t.Id, c.Prefab, Math.Max(1, Math.Min(8, c.Models)), p.Sx, p.Sy, p.Sz, p.Yaw, seed).Count; continue; }
                copies += Math.Max(1, Math.Min(8, c.Models));
            }
        }
        return (parts, cellParts, copies);
    }

    static void Counts(Action<bool, string> Check)
    {
        var sz = UnitTests.Sizes[2];
        foreach (var fixture in new[] { ("Loose", R7Tests.Loose()), ("Variety", UnitTests.Variety(sz.top)) })
        {
            var (plan, bay, grid, idx) = Both(fixture.Item2, sz);
            var runs = ShelfLayout.Runs(sz.s, sz.w, sz.h, sz.d);
            var a = R7Tests.CountsOf(bay, runs, sz.s, sz.w, sz.h, sz.d); var b = SectionCountsOf(plan, sz.s);
            int ra = a.parts + a.cellParts + a.copies + a.lamps, rb = b.parts + b.cellParts + b.copies + a.lamps;
            System.Console.WriteLine($"  counts full warehouse ({fixture.Item1}), bays -> sections: furniture {a.parts} -> {b.parts}, cell parts {a.cellParts} -> {b.cellParts}, copies {a.copies} -> {b.copies}, lamps {a.lamps}; renderers (floor) {ra} -> {rb} ({(rb - ra) * 100.0 / Math.Max(1, ra):F1} %)");
            // Bound: at most 25 % more renderers than the bay drawing on the same stock (measured 17.6 % Loose, 15.4 % Variety). Reason,
            // said plainly: in section mode EVERY generic shelf in use draws its own boards and two posts (a bay drew six boards and two
            // posts for twelve cells), and the dresser and the stand add drawer lines and a foot rail. The bays' drawing is unchanged with
            // the switch off.
            Check(rb <= ra * 1.25, $"RULE frame cost ({fixture.Item1}): section units draw at most 25 % more renderers than the bays ({ra} -> {rb})");
        }
        // Materials: section mode adds no material kind: the rolled cloth uses the kind's baked cloth (bounded at 48 + shared), the rolls
        // the parchment material, the furniture the vanilla parts' own; said in RESULTS from the code.
    }

    // The presenter's section-mode glue (a source read, as the earlier rounds pin their glue): the switch gates SectionMode.On, a repack
    // only when RestructureRule.Due, else RestructureRule.Patch; only changed units rebuilt; the pick table from the section plan; the
    // restructure line behind the dev switch; the new arrangements drawn by SectionPose; the mode flip clears the other mode's drawing.
    static void Glue(Action<bool, string> Check)
    {
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs")), bind = System.IO.File.ReadAllText(R4Tests.Src("Display/IndexBinding.cs"));
        Check(pres.Contains("bool sections = SectionMode.On(DisplayConfig.SectionUnits != null && DisplayConfig.SectionUnits.Value, cabinets);") && bind.Contains("\"Section units\", true") && bind.Contains("\"Restructure seconds\", StorageStructures.Logic.RestructureRule.DefaultSeconds"),
            "glue: [Display] Section units (default on) gates section mode with Cabinets; [Display] Restructure seconds defaults to the rule's 60");
        Check(pres.Contains("bool repacked = RestructureRule.Due(Time.time, lastRepack, seconds, changedSince, shownSections != null);") && pres.Contains("next = SectionPlanBuild.Guarded(grid, kinds, kindsPlain, mps, CapFor(container, mps), shownSections);") && pres.Contains("else next = RestructureRule.Patch(shownSections, shownSections != null && shownSections.StoreUnitsGuarded ? kindsPlain ?? kinds : kinds, mps, CapFor(container, mps));"),
            "glue: a repack over the previous plan only when due, else the patch (deposits to generic shelving)");
        Check(pres.Contains("var (draw, clear) = SectionPlan.ChangedUnits(shownSections, next);") && pres.Contains("foreach (var k in clear) if (unitRoots.TryGetValue(k, out var r)) { Destroy(r.gameObject); unitRoots.Remove(k); }") && pres.Contains("foreach (var k in draw) if (byKey.TryGetValue(k, out var u)) made += RebuildUnit(u);"),
            "glue: only the units whose place or contents moved are rebuilt; the places that lost their unit are emptied");
        Check(pres.Contains("if (Plugin.DevCommandsOn && shownSections != null && (moved > 0 || next.Fresh)) Plugin.Log.LogInfo(RestructureRule.Line(moved, pms, next.Fresh));"), "glue: 'Shown restructure:' line behind the dev switch, on a repack that moved a unit");
        Check(pres.Contains("if (sections) PickTableBuild.FromSections(shownSections, plan, idx, Picks, runs.Mounts, runs.Segments, runs.Hooks, def.Size, boxed, irregular);"), "glue: the pick table from the section plan in section mode");
        Check(pres.Contains("if (type.Arrange == SectionArrange.Rolled)") && pres.Contains("SectionPose.RolledCloth(models, box.x, box.y, box.z, yaw, seed)") && pres.Contains("if (type.Arrange == SectionArrange.Stand)") && pres.Contains("SectionPose.ShieldRail(n, fb.x, fb.y, fb.z, p.Yaw, rs)"),
            "glue: the dresser's rolled cloth and the stand's shield rail are drawn by SectionPose");
        Check(pres.Contains("made += DrawBay(br, run, bi, type, cells, places, infos[bi], PickTableBuild.UnitSeed(u, bi));") && pres.Contains("return DrawBay(br, run, bayInRun, UnitTypes.Get(bay.Type)"), "glue: a unit's bays and a building's bays are drawn by the one DrawBay");
        Check(pres.Contains("if (sections) { foreach (var br in bayRoots) for (int i = br.childCount - 1; i >= 0; i--) Destroy(br.GetChild(i).gameObject); shown = null; }") && pres.Contains("else { ClearUnits(); shownSections = null; }"), "glue: a flip of the switch clears the other mode's drawing and plans afresh");
    }

    // Step 4: deposits to generic shelving, periodic restructuring.
    static void Restructure(Action<bool, string> Check)
    {
        // Due: the first plan always; never without a change; 0 = every change; else after the interval.
        Check(RestructureRule.Due(0f, float.NegativeInfinity, 60, false, false) && !RestructureRule.Due(100f, 50f, 60, false, true) && RestructureRule.Due(100f, 50f, 0, true, true) && !RestructureRule.Due(100f, 50f, 60, true, true) && RestructureRule.Due(110f, 50f, 60, true, true) && !RestructureRule.Due(110f, 50f, 0, false, true),
            "RULE restructure due: first plan always; nothing changed = never; 0 s = on every change; else only when the interval has passed since the last repack");
        Check(RestructureRule.DefaultSeconds == 60, "RULE restructure: default 60 s");
        var wh = UnitTests.Sizes[2];
        var mix = new List<ItemFacts>();
        for (int i = 0; i < 6; i++) mix.Add(F("Sword" + i, "OneHandedWeapon", 1, 1));
        for (int i = 0; i < 3; i++) for (int k = 0; k < 6; k++) mix.Add(F("Bronze" + i, "Material", 30, 30, "bar"));
        for (int i = 0; i < 5; i++) mix.Add(F("ArmorX" + i, "Chest", 1, 1));
        mix.Add(F("Feathers", "Material", 30, 50));
        var (p0, b0, g0, i0) = Both(mix, wh);
        // A new kind deposited between repacks: shown at once on a generic cell, marked patched; no unit moves; its unit is not yet made.
        var dep = mix.ToList(); for (int i = 0; i < 4; i++) dep.Add(F("Scroll" + i, "Material", 1, 1, "modded"));
        var kinds = SectionPlanBuild.Kinds(Index(dep), Lookup, b0);
        var patched = RestructureRule.Patch(p0, kinds, 1, wh.top);
        var scrollCells = patched.Units.SelectMany(u => u.Cells.Select(c => (u, c))).Where(x => x.c.Key.StartsWith("Scroll")).ToList();
        Check(scrollCells.Count == 4 && scrollCells.All(x => x.u.SpecId == SectionCatalogue.Generic && x.c.Patched) && SectionPlan.UnitsMoved(p0, patched) == 0 && patched.OfSpec(SectionCatalogue.ScrollRack).Count() == 0,
            $"RULE deposit: 4 new scroll kinds show at once on generic shelf cells, marked patched ({scrollCells.Count}); no unit moved ({SectionPlan.UnitsMoved(p0, patched)}); no scroll rack yet");
        Check(patched.Units.Select(u => u.PlaceKey + u.SpecId).SequenceEqual(p0.Units.Select(u => u.PlaceKey + u.SpecId)), "RULE deposit: the patched plan keeps every unit at its place");
        // Only the generic units that took a kind are redrawn.
        var (draw, clear) = SectionPlan.ChangedUnits(p0, patched);
        Check(draw.Count >= 1 && draw.Count <= 4 && clear.Count == 0 && draw.All(k => patched.Units.First(u => u.PlaceKey == k).SpecId == SectionCatalogue.Generic), $"RULE deposit redraw: only the generic shelf(s) that took the deposit ({draw.Count}), nothing cleared");
        // Goods past their unit's room: more bar stacks than the metal rack stands for at this density -> the extra shows on a generic cell.
        int rackRoom = p0.OfSpec(SectionCatalogue.MetalRack).Sum(u => u.CellCount(SectionCatalogue.Get(SectionCatalogue.MetalRack))) * UnitTypes.Get(CabinetFamilies.BarPile).StacksPerCell * p0.Density;
        var flood = mix.ToList(); for (int i = 0; i < rackRoom; i++) flood.Add(F("Bronze0", "Material", 30, 30, "bar"));
        var fp = RestructureRule.Patch(p0, SectionPlanBuild.Kinds(Index(flood), Lookup, b0), 1, wh.top);
        var bronzeCells = fp.Units.SelectMany(u => u.Cells.Select(c => (u, c))).Where(x => x.c.Key == "Bronze0").ToList();
        Check(bronzeCells.Any(x => x.u.SpecId == SectionCatalogue.MetalRack) && bronzeCells.Any(x => x.u.SpecId == SectionCatalogue.Generic && x.c.Patched) && SectionPlan.UnitsMoved(p0, fp) == 0,
            $"RULE deposit: bars past the rack's room keep their pile and the rest shows on a generic cell, patched ({bronzeCells.Count(x => x.u.SpecId == SectionCatalogue.Generic)} generic cells); no unit moved");
        // A kind taken away empties its cells; nothing moves.
        var gone = mix.Where(f => f.Prefab != "ArmorX0").ToList();
        var gp = RestructureRule.Patch(p0, SectionPlanBuild.Kinds(Index(gone), Lookup, b0), 1, wh.top);
        Check(!gp.Units.SelectMany(u => u.Cells).Any(c => c.Key == "ArmorX0") && gp.Units.SelectMany(u => u.Cells).Count(c => c.Key.StartsWith("ArmorX")) == 4 && SectionPlan.UnitsMoved(p0, gp) == 0, "RULE take: a kind taken away leaves its cell empty, the dresser stays");
        // Nothing lost in a patch: every kind with a model is in a cell or counted.
        var allKinds = SectionPlanBuild.Kinds(Index(dep), Lookup, b0).Where(k => k.HasModel).Select(k => k.Key).ToHashSet();
        var inCells = patched.Units.SelectMany(u => u.Cells).Select(c => c.Key).ToHashSet();
        Check(allKinds.All(k => inCells.Contains(k)) || allKinds.Count(k => !inCells.Contains(k)) == patched.SectionNotShown.Values.Sum(), "RULE deposit: every kind is in a cell or counted (never silent)");
        // The repack, when due, puts the deposited kinds in their unit: a scroll rack appears, the patched cells leave the generic shelf.
        var rp = Both(dep, wh, p0).plan;
        Check(rp.OfSpec(SectionCatalogue.ScrollRack).Count() == 1 && rp.Units.SelectMany(u => u.Cells).Where(c => c.Key.StartsWith("Scroll")).All(c => !c.Patched && rp.Units.First(u => u.Cells.Contains(c)).SpecId == SectionCatalogue.ScrollRack) && SectionPlan.UnitsMoved(p0, rp) == 1,
            $"RULE repack: the scrolls go to one new scroll rack, every other unit stays ({SectionPlan.UnitsMoved(p0, rp)} unit moved)");
        var (rd, rc) = SectionPlan.ChangedUnits(patched, rp);
        // The rack took the first free section, which is the generic shelf that held the patched scrolls: one place is redrawn (its root
        // emptied and rebuilt as the rack); every place whose unit and contents are unchanged is left alone.
        var rackAt = rp.OfSpec(SectionCatalogue.ScrollRack).First().PlaceKey;
        Check(rd.Contains(rackAt) && rd.Count + rc.Count <= 1 + scrollCells.Select(x => x.u.PlaceKey).Distinct().Count(), $"RULE repack redraw: the new rack's place is redrawn ({rd.Count} drawn, {rc.Count} cleared), nothing else is touched");
        Check(RestructureRule.Line(3, 12.345, false) == "Shown restructure: 3 units moved, 12.3 ms." && RestructureRule.Line(0, 1.0, true).StartsWith("Shown restructure: 0 units moved, 1.0 ms (packed afresh"), "RULE restructure line: 'Shown restructure: <n> units moved, <ms> ms'");
    }

    public const Combined AllOn = R8Tests.R8 | Combined.Weapons;
    static ItemFacts F(string prefab, string type, int stack = 1, int max = 50, params string[] tags)
    {
        var f = new ItemFacts { Prefab = prefab, Token = "$item_" + (prefab ?? "x").ToLowerInvariant(), Type = type, Stack = stack, MaxStack = max, Quality = 1, Variant = 0, Skill = "None", Ammo = "" };
        foreach (var t in tags) f.Tags.Add(t);
        return f;
    }
    static DisplayIndex Index(IEnumerable<ItemFacts> items) { var i = new DisplayIndex(SectionTable.Default()); i.Rebuild(items); return i; }
    static Func<ModelEntry, string, string> Lookup => ShownRules.CabinetLookup(true, null, true, true, true, true, AllOn);

    public static (SectionPlan plan, UnitPlan bay, SectionGrid grid, DisplayIndex idx) Both(List<ItemFacts> items, (Size s, float w, float h, float d, int top) sz, SectionPlan prev = null)
    {
        var (s, w, h, d, top) = sz;
        var runs = ShelfLayout.Runs(s, w, h, d);
        var idx = Index(items);
        float lid = ShelfLayout.LevelY(ShelfLayout.Levels(w, h) - 1) + ShelfLayout.SlotH;
        var mounts = GableMounts.For(s, w, h, d, lid); var segs = RafterPlan.Segments(s, w, h, d, lid); var hooks = HookPlan.Hooks(s, w, h, d, lid);
        var extras = ShownRules.ExtrasFor(true, true, mounts.Count, true, segs.Count, true, hooks.Count, true, true);
        var bay = UnitPlanner.Plan(idx, runs, top, 1, top, Lookup, extras);
        var grid = SectionGrid.Build(runs, w, h);
        var plan = SectionPlanBuild.Plan(idx, grid, Lookup, bay, 1, top, prev);
        return (plan, bay, grid, idx);
    }

    // Every unit's rectangle inside the grid, no two units sharing a section, floor units on the floor row, every furnished section
    // covered once; the kinds' cells all inside their unit's cell count.
    static (bool ok, string why) Sound(SectionPlan p)
    {
        var g = p.Grid; var cover = new int[g.Count];
        foreach (var u in p.Units)
        {
            var spec = SectionCatalogue.Get(u.SpecId);
            if (u.Strip) { if (u.Row != g.Rows(u.Run) || !g.Strips[u.Run].Usable || u.Wide != 1) return (false, $"strip unit {u.PlaceKey} wrong"); continue; }
            if (!g.Fits(u.Run, u.Col, u.Row, u.Wide, u.Tall)) return (false, $"{u.SpecId}#{u.Ordinal} at {u.PlaceKey} outside the grid");
            if (spec.FloorOnly && u.Row != 0) return (false, $"{u.SpecId}#{u.Ordinal} off the floor row");
            if (u.Wide != spec.Wide || u.Tall != spec.Tall) return (false, $"{u.SpecId} footprint");
            for (int c = u.Col; c < u.Col + u.Wide; c++) for (int r = u.Row; r < u.Row + u.Tall; r++) if (++cover[g.At(u.Run, c, r).Index] > 1) return (false, $"section {g.At(u.Run, c, r).Index} covered twice");
            int cells = u.CellCount(spec);
            foreach (var c in u.Cells) if (c.Cell < 0 || c.Cell >= cells) return (false, $"{u.SpecId} cell {c.Cell} past {cells}");
            if (u.Cells.Select(c => c.Cell).Distinct().Count() != u.Cells.Count) return (false, $"{u.SpecId} a cell used twice");
        }
        for (int i = 0; i < cover.Length; i++) if (cover[i] != 1) return (false, $"section {i} covered {cover[i]} times");
        return (true, "ok");
    }

    static string Digest(SectionPlan p) => string.Join("|", p.Units.OrderBy(u => u.PlaceKey, StringComparer.Ordinal).Select(u => u.PlaceKey + "=" + u.SpecId + "#" + u.Ordinal + ":" + u.Signature));

    // Step 3: the packer.
    static void Packer(Action<bool, string> Check)
    {
        // Units needed: kinds and stacks at a density, over the spec's cells.
        var mr = SectionCatalogue.Get(SectionCatalogue.MetalRack);   // 3 levels x 2 cells = 6 cells, 4 stacks a cell at density 1
        Check(SectionPacker.Units(mr, 0, 0, 1) == 0 && SectionPacker.Units(mr, 1, 1, 1) == 1 && SectionPacker.Units(mr, 6, 6, 1) == 1 && SectionPacker.Units(mr, 7, 7, 1) == 2 && SectionPacker.Units(mr, 2, 48, 1) == 2 && SectionPacker.Units(mr, 2, 48, 2) == 1,
            "RULE units needed: one cell a kind, StacksPerCell x density stacks a cell, over the spec's cells (metal rack 6 cells: 7 kinds = 2 units, 48 stacks of 2 kinds = 2 units at density 1, 1 at density 2)");
        foreach (var sz in UnitTests.Sizes)
        {
            var (plan, bay, grid, idx) = Both(UnitTests.Variety(sz.top), sz);
            var (ok, why) = Sound(plan);
            Check(ok, $"RULE packer {sz.s} (Variety {sz.top}): every unit a rectangle of whole free sections inside the grid, floor units on the floor row, every section covered once, cells inside their unit ({why})");
            // Nothing lost: every kind of the index is in a cell, on an extra place, or counted not shown.
            var inCells = new HashSet<string>(plan.Units.SelectMany(u => u.Cells).Select(c => c.Key));
            var extra = new HashSet<string>(bay.Mounts.Select(e => e.Key).Concat(bay.Rafters.Select(e => e.Key)).Concat(bay.Hooks.Select(e => e.Key)));
            int kinds = idx.Sections.Sum(se => se.Models.Count);
            int accounted = idx.Sections.SelectMany(se => se.Models).Count(m => inCells.Contains(m.Key) || extra.Contains(m.Key)) + plan.NotShownKinds;
            Check(accounted == kinds && plan.Groups.Sum(g => g.Kinds) + extra.Count(k => idx.Sections.SelectMany(se => se.Models).Any(m => m.Key == k)) == kinds,
                $"RULE packer {sz.s}: every kind has a place or a count ({kinds} kinds: {inCells.Count} in cells, {extra.Count} on extra places, {plan.NotShownKinds} counted not shown; never silent)");
            // The section planner shows no fewer kinds than the bay planner on the same stock (never worse).
            Check(plan.NotShownKinds <= bay.NotShownKinds, $"RULE packer {sz.s}: not shown {plan.NotShownKinds} (sections) <= {bay.NotShownKinds} (bays): never worse");
            // Same contents in any order: the same plan.
            var items = UnitTests.Variety(sz.top); var rev = Enumerable.Reverse(items).ToList(); var rot = items.Skip(items.Count / 3).Concat(items.Take(items.Count / 3)).ToList();
            Check(Digest(Both(rev, sz).plan) == Digest(plan) && Digest(Both(rot, sz).plan) == Digest(plan), $"RULE packer {sz.s}: the same contents in any order give the same plan");
            int special = plan.Units.Count(u => u.SpecId != SectionCatalogue.Generic), generic = plan.Units.Count(u => u.SpecId == SectionCatalogue.Generic && !u.Strip), strips = plan.Units.Count(u => u.Strip);
            System.Console.WriteLine($"  packer {sz.s}: density {plan.Density}, {special} units + {generic} generic + {strips} strip boards over {grid.Count} sections; by spec " + string.Join(" ", plan.Units.Where(u => !u.Strip).GroupBy(u => u.SpecId).OrderBy(g => g.Key).Select(g => g.Key + "=" + g.Count())) + $"; not shown {plan.NotShownKinds} (bays {bay.NotShownKinds}); {plan.ModelCount} models");
        }
        // A store like the live warehouse's (round 7's Loose fixture): the families take their units, the rest is generic.
        {
            var (lp, lb, lg, li) = Both(R7Tests.Loose(), UnitTests.Sizes[2]);
            Check(Sound(lp).ok && lp.NotShownKinds == 0 && lp.Density == 1 && lp.OfSpec(SectionCatalogue.Dresser).Any() && lp.OfSpec(SectionCatalogue.MetalRack).Any() && lp.OfSpec(SectionCatalogue.WeaponStand).Any() && lp.OfSpec(SectionCatalogue.ScrollRack).Any() && lp.OfSpec(SectionCatalogue.TubStack).Any(),
                $"RULE packer (Loose warehouse): every kind shown at density 1, with dressers, metal racks, a weapon stand, scroll racks and tub stacks");
            System.Console.WriteLine($"  packer Loose warehouse: density {lp.Density}, by spec " + string.Join(" ", lp.Units.Where(u => !u.Strip).GroupBy(u => u.SpecId).OrderBy(g => g.Key).Select(g => g.Key + "=" + g.Count())) + $"; overflow " + string.Join(" ", lp.Groups.Where(g => g.Overflow > 0).Select(g => g.Id + "=" + g.Overflow)) + $"; {lp.ModelCount} models (bays {lb.ModelCount})");
        }
        // Multi-section units only where their WHOLE rectangle is free: a stock of garments (dresser 2x1) on the shed (2-column runs).
        var shed = UnitTests.Sizes[0];
        var garments = new List<ItemFacts>(); for (int i = 0; i < 9; i++) garments.Add(F("ArmorX" + i, i % 2 == 0 ? "Chest" : "Legs", 1, 1));
        var gp = Both(garments, shed).plan;
        var dressers = gp.OfSpec(SectionCatalogue.Dresser).ToList();
        Check(dressers.Count >= 1 && dressers.All(u => u.Wide == 2 && gp.Grid.Fits(u.Run, u.Col, u.Row, 2, 1)) && Sound(gp).ok, $"RULE packer: 9 garments -> {dressers.Count} dresser(s) of 2 whole sections each, nowhere straddling a run's end");
        // Floor units: wood (timber crib 2x1 floor), ore (bin, floor); the stand (2x2 floor) for weapons; bars (metal rack 1x2).
        var mix = new List<ItemFacts>();
        for (int i = 0; i < 40; i++) mix.Add(F("Wood", "Material", 50, 50));
        for (int i = 0; i < 20; i++) mix.Add(F("CopperOre", "Material", 30, 30, "ore"));
        for (int i = 0; i < 6; i++) mix.Add(F("Sword" + i, "OneHandedWeapon", 1, 1));
        for (int i = 0; i < 4; i++) mix.Add(F("ShieldWood" + i, "Shield", 1, 1));
        for (int i = 0; i < 3; i++) for (int k = 0; k < 6; k++) mix.Add(F("Bronze" + i, "Material", 30, 30, "bar"));
        var wh = UnitTests.Sizes[2];
        var mp = Both(mix, wh).plan;
        Check(Sound(mp).ok && mp.OfSpec(SectionCatalogue.WeaponStand).Any() && mp.OfSpec(SectionCatalogue.WeaponStand).All(u => u.Row == 0 && u.Wide == 2 && u.Tall == 2)
            && mp.OfSpec(SectionCatalogue.MetalRack).Any() && mp.OfSpec(SectionCatalogue.MetalRack).All(u => u.Tall == 2) && mp.OfSpec(SectionCatalogue.OreBin).Any() && mp.OfSpec(SectionCatalogue.OreBin).All(u => u.Row == 0),
            $"RULE packer: weapons and shields -> a 2 x 2 stand on the floor ({mp.OfSpec(SectionCatalogue.WeaponStand).Count()}), bars -> 1 x 2 metal racks ({mp.OfSpec(SectionCatalogue.MetalRack).Count()}), ore -> bins on the floor ({mp.OfSpec(SectionCatalogue.OreBin).Count()})");
        Check(mp.Units.SelectMany(u => u.Cells).Where(c => c.Key.StartsWith("ShieldWood")).All(c => mp.Units.First(u => u.Cells.Contains(c)).SpecId == SectionCatalogue.WeaponStand), "RULE packer: shields stand in the weapon stand (Weapons on)");
        // Everything left is generic shelves: every section not under a unit has a generic shelf; a Variety stock fills some generic cells.
        var (vp, _, vg, _) = Both(UnitTests.Variety(wh.top), wh);
        int free = vg.Count - vp.Units.Where(u => !u.Strip).Sum(u => u.Wide * u.Tall);
        Check(free == 0 && vp.Units.Any(u => u.SpecId == SectionCatalogue.Generic && u.Cells.Count > 0), "RULE packer: every section not under a unit is a generic shelf; generic kinds fill them");
        // Stability: a small change moves few units. Bound: adding or removing k units of a spec adds or removes at most k units and
        // moves NO kept unit; a change of stacks within the units' room moves nothing.
        var baseItems = mix.ToList();
        var p0 = Both(baseItems, wh).plan;
        var more = baseItems.ToList(); more.Add(F("Bronze0", "Material", 30, 30, "bar"));   // one more bar stack: within the racks' room at density 1? 18 stacks / 4 a cell = 5 cells of 6
        var p1 = Both(more, wh, p0).plan;
        Check(SectionPlan.UnitsMoved(p0, p1) == 0 && !p1.Fresh, $"RULE stability: one more stack of a kind already housed moves no unit ({SectionPlan.UnitsMoved(p0, p1)} moved)");
        var newKind = baseItems.ToList(); for (int i = 0; i < 12; i++) newKind.Add(F("Scroll" + i, "Material", 1, 1, "modded"));   // scrolls: a new group -> new units
        var p2 = Both(newKind, wh, p0).plan;
        int added = p2.Units.Count(u => u.SpecId != SectionCatalogue.Generic) - p0.Units.Count(u => u.SpecId != SectionCatalogue.Generic);
        bool kept = p0.Units.Where(u => u.SpecId != SectionCatalogue.Generic).All(a => p2.Units.Any(b => b.SpecId == a.SpecId && b.Ordinal == a.Ordinal && b.PlaceKey == a.PlaceKey));
        Check(added >= 1 && kept && SectionPlan.UnitsMoved(p0, p2) == added && !p2.Fresh, $"RULE stability bound: a new family adds {added} unit(s) and moves every kept unit nowhere (moved {SectionPlan.UnitsMoved(p0, p2)} = added)");
        var fewer = baseItems.Where(f => f.Prefab != "CopperOre").ToList();
        var p3 = Both(fewer, wh, p0).plan;
        int removed = p0.OfSpec(SectionCatalogue.OreBin).Count();
        bool keptOthers = p0.Units.Where(u => u.SpecId != SectionCatalogue.Generic && u.SpecId != SectionCatalogue.OreBin).All(a => p3.Units.Any(b => b.SpecId == a.SpecId && b.Ordinal == a.Ordinal && b.PlaceKey == a.PlaceKey));
        Check(removed >= 1 && p3.OfSpec(SectionCatalogue.OreBin).Count() == 0 && keptOthers && SectionPlan.UnitsMoved(p0, p3) == removed && !p3.Fresh, $"RULE stability bound: taking all the ore removes its {removed} bin(s) and moves nothing else (moved {SectionPlan.UnitsMoved(p0, p3)})");
        // At the packer's own boundary (no index to order the kinds): shuffled PackKinds give the same plan.
        {
            var pk = SectionPlanBuild.Kinds(Index(mix), Lookup, null);
            var g2 = SectionGrid.Build(ShelfLayout.Runs(wh.s, wh.w, wh.h, wh.d), wh.w, wh.h);
            var a = SectionPacker.Pack(g2, pk, 1, wh.top);
            var shuffled = pk.OrderBy(k => SectionPlan.StableHash(k.Key + "salt")).ToList();
            var b = SectionPacker.Pack(g2, shuffled, 1, wh.top);
            Check(Digest(a) == Digest(b) && pk.Count > 5 && !pk.Select(k => k.Key).SequenceEqual(shuffled.Select(k => k.Key)), "RULE packer: shuffled kinds at the packer's own boundary give the same plan (the packer sorts, not only the index)");
        }
        // The kept-units rule proper: the weapon stand is placed FIRST (floor, largest), the metal racks after it in grid order; take the
        // weapons away and a fresh pack would slide the racks into the stand's room, while the kept plan leaves them where they stood.
        var noWeapons = baseItems.Where(f => f.Type != "OneHandedWeapon" && f.Type != "Shield").ToList();
        var p4 = Both(noWeapons, wh, p0).plan;
        bool racksStay = p0.OfSpec(SectionCatalogue.MetalRack).All(a => p4.Units.Any(b => b.SpecId == a.SpecId && b.Ordinal == a.Ordinal && b.PlaceKey == a.PlaceKey));
        var p4fresh = Both(noWeapons, wh).plan;
        bool freshWouldMove = !p0.OfSpec(SectionCatalogue.MetalRack).All(a => p4fresh.Units.Any(b => b.SpecId == a.SpecId && b.Ordinal == a.Ordinal && b.PlaceKey == a.PlaceKey));
        Check(racksStay && !p4.Fresh && p4.OfSpec(SectionCatalogue.WeaponStand).Count() == 0 && freshWouldMove, $"RULE stability: taking the weapons away leaves the metal racks where they stood (a fresh pack would have moved them: {freshWouldMove})");
        // Without a previous plan the same contents pack the same (the kept-units path changes nothing when nothing changed).
        Check(Digest(Both(baseItems, wh, p0).plan) == Digest(p0), "RULE stability: repacking unchanged contents over the previous plan gives the same plan");
        // ChangedUnits: only the units whose contents or place moved are redrawn.
        var (draw, clear) = SectionPlan.ChangedUnits(p0, p1);
        Check(draw.Count >= 1 && draw.Count <= 2 && clear.Count == 0, $"RULE redraw: one more bar stack redraws {draw.Count} unit(s) (the one whose pile grew), clears none");
        Check(SectionPlan.ChangedUnits(p0, Both(baseItems, wh, p0).plan).draw.Count == 0, "RULE redraw: unchanged contents redraw nothing");
        // OFF = round 10: the presenter's switch-off path is the bay plan; it is unchanged by this round (digest of the Variety plans
        // field for field against the plan the bay planner gave before: compared here as the same code path with the same inputs).
        foreach (var sz in UnitTests.Sizes)
        {
            var (_, b1, _, _) = Both(UnitTests.Variety(sz.top), sz);
            var runs = ShelfLayout.Runs(sz.s, sz.w, sz.h, sz.d);
            float lid = ShelfLayout.LevelY(ShelfLayout.Levels(sz.w, sz.h) - 1) + ShelfLayout.SlotH;
            var ex = ShownRules.ExtrasFor(true, true, GableMounts.For(sz.s, sz.w, sz.h, sz.d, lid).Count, true, RafterPlan.Segments(sz.s, sz.w, sz.h, sz.d, lid).Count, true, HookPlan.Hooks(sz.s, sz.w, sz.h, sz.d, lid).Count, true, true);
            var b2 = UnitPlanner.Plan(Index(UnitTests.Variety(sz.top)), runs, sz.top, 1, sz.top, Lookup, ex);
            bool same = b1.Bays.Count == b2.Bays.Count && b1.Density == b2.Density && b1.ExtrasSignature == b2.ExtrasSignature;
            for (int i = 0; same && i < b1.Bays.Count; i++) same = b1.Bays[i].Signature == b2.Bays[i].Signature && b1.Bays[i].Type == b2.Bays[i].Type && b1.Bays[i].SectionId == b2.Bays[i].SectionId && b1.Bays[i].Cells.Count == b2.Bays[i].Cells.Count;
            Check(same, $"RULE section units off {sz.s}: the bay plan (type, section, every cell, density, extras) is the bay planner's, field for field");
        }
    }

    // Step 2: the catalogue. Every spec draws by a unit type that exists, footprints as asked (dresser 2x1, metal rack
    // 1x2, the stand 2x2 on the floor, cribs and bins on the floor), the generic shelf 1x1; the routes land on the right spec; a unit run
    // over any section of any size puts every furniture part inside the unit's own rectangle (never the section above or beside).
    static void Catalogue(Action<bool, string> Check)
    {
        var ids = SectionCatalogue.All.Select(x => x.Id).ToList();
        Check(ids.Distinct().Count() == ids.Count && SectionCatalogue.All[0].Id == SectionCatalogue.Generic && SectionCatalogue.All.All(x => x.Wide >= 1 && x.Tall >= 1 && x.Levels >= 1 && x.Pitch > 0f && x.SlotH > 0f && x.Cells > 0 && x.StacksPerCell > 0),
            $"RULE catalogue: {ids.Count} specs, distinct ids, the generic shelf first, every one with a footprint, levels and capacity");
        Check(SectionCatalogue.All.All(x => UnitTypes.Get(x.Draw).Id == x.Draw), "RULE catalogue: every spec draws by a unit type that exists (no id renamed)");
        UnitSpec G(string id) => SectionCatalogue.Get(id);
        Check(G(SectionCatalogue.Generic).Wide == 1 && G(SectionCatalogue.Generic).Tall == 1 && !G(SectionCatalogue.Generic).FloorOnly && G(SectionCatalogue.Generic).Draw == UnitTypes.Shelf, "RULE catalogue: generic shelf 1 x 1, anywhere, drawn as the shelf");
        Check(G(SectionCatalogue.Dresser).Wide == 2 && G(SectionCatalogue.Dresser).Tall == 1 && G(SectionCatalogue.Dresser).Draw == UnitTypes.Dresser && G(SectionCatalogue.Dresser).Lift > 0.5f && G(SectionCatalogue.Dresser).Lift + G(SectionCatalogue.Dresser).SlotH <= 1f,
            "RULE catalogue: dresser 2 wide x 1 tall, drawn as the dresser, its top over half way up with the cloth under the section's top");
        Check(G(SectionCatalogue.MetalRack).Wide == 1 && G(SectionCatalogue.MetalRack).Tall == 2 && G(SectionCatalogue.MetalRack).Draw == CabinetFamilies.BarPile && G(SectionCatalogue.MetalRack).Levels == 3, "RULE catalogue: metal rack 1 wide x 2 tall, three courses of bar piles");
        Check(G(SectionCatalogue.WeaponStand).Wide == 2 && G(SectionCatalogue.WeaponStand).Tall == 2 && G(SectionCatalogue.WeaponStand).FloorOnly && G(SectionCatalogue.WeaponStand).Draw == UnitTypes.WeaponStand, "RULE catalogue: shield and weapon stand 2 x 2 on the floor row");
        Check(G(SectionCatalogue.TimberCrib).FloorOnly && G(SectionCatalogue.TimberCrib).Wide == 2 && G(SectionCatalogue.OreBin).FloorOnly && G(SectionCatalogue.OreBin).Wide == 1, "RULE catalogue: timber crib (2 wide) and ore bin on the floor row");
        Check(G(SectionCatalogue.ScrollRack).Area == 1 && G(SectionCatalogue.TubStack).Area == 1 && G(SectionCatalogue.MeatRail).Area == 1 && G(SectionCatalogue.Larder).Tall == 2, "RULE catalogue: scroll rack, tub stack and meat rail 1 x 1; larder 1 x 2");
        // Every spec's levels fit its height: the top slot's lid under the unit's top.
        Check(SectionCatalogue.All.All(x => x.Lift + (x.Levels - 1) * x.Pitch + x.SlotH <= x.Tall * SectionGrid.SectionH + 1e-4f), "RULE catalogue: every spec's levels fit inside its own sections (top slot's lid under the unit's top)");
        // Routing: the cabinet ids the routes give -> the spec; an alternative ("producecrate+tubshelf") picks the vessel for a small family.
        Check(SectionCatalogue.SpecFor(CabinetFamilies.ArmourRack, 3, 3) == SectionCatalogue.Dresser && SectionCatalogue.SpecFor(CabinetFamilies.BarPile, 2, 8) == SectionCatalogue.MetalRack && SectionCatalogue.SpecFor(CabinetFamilies.MetalRack, 2, 8) == SectionCatalogue.MetalRack
            && SectionCatalogue.SpecFor(CabinetFamilies.WeaponRack, 4, 4) == SectionCatalogue.WeaponStand && SectionCatalogue.SpecFor(CabinetFamilies.ScrollRack, 5, 5) == SectionCatalogue.ScrollRack && SectionCatalogue.SpecFor(CabinetFamilies.TubShelf, 9, 9) == SectionCatalogue.TubStack
            && SectionCatalogue.SpecFor(CabinetFamilies.FoodHooks, 2, 2) == SectionCatalogue.MeatRail && SectionCatalogue.SpecFor(CabinetFamilies.TimberCrib, 1, 40) == SectionCatalogue.TimberCrib && SectionCatalogue.SpecFor(CabinetFamilies.OreBin, 2, 30) == SectionCatalogue.OreBin,
            "RULE routing: garments -> dresser, bars -> metal rack, weapons and shields -> the stand, scrolls -> scroll rack, tubs -> tub stack, hung food -> meat rail, wood -> crib, ore -> bin");
        Check(SectionCatalogue.SpecFor(null, 1, 1) == SectionCatalogue.Generic && SectionCatalogue.SpecFor("", 1, 1) == SectionCatalogue.Generic && SectionCatalogue.SpecFor("nosuch", 1, 1) == SectionCatalogue.Generic && SectionCatalogue.SpecFor(UnitTypes.Shelf, 1, 1) == SectionCatalogue.Generic,
            "RULE routing: no cabinet, an unknown id or the shelf -> the generic shelf");
        Check(SectionCatalogue.SpecFor(CabinetFamilies.ProduceCrate + "+" + CabinetFamilies.TubShelf, 6, 6) == SectionCatalogue.TubStack && SectionCatalogue.SpecFor(CabinetFamilies.ProduceCrate + "+" + CabinetFamilies.TubShelf, 2, 60) == SectionCatalogue.ProduceCrate,
            "RULE routing: a second choice: a small family takes the vessel (tubs), a bulk keeps its crate");
        // Unit runs: over every section of every size where the spec fits, every furniture part inside the unit's rectangle (along the
        // run, up to the unit's top) and inside the run's depth; the slot places inside too; the dresser's top and the stand's foot rail present.
        bool inside = true, slots = true, dresserTop = true, rail = true, drawers = true; string why = null; int units = 0;
        foreach (var (s, w, h, d, _) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d); var g = SectionGrid.Build(runs, w, h); var st = Layout.StyleOf(s);
            foreach (var sec in g.Sections)
                foreach (var spec in SectionCatalogue.All)
                {
                    if (!g.Fits(sec.RunIndex, sec.Col, sec.Row, spec.Wide, spec.Tall) || (spec.FloorOnly && !sec.Floor)) continue;
                    var r = runs[sec.RunIndex];
                    var u = SectionCatalogue.UnitRun(spec, r, sec);
                    units++;
                    float a0 = r.AlongZ ? sec.Cz + sec.Sz / 2f - spec.Wide * SectionGrid.SectionW : sec.Cx - sec.Sx / 2f, a1 = a0 + spec.Wide * SectionGrid.SectionW;
                    float y0 = sec.Cy - sec.Sy / 2f, y1 = SectionCatalogue.TopOf(spec, sec);
                    var parts = UnitTypes.BayParts(UnitTypes.Get(spec.Draw), u, 0, st);
                    if (spec.Wide > 1) parts.AddRange(UnitTypes.BayParts(UnitTypes.Get(spec.Draw), u, 1, st));
                    foreach (var q in parts)
                    {
                        float c = r.AlongZ ? q.Cz : q.Cx, half = (r.AlongZ ? q.Sz : q.Sx) / 2f, ac = r.AlongZ ? q.Cx : q.Cz, ah = (r.AlongZ ? q.Sx : q.Sz) / 2f;
                        float d0 = r.AlongZ ? r.X0 : r.Z0, d1 = r.AlongZ ? r.X1 : r.Z1;
                        // The dresser's open drawer stands out of the run's front by DrawerOut into the aisle (by design: a drawer left open).
                        if (spec.Id == SectionCatalogue.Dresser) { bool frontHi = r.AlongZ ? r.FaceX > 0 : r.FaceZ > 0; if (frontHi) d1 += UnitTypes.DrawerOut; else d0 -= UnitTypes.DrawerOut; }
                        if (c - half < a0 - 1e-3f || c + half > a1 + 1e-3f || q.Cy + q.Sy / 2f > y1 + 1e-3f || q.Cy - q.Sy / 2f < y0 - ShelfLayout.BoardT - 1e-3f || ac - ah < d0 - 1e-3f || ac + ah > d1 + 1e-3f)
                        { inside = false; why = why ?? $"{s} {spec.Id} at run {sec.RunIndex} col {sec.Col} row {sec.Row}: {q}"; }
                    }
                    var pls = ShelfLayout.Places(new List<Rack> { u });
                    if (pls.Count != u.Cols * u.Levels) slots = false;
                    foreach (var p in pls) if (p.Cy + p.Sy / 2f > y1 + 1e-3f || p.Cy - p.Sy / 2f < y0 - 1e-3f) { slots = false; why = why ?? $"{s} {spec.Id} slot above its unit"; }
                    if (spec.Id == SectionCatalogue.Dresser)
                    {
                        if (!parts.Any(q => q.Fit == Fit.Panel && Math.Abs(q.Cy + q.Sy / 2f - (y0 + spec.Lift)) < 1e-3f && (r.AlongZ ? q.Sx : q.Sz) >= r.Depth - 1e-3f)) dresserTop = false;
                        if (parts.Count(q => q.Fit == Fit.Panel && q.Sy < 0.03f) < 2) drawers = false;
                    }
                    if (spec.Id == SectionCatalogue.WeaponStand && !parts.Any(q => q.Fit == Fit.Beam && q.Sy <= UnitTypes.FootRailH + 1e-4f && q.Cy - q.Sy / 2f >= y0 - 1e-3f && q.Cy + q.Sy / 2f <= y0 + 0.2f)) rail = false;
                }
        }
        Check(inside, $"RULE unit runs: every furniture part of every spec over every section where it fits lies inside the unit's own rectangle and the run's depth (the dresser's open drawer {UnitTypes.DrawerOut} m into the aisle) ({units} unit runs; {why ?? "ok"})");
        Check(slots, $"RULE unit runs: the slot places of a unit run lie inside the unit ({why ?? "ok"})");
        Check(dresserTop && drawers, "RULE dresser: a full-depth top board at the lift and two drawer lines on the front");
        Check(rail, "RULE weapon stand: a foot rail on the stand's floor");
        Check(UnitTypes.All.All(t => t.Id != UnitTypes.Dresser && t.Id != UnitTypes.WeaponStand) && UnitTypes.SectionOnly.Length == 2 && UnitTypes.Get(UnitTypes.Dresser).Id == UnitTypes.Dresser && UnitTypes.IsCabinet(UnitTypes.WeaponStand),
            "RULE section-only types: the dresser and the stand are found by id and are cabinets, but are not in the bay planner's catalogue");
    }

    // Step 2: the two new arrangements. Rolled cloth: 2-3 rolls of unequal girth, lying across the run on the board, inside the box,
    // not touching, round (girth = height). Shields in the rail: thin along the run (on edge, side-on), the disc up and across, feet on
    // the floor, leaning the same way with uneven spacing, every box inside the cell.
    static void Poses(Action<bool, string> Check)
    {
        bool inside = true, round = true, apart = true, unequal = true, counts = true; int cases = 0;
        foreach (float yaw in new[] { 0f, 90f, 180f, -90f })
            foreach (int models in new[] { 1, 2, 3, 5 })
                for (uint seed = 1; seed <= 40; seed++)
                {
                    float sx = yaw == 0f || yaw == 180f ? 0.33f * 0.9f : 0.6f * 0.9f, sz = yaw == 0f || yaw == 180f ? 0.6f * 0.9f : 0.33f * 0.9f, sy = 0.35f * 0.9f;
                    var L = SectionPose.RolledCloth(models, sx, sy, sz, yaw, seed * 7919u);
                    cases++;
                    if (L.Count != SectionPose.Rolls(models) || L.Count < 2 || L.Count > 3) counts = false;
                    for (int i = 0; i < L.Count; i++)
                    {
                        var q = L[i];
                        if (!In(q.Cx, q.Cy, q.Cz, q.Sx, q.Sy, q.Sz, sx, sy, sz)) inside = false;
                        bool ax = CabinetArrange.RunAlongX(yaw);
                        float girthA = ax ? q.Sx : q.Sz;
                        if (Math.Abs(girthA - q.Sy) > 1e-4f) round = false;
                        if (Math.Abs(q.Cy - (-sy / 2f + q.Sy / 2f)) > 1e-4f) inside = false;   // lying on the board
                        for (int j = 0; j < i; j++) { var o = L[j]; float da = ax ? Math.Abs(q.Cx - o.Cx) : Math.Abs(q.Cz - o.Cz); if (da < (girthA + (ax ? o.Sx : o.Sz)) / 2f - 1e-4f) apart = false; }
                    }
                    if (L.Count >= 2 && L.Select(q => Math.Round(q.Sy, 4)).Distinct().Count() < 2 && L.Select(q => Math.Round(Math.Max(q.Sx, q.Sz), 4)).Distinct().Count() < 2) unequal = false;
                }
        Check(counts && inside && round, $"RULE rolled cloth: 2-3 rolls by the count, every roll round and lying on the board inside its box ({cases} cases)");
        Check(apart && unequal, "RULE rolled cloth: rolls side by side, not through each other, of unequal girth or length (a bundle, not a parade)");
        Check(SectionPose.RollDMax <= 0.14f && SectionPose.RollDMin < SectionPose.RollDMax && SectionPose.RollsMin == 2, "RULE rolled cloth: girth at most 0.14 m, never one roll alone");
        bool sInside = true, thin = true, feet = true, lean = true, uneven = true, sideOn = true; int sc = 0;
        foreach (float yaw in new[] { 0f, 90f, 180f, -90f })
            foreach (int n in new[] { 1, 2, 3 })
                for (uint seed = 1; seed <= 40; seed++)
                {
                    bool ax = CabinetArrange.RunAlongX(yaw);
                    float along = 0.5f * 0.9f, across = 0.6f * 0.9f, sy = (2f - ShelfLayout.BoardT) * 0.9f * 0.9f;
                    float sx = ax ? along : across, sz = ax ? across : along;
                    var L = SectionPose.ShieldRail(n, sx, sy, sz, yaw, seed * 104729u);
                    sc++;
                    if (L.Count != n) sInside = false;
                    var gaps = new List<float>();
                    for (int i = 0; i < L.Count; i++)
                    {
                        var q = L[i];
                        if (!In(q.Cx, q.Cy, q.Cz, q.Sx, q.Sy, q.Sz, sx, sy, sz)) sInside = false;
                        float runT = ax ? q.Sx : q.Sz, dia = ax ? q.Sz : q.Sx;
                        if (runT > SectionPose.Thick + 1e-4f || dia < runT * 3f) thin = false;
                        if (Math.Abs(q.Yaw - 90f) > 1e-4f) sideOn = false;
                        if (Math.Abs(q.Cy - q.Sy / 2f + sy / 2f) > 1e-4f) feet = false;
                        if (q.Tilt < 0f || q.Tilt > SectionPose.SideLeanDeg + SectionPose.SideLeanJit + 1e-3f) lean = false;
                        // the lean's run-wise reach stays inside the cell
                        float reach = dia * (float)Math.Sin(q.Tilt * Math.PI / 180.0), a = ax ? q.Cx : q.Cz;
                        if (Math.Abs(a) + runT / 2f + reach > along / 2f + 1e-3f) sInside = false;
                        if (i > 0) gaps.Add((ax ? q.Cx : q.Cz) - (ax ? L[i - 1].Cx : L[i - 1].Cz));
                    }
                    if (n >= 3 && gaps.Count >= 2 && Math.Abs(gaps[0] - gaps[1]) < 1e-4f) uneven = false;
                }
        Check(sInside && thin && sideOn, $"RULE shield rail: every shield a thin box along the run (on edge, side-on: yaw 90 to the room), its disc up and across, inside the cell with its lean ({sc} cases)");
        Check(feet && lean, $"RULE shield rail: feet on the floor, leaning 0..{SectionPose.SideLeanDeg + SectionPose.SideLeanJit} degrees along the run (the same way, resting on each other)");
        Check(uneven, "RULE shield rail: three shields are not evenly spaced");
    }

    static bool In(float cx, float cy, float cz, float sx, float sy, float sz, float bx, float by, float bz)
        => Math.Abs(cx) + sx / 2f <= bx / 2f + 1e-4f && Math.Abs(cy) + sy / 2f <= by / 2f + 1e-4f && Math.Abs(cz) + sz / 2f <= bz / 2f + 1e-4f;

    // The unit ids of round 10 (the catalogue of this round adds ids; these must draw exactly as before with the switch off).
    public static readonly string[] R10Ids = { UnitTypes.Shelf, UnitTypes.Crib, UnitTypes.Bin, UnitTypes.Basket, UnitTypes.Rail, CabinetFamilies.MetalRack, CabinetFamilies.OreBin,
        CabinetFamilies.TimberCrib, CabinetFamilies.MeadRack, CabinetFamilies.Larder, CabinetFamilies.HideRack, CabinetFamilies.ProduceCrate, CabinetFamilies.Tray, CabinetFamilies.WeaponRack,
        CabinetFamilies.ScrollRack, CabinetFamilies.ArmourRack, CabinetFamilies.TubShelf, CabinetFamilies.TrayShelf, CabinetFamilies.BottleShelf, CabinetFamilies.FoodBoard, CabinetFamilies.FoodHooks,
        CabinetFamilies.QuiverShelf, CabinetFamilies.BarPile };

    // A digest of every slot place and every round-10 unit type's furniture over every bay of the three sizes, as round 10 computed
    // them: the value was taken on round 10's tip before the run geometry became per-run fields. Section units OFF must keep it.
    public static long FurnitureDigest()
    {
        long h = 17;
        void Add(float v) { unchecked { h = h * 31 + (long)Math.Round(v * 1000f); } }
        void AddS(string s) { unchecked { foreach (char c in s ?? "") h = h * 33 ^ c; } }
        foreach (var (s, w, hh, d, _) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, hh, d); var infos = ShelfLayout.BayInfos(runs); var st = Layout.StyleOf(s);
            foreach (var p in ShelfLayout.Places(runs)) { Add(p.Cx); Add(p.Cy); Add(p.Cz); Add(p.Sx); Add(p.Sy); Add(p.Sz); Add(p.Yaw); }
            foreach (var bi in infos)
            {
                int first = infos.First(x => x.RackIndex == bi.RackIndex).Bay;
                foreach (var id in R10Ids)
                    foreach (var pb in UnitTypes.BayParts(UnitTypes.Get(id), runs[bi.RackIndex], bi.Bay - first, st)) { AddS(pb.Name); Add(pb.Cx); Add(pb.Cy); Add(pb.Cz); Add(pb.Sx); Add(pb.Sy); Add(pb.Sz); Add(pb.Yaw); Add(pb.Pitch); }
            }
        }
        return h;
    }
    public const long R10FurnitureDigest = 5654634643643857825L;   // taken on round 10's geometry (6ff498a, before per-run fields)

    static void FurniturePin(Action<bool, string> Check)
    {
        long dg = FurnitureDigest();
        System.Console.WriteLine($"  furniture digest: {dg}");
        Check(dg == R10FurnitureDigest, $"RULE section units off: every slot place and every round-10 unit's furniture over every bay of the three sizes is round 10's exactly (digest {dg})");
    }

    // Step 1: the section grid. Columns = today's bays (1 m), rows of 1 m from the run's base to its top; the top strip named; every
    // section inside the footprint (lean-tos within W + 2 LeanDepth) and inside its run's face; none in the door walkway; the aisles
    // are the runs' aisles (unchanged, at least MinAisle).
    static void Grid(Action<bool, string> Check)
    {
        Check(Math.Abs(SectionGrid.SectionW - 1f) < 1e-6f && Math.Abs(SectionGrid.SectionH - 1f) < 1e-6f, "RULE grid: sections are 1 m along the run by 1 m up");
        foreach (var (s, w, h, d, _) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d);
            var g = SectionGrid.Build(runs, w, h);
            int bays = ShelfLayout.Bays(runs);
            int expect = 0; for (int ri = 0; ri < runs.Count; ri++) expect += (runs[ri].Cols / ShelfLayout.ColsPerBay) * SectionGrid.RowsFor(runs[ri], w, h);
            int inRows = SectionGrid.RowsFor(runs[0], w, h);
            Check(g.Count == expect && g.Count > 0 && g.ColsOf.Sum() == bays, $"RULE grid {s}: {g.Count} sections = every bay ({bays}) x its run's rows ({inRows} inside)");
            bool inside = true, inRun = true, entry = false, stripOk = true, depth = true; string why = null;
            float eave = Layout.Eave(w, h);
            foreach (var sec in g.Sections)
            {
                var r = runs[sec.RunIndex];
                float x0 = sec.Cx - sec.Sx / 2f, x1 = sec.Cx + sec.Sx / 2f, z0 = sec.Cz - sec.Sz / 2f, z1 = sec.Cz + sec.Sz / 2f, y1 = sec.Cy + sec.Sy / 2f;
                float lim = w / 2f + (sec.Outside ? ShelfLayout.LeanDepth : 0f);
                if (x0 < -lim - 1e-3f || x1 > lim + 1e-3f || Math.Abs(z0) > d / 2f + 1e-3f || Math.Abs(z1) > d / 2f + 1e-3f || y1 > SectionGrid.TopOf(r, w, h) + 1e-3f) { inside = false; why = why ?? $"{s} section {sec.Index} outside"; }
                if (x0 < r.X0 - 1e-3f || x1 > r.X1 + 1e-3f || z0 < r.Z0 - 1e-3f || z1 > r.Z1 + 1e-3f || sec.Cy - sec.Sy / 2f < r.BaseY - 1e-3f) { inRun = false; why = why ?? $"{s} section {sec.Index} outside its run"; }
                if (Math.Abs(r.AlongZ ? sec.Sx : sec.Sz) - r.Depth > 1e-4f) depth = false;
                if (!r.Outside)
                {
                    var probe = new Rack { X0 = x0, X1 = x1, Z0 = z0, Z1 = z1 };
                    if (ShelfLayout.InEntry(probe, s, d)) { entry = true; why = why ?? $"{s} section {sec.Index} in the entry"; }
                }
            }
            foreach (var st in g.Strips) if (st.H < -1e-4f || st.H >= SectionGrid.SectionH || Math.Abs(st.Y0 + st.H - SectionGrid.TopOf(runs[st.RunIndex], w, h)) > 1e-3f) stripOk = false;
            Check(inside && inRun && depth, $"RULE grid {s}: every section inside the footprint and its run's face, the run's depth deep ({why ?? "ok"})");
            Check(!entry, $"RULE grid {s}: no section crosses the door walkway ({why ?? "ok"})");
            Check(stripOk && g.Strips.Count == runs.Count, $"RULE grid {s}: one top strip per run, under a row tall, reaching the run's top (warehouse inside {g.Strips[0].H:F2} m)");
            Check(ShelfLayout.NarrowestAisle(ShelfLayout.Racks(s, w, h, d)) >= ShelfLayout.MinAisle - 1e-4f, $"RULE grid {s}: the aisles are the runs' aisles, at least {ShelfLayout.MinAisle} m (unchanged)");
            // Rows: the warehouse eave at 3.75 m over a 0.1 m floor gives 3 rows and a 0.65 m strip (usable); the shed none to spare.
            if (s == Size.Warehouse) Check(g.Rows(0) == 3 && g.Strips[0].Usable, $"RULE grid warehouse: 3 rows inside and a usable top strip ({g.Strips[0].H:F2} m)");
            // Fits: a rectangle of whole sections only inside the run.
            Check(g.Fits(0, 0, 0, 1, 1) && g.Fits(0, 0, 0, 2, 1) == (g.Cols(0) >= 2) && !g.Fits(0, g.Cols(0) - 1, 0, 2, 1) && !g.Fits(0, 0, g.Rows(0) - 1, 1, 2) && !g.Fits(0, 0, 0, 0, 1),
                $"RULE grid {s}: a rectangle fits only where its whole footprint is inside the run");
            // Columns are today's bays: section (run, col) stands over bay col of that run (the bay's two level-0 slots' centre).
            var infos = ShelfLayout.BayInfos(runs); var places = ShelfLayout.Places(runs); bool overBay = true;
            foreach (var bi in infos)
            {
                int first = infos.First(x => x.RackIndex == bi.RackIndex).Bay;
                var a = places[bi.FirstSlot]; var b = places[bi.FirstSlot + ShelfLayout.ColsPerBay - 1];
                var sec = g.At(bi.RackIndex, bi.Bay - first, 0);
                if (Math.Abs(sec.Cx - (a.Cx + b.Cx) / 2f) > 1e-3f || Math.Abs(sec.Cz - (a.Cz + b.Cz) / 2f) > 1e-3f) overBay = false;
            }
            Check(overBay, $"RULE grid {s}: column c of a run stands over bay c of that run (the same end, the same 1 m)");
            // At: the index arithmetic matches the list.
            bool at = true; foreach (var sec in g.Sections) { var q = g.At(sec.RunIndex, sec.Col, sec.Row); if (q.Index != sec.Index) at = false; }
            Check(at, $"grid {s}: At(run, col, row) finds the section");
            System.Console.WriteLine($"  grid {s}: {runs.Count} runs, {g.Count} sections ({g.Sections.Count(x => x.Floor)} floor row, {g.Sections.Count(x => x.Outside)} outside), strips " + string.Join(" ", g.Strips.Select(x => x.H.ToString("F2"))));
        }
    }

    // Step 0: the switch. Off (or cabinets off) = not in force; both on = in force.
    static void Switch(Action<bool, string> Check)
    {
        Check(SectionMode.On(true, true) && !SectionMode.On(false, true) && !SectionMode.On(true, false) && !SectionMode.On(false, false),
            "RULE section units: in force only with the switch and Cabinets both on");
    }
}
