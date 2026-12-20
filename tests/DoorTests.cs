// 0.7.0: checks of the doorway, door leaf, floor and door rules (src/Logic/Layout.cs, src/Logic/DoorRules.cs).
// Written red-first against 4cf0209 (0.6.2: front wall one unbroken slab, shed door 1.2 x 1.8 m, no floor, static door leaf).
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Logic;

static class DoorTests
{
    static readonly (Size s, float w, float h, float d)[] Sizes = { (Size.Shed, 4, 3, 4), (Size.Storehouse, 6, 4, 8), (Size.Warehouse, 10, 6, 12) };
    const float MinClearW = 1.2f, MinClearH = 2.2f, eps = 1e-3f;

    static (float x0, float x1, float y0, float y1, float z0, float z1) Aabb(PartBox b)
    {
        var cs = Layout.Corners(b).ToList();
        return (cs.Min(c => c.x), cs.Max(c => c.x), cs.Min(c => c.y), cs.Max(c => c.y), cs.Min(c => c.z), cs.Max(c => c.z));
    }

    // Problems with a size's doorway, colliders and leaf; empty when sound. Used by the mutants too.
    public static List<string> Problems(Size s, float w, float h, float d)
    {
        var errs = new List<string>();
        var o = Layout.Doorway(s, w, h, d);
        var C = Layout.Colliders(s, w, h, d);
        float hx = w / 2f, hz = d / 2f, t = Layout.ColT;
        if (o.X1 - o.X0 < MinClearW - eps) errs.Add($"doorway width {o.X1 - o.X0:F2} < {MinClearW}");
        if (o.Y1 - o.Y0 < MinClearH - eps) errs.Add($"doorway height {o.Y1 - o.Y0:F2} < {MinClearH}");
        if (Layout.ClearWidth(s, w, h, d) < MinClearW - eps) errs.Add($"clear width past the open leaf {Layout.ClearWidth(s, w, h, d):F2} < {MinClearW}");
        if (Math.Abs(o.Z1 - hz) > eps || Math.Abs(o.Z0 - (hz - t)) > eps) errs.Add("doorway does not span the front wall thickness");
        // No collider box (upright ones, by their bounds) reaches into the doorway volume.
        foreach (var b in C)
        {
            if (b.Fit == Fit.Slope) continue;
            var a = Aabb(b);
            bool inX = a.x1 > o.X0 + eps && a.x0 < o.X1 - eps, inY = a.y1 > o.Y0 + eps && a.y0 < o.Y1 - eps, inZ = a.z1 > o.Z0 + eps && a.z0 < o.Z1 - eps;
            if (inX && inY && inZ) errs.Add("collider in the doorway: " + b);
        }
        // The roof underside over the doorway's width is above its top (the pitched slabs are not axis-aligned; checked by the line).
        float rise = Layout.Rise(w, h), under = h - Layout.RoofT * (float)Math.Sqrt(hx * hx + rise * rise) / hx - rise * Math.Max(Math.Abs(o.X0), Math.Abs(o.X1)) / hx;
        if (under < o.Y1 - eps) errs.Add($"roof underside {under:F2} below the doorway top {o.Y1:F2}");
        // The closed leaf fills the doorway: same x and y span, within the wall thickness in z.
        var leaf = Aabb(Layout.DoorLeaf(s, w, h, d));
        if (Math.Abs(leaf.x0 - o.X0) > eps || Math.Abs(leaf.x1 - o.X1) > eps || Math.Abs(leaf.y0 - o.Y0) > eps || Math.Abs(leaf.y1 - o.Y1) > eps)
            errs.Add($"closed leaf x {leaf.x0:F2}..{leaf.x1:F2} y {leaf.y0:F2}..{leaf.y1:F2} does not fill the doorway x {o.X0:F2}..{o.X1:F2} y {o.Y0:F2}..{o.Y1:F2}");
        if (leaf.z0 < o.Z0 - eps || leaf.z1 > o.Z1 + eps) errs.Add("closed leaf outside the wall thickness");
        // The front wall is still closed beside and above the doorway: a point just outside the hole on each side meets a collider.
        foreach (var (px, py) in new[] { (o.X0 - 0.05f, (o.Y0 + o.Y1) / 2f), (o.X1 + 0.05f, (o.Y0 + o.Y1) / 2f), (0f, o.Y1 + 0.05f) })
            if (!C.Any(b => b.Fit != Fit.Slope && Covers(Aabb(b), px, py, hz - t / 2f))) errs.Add($"front wall open beside the doorway at ({px:F2},{py:F2})");
        // A floor: top at the doorway sill, spanning the inside between the wall slabs.
        var floor = C.Where(b => b.Fit != Fit.Slope).Select(Aabb).Where(a => Math.Abs(a.y1 - o.Y0) < eps && a.x0 <= -hx + t + eps && a.x1 >= hx - t - eps && a.z0 <= -hz + t + eps && a.z1 >= hz - t - eps).ToList();
        if (floor.Count != 1) errs.Add($"{floor.Count} floor collider(s) with top at {o.Y0:F2} spanning the inside");
        // A way up to the sill through the doorway: a collider top in the doorway line below the sill, no single rise over 0.3 m.
        float sill = o.Y0;
        if (sill > 0.3f + eps)
        {
            var steps = C.Where(b => b.Fit != Fit.Slope).Select(Aabb).Where(a => a.x0 <= o.X0 + eps && a.x1 >= o.X1 - eps && a.z1 >= hz - eps && a.y1 < sill - eps && a.y0 <= eps).ToList();
            if (!steps.Any(a => a.y1 <= 0.3f + eps && sill - a.y1 <= 0.3f + eps)) errs.Add($"no step of at most 0.3 m up to the {sill:F2} m sill");
        }
        if (C.Count > Layout.ColliderBudget) errs.Add($"{C.Count} colliders > {Layout.ColliderBudget}");
        return errs;
    }

    static bool Covers((float x0, float x1, float y0, float y1, float z0, float z1) a, float x, float y, float z)
        => x >= a.x0 - eps && x <= a.x1 + eps && y >= a.y0 - eps && y <= a.y1 + eps && z >= a.z0 - eps && z <= a.z1 + eps;

    public static void Run(Action<bool, string> Check)
    {
        foreach (var (s, w, h, d) in Sizes)
        {
            var errs = Problems(s, w, h, d);
            foreach (var e in errs.Take(6)) System.Console.WriteLine("  " + s + ": " + e);
            var o = Layout.Doorway(s, w, h, d);
            Check(errs.Count == 0, $"RULE door {s}: doorway {o.X1 - o.X0:F2} x {o.Y1 - o.Y0:F2} m clear (>= {MinClearW} x {MinClearH}), colliders split round it ({Layout.Colliders(s, w, h, d).Count} <= {Layout.ColliderBudget}), closed leaf fills it, floor at the sill, roof clear of the lintel");
            var L = Layout.Build(s, w, h, d);
            Check(!L.Any(b => b.Fit == Fit.Door), $"RULE door {s}: no static door leaf in the visual layout (the leaf hangs on the hinge and turns)");
            Check(L.Any(b => b.Name == Layout.FallbackRoof && b.Fit == Fit.Panel && Math.Abs(b.Cy + b.Sy / 2f - o.Y0) < eps), $"RULE floor {s}: visible floor parts ({Layout.FallbackRoof}) with their top at the sill {o.Y0:F2} m");
            Check(Layout.Check(L, w, h, d).Count == 0, $"layout {s} still sound with the floor and the cut walls ({L.Count} parts <= {Layout.Budget})");
            var hg = Layout.Hinge(s, w, h, d);
            Check(Math.Abs(hg.x - o.X0) < eps && Math.Abs(hg.z - Layout.LeafPlane(d)) < eps && hg.z > o.Z0 && hg.z < o.Z1, $"door {s}: hinge on the doorway's -x jamb, in the wall plane");
            var leafLocal = Layout.LeafLocal(s, w, h, d);
            Check(Math.Abs(leafLocal.Cx - leafLocal.Sx / 2f) < eps && Math.Abs(leafLocal.Cy) < eps && Math.Abs(leafLocal.Cz) < eps && leafLocal.Name == Layout.StyleOf(s).Door,
                $"door {s}: leaf hangs from the hinge along +x, named {Layout.StyleOf(s).Door}");
            // No visual part stands in the doorway either (jambs, lintel, gable and plate pieces are cut round it).
            var inHole = L.Where(b => b.Fit != Fit.Slope).Where(b => { var a = Aabb(b); return a.x1 > o.X0 + eps && a.x0 < o.X1 - eps && a.y1 > o.Y0 + eps && a.y0 < o.Y1 - eps && a.z1 > o.Z0 + eps && a.z0 < o.Z1 - eps; }).ToList();
            foreach (var b in inHole.Take(3)) System.Console.WriteLine("  " + s + " visual in doorway: " + b);
            Check(inHole.Count == 0, $"RULE door {s}: no visual part in the doorway");
        }
        // Figures (0.7.0): shed 1.5 x 2.2 (was 1.2 x 1.8), storehouse 2.0 x 2.2 (was 2.0 x 2.0, capped to 1.85 by the eave), warehouse 3.0 x 2.6.
        var a = Layout.StyleOf(Size.Shed); var b2 = Layout.StyleOf(Size.Storehouse); var c2 = Layout.StyleOf(Size.Warehouse);
        Check(a.DoorW == 1.5f && a.DoorH == 2.2f && b2.DoorW == 2.0f && b2.DoorH == 2.2f && c2.DoorW == 3.0f && c2.DoorH == 2.6f, "door sizes: shed 1.5 x 2.2, storehouse 2.0 x 2.2, warehouse 3.0 x 2.6");
        // CutOut: the pure rectangle cutter behind the jambs and lintel.
        var r = new Layout.Rect { X0 = -2, X1 = 2, Y0 = 0, Y1 = 3 };
        var hole = new Layout.Rect { X0 = -0.5f, X1 = 0.5f, Y0 = 0, Y1 = 2 };
        var cut = Layout.CutOut(r, hole);
        Check(cut.Count == 3 && cut.Any(p => p.X1 <= -0.5f + eps) && cut.Any(p => p.X0 >= 0.5f - eps) && cut.Any(p => p.Y0 >= 2 - eps), "cutout: a hole from the bottom leaves two jambs and a lintel");
        Check(Layout.CutOut(r, new Layout.Rect { X0 = 5, X1 = 6, Y0 = 0, Y1 = 1 }).Count == 1, "cutout: a hole outside leaves the rectangle whole");
        Check(Layout.CutOut(r, new Layout.Rect { X0 = -0.5f, X1 = 0.5f, Y0 = 0.5f, Y1 = 2 }).Count == 4, "cutout: a hole in the middle leaves four pieces");
        Check(Layout.CutOut(r, new Layout.Rect { X0 = -3, X1 = 3, Y0 = 0, Y1 = 2 }).Count == 1 && Layout.CutOut(r, new Layout.Rect { X0 = -3, X1 = 3, Y0 = 0, Y1 = 2 })[0].Y0 >= 2 - eps, "cutout: a hole wider than the rectangle leaves only the top");
        Check(Layout.CutOut(r, new Layout.Rect { X0 = -3, X1 = 3, Y0 = -1, Y1 = 4 }).Count == 0, "cutout: a hole covering everything leaves nothing");
        float area = Layout.CutOut(r, hole).Sum(p => (p.X1 - p.X0) * (p.Y1 - p.Y0));
        Check(Math.Abs(area - (12 - 2)) < eps, $"cutout: pieces add up to the rectangle minus the hole (area {area:F2} = 10)");
        // Door rules: state 0 closed, 1 open inward (used from outside), -1 open outward (used from inside); any open -> closed.
        Check(DoorRules.Next(DoorRules.Closed, true) == DoorRules.OpenIn && DoorRules.Next(DoorRules.Closed, false) == DoorRules.OpenOut, "RULE door: a closed door opens AWAY from the user (inward from outside, outward from inside)");
        Check(DoorRules.Next(DoorRules.OpenIn, true) == DoorRules.Closed && DoorRules.Next(DoorRules.OpenOut, true) == DoorRules.Closed && DoorRules.Next(DoorRules.OpenIn, false) == DoorRules.Closed, "RULE door: an open door closes from either side");
        Check(DoorRules.Yaw(DoorRules.Closed) == 0f && DoorRules.Yaw(DoorRules.OpenIn) == 90f && DoorRules.Yaw(DoorRules.OpenOut) == -90f, "door: hinge yaw 0 / +90 (leaf along -z, inside) / -90 (leaf along +z, outside)");
        Check(DoorRules.UserOutside(0.4f) && !DoorRules.UserOutside(-0.4f) && !DoorRules.UserOutside(0f), "door: the user is outside when on the +z side of the leaf plane");
        Check(DoorRules.Valid(0) && DoorRules.Valid(1) && DoorRules.Valid(-1) && !DoorRules.Valid(2) && !DoorRules.Valid(-7), "RULE door: only 0 / 1 / -1 are accepted from the wire; anything else is ignored by the owner");
        Check(!DoorRules.IsOpen(0) && DoorRules.IsOpen(1) && DoorRules.IsOpen(-1), "door: absent key (0) = closed, so a 0.5.0-0.6.2 building loads with its door shut");
        string ht = DoorRules.HoverText("$sstruct_door", DoorRules.Closed), ho = DoorRules.HoverText("$sstruct_door", DoorRules.OpenIn);
        Check(ht.StartsWith("$sstruct_door\n") && ht.EndsWith("$piece_door_open") && ho.EndsWith("$piece_door_close") && ht.Contains("$KEY_Use"), "door hover: name, [Use] open / close (vanilla door tokens)");
        Check(DoorRules.Yaw(5) == 0f, "door: an unknown state shows closed");
        // Mutant hooks: the checks catch what they claim to.
        var bad = Layout.Colliders(Size.Shed, 4, 3, 4);
        var o2 = Layout.Doorway(Size.Shed, 4, 3, 4);
        Check(CollidersProblems(bad.Concat(new[] { new PartBox { Name = "collider", Fit = Fit.Panel, Cx = 0, Cy = (o2.Y0 + o2.Y1) / 2f, Cz = o2.Z1 - 0.15f, Sx = 0.5f, Sy = 0.5f, Sz = 0.3f } }).ToList(), Size.Shed, 4, 3, 4).Any(e => e.StartsWith("collider in the doorway")),
            "door check: a box in the doorway is caught");
        Check(CollidersProblems(bad.Where(b => !(Math.Abs(b.Cy + b.Sy / 2f - o2.Y0) < eps && b.Sz > 2f)).ToList(), Size.Shed, 4, 3, 4).Any(e => e.Contains("floor")), "door check: a missing floor is caught");
    }

    // The collider part of Problems over a given list (negative controls).
    static List<string> CollidersProblems(List<PartBox> C, Size s, float w, float h, float d)
    {
        var errs = new List<string>();
        var o = Layout.Doorway(s, w, h, d);
        float hx = w / 2f, hz = d / 2f, t = Layout.ColT;
        foreach (var b in C)
        {
            if (b.Fit == Fit.Slope) continue;
            var a = Aabb(b);
            if (a.x1 > o.X0 + eps && a.x0 < o.X1 - eps && a.y1 > o.Y0 + eps && a.y0 < o.Y1 - eps && a.z1 > o.Z0 + eps && a.z0 < o.Z1 - eps) errs.Add("collider in the doorway: " + b);
        }
        var floor = C.Where(b => b.Fit != Fit.Slope).Select(Aabb).Where(a => Math.Abs(a.y1 - o.Y0) < eps && a.x0 <= -hx + t + eps && a.x1 >= hx - t - eps && a.z0 <= -hz + t + eps && a.z1 >= hz - t - eps).ToList();
        if (floor.Count != 1) errs.Add($"{floor.Count} floor collider(s)");
        return errs;
    }
}
