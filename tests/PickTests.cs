// wow-r1 step 2: naming the item under the crosshair (CellPick, pure): nearest box on the ray, the solid-hit limit, the off switch,
// the text and how it composes with the game's own hover line.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class PickTests
{
    static PickBox B(float cx, float cy, float cz, string key, long total = 10, float s = 0.45f)
        => new PickBox { Cx = cx, Cy = cy, Cz = cz, Sx = s, Sy = s, Sz = s, Key = key, Prefab = key, Token = "$item_" + key.ToLowerInvariant(), Total = total };

    public static void Run(Action<bool, string> Check)
    {
        // Three boxes along +z at 2, 4 and 6 m from a camera at the origin looking down +z; one off to the side.
        var boxes = new List<PickBox> { B(0, 0, 6, "Far"), B(0, 0, 2, "Near"), B(0, 0, 4, "Mid"), B(3, 0, 2, "Aside") };
        int i = CellPick.Nearest(boxes, 0, 0, 0, 0, 0, 1, CellPick.MaxDistance, out float d);
        Check(i >= 0 && boxes[i].Key == "Near" && Math.Abs(d - 1.775f) < 1e-3f, $"RULE pick: the nearest box on the ray wins (got {(i < 0 ? "none" : boxes[i].Key)} at {d:F3}, want Near at 1.775)");
        i = CellPick.Nearest(boxes, 0, 0, 0, 0, 0, 1, 1.5f, out d);
        Check(i < 0, "RULE pick: a limit short of the first box names nothing (a wall between)");
        i = CellPick.Nearest(boxes, 0, 0, 0, 0, 0, 1, 3.0f, out d);
        Check(i >= 0 && boxes[i].Key == "Near", "pick: a limit past the first box and short of the second still names the first");
        i = CellPick.Nearest(boxes, 0, 0, 0, 0, 0, -1, CellPick.MaxDistance, out d);
        Check(i < 0, "RULE pick: looking away names nothing");
        i = CellPick.Nearest(boxes, 0, 0.5f, 0, 0, 0, 1, CellPick.MaxDistance, out d);
        Check(i < 0, "pick: a ray above every box (0.5 m up, boxes 0.225 m high) misses");
        i = CellPick.Nearest(boxes, 0, 0, 0, 0.832f, 0, 0.5547f, CellPick.MaxDistance, out d);   // toward (3, 0, 2)
        Check(i >= 0 && boxes[i].Key == "Aside", "pick: a slanted ray finds the box beside (3, 0, 2)");
        i = CellPick.Nearest(boxes, 0, 0, 2, 0, 0, 1, CellPick.MaxDistance, out d);
        Check(i >= 0 && boxes[i].Key == "Near" && d == 0f, "pick: a camera inside a box names that box at distance 0");
        i = CellPick.Nearest(boxes, 0, 0, 0, 0, 0, 1, 0f, out d);
        Check(i < 0 && CellPick.Nearest(null, 0, 0, 0, 0, 0, 1, 5f, out d) < 0 && CellPick.Nearest(new List<PickBox>(), 0, 0, 0, 0, 0, 1, 5f, out d) < 0, "pick: limit 0, null or empty table -> nothing (no throw)");
        i = CellPick.Nearest(boxes, 0, 0, 0, 0, 0, 1, 20f, out d);
        Check(i >= 0 && boxes[i].Key == "Near", "pick: a limit past MaxDistance still works on the nearest (the glue caps it; Limit does too)");
        var far = new List<PickBox> { B(0, 0, 12, "TooFar") };
        Check(CellPick.Nearest(far, 0, 0, 0, 0, 0, 1, CellPick.Limit(false, 0f), out d) < 0, "RULE pick: a box past MaxDistance (10 m) is not named");

        // Enter: the slab test.
        Check(CellPick.Enter(B(0, 0, 2, "k"), 0, 0, 0, 0, 0, 1, out float t) && Math.Abs(t - 1.775f) < 1e-3f, "pick enter: entry distance = centre - half size");
        Check(!CellPick.Enter(B(0, 0, 2, "k"), 1, 0, 0, 0, 0, 1, out t), "pick enter: a parallel ray outside the slab misses");
        Check(CellPick.Enter(B(0, 0, 2, "k"), 0.2f, 0, 0, 0, 0, 1, out t), "pick enter: a parallel ray inside the slab hits");

        // Limit: the physics hit cuts the reach; no hit = MaxDistance; a hit beyond MaxDistance is still capped.
        Check(CellPick.Limit(false, 0f) == CellPick.MaxDistance && CellPick.Limit(true, 3.2f) == 3.2f && CellPick.Limit(true, 50f) == CellPick.MaxDistance && CellPick.Limit(true, -1f) == 0f,
            "RULE pick limit: no solid hit = 10 m; a solid hit at 3.2 m = 3.2 m; a hit at 50 m = 10 m; a negative hit = 0");

        // Active: the off switch.
        Check(CellPick.Active(true, true, false, true, true), "RULE pick active: setting on, contents shown, window closed, player, near -> on");
        Check(!CellPick.Active(false, true, false, true, true), "RULE pick active: [Display] Item names off -> off");
        Check(!CellPick.Active(true, false, false, true, true), "RULE pick active: Show contents off -> off");
        Check(!CellPick.Active(true, true, true, true, true), "RULE pick active: the storage window open -> off (nothing shown)");
        Check(!CellPick.Active(true, true, false, false, true) && !CellPick.Active(true, true, false, true, false), "pick active: no local player, or too far -> off");

        // Text.
        Check(CellPick.Text("Iron", "$item_iron", "Iron", "Iron", 1240) == "Iron x 1,240", "RULE pick text: 'Iron x 1,240'");
        Check(CellPick.Text(null, "$item_iron", "Iron", "Iron", 7) == "$item_iron x 7", "pick text: no localizer -> the token");
        Check(CellPick.Text("", null, "Iron", "Iron", 7) == "Iron x 7" && CellPick.Text(null, null, null, "?key", 7) == "?key x 7", "pick text: falls back to the prefab, then the key; never empty");
        Check(CellPick.Text("Wood", "$item_wood", "Wood", "Wood", 1234567) == "Wood x 1,234,567" && CellPick.Text("Wood", "$item_wood", "Wood", "Wood", 0) == "Wood x 0" && CellPick.Text("Wood", "$item_wood", "Wood", "Wood", -3) == "Wood x 0",
            "pick text: millions grouped; zero shown as 0; a negative total shown as 0, never hidden");

        // wow-r2: when our own label shows.
        Check(CellPick.Show("Iron x 5", true, true) && CellPick.Show("Iron x 5", false, false), "RULE pick label: shown when the game hovers our building, or nothing");
        Check(!CellPick.Show("Iron x 5", true, false), "RULE pick label: the game hovers something else -> hidden");
        Check(!CellPick.Show(null, false, false) && !CellPick.Show("", true, true), "RULE pick label: nothing picked -> hidden");
        Check(!CellPick.Covered(false, false, false, false, false), "RULE pick label: no UI up -> not covered");
        Check(CellPick.Covered(true, false, false, false, false) && CellPick.Covered(false, true, false, false, false) && CellPick.Covered(false, false, true, false, false) && CellPick.Covered(false, false, false, true, false) && CellPick.Covered(false, false, false, false, true), "RULE pick label: inventory, Esc menu, console, map or a hidden HUD each cover it");
        // Compose with the game's hover line.
        Check(CellPick.Compose("Iron x 5", "Warehouse\n[E] Open", true) == "Iron x 5\nWarehouse\n[E] Open", "RULE pick compose: our line above the building's own hover text (its Open line stays)");
        Check(CellPick.Compose("Iron x 5", "", true) == "Iron x 5" && CellPick.Compose("Iron x 5", null, false) == "Iron x 5", "pick compose: the game hovers nothing -> our line alone");
        Check(CellPick.Compose("Iron x 5", "Some other thing", false) == "Some other thing", "RULE pick compose: the game hovers something else -> its text alone, ours hidden");
        Check(CellPick.Compose(null, "Warehouse", true) == "Warehouse" && CellPick.Compose("", null, false) == "", "pick compose: nothing of ours -> the game's text unchanged");

        // The table the presenter fills: one box per drawn cell, the building total of the kind, the plan's revision.
        var tbl = new PickTable();
        tbl.Add(B(0, 0, 1, "A", 100)); tbl.Add(B(0, 0, 3, "A", 100)); tbl.Add(B(1, 0, 1, "B", 5));
        tbl.Revision = 7;
        Check(tbl.Boxes.Count == 3 && tbl.Boxes.All(b => b.Key != "A" || b.Total == 100), "pick table: a kind in two cells carries the building total in each box");
        tbl.Clear();
        Check(tbl.Boxes.Count == 0, "pick table: Clear empties it (reused, not reallocated)");

        // From a real plan: every drawn cell of a shelf plan gives one box inside its cell's place; totals equal the index's totals.
        var items = UnitTests.Mixed(240);
        var idx = new DisplayIndex(SectionTable.Default()); idx.Rebuild(items);
        var runs = ShelfLayout.Runs(Size.Shed, 4, 3, 4);
        var places = ShelfLayout.Places(runs); var infos = ShelfLayout.BayInfos(runs);
        var plan = UnitPlanner.Plan(idx, runs, 240, 1, 240);
        var table = PickTableBuild.From(plan, infos, places, idx);
        int cells = plan.Bays.Sum(b => b.Cells.Count);
        var totals = idx.Sections.SelectMany(s => s.Models).ToDictionary(m => m.Key, m => m.Total);
        Check(table.Boxes.Count == cells && cells > 0, $"RULE pick table from a plan: one box per drawn cell ({table.Boxes.Count} of {cells})");
        Check(table.Boxes.All(b => totals.TryGetValue(b.Key, out long tt) && tt == b.Total), "RULE pick table from a plan: each box carries the building's total of its kind (the index's Total)");
        bool inside = true;
        foreach (var bu in plan.Bays)
        {
            var type = UnitTypes.Get(bu.Type ?? UnitTypes.Shelf);
            foreach (var c in bu.Cells)
            {
                var p = ShelfLayout.CellPlace(places, infos[bu.Bay], type.CellsPerLevel, c.Cell, type.CellFillH);
                var bx = table.Boxes.First(b => b.Key == c.Key && Math.Abs(b.Cx - p.Cx) < 1e-3f && Math.Abs(b.Cz - p.Cz) < 1e-3f && Math.Abs(b.Cy - p.Cy) < 1e-3f);
                if (bx.Sx > p.Sx + 1e-3f || bx.Sy > p.Sy + 1e-3f || bx.Sz > p.Sz + 1e-3f) inside = false;
            }
        }
        Check(inside, "RULE pick table from a plan: every box sits at its cell's place and within its size");
        Check(table.Revision == idx.Revision, "pick table from a plan: carries the index revision");
    }
}
