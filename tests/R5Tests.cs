// real-r5 (realism round 5). Step B: the dev size log logs every kind (no 300 cap) and a built copy whose real drawn size is more
// than 10 % over the box it was fitted into gets one dev line naming the parts that stick out (pure: Logic/BuiltSize).
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class R5Tests
{
    static BuiltPart P(string n, float x0, float y0, float z0, float x1, float y1, float z1)
        => new BuiltPart { Name = n, X0 = x0, Y0 = y0, Z0 = z0, X1 = x1, Y1 = y1, Z1 = z1 };

    public static void Built(Action<bool, string> Check)
    {
        // The size log: every kind of a full building is logged (369 kinds were seen in one warehouse session; 300 were logged).
        var seen = new HashSet<string>(); var over = new HashSet<string>();
        for (int i = 0; i < 2000; i++) SizeLog.Take(seen, over, "k" + i);
        Check(seen.Count == 2000 && over.Count == 0, $"RULE size log: 2,000 kinds in one session are all logged ({seen.Count} logged, {over.Count} not)");
        Check(SizeLog.Cap >= 2400, $"RULE size log: the cap ({SizeLog.Cap}) is above the largest building's 2,400 stacks, so no real session reaches it");

        // A copy inside its box: no line.
        var fits = new List<BuiltPart> { P("body", -0.14f, 0f, -0.10f, 0.14f, 0.28f, 0.10f) };
        Check(BuiltSize.Check("Stone", "shelf cell", "bay1/cell2", 0.28f, 0.28f, 0.28f, fits) == null, "RULE built size: a copy filling its 0.28 m box exactly gives no line");
        // 10 % over is allowed (rounding, a mesh's bounds), more is not.
        var ten = new List<BuiltPart> { P("body", -0.154f, 0f, -0.10f, 0.154f, 0.28f, 0.10f) };   // 0.308 = 1.10 x 0.28
        var eleven = new List<BuiltPart> { P("body", -0.1556f, 0f, -0.10f, 0.1556f, 0.28f, 0.10f) };   // 0.3112 = 1.111 x 0.28
        Check(BuiltSize.Check("Stone", "shelf cell", "x", 0.28f, 0.28f, 0.28f, ten) == null, "RULE built size: exactly 10 % over a side gives no line");
        Check(BuiltSize.Check("Stone", "shelf cell", "x", 0.28f, 0.28f, 0.28f, eleven) != null, "RULE built size: 11 % over a side gives a line");
        Check(BuiltSize.Over(0.28f, 0.28f, 0.28f, 0.28f, 0.32f, 0.28f) && BuiltSize.Over(0.28f, 0.28f, 0.28f, 0.28f, 0.28f, 0.32f) && BuiltSize.Over(0.28f, 0.28f, 0.28f, 0.32f, 0.28f, 0.28f),
            "RULE built size: each of the three sides is checked");
        // The monolith case: a small expected box, a copy drawn a metre tall by one part.
        var mono = new List<BuiltPart> { P("base", -0.05f, 0.45f, -0.05f, 0.05f, 0.55f, 0.05f), P("stone_glow", -0.2f, 0f, -0.2f, 0.2f, 1.0f, 0.2f) };
        string line = BuiltSize.Check("PT_HallRoomU_MonolithHall", "boxed sample", "bay4/cell1/sample", 0.12f, 0.12f, 0.12f, mono);
        Check(line == "Shown built: PT_HallRoomU_MonolithHall on a boxed sample at bay4/cell1/sample is drawn 0.400 x 1.000 x 0.400 m, its box is 0.12 x 0.12 x 0.12 m (more than 10 % over); parts sticking out: stone_glow.",
            "RULE built size line: kind, place, where, built size, box, and the part that sticks out (" + line + ")");
        // Only the parts past the box are named; a part inside it is not.
        var two = new List<BuiltPart> { P("small", -0.05f, 0.45f, -0.05f, 0.05f, 0.55f, 0.05f), P("big", -0.5f, 0f, -0.1f, 0.5f, 1.0f, 0.1f) };
        var st = BuiltSize.Sticking(two, 0.28f, 0.28f, 0.28f);
        Check(st.Count == 1 && st[0] == "big", "RULE built size: only the part reaching past the box is named (" + string.Join(",", st) + ")");
        // Two parts that each fit but sit apart: the copy is over, nothing sticks out alone.
        var apart = new List<BuiltPart> { P("a", -0.5f, 0f, 0f, -0.4f, 0.1f, 0.1f), P("b", 0.4f, 0f, 0f, 0.5f, 0.1f, 0.1f) };
        Check(BuiltSize.Check("X", "shelf cell", "w", 0.28f, 0.28f, 0.28f, apart).EndsWith("parts sticking out: a, b."),
            "built size: two parts far apart are both named (each reaches past the box centred on the copy)");
        Check(BuiltSize.Check("X", "shelf cell", "w", 0.28f, 0.28f, 0.28f, new List<BuiltPart>()) == null && BuiltSize.Check("X", "shelf cell", "w", 0.28f, 0.28f, 0.28f, null) == null,
            "built size: no parts, no line");
        var said = new HashSet<string>();
        Check(BuiltSize.Take(said, "Stone", "shelf cell") && !BuiltSize.Take(said, "Stone", "shelf cell") && BuiltSize.Take(said, "Stone", "boxed sample") && !BuiltSize.Take(said, null, "x"),
            "RULE built size: one line per kind and place a session");

        // Source pins: the glue runs only with dev commands on, after the copy is built, and costs nothing otherwise.
        string look = System.IO.File.ReadAllText(R4Tests.Src("Display/ItemLook.cs"));
        Check(look.Contains("if (Plugin.DevCommandsOn) BuiltCheck(parent, boxSize, place, built);") && look.Contains("var built = Plugin.DevCommandsOn ? new List<(Transform t, Mesh m, string n)>() : null;")
              && look.Contains("BuiltSize.Check(Prefab, place, Where(parent)"),
            "RULE built size glue: dev-only, measured after the build, the pure check writes the line");
    }


    // real-r5 step C: one pose per part for the measure and the drawing.
    static bool Near(float a, float b) => Math.Abs(a - b) < 1e-4f;
    static float[] Mul(float[] a, float[] b)   // 3x4 affine product a * b
    {
        var r = new float[12];
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 3; j++) r[i * 4 + j] = a[i * 4] * b[j] + a[i * 4 + 1] * b[4 + j] + a[i * 4 + 2] * b[8 + j];
            r[i * 4 + 3] = a[i * 4] * b[3] + a[i * 4 + 1] * b[7] + a[i * 4 + 2] * b[11] + a[i * 4 + 3];
        }
        return r;
    }
    static float[] RotY(float deg, float tx = 0, float ty = 0, float tz = 0) { double r = deg * Math.PI / 180; float c = (float)Math.Cos(r), s = (float)Math.Sin(r); return new[] { c, 0, s, tx, 0, 1, 0, ty, -s, 0, c, tz }; }
    static float[] RotX(float deg) { double r = deg * Math.PI / 180; float c = (float)Math.Cos(r), s = (float)Math.Sin(r); return new[] { 1, 0, 0, 0, 0, c, -s, 0, 0, s, c, 0 }; }
    static float[] RotZ(float deg) { double r = deg * Math.PI / 180; float c = (float)Math.Cos(r), s = (float)Math.Sin(r); return new[] { c, -s, 0, 0, s, c, 0, 0, 0, 0, 1, 0 }; }
    static float[] Scale(float x, float y, float z) => new[] { x, 0, 0, 0, 0, y, 0, 0, 0, 0, z, 0 };
    static bool SameAsMatrix(float[] m, PartPose p)
    {
        foreach (var v in new[] { (0.3f, -0.2f, 0.5f), (1f, 0f, 0f), (0f, 1f, 0f), (0f, 0f, 1f), (-0.7f, 0.4f, 0.1f) })
        {
            var q = p.Apply(v.Item1, v.Item2, v.Item3);
            float x = m[0] * v.Item1 + m[1] * v.Item2 + m[2] * v.Item3 + m[3], y = m[4] * v.Item1 + m[5] * v.Item2 + m[6] * v.Item3 + m[7], z = m[8] * v.Item1 + m[9] * v.Item2 + m[10] * v.Item3 + m[11];
            if (!Near(q.x, x) || !Near(q.y, y) || !Near(q.z, z)) return false;
        }
        return true;
    }
    static bool Orthonormal(PartPose p)
    {
        float[] c0 = { p.R00, p.R10, p.R20 }, c1 = { p.R01, p.R11, p.R21 }, c2 = { p.R02, p.R12, p.R22 };
        float Dot(float[] a, float[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        float det = p.R00 * (p.R11 * p.R22 - p.R12 * p.R21) - p.R01 * (p.R10 * p.R22 - p.R12 * p.R20) + p.R02 * (p.R10 * p.R21 - p.R11 * p.R20);
        return Near(Dot(c0, c0), 1) && Near(Dot(c1, c1), 1) && Near(Dot(c2, c2), 1) && Near(Dot(c0, c1), 0) && Near(Dot(c0, c2), 0) && Near(Dot(c1, c2), 0) && Near(det, 1);
    }

    public static void Pose(Action<bool, string> Check)
    {
        // A child turned and scaled evenly, moved: the pose IS the matrix (nothing changes for ordinary parts).
        var plain = Mul(RotY(30, 0.1f, 0.2f, -0.3f), Mul(RotX(20), Scale(0.5f, 2f, 1.5f)));
        var pp = PartPose.From(plain);
        Check(SameAsMatrix(plain, pp) && Orthonormal(pp) && Near(pp.Sx, 0.5f) && Near(pp.Sy, 2f) && Near(pp.Sz, 1.5f),
            "RULE part pose: a turn x per-axis scale + move is reproduced exactly (scale 0.5, 2, 1.5; rotation orthonormal)");
        // A mirrored part (negative scale on one axis): reproduced exactly, the mirror on x, rotation still right-handed.
        var mir = Mul(RotY(45, 1, 0, 0), Scale(1f, -1f, 1f));
        var pm = PartPose.From(mir);
        Check(SameAsMatrix(mir, pm) && Orthonormal(pm) && pm.Sx < 0f, "RULE part pose: a mirrored part is reproduced exactly (mirror carried as a negative x scale)");
        // A SKEWED part: a child turned 45 degrees under a parent scaled 3 x 1 x 1 (an unevenly scaled node over a turned one). A
        // Transform cannot hold this; the drawn pose differs from the matrix, and the measure must follow the DRAWN pose.
        var skew = Mul(Scale(3f, 1f, 1f), RotY(45));
        var ps = PartPose.From(skew);
        Check(!SameAsMatrix(skew, ps) && Orthonormal(ps), "part pose: a skewed matrix cannot be one Transform (the pose differs from it; rotation still orthonormal)");
        var raw = PartPose.RawBounds(skew, 0, 0, 0, 0.5f, 0.5f, 0.5f);
        var drawn = ps.Bounds(0, 0, 0, 0.5f, 0.5f, 0.5f);
        float rawX = raw.x1 - raw.x0, drawnX = drawn.x1 - drawn.x0, drawnZ = drawn.z1 - drawn.z0, rawZ = raw.z1 - raw.z0;
        Check(Math.Abs(rawX - drawnX) > 0.05f || Math.Abs(rawZ - drawnZ) > 0.05f,
            $"part pose: on the skewed part the measure through the raw matrix ({rawX:F3} x {rawZ:F3}) is not the drawn size ({drawnX:F3} x {drawnZ:F3}): measuring the raw matrix and drawing a Transform disagree");
        // The drawn size is what Bounds reports: every corner of the unit cube, put through Apply, lies inside it, and touches it.
        bool inside = true; float mx = float.MinValue;
        for (int i = 0; i < 8; i++) { var q = ps.Apply((i & 1) == 0 ? -0.5f : 0.5f, (i & 2) == 0 ? -0.5f : 0.5f, (i & 4) == 0 ? -0.5f : 0.5f); inside &= q.x >= drawn.x0 - 1e-5f && q.x <= drawn.x1 + 1e-5f && q.z >= drawn.z0 - 1e-5f && q.z <= drawn.z1 + 1e-5f; mx = Math.Max(mx, q.x); }
        Check(inside && Near(mx, drawn.x1), "RULE part pose: the measured bounds are the drawn pose's own corners (same pose for both)");
        // The shear may lie between any two axes: a part turned about z under a 3 x 1 x 1 node shears x against y. The pose's rotation
        // must still be a rotation (orthonormal, right-handed), else the drawn part is itself skewed by Unity's quaternion.
        var skewXY = Mul(Scale(3f, 1f, 1f), RotZ(45));
        var pxy = PartPose.From(skewXY);
        Check(Orthonormal(pxy) && Near(Math.Abs(pxy.Sx), (float)Math.Sqrt(4.5 + 0.5)), "RULE part pose: a shear between x and y still gives a true rotation (orthonormal)");
        // Source pins: ItemLook measures B through the pose and draws each part from the same pose (no M.rotation / M.lossyScale).
        string look = System.IO.File.ReadAllText(R4Tests.Src("Display/ItemLook.cs"));
        Check(look.Contains("var pb = pose.Bounds(mb.center.x, mb.center.y, mb.center.z, mb.extents.x, mb.extents.y, mb.extents.z);")
              && look.Contains("go.transform.localScale = new Vector3(ps.Sx, ps.Sy, ps.Sz);") && !look.Contains("p.M.lossyScale") && !look.Contains("p.M.rotation"),
            "RULE part pose glue: ItemLook measures B through PartPose and draws every part from the same pose");
    }

    // real-r5 step D (READ, characterisation; the parent behaves the same): the crosshair label is the nearest pick-table BOX the ray
    // enters at or past the player, within Reach of the player and before the first physics hit. Only cells, mounts, rafter segments
    // and hooks are in the table; bay posts, boards and the drawn copies have no collider and are not in it, so they never stop the
    // ray. So aiming at a post (or at a copy drawn past its own box) names whatever cell box the ray enters next, possibly behind it.
    public static void Label(Action<bool, string> Check)
    {
        var cellNear = new PickBox { Cx = 0, Cy = 1.5f, Cz = 3.0f, Sx = 0.5f, Sy = 0.5f, Sz = 0.5f, Prefab = "Behind", Key = "Behind" };
        var cellSide = new PickBox { Cx = 0.6f, Cy = 1.5f, Cz = 1.8f, Sx = 0.5f, Sy = 0.5f, Sz = 0.5f, Prefab = "Owner", Key = "Owner" };
        var table = new List<PickBox> { cellNear, cellSide };
        // Camera at z = -2, player eye at z = 0, looking +z at height 1.5; a post (not in the table) stands at z = 1.0 on the ray.
        int i = CellPick.Nearest(table, 0, 1.5f, -2f, 0, 0, 1, CellPick.MaxDistance, 2f, 0, 1.5f, 0, out float d);
        Check(i == 0 && Math.Abs(d - 4.75f) < 1e-4f, "READ label: a post or board on the ray (not a pick box) does not stop it; the cell behind is named (" + i + ")");
        // A copy of cell 'Owner' drawn beyond its box into the ray in front of 'Behind': the label follows the BOXES, so 'Behind' is named.
        Check(i == 0 && table[i].Prefab == "Behind", "READ label: the label follows cell boxes, not drawn shapes; a copy sticking out of its box is named by the box the ray enters");
        // real-r5 step D rule: a bay post in front of the picked box hides it; a post behind it, or off the ray, does not.
        var post = new List<PickBox> { new PickBox { Cx = 0, Cy = 1.5f, Cz = 1.0f, Sx = 0.12f, Sy = 3f, Sz = 0.12f, Prefab = "woodiron_pole" } };
        Check(CellPick.Blocked(post, 0, 1.5f, -2f, 0, 0, 1, CellPick.MaxDistance, 2f, 0, 1.5f, 0, d), "RULE label: a post the ray enters before the picked cell hides it (nothing named)");
        var postBehind = new List<PickBox> { new PickBox { Cx = 0, Cy = 1.5f, Cz = 3.6f, Sx = 0.12f, Sy = 3f, Sz = 0.12f } };
        var postAside = new List<PickBox> { new PickBox { Cx = 0.4f, Cy = 1.5f, Cz = 1.0f, Sx = 0.12f, Sy = 3f, Sz = 0.12f } };
        Check(!CellPick.Blocked(postBehind, 0, 1.5f, -2f, 0, 0, 1, CellPick.MaxDistance, 2f, 0, 1.5f, 0, d) && !CellPick.Blocked(postAside, 0, 1.5f, -2f, 0, 0, 1, CellPick.MaxDistance, 2f, 0, 1.5f, 0, d)
              && !CellPick.Blocked(null, 0, 1.5f, -2f, 0, 0, 1, CellPick.MaxDistance, 2f, 0, 1.5f, 0, d),
            "RULE label: a post behind the picked cell, beside the ray, or no posts at all: the cell is still named");
        // A post between the camera and the player (behind the view) does not hide anything (same admission as a box).
        var postBehindPlayer = new List<PickBox> { new PickBox { Cx = 0, Cy = 1.5f, Cz = -1.0f, Sx = 0.12f, Sy = 3f, Sz = 0.12f } };
        Check(!CellPick.Blocked(postBehindPlayer, 0, 1.5f, -2f, 0, 0, 1, CellPick.MaxDistance, 2f, 0, 1.5f, 0, d), "RULE label: a post between the camera and the player does not hide the cell");
        // The full warehouse's table carries the bay posts: two per used bay, upright, 0.12 m square, each inside its rack's envelope.
        var tbl = LabelTests.FullWarehouse(out var racks);
        Check(tbl.Blocks.Count > 0 && tbl.Blocks.All(b => Math.Abs(b.Sx - ShelfLayout.RackPostT) < 1e-4f && Math.Abs(b.Sz - ShelfLayout.RackPostT) < 1e-4f && b.Sy > 2f),
            $"RULE label: the full warehouse's pick table holds its bay posts ({tbl.Blocks.Count}), each 0.12 m square and over 2 m tall");
        // Never worse for a label aimed at a cell from the aisle: the posts stand at the rack's back (wall side or an island's centre
        // line), so a ray straight at a cell's centre from 1.5 m in front of its open face (either across-run direction is tried; the
        // open one is the one with no post first) still names that cell. Every cell of the full warehouse is tried.
        int hidden = 0, tried = 0;
        for (int k = 0; k < tbl.Boxes.Count; k++)
        {
            var c = tbl.Boxes[k];
            if (c.Sy > 1.0f) continue;   // rafter segments and other non-rack boxes: not in a bay
            bool anyOpen = false;
            foreach (var (dx, dz) in new[] { (1f, 0f), (-1f, 0f), (0f, 1f), (0f, -1f) })
            {
                float ox = c.Cx - dx * 1.5f, oz = c.Cz - dz * 1.5f;
                int pick = CellPick.Nearest(tbl.Boxes, ox, c.Cy, oz, dx, 0, dz, CellPick.MaxDistance, 0.3f, ox, c.Cy, oz, out float dd);
                if (pick < 0 || tbl.Boxes[pick].Cx != c.Cx || tbl.Boxes[pick].Cz != c.Cz || tbl.Boxes[pick].Cy != c.Cy) continue;
                if (!CellPick.Blocked(tbl.Blocks, ox, c.Cy, oz, dx, 0, dz, CellPick.MaxDistance, 0.3f, ox, c.Cy, oz, dd)) { anyOpen = true; break; }
            }
            tried++; if (!anyOpen) hidden++;
        }
        Check(tried > 500 && hidden == 0, $"RULE label never worse: every rack cell of the full warehouse ({tried}) is still named from at least one side by a ray at its centre ({hidden} hidden by posts)");
        string hover = System.IO.File.ReadAllText(R4Tests.Src("Display/ItemNameHover.cs")), pres = System.IO.File.ReadAllText(R4Tests.Src("Display/ShelfPresenter.cs"));
        Check(hover.Contains("if (i >= 0 && CellPick.Blocked(table.Blocks, lo.x, lo.y, lo.z, ld.x, ld.y, ld.z, limit, minDist, le.x, le.y, le.z, d)) i = -1;")
              && pres.Contains("runs.Hooks, runs.All, def.Size, boxed, irregular);"), "RULE label glue: the hover asks CellPick.Blocked with the table's posts; the presenter builds the table with its runs");
        // Past Reach (5 m beyond the player): nothing.
        var far = new List<PickBox> { new PickBox { Cx = 0, Cy = 1.5f, Cz = 5.6f, Sx = 0.5f, Sy = 0.5f, Sz = 0.5f, Prefab = "Far" } };
        Check(CellPick.Nearest(far, 0, 1.5f, -2f, 0, 0, 1, CellPick.MaxDistance, 2f, 0, 1.5f, 0, out _) == -1, "READ label: a box entered more than 5 m past the player is not named");
    }


    // Own check after the round (tests only; each of these was a change to the source that the tests above did not notice).
    public static void Own(Action<bool, string> Check)
    {
        // A flattened part (one column of its matrix is zero): drawn and measured with the column lengths as scale, not as a unit cube.
        var flat = Scale(2f, 0f, 3f);
        var pf = PartPose.From(flat);
        Check(Near(pf.Sx, 2f) && Near(pf.Sy, 0f) && Near(pf.Sz, 3f) && SameAsMatrix(flat, pf), $"RULE part pose: a flattened part keeps its column lengths as scale ({pf.Sx}, {pf.Sy}, {pf.Sz})");
        // A part is named as sticking out when it reaches past HALF the box (plus tolerance) from the copy's centre, not past the whole box.
        var half = new List<BuiltPart> { P("small", -0.05f, 0f, -0.05f, 0.05f, 0.1f, 0.05f), P("wide", -0.25f, 0f, -0.05f, 0.25f, 0.1f, 0.05f) };
        var sh = BuiltSize.Sticking(half, 0.28f, 0.28f, 0.28f);
        Check(sh.Count == 1 && sh[0] == "wide", "RULE built size: a part 0.25 m from the centre of a 0.28 m box sticks out (" + string.Join(",", sh) + ")");
        // The pick table's posts are emptied with its boxes (a table is reused on every plan).
        var t0 = new PickTable(); t0.Add(new PickBox { Prefab = "a" }); t0.Blocks.Add(new PickBox { Prefab = "post" }); t0.Clear();
        Check(t0.Boxes.Count == 0 && t0.Blocks.Count == 0, $"RULE label: clearing the pick table clears its posts too ({t0.Blocks.Count} left)");
        var (s, w, h, d, top) = (Size.Warehouse, 10f, 6f, 12f, 2400);
        var runs = ShelfLayout.Runs(s, w, h, d);
        PickTable Table(int kinds, PickTable into, out UnitPlan plan)
        {
            var idx = new DisplayIndex(SectionTable.Default()); idx.Rebuild(UnitTests.Variety(kinds));
            float lid = ShelfLayout.LevelY(ShelfLayout.Levels(w, h) - 1) + ShelfLayout.SlotH;
            var mounts = GableMounts.For(s, w, h, d, lid); var segs = RafterPlan.Segments(s, w, h, d, lid); var hooks = HookPlan.Hooks(s, w, h, d, lid);
            var extras = ShownRules.ExtrasFor(true, true, mounts.Count, true, segs.Count, true, hooks.Count, true, true);
            plan = UnitPlanner.Plan(idx, runs, top, 1, top, ShownRules.CabinetLookup(true, null, true, true, true), extras);
            return PickTableBuild.From(plan, ShelfLayout.BayInfos(runs), ShelfLayout.Places(runs), idx, into, mounts, segs, hooks, runs, s);
        }
        var full = Table(top, null, out var fullPlan);
        int fullPosts = full.Blocks.Count;
        // Every post lies inside the footprint of one of the building's racks (a post counted from the wrong bay of its run would stand past the run's end).
        int outside = full.Blocks.Count(b => !runs.Any(r => b.Cx >= r.X0 - 1e-3f && b.Cx <= r.X1 + 1e-3f && b.Cz >= r.Z0 - 1e-3f && b.Cz <= r.Z1 + 1e-3f));
        Check(fullPosts > 0 && outside == 0, $"RULE label: every post of the full warehouse's pick table stands inside a rack's footprint ({outside} of {fullPosts} outside)");
        // Two posts per bay that shows cells, none for a bay without; and a table rebuilt for a smaller plan holds only that plan's posts.
        var part = Table(40, full, out var partPlan);
        int shown = partPlan.Bays.Count(b => b.Type != null && b.Cells.Count > 0);
        Check(shown > 0 && shown < fullPlan.Bays.Count(b => b.Type != null && b.Cells.Count > 0) && part.Blocks.Count == 2 * shown,
            $"RULE label: two posts per bay that shows cells and no others, also after the table is reused ({part.Blocks.Count} posts, {shown} bays, {fullPosts} before)");
        // Source pins for the Unity glue: the part's turn is built from the pose's z column (forward) and y column (up), and the
        // measured bounds take both corners of each part's extent.
        string look = System.IO.File.ReadAllText(R4Tests.Src("Display/ItemLook.cs"));
        Check(look.Contains("Quaternion.LookRotation(new Vector3(ps.R02, ps.R12, ps.R22), new Vector3(ps.R01, ps.R11, ps.R21))"), "RULE part pose glue: the drawn turn is LookRotation(z column, y column) of the pose");
        Check(look.Contains("else look.B.Encapsulate(lo);") && look.Contains("look.B.Encapsulate(hi);"), "RULE part pose glue: B takes the low and the high corner of every part");
    }

    public static void Run(Action<bool, string> Check)
    {
        Built(Check);
        Pose(Check);
        Label(Check);
        Own(Check);
    }
}
