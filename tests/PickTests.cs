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
        // real-r1: the pick starts at the player (minDist): a box the camera sits in, or one between the camera and the player, is
        // skipped; a box the player stands in still counts; 0 = as before.
        var packed = new List<PickBox> { B(0, 0, 0, "AroundCamera", 10, 1.0f), B(0, 0, 1.2f, "BetweenCamAndPlayer"), B(0, 0, 4, "Looked"), B(0, 0, 2.5f, "AroundPlayer", 10, 1.0f) };
        i = CellPick.Nearest(packed, 0, 0, 0, 0, 0, 1, CellPick.MaxDistance, 2.0f, out d);
        Check(i >= 0 && packed[i].Key == "AroundPlayer", $"RULE pick from the player: with the camera 2 m behind the player, the cell around the camera (t 0) and the one between (t 0.98) are skipped; the box the player stands in wins (got {(i < 0 ? "none" : packed[i].Key)})");
        i = CellPick.Nearest(packed, 0, 0, 0, 0, 0, 1, CellPick.MaxDistance, 3.5f, out d);
        Check(i >= 0 && packed[i].Key == "Looked", $"RULE pick from the player: past every near box the looked-at one wins (got {(i < 0 ? "none" : packed[i].Key)})");
        i = CellPick.Nearest(packed, 0, 0, 0, 0, 0, 1, CellPick.MaxDistance, 0f, out d);
        Check(i >= 0 && packed[i].Key == "AroundCamera", "pick from the player: minDist 0 = the old rule (the box around the camera wins)");
        // real-r2 step 1b (the clause round 1 left untested): a box that BEGINS before the player and REACHES past the player is
        // still named; one that ends before the player is not. Camera at 0, player at 2.0 along +z.
        var reach = new List<PickBox> { B(0, 0, 2.2f, "ReachesPast", 10, 1.0f), B(0, 0, 4, "Behind") };   // ReachesPast spans 1.7..2.7
        i = CellPick.Nearest(reach, 0, 0, 0, 0, 0, 1, CellPick.MaxDistance, 2.0f, out d);
        Check(i >= 0 && reach[i].Key == "ReachesPast" && Math.Abs(d - 1.7f) < 1e-3f, $"RULE pick from the player: a box entered at 1.7 m that reaches to 2.7 m, past the player at 2.0 m, is still named (got {(i < 0 ? "none" : reach[i].Key)})");
        var ends = new List<PickBox> { B(0, 0, 1.5f, "EndsBefore", 10, 0.8f), B(0, 0, 4, "Behind") };   // EndsBefore spans 1.1..1.9
        i = CellPick.Nearest(ends, 0, 0, 0, 0, 0, 1, CellPick.MaxDistance, 2.0f, out d);
        Check(i >= 0 && ends[i].Key == "Behind", $"RULE pick from the player: a box that ends at 1.9 m, before the player at 2.0 m, is skipped (got {(i < 0 ? "none" : ends[i].Key)})");
        Check(CellPick.Exits(B(0, 0, 2.2f, "k", 10, 1.0f), 0, 0, 0, 0, 0, 1, 2.0f) && !CellPick.Exits(B(0, 0, 1.5f, "k", 10, 0.8f), 0, 0, 0, 0, 0, 1, 2.0f), "pick exits: inside at 2.0 for the 1.7..2.7 box, outside for the 1.1..1.9 box");
        i = CellPick.Nearest(packed, 0, 0, 0, 0, 0, 1, CellPick.MaxDistance, out d);
        Check(i >= 0 && packed[i].Key == "AroundCamera", "pick: the 9-argument overload is the old rule");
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
        // real-r2 step 1: the label never shows markup. Seen in a client: "<#BE0505>Assassin Blood Hood x 3" and "<#9289AA>Mage Blood Drape x 1".
        Check(CellPick.Text("<#BE0505>Assassin Blood Hood", "$item_x", "X", "X", 3) == "Assassin Blood Hood x 3", "RULE label markup: a TMP short colour tag <#RRGGBB> is stripped from the name (seen in a client)");
        Check(CellPick.Text("<#9289AA>Mage Blood Drape", "$item_x", "X", "X", 1) == "Mage Blood Drape x 1", "RULE label markup: second seen name stripped");
        Check(CellPick.Clean("<color=#FF0000>Red</color> <b>bold</b> <i>it</i> <size=20>big</size> <color=red>named</color>") == "Red bold it big named", "label markup: <color=...>, </color>, <b>, <i>, <size=...> and their closers are stripped");
        Check(CellPick.Clean("Hood <#BE05") == "Hood" && CellPick.Clean("<color=#FF0000 Unclosed") == "" && CellPick.Text("<color=#FF0000 Unclosed", "$item_hood", "Hood", "Hood", 2) == "$item_hood x 2", "RULE label markup: an unclosed tag is stripped to the end of the string; an emptied name falls through to the token");
        Check(CellPick.Clean("Sword <3 Shield") == "Sword <3 Shield" && CellPick.Clean("a < b") == "a < b" && CellPick.Clean("Key <of> Doors") == "Key <of> Doors" && CellPick.Clean("<-> arrow") == "<-> arrow",
            "RULE label markup: a '<' followed by a space, a digit or a word that is not a TMP tag name is text and stays");
        Check(CellPick.Clean("<#abc>x</#abc>") == "x" && CellPick.Clean("<#12345G>x") == "<#12345G>x" && CellPick.Clean("  <b> ") == "" && CellPick.Clean(null) == null && CellPick.Clean("") == "",
            "label markup: '#' needs hex digits only; the result is trimmed; null and empty pass through");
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
