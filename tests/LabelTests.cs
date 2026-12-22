// real-r3 step 1: the stuck crosshair label. A player stands in a full warehouse (every cell, mount, rafter and hook named) at
// several places across each aisle, including pressed into a rack face (racks have no collider, so a player can walk into the
// shelves), and turns through eight yaws at three pitches with the third-person camera behind the eye. The pick must change with the
// direction, never be a box that contains the eye point or the point where the camera ray passes the player, and never a box the ray
// enters before it reaches the player (behind the view). Nothing picked = an empty label (no last value kept).
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Display;
using StorageStructures.Logic;

static class LabelTests
{
    static DisplayIndex Index(IEnumerable<ItemFacts> items) { var i = new DisplayIndex(SectionTable.Default()); i.Rebuild(items); return i; }
    static float Lid(float w, float h) => ShelfLayout.LevelY(ShelfLayout.Levels(w, h) - 1) + ShelfLayout.SlotH;
    static bool Inside(PickBox b, float x, float y, float z)
        => Math.Abs(x - b.Cx) <= b.Sx / 2f && Math.Abs(y - b.Cy) <= b.Sy / 2f && Math.Abs(z - b.Cz) <= b.Sz / 2f;

    public static readonly float[] EyeHs = { 1.6f, 1.75f };   // the eye above the floor top (GUESS: the game's eye height is not read here; 1.7 m lies inside the level-2 cells, 1.3-1.795 m; 1.85 m in the gap above)
    public const float CamBack = 4f;          // the game's third-person distance default (GameCamera.m_distance = 4f, READ)
    public static readonly float[] Shoulders = { 0f, 0.3f };   // the camera's sideways offset (m_3rdOffset is set on the prefab; its value NOT read here)

    // The full warehouse's pick table, as the presenter builds it (cells, mounts, rafters, hooks).
    public static PickTable FullWarehouse(out List<Rack> racks)
    {
        var (s, w, h, d, top) = (Size.Warehouse, 10f, 6f, 12f, 2400);
        var runs = ShelfLayout.Runs(s, w, h, d);
        racks = ShelfLayout.Racks(s, w, h, d);
        var idx = Index(UnitTests.Variety(top));
        float lid = Lid(w, h);
        var mounts = GableMounts.For(s, w, h, d, lid); var segs = RafterPlan.Segments(s, w, h, d, lid); var hooks = HookPlan.Hooks(s, w, h, d, lid);
        var extras = ShownRules.ExtrasFor(true, true, mounts.Count, true, segs.Count, true, hooks.Count, true, true);
        var plan = UnitPlanner.Plan(idx, runs, top, 1, top, ShownRules.CabinetLookup(true, null, true, true, true), extras);
        return PickTableBuild.From(plan, ShelfLayout.BayInfos(runs), ShelfLayout.Places(runs), idx, null, mounts, segs, hooks, runs, s);
    }

    // Where a player can stand: across every aisle between racks running along z, at z = 0 (the middle of the hall): the centre,
    // 0.45 m from each face (body against the shelves) and 0.1 m INSIDE each face (walked into the shelves, no collider).
    public static List<(float x, float z, string what)> Stands(List<Rack> racks, float w)
    {
        var L = new List<(float, float, string)>();
        float wall = w / 2f - Layout.ColT;
        var edges = racks.Where(r => r.AlongZ && 0f >= r.Z0 && 0f <= r.Z1).Select(r => (r.X0, r.X1)).OrderBy(e => e.X0).ToList();
        float left = -wall;
        foreach (var e in edges.Concat(new[] { (wall, wall) }))
        {
            if (e.Item1 - left >= ShelfLayout.MinAisle - 1e-4f)
            {
                L.Add(((left + e.Item1) / 2f, 0f, "aisle centre"));
                L.Add((left + 0.45f, 0f, "against the left face")); L.Add((e.Item1 - 0.45f, 0f, "against the right face"));
                foreach (float into in new[] { 0.15f, 0.3f })
                {
                    if (left > -wall + 1e-3f) L.Add((left - into, 0f, $"{into:F2} m into the left rack"));
                    if (e.Item1 < wall - 1e-3f) L.Add((e.Item1 + into, 0f, $"{into:F2} m into the right rack"));
                }
            }
            left = Math.Max(left, e.Item2);
        }
        return L;
    }

    // The camera for a yaw / pitch: CamBack behind the eye along the view, Shoulder to the right, kept inside the walls (the game's
    // camera collides with the building's wall colliders; the racks have none).
    public static (float ox, float oy, float oz, float dx, float dy, float dz) Camera(float ex, float ey, float ez, float yawDeg, float pitchDeg, float shoulder, float w, float d, float back0 = CamBack)
    {
        double yw = yawDeg * Math.PI / 180, pt = pitchDeg * Math.PI / 180;
        float dx = (float)(Math.Sin(yw) * Math.Cos(pt)), dy = (float)Math.Sin(pt), dz = (float)(Math.Cos(yw) * Math.Cos(pt));
        float rx = (float)Math.Cos(yw), rz = (float)-Math.Sin(yw);
        return CameraAt(ex, ey, ez, dx, dy, dz, rx, rz, shoulder, w, d, back0);
    }
    static (float, float, float, float, float, float) CameraAt(float ex, float ey, float ez, float dx, float dy, float dz, float rx, float rz, float shoulder, float w, float d, float back0)
    {
        float back = back0;
        float wall = w / 2f - Layout.ColT - 0.2f, end = d / 2f - Layout.ColT - 0.2f;
        for (; back > 0.05f; back -= 0.1f)
        {
            float cx = ex - dx * back + rx * shoulder, cz = ez - dz * back + rz * shoulder;
            if (Math.Abs(cx) <= wall && Math.Abs(cz) <= end) break;
        }
        return (ex - dx * back + rx * shoulder, ey - dy * back, ez - dz * back + rz * shoulder, dx, dy, dz);
    }

    public delegate int Picker(List<PickBox> boxes, float ox, float oy, float oz, float dx, float dy, float dz, float minDist, float ex, float ey, float ez, out float t);

    // The sweep was first run on the parent's API (the 10-argument Nearest the glue called, shoulder 0): red 1673/3 (RESULTS step 1).
    // Now on the rule the glue calls (13 arguments: the eye point too), with and without the shoulder offset.
    public static void Run(Action<bool, string> Check)
    {
        // real-r4 step 1a (owed from a reviewer's mutant on round 3: removing ONLY the "ray's point at the player is inside the box" line
        // of CellPick.Nearest survived). With t >= minDist already required, that line refuses exactly the box the ray enters AT the
        // player (its near face at the player's distance: the player stands against it). Camera at the origin looking +z, player 2 m
        // ahead, the eye beside the ray (shoulder 0.3 m) and outside both boxes: the box touching the player is refused, the one ahead wins.
        var touch = new List<PickBox>
        {
            new PickBox { Cx = 0f, Cy = 0f, Cz = 2.5f, Sx = 0.5f, Sy = 0.5f, Sz = 1.0f, Key = "AtPlayer", Token = "$a", Total = 1 },
            new PickBox { Cx = 0f, Cy = 0f, Cz = 4.0f, Sx = 0.5f, Sy = 0.5f, Sz = 0.5f, Key = "Ahead", Token = "$b", Total = 1 },
        };
        int tp = CellPick.Nearest(touch, 0f, 0f, 0f, 0f, 0f, 1f, CellPick.MaxDistance, 2f, 0.3f, 0f, 2f, out _);
        Check(tp == 1, $"RULE label: a box whose near face is at the player (the ray at the player is on it) is never named; the box ahead is (picked {(tp < 0 ? "none" : touch[tp].Key)})");
        // Control: the same box moved 1 cm ahead of the player is a fair pick.
        touch[0] = new PickBox { Cx = 0f, Cy = 0f, Cz = 2.51f, Sx = 0.5f, Sy = 0.5f, Sz = 1.0f, Key = "AtPlayer", Token = "$a", Total = 1 };
        int tp2 = CellPick.Nearest(touch, 0f, 0f, 0f, 0f, 0f, 1f, CellPick.MaxDistance, 2f, 0.3f, 0f, 2f, out _);
        Check(tp2 == 0, $"label control: the same box 1 cm ahead of the player is named (picked {(tp2 < 0 ? "none" : touch[tp2].Key)})");
        Sweep(Check, "eye rule", new[] { 0f, 0.3f }, (List<PickBox> b, float ox, float oy, float oz, float dx, float dy, float dz, float md, float ex, float ey, float ez, out float t) => CellPick.Nearest(b, ox, oy, oz, dx, dy, dz, CellPick.MaxDistance, md, ex, ey, ez, out t));
        var table = FullWarehouse(out var racks);
        var stands = Stands(racks, 10f);
        // The geometry behind the stuck label, pinned: the racks have no collider, so a player can walk into the shelves; 0.15 m in, the
        // eye (1.6 m above the floor top) is inside a level-2 shelf cell (1.3-1.795 m) and that cell is named.
        var (sx, sz, _) = stands.First(p => p.what.StartsWith("0.15 m into"));
        float ey2 = Layout.FloorT + 1.6f;
        int cellAtEye = table.Boxes.Count(b => Inside(b, sx, ey2, sz));
        Check(cellAtEye >= 1, $"label cause: 0.15 m into a rack the eye ({ey2:F2} m up) is inside {cellAtEye} named box(es)");
        // Pure: the box the eye is in, entered by the ray AFTER the player (the camera's shoulder offset passes the eye sideways), is
        // still refused; the box ahead wins.
        var side = new List<PickBox> { new PickBox { Cx = 0.2f, Cy = 0, Cz = 2.3f, Sx = 0.5f, Sy = 0.5f, Sz = 1.0f, Key = "AroundEye", Token = "$a", Total = 1 }, new PickBox { Cx = 0.3f, Cy = 0, Cz = 4f, Sx = 0.5f, Sy = 0.5f, Sz = 0.5f, Key = "Ahead", Token = "$b", Total = 1 } };
        int si = CellPick.Nearest(side, 0.3f, 0, 0, 0, 0, 1, CellPick.MaxDistance, 2f, 0.0f, 0f, 2.2f, out float sdist);
        Check(si >= 0 && side[si].Key == "Ahead", $"RULE label: a box holding the eye is refused even when the ray enters it after the player (got {(si < 0 ? "none" : side[si].Key)})");

        // Reach: nothing farther than CellPick.Reach from the player is named; nothing in reach = nothing (-1), never a kept value.
        var lone = new List<PickBox> { new PickBox { Cx = 0, Cy = 0, Cz = 9, Sx = 0.4f, Sy = 0.4f, Sz = 0.4f, Key = "Far", Token = "$x", Total = 1 } };
        int f = CellPick.Nearest(lone, 0, 0, 0, 0, 0, 1, CellPick.MaxDistance, 2f, 0, 0, 2f, out _);
        Check(f < 0, $"RULE label: a box {9 - 0.2f - 2f:F1} m past the player (reach {CellPick.Reach} m) is not named");
        f = CellPick.Nearest(lone, 0, 0, 0, 0, 0, 1, CellPick.MaxDistance, 5f, 0, 0, 5f, out _);
        Check(f == 0, "label: the same box 3.8 m past the player is named");
        Check(CellPick.Label(-1, false, "Ring x 15", "Other x 1") == null, "RULE label: nothing picked -> empty label, the last value is not kept");
        Check(CellPick.Label(3, true, "Ring x 15", "Ring x 15 (new)") == "Ring x 15", "label: the same box as last time keeps its string (nothing remade)");
        Check(CellPick.Label(3, false, "Ring x 15", "Iron x 4") == "Iron x 4" && CellPick.Label(3, true, null, "Iron x 4") == "Iron x 4", "label: a new box (or no string yet) takes the new text");
    }

    public static void Sweep(Action<bool, string> Check, string tag, float[] shoulders, Picker pick)
    {
        var table = FullWarehouse(out var racks);
        var stands = Stands(racks, 10f);
        Check(table.Boxes.Count > 500 && stands.Count >= 9, $"label {tag} setup: a full warehouse's table ({table.Boxes.Count} boxes), {stands.Count} places to stand");
        int bad = 0, inside = 0, behind = 0, stuck = 0, picks = 0, cases = 0; string first = null;
        foreach (float eh in EyeHs) foreach (float sh in shoulders) foreach (float cb in new[] { CamBack, 0f }) foreach (var (x, z, what0) in stands)
        {
            float eyeY = Layout.FloorT + eh; string what = $"{what0}, eye {eh} m, shoulder {sh} m, camera {cb} m back"; cases++;
            var seen = new HashSet<int>();
            int dirs = 0;
            foreach (float pitch in new[] { -30f, 0f, 30f })
                for (int k = 0; k < 8; k++)
                {
                    float yaw = k * 45f;
                    var c = Camera(x, eyeY, z, yaw, pitch, cb == 0f ? 0f : sh, 10f, 12f, cb);
                    float minDist = Math.Max(0f, (x - c.ox) * c.dx + (eyeY - c.oy) * c.dy + (z - c.oz) * c.dz);
                    int i = pick(table.Boxes, c.ox, c.oy, c.oz, c.dx, c.dy, c.dz, minDist, x, eyeY, z, out float t);
                    dirs++;
                    seen.Add(i);
                    if (i < 0) continue;
                    picks++;
                    var b = table.Boxes[i];
                    float px = c.ox + c.dx * minDist, py = c.oy + c.dy * minDist, pz = c.oz + c.dz * minDist;
                    if (Inside(b, x, eyeY, z) || Inside(b, px, py, pz)) { inside++; first ??= $"{what} yaw {yaw} pitch {pitch}: {b.Key} contains the eye or the ray's point at the player"; }
                    if (t < minDist - 1e-4f) { behind++; first ??= $"{what} yaw {yaw} pitch {pitch}: {b.Key} entered at {t:F2} m, before the player at {minDist:F2} m"; }
                }
            if (seen.Count < 3) { stuck++; first ??= $"{what} (x {x:F2}): only {seen.Count} distinct pick(s) over {dirs} directions"; }
        }
        bad = inside + behind + stuck;
        Check(inside == 0, $"RULE label {tag}: a box containing the eye point (or the ray's point at the player) never wins ({inside} such picks{(first == null ? "" : "; first " + first)})");
        Check(behind == 0, $"RULE label {tag}: a box wins only if the ray enters it in front of the player ({behind} picks entered behind)");
        Check(stuck == 0, $"RULE label {tag}: turning through 8 yaws x 3 pitches changes the pick at every place a player can stand, in the aisles and walked into the shelves ({stuck} of {cases} cases stuck)");
        Check(picks > 0, $"label {tag}: something is named at all ({picks} picks)");

    }
}
