// real-r3 step 2: SAY WHAT IS IN THE CRATE. The picture card on each boxed crate (SizeCap.CardBox, pure): on the crate's aisle side,
// inside the cell, facing the aisle, small; the boxed set, the plan and the pick table are untouched (every kind and count stays on
// the label); [Display] Crate cards off = round 2's drawing (source pins: the card is made only when the switch and Size cap are on).
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class CardTests
{
    public static void Run(Action<bool, string> Check)
    {
        // The warehouse's real slots: every facing a shelf cell has (back rack 0/180, side racks and islands +-90).
        var runs = ShelfLayout.Runs(Size.Warehouse, 10, 6, 12);
        var places = ShelfLayout.Places(runs); var infos = ShelfLayout.BayInfos(runs);
        var shelf = UnitTypes.Get(UnitTypes.Shelf);
        int checkedCells = 0, bad = 0; string first = null;
        var yaws = new HashSet<float>();
        foreach (var bi in infos)
            for (int cell = 0; cell < bi.Slots / ShelfLayout.ColsPerBay * shelf.CellsPerLevel; cell++)
            {
                var p = ShelfLayout.CellPlace(places, bi, shelf.CellsPerLevel, cell, shelf.CellFillH);
                var box = (x: p.Sx * 0.9f, y: p.Sy * 0.9f, z: p.Sz * 0.9f);   // the presenter's cell box
                bool alongX = CabinetArrange.RunAlongX(p.Yaw);
                var parts = SizeCap.BoxParts(box.x, box.y, box.z, alongX);
                var c = SizeCap.CardBox(box.x, box.y, box.z, alongX, p.Yaw);
                yaws.Add(p.Yaw);
                checkedCells++;
                // Aisle direction from the rack's face (the slot's yaw is set from FaceX / FaceZ).
                var rack = runs[bi.RackIndex];
                float ax = rack.FaceX, az = rack.FaceZ;
                float lidHalfX = parts[0].Sx / 2f, lidHalfZ = parts[0].Sz / 2f;
                bool front = ax != 0 ? Math.Abs(c.Cx - ax * lidHalfX) < 0.01f && Math.Abs(c.Cz) < 1e-4f : Math.Abs(c.Cz - az * lidHalfZ) < 0.01f && Math.Abs(c.Cx) < 1e-4f;
                bool inside = Math.Abs(c.Cx) + c.Sx / 2f <= box.x / 2f + 1e-4f && Math.Abs(c.Cz) + 0.001f <= box.z / 2f + 1e-4f && c.Cy - c.Sy / 2f >= -box.y / 2f - 1e-4f && c.Cy + c.Sy / 2f <= parts[0].Cy + parts[0].Sy / 2f + 1e-4f;
                // A quad faces the viewer when its forward points away from the viewer: forward = -(aisle direction).
                double r = c.Yaw * Math.PI / 180.0; float fx = (float)Math.Sin(r), fz = (float)Math.Cos(r);
                bool faces = Math.Abs(fx + ax) < 1e-3f && Math.Abs(fz + az) < 1e-3f;
                bool small = c.Sx <= SizeCap.CardSize + 1e-6f && c.Sx >= 0.05f;
                if (!(front && inside && faces && small)) { bad++; first ??= $"rack {rack.Name} yaw {p.Yaw}: front {front} inside {inside} faces {faces} size {c.Sx:F3} at ({c.Cx:F3},{c.Cy:F3},{c.Cz:F3})"; }
            }
        // real-r4 step 1b (owed from a reviewer's mutant on round 3: CardSize 0.13 -> 0.30 survived, since the size test above compares with
        // the constant itself). The card is bounded by the CRATE and the CELL it stands on, not by its own constant: at most two thirds of
        // the crate's height (the lid and the board stay visible above and below it), at most half the crate's front length, and at
        // least 0.05 m (readable), on every warehouse shelf cell.
        int sizeBad = 0; string sizeFirst = null; float maxCard = 0f;
        foreach (var bi in infos)
            for (int cell = 0; cell < bi.Slots / ShelfLayout.ColsPerBay * shelf.CellsPerLevel; cell++)
            {
                var p = ShelfLayout.CellPlace(places, bi, shelf.CellsPerLevel, cell, shelf.CellFillH);
                var box = (x: p.Sx * 0.9f, y: p.Sy * 0.9f, z: p.Sz * 0.9f);
                bool alongX = CabinetArrange.RunAlongX(p.Yaw);
                var lid = SizeCap.BoxParts(box.x, box.y, box.z, alongX)[0];
                float crateH = lid.Cy + lid.Sy / 2f + box.y / 2f, front = alongX ? lid.Sx : lid.Sz;
                var c = SizeCap.CardBox(box.x, box.y, box.z, alongX, p.Yaw);
                maxCard = Math.Max(maxCard, c.Sx);
                if (!(c.Sx <= crateH * 2f / 3f + 1e-4f && c.Sx <= front / 2f + 1e-4f && c.Sx >= 0.05f && c.Sx <= box.y / 2f))
                { sizeBad++; sizeFirst ??= $"card {c.Sx:F3} m, crate {crateH:F3} m high, front {front:F3} m, cell {box.y:F3} m high"; }
            }
        Check(sizeBad == 0, $"RULE crate card size: on every warehouse shelf cell the card is at most 2/3 of the crate's height and half its front, at least 0.05 m (largest {maxCard:F3} m; {sizeBad} bad{(sizeFirst == null ? "" : "; first " + sizeFirst)})");
        Check(bad == 0 && checkedCells > 100 && yaws.Count >= 3, $"RULE crate card: on every warehouse shelf cell ({checkedCells}, facings {string.Join("/", yaws.OrderBy(y => y))}) the card sits on the crate's aisle side, inside the cell, under the lid, faces the aisle, at most {SizeCap.CardSize} m ({bad} bad{(first == null ? "" : "; first " + first)})");

        // The card is drawn per boxed CELL, and the boxed set comes from the plan's cells, so every boxed kind gets its own card (39
        // different hall-room tokens -> 39 different pictures); the plan and pick table never see it.
        var hall = RealTests2.Measured.Where(m => m.prefab.StartsWith("PT_HallRoom")).ToList();
        var set = SizeCap.Boxed(hall, true);
        Check(set.Count == 39, $"crate card: the 39 measured hall-room tokens are boxed, one crate and one card each (got {set.Count})");

        // Source pins: the presenter makes a card only for a boxed cell, only with the switch (which needs Size cap), and the switch is in
        // the redraw key; the planner and the pick table never name the card.
        string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, "../../../../src/Display/"));
        string pres = System.IO.File.ReadAllText(root + "ShelfPresenter.cs");
        Check(pres.Contains("if (cards) made += Card(jit.transform, c.Prefab, c.Variant, SizeCap.CardBox(") && pres.Contains("cards = sizeCap && DisplayConfig.CrateCards != null && DisplayConfig.CrateCards.Value;")
              && pres.Contains("(cards ? 512000000 : 0)") && pres.Contains("+ (cards ? 2 : 0)"),
            "RULE crate card switch: drawn only on a boxed cell with [Display] Crate cards on (and Size cap on); the switch redraws through the key; off = round 2's drawing");
        Check(System.IO.File.ReadAllText(root + "UnitPlan.cs").IndexOf("Card", StringComparison.Ordinal) < 0 && System.IO.File.ReadAllText(root + "PickTableBuild.cs").IndexOf("Card", StringComparison.Ordinal) < 0,
            "RULE crate card: the planner and the pick table never see the card (every kind and count stays on the label; switch off = round 2's plan field for field)");
        Check(System.IO.File.ReadAllText(root + "IndexBinding.cs").Contains("CrateCards = config.Bind(\"Display\", \"Crate cards\", true,"), "crate card: [Display] Crate cards, default true");
    }
}
