// real-r6: combined containers. Step 2: scrolls and maps in a pigeonhole scroll rack (classifier, rolls, furniture, planner, label).
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class R6Tests
{
    static ItemFacts F(string prefab, string type, int stack = 1, int max = 1, params string[] tags)
    {
        var f = new ItemFacts { Prefab = prefab, Token = "$item_" + prefab.ToLowerInvariant(), Type = type, Stack = stack, MaxStack = max, Quality = 1 };
        foreach (var t in tags) f.Tags.Add(t);
        return f;
    }
    static DisplayIndex Index(IEnumerable<ItemFacts> items) { var i = new DisplayIndex(SectionTable.Default()); i.Rebuild(items); return i; }

    // A store like the live warehouse: `hall` hall-room token kinds of a few stacks each, one scroll kind of many stacks, a treasure map,
    // plus `mats` other material kinds (modded tag so they land in the modded section, like the live tokens).
    public static List<ItemFacts> Papers(int hall, int scrollStacks, int mats)
    {
        var L = new List<ItemFacts>();
        for (int i = 0; i < hall; i++) for (int k = 0; k < 1 + i % 5; k++) L.Add(F("PT_HallRoom_Test" + i.ToString("D2"), "Material", 1, 1, "modded"));
        for (int k = 0; k < scrollStacks; k++) L.Add(F("PT_EnchantScroll", "Material", 1, 1, "modded"));
        L.Add(F("PoV_TreasureMap_Meadows", "Material", 1, 1, "modded"));
        for (int i = 0; i < mats; i++) L.Add(F("Mat" + i.ToString("D3"), "Material", 10, 50));
        return L;
    }

    public static void Run(Action<bool, string> Check)
    {
        Classifier(Check);
        Rack(Check);
        Planner(Check);
        Families(Check);
        Irregular(Check);
        LabelBoxes(Check);
    }

    // Step 5: a boxed crate's pick box is the drawn crate (turned and offset as drawn, card in front, sample on top) plus 0.03 m a side,
    // never larger than the cell; and never worse: every rack cell of a full warehouse, every shelf kind boxed (the worst case for
    // shrinking), is still named by a ray at its box's centre from at least one side, posts counted.
    static void LabelBoxes(Action<bool, string> Check)
    {
        var (s, w, h, d, top) = UnitTests.Sizes[2];
        var runs = ShelfLayout.Runs(s, w, h, d); var infos = ShelfLayout.BayInfos(runs); var places = ShelfLayout.Places(runs);
        var p0 = ShelfLayout.CellPlace(places, infos[0], 2, 0, UnitTypes.Get(UnitTypes.Shelf).CellFillH);
        float bx = p0.Sx * 0.9f, by = p0.Sy * 0.9f, bz = p0.Sz * 0.9f; bool ax = CabinetArrange.RunAlongX(p0.Yaw);
        var lb = SizeCap.LabelBox(bx, by, bz, ax, default);
        var lid = SizeCap.BoxParts(bx, by, bz, ax)[0]; var smp = SizeCap.SampleBox(bx, by, bz);
        float crateTop = smp.Cy + smp.Sy / 2f;
        System.Console.WriteLine($"  label box warehouse crate cell: cell {p0.Sx:F3} x {p0.Sy:F3} x {p0.Sz:F3} m; drawn crate {lid.Sx:F3} x {lid.Cy + lid.Sy / 2f + by / 2f:F3} x {lid.Sz:F3} m (+ sample to {crateTop + by / 2f:F3} m up); pick box now {lb.Sx:F3} x {lb.Sy:F3} x {lb.Sz:F3} m");
        Check(lb.Sx < p0.Sx - 0.1f && lb.Sz < p0.Sz - 0.1f && lb.Sy < p0.Sy - 0.05f, $"RULE label box: a crate cell's pick box shrinks from the cell ({p0.Sx:F2} x {p0.Sy:F2} x {p0.Sz:F2}) to the crate + margin ({lb.Sx:F2} x {lb.Sy:F2} x {lb.Sz:F2})");
        float along = ax ? lb.Sx : lb.Sz, across = ax ? lb.Sz : lb.Sx, cAlong = ax ? lid.Sx : lid.Sz, cAcross = (ax ? lid.Sz : lid.Sx) + SizeCap.CardDepth;
        Check(Math.Abs(along - (cAlong + 2 * SizeCap.LabelMargin)) < 1e-3f && Math.Abs(across - (cAcross + 2 * SizeCap.LabelMargin)) < 1e-3f && Math.Abs(lb.Cy + lb.Sy / 2f - (crateTop + SizeCap.LabelMargin)) < 1e-3f && Math.Abs(lb.Cy - lb.Sy / 2f + by / 2f) < 1e-3f,
            "RULE label box: exactly the drawn crate (card counted, sample on top) plus 0.03 m a side (none under the crate)");
        // Turned and offset: the box still holds the drawn crate's corners.
        bool holds = true, inCell = true; int poses = 0;
        foreach (var bi in infos) for (int cell = 0; cell < 2 * runs[bi.RackIndex].Levels; cell++)
        {
            var p = ShelfLayout.CellPlace(places, bi, 2, cell, UnitTypes.Get(UnitTypes.Shelf).CellFillH);
            float qx = p.Sx * 0.9f, qy = p.Sy * 0.9f, qz = p.Sz * 0.9f; bool qa = CabinetArrange.RunAlongX(p.Yaw);
            var j = SizeCap.Jitter("PT_HallRoom_X", bi.Bay, cell, qx, qy, qz, qa, true);
            var b = SizeCap.LabelBox(qx, qy, qz, qa, j);
            var (ex, ez) = SizeCap.TurnedFootprint(qx, qy, qz, qa, j.Yaw);
            poses++;
            if (Math.Abs(j.Dx - b.Cx) > 1e-4f || Math.Abs(j.Dz - b.Cz) > 1e-4f || b.Sx < ex + 1e-4f || b.Sz < ez + 1e-4f) holds = false;
            if (Math.Abs(b.Cx) + b.Sx / 2f > p.Sx / 2f + 1e-3f || Math.Abs(b.Cz) + b.Sz / 2f > p.Sz / 2f + 1e-3f || Math.Abs(b.Cy) + b.Sy / 2f > p.Sy / 2f + 1e-3f) { if (inCell) System.Console.WriteLine($"  label box out of cell: c({b.Cx:F3},{b.Cy:F3},{b.Cz:F3}) s({b.Sx:F3},{b.Sy:F3},{b.Sz:F3}) cell {p.Sx:F3}x{p.Sy:F3}x{p.Sz:F3}"); inCell = false; }
        }
        Check(holds, $"RULE label box: follows the drawn pose and holds the turned crate ({poses} cells)");
        Check(inCell, "RULE label box: never larger than its cell");
        // Never worse over the full warehouse, every shelf kind boxed, irregular on.
        var idx = Index(UnitTests.Variety(top));
        float lidY = ShelfLayout.LevelY(ShelfLayout.Levels(w, h) - 1) + ShelfLayout.SlotH;
        var mounts = GableMounts.For(s, w, h, d, lidY); var segs = RafterPlan.Segments(s, w, h, d, lidY); var hooks = HookPlan.Hooks(s, w, h, d, lidY);
        var extras = ShownRules.ExtrasFor(true, true, mounts.Count, true, segs.Count, true, hooks.Count, true, true);
        var plan = UnitPlanner.Plan(idx, runs, top, 1, top, ShownRules.CabinetLookup(true, null, true, true, true), extras);
        var boxed = new HashSet<string>(plan.Bays.Where(b => b.Type == UnitTypes.Shelf).SelectMany(b => b.Cells).Select(c => c.Prefab));
        var tbl = PickTableBuild.From(plan, infos, places, idx, null, mounts, segs, hooks, runs, s, boxed, true);
        var plain = PickTableBuild.From(plan, infos, places, idx, null, mounts, segs, hooks, runs, s);
        Check(tbl.Boxes.Count == plain.Boxes.Count && boxed.Count > 100, $"label box: the same boxes named ({tbl.Boxes.Count}), {boxed.Count} kinds boxed");
        // The table's crate box sits where the crate is DRAWN (the same seeded offset), cell by cell.
        int offMatch = 0, offTried = 0;
        foreach (var bu in plan.Bays.Where(b => b.Type == UnitTypes.Shelf))
            foreach (var c in bu.Cells)
            {
                var p = ShelfLayout.CellPlace(places, infos[bu.Bay], 2, c.Cell, UnitTypes.Get(UnitTypes.Shelf).CellFillH);
                var j = SizeCap.Jitter(c.Prefab, bu.Bay, c.Cell, p.Sx * 0.9f, p.Sy * 0.9f, p.Sz * 0.9f, CabinetArrange.RunAlongX(p.Yaw), true);
                var pb = tbl.Boxes.FirstOrDefault(b => b.Key == c.Key && Math.Abs(b.Cy - p.Cy) < 0.2f && Math.Abs(b.Cx - p.Cx) < 0.2f && Math.Abs(b.Cz - p.Cz) < 0.2f);
                offTried++;
                if (Math.Abs(pb.Cx - p.Cx - j.Dx) < 1e-4f && Math.Abs(pb.Cz - p.Cz - j.Dz) < 1e-4f && (Math.Abs(j.Dx) + Math.Abs(j.Dz)) > 0f) offMatch++;
            }
        Check(offTried > 500 && offMatch > offTried * 9 / 10, $"RULE label box: the table's crate box is centred where the crate is drawn (seeded offset), {offMatch} of {offTried}");
        int hidden = 0, tried = 0, shrunk = 0;
        for (int k = 0; k < tbl.Boxes.Count; k++)
        {
            var c = tbl.Boxes[k];
            if (c.Sy > 1.0f) continue;
            if (c.Sx < plain.Boxes[k].Sx - 1e-3f) shrunk++;
            bool anyOpen = false;
            foreach (var (dx, dz) in new[] { (1f, 0f), (-1f, 0f), (0f, 1f), (0f, -1f) })
            {
                float ox = c.Cx - dx * 1.5f, oz = c.Cz - dz * 1.5f;
                int pick = CellPick.Nearest(tbl.Boxes, ox, c.Cy, oz, dx, 0, dz, CellPick.MaxDistance, 0.3f, ox, c.Cy, oz, out float dd);
                if (pick != k) continue;
                if (!CellPick.Blocked(tbl.Blocks, ox, c.Cy, oz, dx, 0, dz, CellPick.MaxDistance, 0.3f, ox, c.Cy, oz, dd)) { anyOpen = true; break; }
            }
            tried++; if (!anyOpen) hidden++;
        }
        Check(tried > 500 && hidden == 0 && shrunk > 100, $"RULE label never worse with tight crate boxes: every rack cell of the full warehouse ({tried}, {shrunk} shrunk) still named from at least one side ({hidden} not)");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs"));
        Check(pres.Contains("runs.Hooks, runs.All, def.Size, boxed, irregular);"), "label box glue: the presenter passes its boxed kinds and the irregular switch to the pick table");
    }

    // Step 4: every shelf cell of every size (both run directions), as the presenter draws a boxed crate there: the cell x 0.9, the
    // crate's turned footprint (card in front counted) moved by the jitter, all four corners inside the drawn box; cells never overlap,
    // so no crate overlaps a neighbour. Deterministic; off = centred and square; not a grid (offsets and turns differ).
    static void Irregular(Action<bool, string> Check)
    {
        var names = new[] { "PT_HallRoom_Gemcutter_Mountain", "ArmorTotemcallerLegs_DO", "PT_EnchantScroll", "MWL_skillBook_Sneak_bookTier1", "X", "" };
        int tried = 0, outside = 0, overTurn = 0, notSame = 0, offNonZero = 0; string why = null;
        var dx = new HashSet<int>(); var yw = new HashSet<int>();
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d); var infos = ShelfLayout.BayInfos(runs); var places = ShelfLayout.Places(runs);
            var shelf = UnitTypes.Get(UnitTypes.Shelf);
            var all = new List<SlotPlace>();
            foreach (var bi in infos)
                for (int cell = 0; cell < UnitTypes.CellsPerBay(shelf, runs[bi.RackIndex].Levels); cell++)
                {
                    var p = ShelfLayout.CellPlace(places, bi, shelf.CellsPerLevel, cell, shelf.CellFillH);
                    all.Add(p);
                    float bx = p.Sx * 0.9f, by = p.Sy * 0.9f, bz = p.Sz * 0.9f;
                    bool ax = CabinetArrange.RunAlongX(p.Yaw);
                    foreach (var n in names)
                    {
                        tried++;
                        var j = SizeCap.Jitter(n, bi.Bay, cell, bx, by, bz, ax, true);
                        var j2 = SizeCap.Jitter(n, bi.Bay, cell, bx, by, bz, ax, true);
                        if (j.Dx != j2.Dx || j.Dz != j2.Dz || j.Yaw != j2.Yaw) notSame++;
                        var o = SizeCap.Jitter(n, bi.Bay, cell, bx, by, bz, ax, false);
                        if (o.Dx != 0f || o.Dz != 0f || o.Yaw != 0f) offNonZero++;
                        if (Math.Abs(j.Yaw) > SizeCap.MaxTurn + 1e-4f) overTurn++;
                        var (ex, ez) = SizeCap.TurnedFootprint(bx, by, bz, ax, j.Yaw);
                        if (Math.Abs(j.Dx) + ex / 2f > bx / 2f + 1e-4f || Math.Abs(j.Dz) + ez / 2f > bz / 2f + 1e-4f) { outside++; why ??= $"{s} bay {bi.Bay} cell {cell} {n}: {ex:F3}x{ez:F3} at ({j.Dx:F3},{j.Dz:F3}) in {bx:F3}x{bz:F3}"; }
                        // The corners of the drawn crate itself (lid footprint and card, turned about the cell's centre then offset).
                        var lid = SizeCap.BoxParts(bx, by, bz, ax)[0];
                        float a = lid.Sx / 2f + (ax ? 0f : SizeCap.CardDepth / 2f), c = lid.Sz / 2f + (ax ? SizeCap.CardDepth / 2f : 0f);
                        double r = j.Yaw * Math.PI / 180.0;
                        foreach (var (u, v) in new[] { (a, c), (-a, c), (a, -c), (-a, -c) })
                        {
                            float x = (float)(u * Math.Cos(r) + v * Math.Sin(r)) + j.Dx, z = (float)(-u * Math.Sin(r) + v * Math.Cos(r)) + j.Dz;
                            if (Math.Abs(x) > bx / 2f + 1e-4f || Math.Abs(z) > bz / 2f + 1e-4f) { outside++; why ??= $"corner {s} bay {bi.Bay} cell {cell} ({x:F3},{z:F3})"; }
                        }
                        dx.Add((int)Math.Round((j.Dx + j.Dz) * 1000)); yw.Add((int)Math.Round(j.Yaw * 10));
                    }
                }
            int overlaps = 0;
            for (int i = 0; i < all.Count; i++) for (int k = i + 1; k < all.Count; k++)
            {
                var A = all[i]; var B = all[k];
                if (Math.Abs(A.Cx - B.Cx) < (A.Sx + B.Sx) / 2f - 1e-3f && Math.Abs(A.Cy - B.Cy) < (A.Sy + B.Sy) / 2f - 1e-3f && Math.Abs(A.Cz - B.Cz) < (A.Sz + B.Sz) / 2f - 1e-3f) overlaps++;
            }
            Check(overlaps == 0, $"RULE irregular crates {s}: no two shelf cells overlap ({all.Count} cells), so a crate inside its cell never overlaps a neighbour");
        }
        Check(outside == 0, $"RULE irregular crates: every turned and offset crate (card in front counted) inside its cell's drawn box, every shelf cell of every size, both run directions ({tried} tried)" + (why == null ? "" : " [" + why + "]"));
        {
            var lid = SizeCap.BoxParts(0.45f, 0.40f, 0.54f, true)[0];
            var (fx, fz) = SizeCap.TurnedFootprint(0.45f, 0.40f, 0.54f, true, 0f);
            var (gx, gz) = SizeCap.TurnedFootprint(0.45f, 0.40f, 0.54f, true, 7f);
            Check(Math.Abs(fx - lid.Sx) < 1e-4f && Math.Abs(fz - (lid.Sz + SizeCap.CardDepth)) < 1e-4f && gx > fx + 0.02f && gz > fz,
                $"RULE irregular footprint: square = the crate plus the card's depth across ({fx:F3} x {fz:F3}); turned 7 degrees it grows ({gx:F3} x {gz:F3})");
        }
        Check(overTurn == 0, $"RULE irregular crates: every turn within {SizeCap.MaxTurn} degrees");
        Check(notSame == 0 && offNonZero == 0, "RULE irregular crates: the same kind and place give the same pose every time (seeded, no random); switch off = centred and square");
        Check(dx.Count > 50 && yw.Count > 50, $"RULE irregular crates: not a grid ({dx.Count} different offsets, {yw.Count} different turns)");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs")), all2 = string.Join("\n", System.IO.Directory.GetFiles(R4Tests.Src(""), "*.cs", System.IO.SearchOption.AllDirectories).Select(System.IO.File.ReadAllText));
        Check(pres.Contains("var jp = SizeCap.Jitter(c.Prefab, b, c.Cell, box.x, box.y, box.z, alongX0, irregular);") && pres.Contains("smp.transform.SetParent(jit.transform, false);") && pres.Contains("Card(jit.transform,"),
            "irregular glue: crate, sample and card turn and move together under the seeded holder");
        Check(!System.IO.File.ReadAllText(R4Tests.Src("Logic/SizeCap.cs")).Contains("Random") && !System.IO.File.ReadAllText(R4Tests.Src("Logic/CombinedKinds.cs")).Contains("Random"),
            "RULE irregular: no Random in the seeded logic");
    }

    // A store with many armour pieces and many bar kinds (some modded, landing in the modded section), beside other materials.
    public static List<ItemFacts> Gear(int armour, int bars, int mats)
    {
        var L = new List<ItemFacts>();
        string[] at = { "Helmet", "Chest", "Legs", "Shoulder", "Hands" };
        for (int i = 0; i < armour; i++) L.Add(F("ArmorTest" + i.ToString("D2") + "_DO", at[i % at.Length], 1, 1));
        for (int i = 0; i < bars; i++) for (int k = 0; k < 1 + i % 3; k++) L.Add(i % 2 == 0 ? F("Item_Test" + i + "Bar_RtD", "Material", 20, 50, "modded") : F("PT_AlloyTest" + i, "Material", 20, 50, "bar"));
        for (int i = 0; i < mats; i++) L.Add(F("Mat" + i.ToString("D3"), "Material", 10, 50));
        return L;
    }

    static void Families(Action<bool, string> Check)
    {
        // Classifiers: section first, then name; modded names fall in; look-alikes do not.
        Check(CombinedKinds.IsArmour("armour", "ArmorCrusaderChest_DO") && CombinedKinds.IsArmour("armour", "XY_ModHood") && !CombinedKinds.IsArmour("utility", "ArmorPlagueBelt_DO") && !CombinedKinds.IsArmour("modded", "ArmorTest") && !CombinedKinds.IsArmour("armour", null),
            "RULE armour class: the armour SECTION decides (any name, modded too); a belt in utility or an armour-named thing elsewhere does not");
        string[] barYes = { "Item_GoldBar_RtD", "FelmetalBar_RtD", "PT_AlloyWarSteel", "SilverIngot", "XY_MoonIngot", "BlackMetalBar_x" };
        string[] barNo = { "Barley", "Barley_Bar", "BarrelBar", "BarleyFlour", "BarrelRings", "ElderBark", "PT_BombBar", "Bard_Lute", "Wood" };
        foreach (var n in barYes) Check(CombinedKinds.IsBar("modded", n) && CombinedKinds.IsBar("metal", n), $"RULE bar class: '{n}' (metal or a catch-all section) is a bar");
        foreach (var n in barNo) Check(!CombinedKinds.IsBar("modded", n), $"RULE bar class: '{n}' is not a bar");
        Check(!CombinedKinds.IsBar("produce", "Item_GoldBar") && !CombinedKinds.IsBar("onehanded", "CrowBar") && !CombinedKinds.IsBar("meals", "CandyBar"),
            "RULE bar class: SECTION first: food, weapons, produce never become bars by name");
        Check(CabinetFamilies.ForCombined("ArmorX", "armour", Combined.Armour) == CabinetFamilies.ArmourRack && CabinetFamilies.ForCombined("ArmorX", "armour", Combined.Scrolls | Combined.Bars) == null
              && CabinetFamilies.ForCombined("Item_GoldBar_RtD", "modded", Combined.Bars) == CabinetFamilies.BarPile && CabinetFamilies.ForCombined("Item_GoldBar_RtD", "modded", Combined.Armour) == null,
            "RULE combined routes: each family only with its own switch");
        // Units: furniture inside the bay and the footprint, exact parts; cells side by side; copies inside cells.
        foreach (var id in new[] { CabinetFamilies.ArmourRack, CabinetFamilies.BarPile })
        {
            var t = UnitTypes.Get(id);
            Check(t.Id == id && t.Cabinet && t.Fill && t.Arrange != null, $"RULE {id}: a cabinet that fills (several kinds to one bay)");
            foreach (var (s, w, h, d, top) in UnitTests.Sizes)
            {
                var runs = ShelfLayout.Runs(s, w, h, d); var infos = ShelfLayout.BayInfos(runs); var places = ShelfLayout.Places(runs); var st = Layout.StyleOf(s);
                var inParts = new List<PartBox>(); var outParts = new List<PartBox>();
                bool exact = true, cellsOk = true, copiesIn = true; string why = null;
                foreach (var bi in infos)
                {
                    var run = runs[bi.RackIndex];
                    int bay = bi.Bay - infos.First(x => x.RackIndex == bi.RackIndex).Bay;
                    var parts = UnitTypes.BayParts(t, run, bay, st);
                    (bi.Outside ? outParts : inParts).AddRange(parts);
                    int boards = run.Outside ? run.Levels : run.Levels - 1;
                    int want = id == CabinetFamilies.ArmourRack ? 2 + run.Levels : 2 + 2 * run.Levels + boards;
                    if (parts.Count != want) { exact = false; why = $"{parts.Count} != {want}"; }
                    float used = ShelfLayout.ColsPerBay * ShelfLayout.SlotW;
                    float a0 = run.AlongZ ? run.Z1 - (bay + 1) * used : run.X0 + bay * used, a1 = a0 + used;
                    var cells = Enumerable.Range(0, UnitTypes.CellsPerBay(t, run.Levels)).Select(c => ShelfLayout.CellPlace(places, bi, t.CellsPerLevel, c, t.CellFillH)).ToList();
                    foreach (var p in cells)
                    {
                        float c = run.AlongZ ? p.Cz : p.Cx, half = (run.AlongZ ? p.Sz : p.Sx) / 2f;
                        if (c - half < a0 - 1e-3f || c + half > a1 + 1e-3f || Math.Abs(2 * half - used / t.CellsPerLevel) > 1e-3f) { cellsOk = false; why = "cell"; }
                        var box = (x: p.Sx * 0.9f, y: p.Sy * 0.9f, z: p.Sz * 0.9f);
                        for (int n = 1; n <= t.ModelsFull; n++)
                            foreach (var q in CabinetArrange.Boxes(t.Arrange, n, box.x, box.y, box.z, CabinetArrange.RunAlongX(p.Yaw)))
                                if (Math.Abs(q.Cx) + q.Sx / 2f > box.x / 2f + 1e-4f || Math.Abs(q.Cy) + q.Sy / 2f > box.y / 2f + 1e-4f || Math.Abs(q.Cz) + q.Sz / 2f > box.z / 2f + 1e-4f) { copiesIn = false; why = "copy"; }
                    }
                    for (int i = 0; i < cells.Count; i++) for (int j = i + 1; j < cells.Count; j++)
                        if (Math.Abs(cells[i].Cx - cells[j].Cx) < (cells[i].Sx + cells[j].Sx) / 2f - 1e-3f && Math.Abs(cells[i].Cy - cells[j].Cy) < (cells[i].Sy + cells[j].Sy) / 2f - 1e-3f && Math.Abs(cells[i].Cz - cells[j].Cz) < (cells[i].Sz + cells[j].Sz) / 2f - 1e-3f) { cellsOk = false; why = "overlap"; }
                }
                var errs = Layout.Check(inParts, w, h, d).Concat(ShelfLayout.CheckOutside(outParts, w, h, d)).Where(e => !e.StartsWith("duplicate") && !e.Contains("parts > budget")).ToList();
                Check(errs.Count == 0, $"RULE {id} {s}: vanilla part names only, inside the footprint / lean-to" + (errs.Count > 0 ? " [" + errs[0] + "]" : ""));
                Check(exact, $"RULE {id} {s}: exact parts a bay" + (exact ? "" : " [" + why + "]"));
                Check(cellsOk, $"RULE {id} {s}: {t.CellsPerLevel} cells a level, equal, inside the bay, none overlapping" + (cellsOk ? "" : " [" + why + "]"));
                Check(copiesIn, $"RULE {id} {s}: every copy inside its cell (cell x 0.9, as the presenter draws)" + (copiesIn ? "" : " [" + why + "]"));
            }
        }
        Check(UnitTypes.Get(CabinetFamilies.ArmourRack).Hang && !UnitTypes.Get(CabinetFamilies.BarPile).Hang && SizeCap.TryRule("armourrack cell", out var ar) && ar.Abs <= SizeCap.MaxAcross && ar.AbsY <= SizeCap.MaxHungY && SizeCap.TryRule("barpile cell", out var bp) && bp.Abs <= SizeCap.MaxAcross,
            "RULE combined sizes: armour hangs by its top, at most 0.35 m across and 0.55 m long; a bar at most 0.35 m");
        // Planner: several kinds to one container, never one bar alone, never worse, switch off = 0.9.9.
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d);
            var idx = Index(Gear(s == Size.Shed ? 6 : 24, s == Size.Shed ? 4 : 13, s == Size.Shed ? 20 : 300));
            var off = UnitPlanner.Plan(idx, runs, top, 1, top, ShownRules.CabinetLookup(true, null, true, true, true, true, Combined.Scrolls));
            var on = UnitPlanner.Plan(idx, runs, top, 1, top, ShownRules.CabinetLookup(true, null, true, true, true, true, Combined.Scrolls | Combined.Armour | Combined.Bars));
            Check(on.NotShownKinds <= off.NotShownKinds && on.Sections.Sum(g => g.Shown) + on.NotShownKinds == idx.Models, $"RULE armour/bars {s}: never worse ({off.NotShownKinds} -> {on.NotShownKinds}), no count lost");
            var arm = on.Bays.Where(b => b.Type == CabinetFamilies.ArmourRack).ToList();
            var bar = on.Bays.Where(b => b.Type == CabinetFamilies.BarPile).ToList();
            int armK = arm.SelectMany(b => b.Cells).Select(c => c.Key).Distinct().Count(), barK = bar.SelectMany(b => b.Cells).Select(c => c.Key).Distinct().Count();
            int offArmCells = off.Bays.Where(b => b.Type == UnitTypes.Shelf).SelectMany(b => b.Cells).Count(c => c.Prefab.StartsWith("ArmorTest"));
            int offBarCells = off.Bays.Where(b => b.Type == UnitTypes.Shelf).SelectMany(b => b.Cells).Count(c => c.Prefab.Contains("Bar_RtD") || c.Prefab.StartsWith("PT_Alloy"));
            System.Console.WriteLine($"  armour/bars {s}: armour {armK} kinds in {arm.Count} peg racks (off: {offArmCells} shelf cells); bars {barK} kinds in {bar.Count} piles (off: {offBarCells} shelf cells)");
            Check(bar.SelectMany(b => b.Cells).All(c => c.Models >= 2), $"RULE bar piles {s}: never one bar alone in a stocked pile");
            if (s == Size.Warehouse)
                Check(armK == 24 && arm.Count <= 2 && barK == 13 && bar.Count <= 2 && arm.All(b => b.Cells.Select(c => c.Key).Distinct().Count() >= 3) && bar.All(b => b.Cells.Select(c => c.Key).Distinct().Count() >= 3),
                    $"RULE armour/bars warehouse: 24 armour kinds share {arm.Count} peg rack(s), 13 bar kinds {bar.Count} pile rack(s), several kinds each");
            var on1 = UnitPlanner.Plan(idx, runs, top, 1, top, ShownRules.CabinetLookup(true, null, true, true, true, true, Combined.None));
            var on0 = UnitPlanner.Plan(idx, runs, top, 1, top, ShownRules.CabinetLookup(true, null, true, true, true, true));
            Check(CabinetPlanTests.Digest(on1) == CabinetPlanTests.Digest(on0), $"RULE combined switches {s}: all off = the 0.9.9 plan field for field");
            var table = PickTableBuild.From(on, ShelfLayout.BayInfos(runs), ShelfLayout.Places(runs), idx, null, null, null, null, runs, s);
            int cellsN = arm.Concat(bar).Sum(b => b.Cells.Count);
            int named = table.Boxes.Count(b => arm.Concat(bar).Any(r => r.Cells.Any(c => c.Key == b.Key)));
            Check(named >= cellsN && cellsN > 0, $"RULE armour/bars {s}: one pick box per cell naming its kind ({named} >= {cellsN})");
        }
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs"));
        Check(pres.Contains("combined |= Combined.Armour") && pres.Contains("combined |= Combined.Bars") && pres.Contains("type.Id + \" cell\", type.Hang);"),
            "armour/bars glue: the presenter follows both switches and hangs armour by its top");
    }

    static void Classifier(Action<bool, string> Check)
    {
        string[] yes = { "PT_EnchantScroll", "PT_EnchantScrollBoss", "PT_HallRoom_Gemcutter_Mountain", "PT_HallRoomU_MonolithHall", "PoV_TreasureMap_Meadows",
                         "XY_TreasureMap_Swamp", "scroll_of_fire", "OldDeed", "MapFragment", "WorldMap", "Map_Plains", "LostPage", "RS_Parchment" };
        string[] no = { "MapleSeed_RtD", "MapleWood", "PT_BombScroll", "Stone", "Wood", "PT_GlyphMemory", "MWL_skillBook_Sneak_bookTier1", "SilverMapping_x", "Trophy_Map" };
        foreach (var n in yes) Check(CombinedKinds.IsScroll("modded", n), $"RULE scroll class: '{n}' in the modded section is a scroll kind");
        foreach (var n in no.Take(8)) Check(!CombinedKinds.IsScroll("modded", n), $"RULE scroll class: '{n}' is not a scroll kind");
        Check(CombinedKinds.IsScroll("materials", "PT_HallRoom_X") && CombinedKinds.IsScroll("other", "Map_X") && CombinedKinds.IsScroll("utility", "Deed_X"),
            "RULE scroll class: materials, other and utility sections are tested by name too");
        Check(!CombinedKinds.IsScroll("trophies", "Trophy_Map") && !CombinedKinds.IsScroll("onehanded", "ScrollSword") && !CombinedKinds.IsScroll("valuables", "TreasureMap")
              && !CombinedKinds.IsScroll(null, "PT_EnchantScroll") && !CombinedKinds.IsScroll("modded", null) && !CombinedKinds.IsScroll("modded", ""),
            "RULE scroll class: SECTION first: a weapon, trophy or valuable is never a scroll whatever its name; no section or no name = no");
        Check(CabinetFamilies.ForCombined("PT_EnchantScroll", "modded", Combined.Scrolls) == CabinetFamilies.ScrollRack
              && CabinetFamilies.ForCombined("PT_EnchantScroll", "modded", Combined.None) == null
              && CabinetFamilies.ForCombined("Stone", "modded", Combined.Scrolls) == null,
            "RULE scroll route: a scroll kind takes the scroll rack only with its switch on; a non-scroll never");
    }

    static void Rack(Action<bool, string> Check)
    {
        var t = UnitTypes.Get(CabinetFamilies.ScrollRack);
        Check(t.Id == CabinetFamilies.ScrollRack && t.Cabinet && t.Arrange == CabinetArrange.Scroll && t.CellsPerLevel == 4 && t.StacksPerCell >= 12,
            "RULE scroll rack unit: a cabinet, four pigeonholes a level, many stacks a hole");
        // Rolls: follow stock, never one alone, never a readable count, capped.
        Check(ScrollRack.Rolls(0) == 0 && ScrollRack.Rolls(1) == 2 && ScrollRack.Rolls(2) == 2 && ScrollRack.Rolls(3) == 3 && ScrollRack.Rolls(12) == 6 && ScrollRack.Rolls(500) == 6 && ScrollRack.Rolls(-3) == 0,
            "RULE rolls: 0 for none, 2 for a little (never one alone), one more per 3 stacks, at most 6");
        Check(Enumerable.Range(1, 100).All(s => ScrollRack.Rolls(s) <= ScrollRack.RollMax && ScrollRack.Rolls(s) >= ScrollRack.RollMin) && Enumerable.Range(1, 99).All(s => ScrollRack.Rolls(s + 1) >= ScrollRack.Rolls(s)),
            "RULE rolls: never fall as stock grows; always 2..6");
        // The parts themselves are capped too, whatever count a caller passes (own mutant J6: the cap in RollParts raised by 6 survived).
        Check(ScrollRack.RollParts(50, 0.25f, 0.30f, 0.50f, 0f, 7u).Count == ScrollRack.RollMax && ScrollRack.RollParts(ScrollRack.RollMax + 1, 0.50f, 0.30f, 0.25f, 90f, 7u).Count == ScrollRack.RollMax
              && ScrollRack.RollParts(0, 0.25f, 0.30f, 0.50f, 0f, 7u).Count == 0,
            "RULE roll parts: never more than 6 rolls drawn in a hole, whatever count is asked; none for none");
        Check(ScrollRack.Seed("PT_A", 3, 4) == ScrollRack.Seed("PT_A", 3, 4) && ScrollRack.Seed("PT_A", 3, 4) != ScrollRack.Seed("PT_A", 3, 5) && ScrollRack.Seed("PT_A", 3, 4) != ScrollRack.Seed("PT_B", 3, 4)
              && ScrollRack.Seed("abc", 1, 2) == 0x58A155F4u,
            "RULE seed: FNV-1a over name and place, the same on every run and client (pinned value), different per place and kind");
        bool jitIn = true; for (int k = 0; k < 2000; k++) { float j = ScrollRack.Jit((uint)(k * 7919), k % 9); if (j < -1f || j > 1f) jitIn = false; }
        Check(jitIn, "RULE seed: the jitter is within [-1, 1]");
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d);
            var infos = ShelfLayout.BayInfos(runs);
            var places = ShelfLayout.Places(runs);
            var st = Layout.StyleOf(s);
            var inParts = new List<PartBox>(); var outParts = new List<PartBox>();
            bool exact = true, inBay = true, holesIn = true, holesApart = true, rollsIn = true, rollsAcross = true, rollsApart = true, tagIn = true; string why = null;
            foreach (var bi in infos)
            {
                var run = runs[bi.RackIndex];
                int bay = bi.Bay - infos.First(x => x.RackIndex == bi.RackIndex).Bay;
                var parts = UnitTypes.BayParts(t, run, bay, st);
                (bi.Outside ? outParts : inParts).AddRange(parts);
                int boards = run.Outside ? run.Levels : run.Levels - 1;
                if (parts.Count != 2 + 1 + (ScrollRack.Holes - 1) + boards + 1) { exact = false; why = $"{parts.Count} parts"; }
                float used = ShelfLayout.ColsPerBay * ShelfLayout.SlotW;
                float a0 = run.AlongZ ? run.Z1 - (bay + 1) * used : run.X0 + bay * used, a1 = a0 + used;
                foreach (var q in parts)
                {
                    float c = run.AlongZ ? q.Cz : q.Cx, half = (run.AlongZ ? q.Sz : q.Sx) / 2f;
                    if (c - half < a0 - 1e-3f || c + half > a1 + 1e-3f) { inBay = false; why = q.ToString(); }
                }
                // The holes: inside the bay's slots, side by side without overlap, each its rolls inside it, lying across the run.
                var holes = new List<SlotPlace>();
                for (int cell = 0; cell < UnitTypes.CellsPerBay(t, run.Levels); cell++) holes.Add(ShelfLayout.CellPlace(places, bi, t.CellsPerLevel, cell, t.CellFillH));
                foreach (var p in holes)
                {
                    float c = run.AlongZ ? p.Cz : p.Cx, half = (run.AlongZ ? p.Sz : p.Sx) / 2f;
                    if (c - half < a0 - 1e-3f || c + half > a1 + 1e-3f || Math.Abs(half * 2f - used / ScrollRack.Holes) > 1e-3f) { holesIn = false; why = $"hole {c:F3} +- {half:F3} in {a0:F3}..{a1:F3}"; }
                    foreach (int n in new[] { 1, 2, 3, 6 })
                    {
                        var rolls = ScrollRack.RollParts(n, p.Sx, p.Sy, p.Sz, p.Yaw, ScrollRack.Seed("k", bi.Bay, n));
                        if (rolls.Count != n) rollsIn = false;
                        foreach (var r in rolls)
                            foreach (var cn in Layout.Corners(r))
                                if (Math.Abs(cn.x) > p.Sx / 2f + 1e-3f || Math.Abs(cn.z) > p.Sz / 2f + 1e-3f || cn.y < -p.Sy / 2f - 1e-3f || cn.y > p.Sy / 2f + 1e-3f) { rollsIn = false; why = $"roll {r} out of hole {p.Sx:F2}x{p.Sy:F2}x{p.Sz:F2}"; }
                        foreach (var r in rolls)
                        {
                            // real-r7: rolls are skewed a few degrees on purpose; "across" is judged on the roll squared to the nearest quarter turn.
                            var sq = r; sq.Yaw = (float)(Math.Round(r.Yaw / 90.0) * 90.0);
                            var cs = Layout.Corners(sq).ToList();
                            float ex = cs.Max(q => q.x) - cs.Min(q => q.x), ez = cs.Max(q => q.z) - cs.Min(q => q.z);
                            if ((run.AlongZ ? ex : ez) < 3f * (run.AlongZ ? ez : ex)) { rollsAcross = false; why = $"roll {r} not across the run"; }
                        }
                        for (int i = 0; i < rolls.Count; i++) for (int j = i + 1; j < rolls.Count; j++)
                        {
                            var A = rolls[i]; var B = rolls[j];
                            float dAlong = run.AlongZ ? Math.Abs(A.Cz - B.Cz) : Math.Abs(A.Cx - B.Cx);
                            if (dAlong < A.Sx * 0.99f && Math.Abs(A.Cy - B.Cy) < A.Sx * 0.9f) { rollsApart = false; why = $"rolls {i},{j} share space"; }
                        }
                    }
                    var tg = ScrollRack.Tag(p.Sx, p.Sy, p.Sz, p.Yaw);
                    if (Math.Abs(tg.Cx) > p.Sx / 2f || Math.Abs(tg.Cz) > p.Sz / 2f || Math.Abs(tg.Cy) + tg.Sy / 2f > p.Sy / 2f + 1e-3f || tg.Sx > Math.Min(p.Sx, p.Sz)) { tagIn = false; why = "tag"; }
                }
                for (int i = 0; i < holes.Count; i++) for (int j = i + 1; j < holes.Count; j++)
                {
                    var A = holes[i]; var B = holes[j];
                    if (Math.Abs(A.Cx - B.Cx) < (A.Sx + B.Sx) / 2f - 1e-3f && Math.Abs(A.Cy - B.Cy) < (A.Sy + B.Sy) / 2f - 1e-3f && Math.Abs(A.Cz - B.Cz) < (A.Sz + B.Sz) / 2f - 1e-3f) { holesApart = false; why = $"holes {i},{j}"; }
                }
            }
            var errs = Layout.Check(inParts, w, h, d).Concat(ShelfLayout.CheckOutside(outParts, w, h, d)).Where(e => !e.StartsWith("duplicate") && !e.Contains("parts > budget")).ToList();
            Check(errs.Count == 0, $"RULE scroll rack {s}: vanilla part names only, inside the footprint / lean-to" + (errs.Count > 0 ? " [" + errs[0] + "]" : ""));
            Check(exact, $"RULE scroll rack {s}: exact parts a bay (2 posts, a back panel, 3 dividers, a board a level where no floor slab)" + (exact ? "" : " [" + why + "]"));
            Check(inBay, $"RULE scroll rack {s}: every part within its own bay" + (inBay ? "" : " [" + why + "]"));
            Check(holesIn, $"RULE scroll rack {s}: four holes a level, each a quarter of the bay, inside the bay" + (holesIn ? "" : " [" + why + "]"));
            Check(holesApart, $"RULE scroll rack {s}: no two holes overlap" + (holesApart ? "" : " [" + why + "]"));
            Check(rollsIn, $"RULE scroll rack {s}: n rolls, every roll inside its hole, both run directions" + (rollsIn ? "" : " [" + why + "]"));
            Check(rollsAcross, $"RULE scroll rack {s}: every roll lies across the run (its end to the room)" + (rollsAcross ? "" : " [" + why + "]"));
            Check(rollsApart, $"RULE scroll rack {s}: no two rolls share space" + (rollsApart ? "" : " [" + why + "]"));
            Check(tagIn, $"RULE scroll rack {s}: the picture tag inside its hole's box" + (tagIn ? "" : " [" + why + "]"));
        }
        Check(Layout.Parts.Contains(ScrollRack.RollPart), "RULE scroll rack: rolls are a vanilla part the layouts already use (wood_pole_log)");
        Check(SizeCap.IsExempt("scrollrack cell"), "scroll rack: its place is listed (no item copy is drawn there)");
        string pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs"));
        Check(pres.Contains("if (type.Arrange == CabinetArrange.Scroll)") && pres.Contains("ScrollRack.RollParts(ScrollRack.RollsVaried(c.Stacks, rs)") && pres.Contains("combined |= Combined.Scrolls"),
            "scroll rack glue: the presenter draws rolls from the pure plan and follows the switch");
    }

    static void Planner(Action<bool, string> Check)
    {
        foreach (var (s, w, h, d, top) in UnitTests.Sizes)
        {
            var runs = ShelfLayout.Runs(s, w, h, d);
            var idx = Index(Papers(s == Size.Shed ? 6 : 40, s == Size.Shed ? 6 : 72, s == Size.Shed ? 20 : 300));
            var off = UnitPlanner.Plan(idx, runs, top, 1, top, ShownRules.CabinetLookup(true, null, true, true, true, true));
            var off2 = UnitPlanner.Plan(idx, runs, top, 1, top, ShownRules.CabinetLookup(true, null, true, true, true, true, Combined.None));
            var on = UnitPlanner.Plan(idx, runs, top, 1, top, ShownRules.CabinetLookup(true, null, true, true, true, true, Combined.Scrolls));
            Check(CabinetPlanTests.Digest(off) == CabinetPlanTests.Digest(off2), $"RULE scroll switch {s}: off = the 0.9.9 plan field for field");
            Check(on.NotShownKinds <= off.NotShownKinds, $"RULE scroll never worse {s}: kinds not shown {off.NotShownKinds} -> {on.NotShownKinds}");
            Check(on.Sections.Sum(g => g.Shown) + on.NotShownKinds == idx.Models, $"scroll {s}: no count lost");
            var racks = on.Bays.Where(b => b.Type == CabinetFamilies.ScrollRack).ToList();
            int paperKinds = idx.Sections.SelectMany(x => x.Models).Count(m => CombinedKinds.IsScroll(x_sid(idx, m), m.Prefab));
            int inRacks = racks.SelectMany(b => b.Cells).Select(c => c.Key).Distinct().Count();
            int shelfCellsOff = off.Bays.Where(b => b.Type == UnitTypes.Shelf).SelectMany(b => b.Cells).Count(c => CombinedKinds.IsScroll("modded", c.Prefab));
            System.Console.WriteLine($"  scroll racks {s}: {paperKinds} paper kinds -> {racks.Count} racks hold {inRacks} kinds; with racks off those kinds took {shelfCellsOff} shelf cells (one crate each when boxed)");
            if (s == Size.Warehouse)
            {
                Check(racks.Count >= 1 && racks.Count <= 4 && inRacks == paperKinds, $"RULE scroll racks warehouse: {paperKinds} paper kinds share {racks.Count} rack(s) (several kinds to one container), all of them shown there");
                Check(racks.All(b => b.Cells.Select(c => c.Key).Distinct().Count() >= 4), "RULE scroll racks: every rack holds several kinds");
                Check(shelfCellsOff > 3 * inRacks / 2, $"scroll racks warehouse: without racks the papers took {shelfCellsOff} shelf cells");
            }
            // Label: every hole of a rack is a pick box naming its kind (PickTableBuild uses the same CellPlace).
            var infos = ShelfLayout.BayInfos(runs); var places = ShelfLayout.Places(runs);
            var table = PickTableBuild.From(on, infos, places, idx, null, null, null, null, runs, s);
            int holes = racks.Sum(b => b.Cells.Count);
            int named = table.Boxes.Count(b => racks.Any(r => r.Cells.Any(c => c.Key == b.Key)) && Math.Min(b.Sx, b.Sz) < 0.3f);
            Check(named == holes, $"RULE scroll racks {s}: one pick box per hole, a quarter-bay wide, each naming its kind ({named} of {holes})");
        }
    }

    static string x_sid(DisplayIndex idx, ModelEntry m) { foreach (var se in idx.Sections) if (se.Models.Contains(m)) return se.Section.Id; return null; }
}
