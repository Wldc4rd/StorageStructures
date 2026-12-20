// 0.4.0 task B: checks of the pure building layout (src/Logic/Layout.cs).
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Logic;

static class LayoutTests
{
    static readonly (Size s, float w, float h, float d)[] Sizes = { (Size.Shed, 4, 3, 4), (Size.Storehouse, 6, 4, 8), (Size.Warehouse, 10, 6, 12) };

    public static void Run(Action<bool, string> Check)
    {
        foreach (var (s, w, h, d) in Sizes)
        {
            var L = Layout.Build(s, w, h, d);
            var errs = Layout.Check(L, w, h, d);
            foreach (var e in errs.Take(5)) System.Console.WriteLine("  " + s + ": " + e);
            Check(errs.Count == 0, $"RULE layout {s}: every part named from Layout.Parts, inside {w}x{h}x{d} (roof overhang {Layout.Overhang} m in x/z only), no duplicates, {L.Count} parts <= {Layout.Budget}");
            var st = Layout.StyleOf(s);
            // 0.7.0: the door leaf is no longer a static layout part; it hangs on the hinge (DoorTests). The doorway is on the front (+z) face.
            Check(L.Count(b => b.Fit == Fit.Door) == 0 && Layout.Doorway(s, w, h, d).Z1 > d / 2f - 0.01f && Layout.DoorLeaf(s, w, h, d).Cz > d / 2f - 0.5f, $"RULE layout {s}: one doorway with a hinged leaf, on the front (+z) face");
            Check(L.Count(b => b.Fit == Fit.Slope) >= 2 && L.Where(b => b.Fit == Fit.Slope).All(b => Math.Abs(b.Pitch) > 10f), $"RULE layout {s}: a pitched roof");
            float top = L.SelectMany(Layout.Corners).Max(c => c.y);
            Check(Math.Abs(top - h) < 0.01f, $"layout {s}: fills the height (top {top:F2} of {h})");
            float minX = L.SelectMany(Layout.Corners).Min(c => c.x), maxZ = L.SelectMany(Layout.Corners).Max(c => c.z);
            Check(minX <= -w / 2f + 0.01f && maxZ >= d / 2f - 0.01f, $"layout {s}: reaches the footprint edges");
            var C = Layout.Colliders(s, w, h, d);
            var cerr = Layout.Check(C.Select(b => { b.Name = Layout.Parts[0]; return b; }).ToList(), w, h, d).Where(e => !e.StartsWith("duplicate")).ToList();
            foreach (var e in cerr.Take(3)) System.Console.WriteLine("  " + s + " collider: " + e);
            Check(cerr.Count == 0 && C.Count <= Layout.ColliderBudget, $"RULE colliders {s}: {C.Count} boxes inside the footprint (no overhang), <= {Layout.ColliderBudget}");
            Check(C.Count(b => b.Fit == Fit.Panel && b.Cy < Layout.Eave(w, h)) >= 4, $"RULE colliders {s}: a solid wall on all four sides (E works from any side)");
            System.Console.WriteLine($"  {s}: {L.Count} parts, names {string.Join(",", L.Select(b => b.Name).Distinct())}; {C.Count} collider boxes; eave {Layout.Eave(w, h):F2} m");
        }
        // Composer helpers.
        var roof = Layout.Build(Size.Storehouse, 6, 4, 8).First(b => b.Fit == Fit.Slope && b.Cx > 0);
        var wdg = Layout.Wedge(roof);
        double pitch = Math.Atan2(Layout.Rise(6, 4), 3) * 180 / Math.PI;
        Check(Math.Abs(wdg.along - roof.Sx) < 1e-3 && wdg.rise > 0 && wdg.run > 0 && wdg.cx > 0, "wedge: right roof slab -> box along the ridge, rise and run positive, on the right");
        Check(Math.Abs(Math.Atan2(wdg.rise, wdg.run) * 180 / Math.PI - pitch) < 3.5, $"wedge: its diagonal is within 3.5 deg of the roof pitch ({pitch:F1}; slab thickness adds the rest)");
        Check(Layout.TurnFor(2, 0.2f, 0.2f, 2) == 90 && Layout.TurnFor(2, 0.2f, 2, 0.2f) == 0 && Layout.TurnFor(0.2f, 0.2f, 0.25f, 0.25f) == 0, "turn: long side follows the box's long side");
        Check(Layout.RiseTurn(0, 1) == 0 && Layout.RiseTurn(0, -1) == 180 && Layout.RiseTurn(1, 0) == 270 && Layout.RiseTurn(-1, 0) == 90, "rise turn: snap-point direction turned back onto +z");
        var cellPts = new List<(float x, float y, float z)> { (-1, 0, -1), (1, 0, -1), (-1, 1, 1), (1, 1, 1) };
        Check(Layout.SnapCell(cellPts, out var cmin, out var cmax) && cmax.x - cmin.x == 2 && cmax.y - cmin.y == 1 && cmax.z - cmin.z == 2, "RULE 0.8.2 roof snap cell: four corner snaps give the 2 x 1 x 2 cell the part tiles on");
        Check(!Layout.SnapCell(cellPts.Take(3).ToList(), out _, out _), "RULE 0.8.2 snap cell: fewer than four snap points -> no cell (measured bounds are used)");
        Check(!Layout.SnapCell(new List<(float x, float y, float z)> { (-1, 0, -1), (1, 0, -1), (-1, 0.1f, 1), (1, 0.1f, 1) }, out _, out _), "RULE 0.8.2 snap cell: a flat set of snaps (no rise) -> no cell");
        Check(!Layout.SnapCell(null, out _, out _), "snap cell: null -> no cell");
        Check(Layout.DoorFlip("wood_door") == 180 && Layout.DoorFlip("wood_gate") == 0, "RULE 0.8.3 the shed's wood_door is hung turned half round (handle away from the hinge); the gate is not");
        Check(Layout.IsSnowMesh("pole_top_snow", "wood_door") && Layout.IsSnowMesh("pole_top_snow (1)", "pole_top_snow") && Layout.IsSnowMesh("Snow2", "New") && Layout.IsSnowMesh("x", "pole_top_snow"), "RULE 0.8.3 snow caps are not drawn");
        Check(!Layout.IsSnowMesh("plank (1)", "door") && !Layout.IsSnowMesh("stone_high", "New") && !Layout.IsSnowMesh(null, null), "RULE 0.8.3 ordinary meshes are not taken for snow");
        Check(Layout.RiseTurn(0.01f, -0.02f) == -1, "RULE rise turn: no clear direction -> unreadable (-1), composer uses the flat fallback");
        Check(!Layout.ShouldFallback(6, 2) && Layout.ShouldFallback(6, 3) && Layout.ShouldFallback(5, 2) && !Layout.ShouldFallback(5, 1), "RULE fallback: only when MORE than a third of the part names are missing");
        // Progression: distinct looks.
        var a = Layout.StyleOf(Size.Shed); var b2 = Layout.StyleOf(Size.Storehouse); var c2 = Layout.StyleOf(Size.Warehouse);
        Check(a.Footing == null && b2.Footing != null && c2.Band != null && c2.Wall.StartsWith("stone"), "RULE looks: shed plain timber, storehouse with stone footing, warehouse stone walls with iron bands");
        // Negative controls: Check catches what it claims to.
        var bad = Layout.Build(Size.Shed, 4, 3, 4);
        var x = bad[0]; x.Cx += 5f; bad.Add(x); bad.Add(bad[1]); var y = bad[2]; y.Name = "nope"; bad.Add(y);
        var be = Layout.Check(bad, 4, 3, 4);
        Check(be.Any(e => e.StartsWith("outside")) && be.Any(e => e.StartsWith("duplicate")) && be.Any(e => e.StartsWith("unknown")), "layout check: catches outside, duplicate and unknown parts");
        Check(Layout.Check(Layout.Build(Size.Warehouse, 10, 6, 12), 9, 6, 12).Any(), "layout check: a smaller footprint fails (bounds are really checked)");
    }
}
