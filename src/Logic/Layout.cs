// 0.4.0 task B. The building shells as pure data (no Unity types), checked in tests/LayoutTests.cs.
// Each entry is a BOX: a vanilla part name, a centre, a size in the part's own axes, yaw and pitch in degrees (Unity order:
// rotation = Ry(yaw) * Rx(pitch)). At run time (src/Models.cs) a copy of the part's visual is scaled so its MEASURED mesh bounds fill
// the box exactly. So the shell's shape comes from these numbers, never from unread part dimensions; a part's own size only sets
// its texture scale. Footprint: x in [-W/2, W/2], z in [-D/2, D/2], y in [0, H]; ridge along z; the door is on the +z face (front).
// 0.7.0 (the author's client session of 12/17): a real doorway. The front face (walls, gable strips, plate, footing, bands and
// the colliders) is CUT round the doorway (CutOut), a floor slab stands inside (FloorT thick, its top is the door sill), and the
// door leaf is no longer a static part of the layout: it hangs on a hinge at the doorway's -x jamb (Hinge/LeafLocal) and turns
// with the building's door state (src/Door.cs; DoorRules). The doorway is DoorW wide and DoorH high above the sill on every size.
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    // Panel/Post/Beam/Door: upright parts (y stays y); the composer turns them 0 or 90 degrees so their longer horizontal side lies
    // along the box's longer horizontal side. Slope: a roof part rising toward the box's local +z (direction read from the part's
    // snap points at run time; if unreadable the composer lays the flat FallbackRoof part along the slope instead).
    public enum Fit { Panel, Post, Beam, Door, Slope }

    public struct PartBox
    {
        public string Name;
        public float Cx, Cy, Cz, Sx, Sy, Sz, Yaw, Pitch;
        public Fit Fit;
        public override string ToString() => $"{Name} {Fit} c({Cx:F2},{Cy:F2},{Cz:F2}) s({Sx:F2},{Sy:F2},{Sz:F2}) yaw {Yaw} pitch {Pitch}";
    }

    public sealed class Style
    {
        public string Wall, Post, Beam, Roof, Door, Footing, Band;   // Footing/Band null = none
        public float FootingH, DoorW, DoorH, PostEvery;               // PostEvery 0 = corner posts only
        public int GableSteps;
    }

    public static class Layout
    {
        public const float Overhang = 0.3f;      // roof may pass the footprint by this much in x and z (never in y)
        public const float WallT = 0.2f, Inset = 0.05f, PostT = 0.25f, BeamT = 0.2f, RoofT = 0.08f;
        // UNEVEN STONE. A wall's box is what the part's MESH fills, but the stone that is SEEN stands out of that box, by a different amount at every place (the
        // game's building shader can move a mesh's points while drawing: its _RippleDistance; that the stone uses it is concluded, not read). No mesh bound
        // and no ray sees that. Worked out from a game picture
        // (round 15, the wall behind the jeweller's caskets, thirteen places): 5 to 12 cm in front of the wall's plane. StoneOut is what anything mounted
        // on stone keeps clear of it (12 cm and 3 for the error of the reading); RackClear is how much farther than the collider slab, or the footprint's
        // edge outside, the racks stand where there is stone, so their backs begin StoneOut from the wall's plane.
        public const float StoneOut = 0.15f, RackClear = 0.10f;
        public static bool StoneWall(Size s) => StyleOf(s).Wall.StartsWith("stone", StringComparison.Ordinal);
        public static bool AnyStone(Size s) => StoneWall(s) || (StyleOf(s).Footing ?? "").StartsWith("stone", StringComparison.Ordinal);
        public static float RackBack(Size s) => AnyStone(s) ? RackClear : 0f;
        public const float FloorT = 0.1f;        // 0.7.0: floor slab thickness; its top (= the door sill) is FloorT above the base
        public const int Budget = 240;           // visual parts per size, hard cap checked by tests
        public const int ColliderBudget = 24;    // collider boxes per size (Colliders; the turning door leaf is one more, src/Door.cs)
        public const float ColT = 0.3f;          // collider slab thickness, flush with the outer face
        public const string FallbackRoof = "wood_floor";

        // Every part name the layouts may use. Anything else is a bug (tests check).
        public static readonly string[] Parts =
        {
            "woodwall", "wood_pole2", "wood_beam", "wood_roof", "wood_door", "wood_gate", "wood_floor",
            "wood_pole_log", "stone_wall_2x1", "stone_wall_4x2", "woodiron_beam", "woodiron_pole", "darkwood_roof",
        };

        public static Style StyleOf(Size s)
        {
            switch (s)
            {
                // 0.7.0: shed door 1.2 x 1.8 -> 1.5 x 2.2 m, storehouse 2.0 x 2.0 (cut to 1.85 by the eave) -> 2.0 x 2.2 m; warehouse unchanged.
                case Size.Shed: return new Style { Wall = "woodwall", Post = "wood_pole2", Beam = "wood_beam", Roof = "wood_roof",
                    Door = "wood_door", DoorW = 1.5f, DoorH = 2.2f, GableSteps = 4 };
                case Size.Storehouse: return new Style { Wall = "woodwall", Post = "wood_pole_log", Beam = "wood_beam", Roof = "wood_roof",
                    Door = "wood_gate", Footing = "stone_wall_2x1", FootingH = 0.5f, DoorW = 2.0f, DoorH = 2.2f, PostEvery = 4f, GableSteps = 5 };
                default: return new Style { Wall = "stone_wall_4x2", Post = "woodiron_pole", Beam = "woodiron_beam", Roof = "darkwood_roof",
                    Door = "wood_gate", Footing = "stone_wall_2x1", Band = "woodiron_beam", FootingH = 0.6f, DoorW = 3.0f, DoorH = 2.6f,
                    PostEvery = 3.4f, GableSteps = 6 };
            }
        }

        // Eave height: the roof takes the top of H at a pitch of about 25 degrees (rise = 0.45 x half width), walls take the rest.
        public static float Eave(float w, float h) => h - Rise(w, h);
        public static float Rise(float w, float h) => Math.Min(0.45f * w / 2f, 0.45f * h);

        public static List<PartBox> Build(Size s, float w, float h, float d)
        {
            var st = StyleOf(s);
            var L = new List<PartBox>();
            float eave = Eave(w, h), rise = Rise(w, h), f = st.Footing != null ? st.FootingH : 0f;
            float hx = w / 2f, hz = d / 2f;
            Footing(L, st, hx, hz, f);
            Walls(L, st, hx, hz, f, eave);
            Posts(L, st, hx, hz, eave);
            Beams(L, st, hx, hz, f, eave, rise);
            Gables(L, st, hx, hz, eave, rise);
            Roof(L, st, hx, hz, eave, rise);
            Floor(L, hx, hz);
            return L;
        }

        // 0.7.0: the doorway and the door leaf, pure (tests/DoorTests.cs).
        public struct Rect { public float X0, X1, Y0, Y1; }
        public struct Opening { public float X0, X1, Y0, Y1, Z0, Z1; }

        // The clear doorway in footprint space: DoorW wide centred on x = 0, from the floor top (sill) DoorH up, through the front
        // collider slab (z from D/2 - ColT to D/2).
        public static Opening Doorway(Size s, float w, float h, float d)
        {
            var st = StyleOf(s);
            return new Opening { X0 = -st.DoorW / 2f, X1 = st.DoorW / 2f, Y0 = FloorT, Y1 = FloorT + st.DoorH, Z0 = d / 2f - ColT, Z1 = d / 2f };
        }

        // The hole cut out of the front face for visuals and colliders: the doorway down to the base (nothing below the sill but the floor).
        static Rect DoorHole(Style st) => new Rect { X0 = -st.DoorW / 2f, X1 = st.DoorW / 2f, Y0 = 0f, Y1 = FloorT + st.DoorH };

        // The plane of the wall visuals on the front face, where the leaf hangs.
        public static float LeafPlane(float d) => d / 2f - Inset - WallT / 2f;

        // Hinge point: the doorway's -x jamb, at half its height, in the wall plane. The leaf turns about the vertical through it.
        public static (float x, float y, float z) Hinge(Size s, float w, float h, float d)
        {
            var o = Doorway(s, w, h, d);
            return (o.X0, (o.Y0 + o.Y1) / 2f, LeafPlane(d));
        }

        // The leaf in the HINGE's frame: the door part, DoorW along local +x from the hinge, DoorH high, WallT thick, centred on the hinge in y.
        public static PartBox LeafLocal(Size s, float w, float h, float d)
        {
            var st = StyleOf(s);
            return new PartBox { Name = st.Door, Fit = Fit.Door, Cx = st.DoorW / 2f, Cy = 0f, Cz = 0f, Sx = st.DoorW, Sy = st.DoorH, Sz = WallT };
        }

        // The closed leaf in footprint space (hinge yaw 0): it fills the doorway exactly.
        public static PartBox DoorLeaf(Size s, float w, float h, float d)
        {
            var l = LeafLocal(s, w, h, d); var hg = Hinge(s, w, h, d);
            l.Cx += hg.x; l.Cy += hg.y; l.Cz += hg.z;
            return l;
        }

        // Clear width past the open leaf: it stands along z at the hinge jamb, WallT thick, half of that inside the doorway.
        public static float ClearWidth(Size s, float w, float h, float d) => StyleOf(s).DoorW - WallT / 2f;

        // r minus hole as up to four rectangles: the part left of the hole, right of it, below it and above it (each spanning the
        // hole's x range only for below/above). No overlap: r whole when they do not meet; nothing when the hole covers r.
        public static List<Rect> CutOut(Rect r, Rect hole)
        {
            var L = new List<Rect>();
            float x0 = Math.Max(r.X0, hole.X0), x1 = Math.Min(r.X1, hole.X1), y0 = Math.Max(r.Y0, hole.Y0), y1 = Math.Min(r.Y1, hole.Y1);
            if (x1 <= x0 || y1 <= y0) { L.Add(r); return L; }
            if (x0 > r.X0) L.Add(new Rect { X0 = r.X0, X1 = x0, Y0 = r.Y0, Y1 = r.Y1 });
            if (x1 < r.X1) L.Add(new Rect { X0 = x1, X1 = r.X1, Y0 = r.Y0, Y1 = r.Y1 });
            if (y0 > r.Y0) L.Add(new Rect { X0 = x0, X1 = x1, Y0 = r.Y0, Y1 = y0 });
            if (y1 < r.Y1) L.Add(new Rect { X0 = x0, X1 = x1, Y0 = y1, Y1 = r.Y1 });
            return L;
        }

        // Gable strip boundaries from the eave to the top: `steps` equal steps, except that when `splitAt` lies between them (the doorway
        // top passes the eave, the shed) the first boundary is splitAt and the rest are equal steps above it, so no strip is cut into a sliver.
        public static List<float> GableYs(float eave, float top, int steps, float splitAt)
        {
            var ys = new List<float> { eave };
            float from = eave; int n = steps;
            if (splitAt > eave + 0.05f && splitAt < top - 0.05f) { ys.Add(splitAt); from = splitAt; n = Math.Max(1, steps - 1); }
            for (int k = 1; k <= n; k++) ys.Add(from + k * (top - from) / n);
            return ys;
        }

        // The 8 corners of a box in footprint space, rotation = Ry(yaw) * Rx(pitch) as Unity's Quaternion.Euler(pitch, yaw, 0).
        public static IEnumerable<(float x, float y, float z)> Corners(PartBox b)
        {
            double p = b.Pitch * Math.PI / 180.0, yw = b.Yaw * Math.PI / 180.0;
            double cp = Math.Cos(p), sp = Math.Sin(p), cy = Math.Cos(yw), sy = Math.Sin(yw);
            for (int i = 0; i < 8; i++)
            {
                double x = ((i & 1) == 0 ? -0.5 : 0.5) * b.Sx, y = ((i & 2) == 0 ? -0.5 : 0.5) * b.Sy, z = ((i & 4) == 0 ? -0.5 : 0.5) * b.Sz;
                double y1 = y * cp - z * sp, z1 = y * sp + z * cp;       // Rx
                double x2 = x * cy + z1 * sy, z2 = -x * sy + z1 * cy;    // Ry
                yield return ((float)(b.Cx + x2), (float)(b.Cy + y1), (float)(b.Cz + z2));
            }
        }

        // Problems with a layout, empty when sound: names from Parts, corners inside the footprint (+ Overhang for Slope parts, in x
        // and z only), no two parts with the same name and transform, count within Budget, positive sizes.
        public static List<string> Check(List<PartBox> L, float w, float h, float d)
        {
            var errs = new List<string>();
            const float eps = 1e-3f;
            if (L.Count > Budget) errs.Add($"{L.Count} parts > budget {Budget}");
            var seen = new HashSet<string>();
            foreach (var b in L)
            {
                if (Array.IndexOf(Parts, b.Name) < 0) errs.Add("unknown part " + b.Name);
                if (b.Sx <= 0f || b.Sy <= 0f || b.Sz <= 0f) errs.Add("non-positive size " + b);
                string key = $"{b.Name}|{b.Cx:F3}|{b.Cy:F3}|{b.Cz:F3}|{b.Yaw:F1}|{b.Pitch:F1}";
                if (!seen.Add(key)) errs.Add("duplicate " + b);
                float o = b.Fit == Fit.Slope ? Overhang : 0f;
                foreach (var c in Corners(b))
                    if (Math.Abs(c.x) > w / 2f + o + eps || Math.Abs(c.z) > d / 2f + o + eps || c.y < -eps || c.y > h + eps)
                    { errs.Add($"outside footprint {b} at ({c.x:F3},{c.y:F3},{c.z:F3})"); break; }
            }
            return errs;
        }

        // Composer helpers (pure; used by src/Models.cs, checked in tests).

        // A sloped roof box as the axis-aligned box (in its yawed frame) that holds it: along the ridge, rise (vertical), run
        // (horizontal, toward the ridge = local +z). A vanilla roof part's measured bounds are mapped onto this, so its own sloped
        // plate (the diagonal of its bounds) lands on this box's diagonal at our pitch.
        public static (float cx, float cy, float cz, float along, float rise, float run) Wedge(PartBox b)
        {
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (var c in Corners(b))
            {
                x0 = Math.Min(x0, c.x); x1 = Math.Max(x1, c.x); y0 = Math.Min(y0, c.y); y1 = Math.Max(y1, c.y); z0 = Math.Min(z0, c.z); z1 = Math.Max(z1, c.z);
            }
            return ((x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f, z1 - z0, y1 - y0, x1 - x0);
        }

        // 0 or 90: turn an upright part about y so its longer horizontal side lies along the box's longer horizontal side.
        public static int TurnFor(float partX, float partZ, float boxX, float boxZ) => (partX >= partZ) == (boxX >= boxZ) ? 0 : 90;

        // Rise direction of a roof part from its snap points: mean of the upper snaps minus mean of the lower ones, horizontal part
        // (dx, dz). Returns the yaw (0/90/180/270) that turns that direction onto +z, or -1 when unreadable (no clear direction).
        public static int RiseTurn(float dx, float dz)
        {
            if (Math.Abs(dx) < 0.05f && Math.Abs(dz) < 0.05f) return -1;
            int deg = (int)Math.Round(Math.Atan2(dx, dz) * 180.0 / Math.PI / 90.0) * 90;   // direction's yaw from +z
            return ((360 - deg) % 360 + 360) % 360;                                          // turn back onto +z
        }

        // 0.8.2: the cell a roof part tiles on, from its snap points (the game's own grid: neighbours meet at the snap points and
        // the drawn thatch or shingle overlaps past them). Returns false unless there are at least 4 points spanning 0.25 m or more
        // on every axis. Seen in the author's client log 12/18: wood_roof's mesh bounds measure 2.22 x 1.61 x 2.96 m, so fitting those
        // bounds to the cell (0.4.0-0.8.1) shrank every roof part and left gaps between them.
        public static bool SnapCell(IList<(float x, float y, float z)> pts, out (float x, float y, float z) min, out (float x, float y, float z) max)
        {
            min = (0f, 0f, 0f); max = (0f, 0f, 0f);
            if (pts == null || pts.Count < 4) return false;
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (var p in pts)
            {
                x0 = Math.Min(x0, p.x); x1 = Math.Max(x1, p.x); y0 = Math.Min(y0, p.y); y1 = Math.Max(y1, p.y); z0 = Math.Min(z0, p.z); z1 = Math.Max(z1, p.z);
            }
            if (x1 - x0 < 0.25f || y1 - y0 < 0.25f || z1 - z0 < 0.25f) return false;
            min = (x0, y0, z0); max = (x1, y1, z1);
            return true;
        }

        // 0.8.3 (seen by the author 12/18 on 0.8.2): the game's wood_door has its handle at the end our hinge sits on, so the shed's
        // leaf is turned half round about the vertical before it is hung. The gate (storehouse, warehouse) was not reported and stays.
        public static int DoorFlip(string doorPart) => doorPart == "wood_door" ? 180 : 0;

        // 0.8.3: the game's snow caps (shown by the game only in snow) are never part of a building's look. Seen 12/18 as a white
        // cap on the door tops after 0.8.2 began reading door parts whole.
        public static bool IsSnowMesh(string meshName, string parentName)
            => (meshName ?? "").IndexOf("snow", StringComparison.OrdinalIgnoreCase) >= 0 || (parentName ?? "").IndexOf("snow", StringComparison.OrdinalIgnoreCase) >= 0;

        // ONE LEVEL OF DETAIL. A game part may carry its coarse stand-ins and its loose planks beside the mesh that is meant to be seen, and nothing under its
        // new look that says which level is which (read in a client's log: wood_floor kept a combined mesh of its planks, the five planks again and a plain
        // box "large_lod"; woodiron_beam and _pole kept "high", "med" and "low"; wood_pole_log "log (1)" and "low (1)"). Drawn all at once their faces lie in
        // almost the same plane and cut through each other in three-cornered patches. Kept: what is neither a coarser level while a finer one is there, nor a
        // piece of a group whose combined mesh is there. Never nothing.
        static readonly string[] coarse = { "lod", "low", "med" };
        static bool IsCoarse(string mesh)
        {
            string n = (mesh ?? "").ToLowerInvariant(); if (n.Contains("lod")) return true;
            foreach (var w in n.Split(' ', '_', '(', ')')) foreach (var c in coarse) if (w == c) return true;
            return false;
        }
        public static bool[] OneLevel(IReadOnlyList<(string mesh, string parent)> parts)
        {
            var keep = new bool[parts.Count]; bool fine = false;
            foreach (var p in parts) if (!IsCoarse(p.mesh)) fine = true;
            for (int i = 0; i < parts.Count; i++)
            {
                keep[i] = !(fine && IsCoarse(parts[i].mesh));
                foreach (var q in parts) if (q.mesh != null && q.mesh.StartsWith("_Combined Mesh", StringComparison.Ordinal) && q.mesh.EndsWith("[" + parts[i].parent + "]", StringComparison.Ordinal)) keep[i] = false;
            }
            return keep;
        }

        // More than a third of the part names a size uses are missing from the game: use the scaled-chest look instead.
        public static bool ShouldFallback(int namesUsed, int namesMissing) => namesUsed > 0 && namesMissing * 3 > namesUsed;

        // The physical shell, independent of any mesh (so a headless server and every client build identical colliders): four wall
        // slabs from the ground to the eave on the outer faces (0.7.0: the front one cut round the doorway into jambs and lintel), the
        // gable strips (the front ones cut too where the doorway passes the eave), one slab per roof side, and (0.7.0) a floor slab
        // inside the walls whose top is the door sill. Name = "collider". The door leaf's collider is separate (src/Door.cs).
        public static List<PartBox> Colliders(Size s, float w, float h, float d)
        {
            var st = StyleOf(s);
            var L = new List<PartBox>();
            float eave = Eave(w, h), rise = Rise(w, h), hx = w / 2f, hz = d / 2f, t = ColT;
            var hole = DoorHole(st);
            Add(L, "collider", Fit.Panel, hx - t / 2f, eave / 2f, 0f, t, eave, d);
            Add(L, "collider", Fit.Panel, -hx + t / 2f, eave / 2f, 0f, t, eave, d);
            foreach (var r in CutOut(new Rect { X0 = -hx + t, X1 = hx - t, Y0 = 0f, Y1 = eave }, hole)) AddRect(L, "collider", Fit.Panel, r, hz - t / 2f, t);
            Add(L, "collider", Fit.Panel, 0f, eave / 2f, -hz + t / 2f, w - 2f * t, eave, t);
            float h2 = eave + rise, drop = RoofDrop(hx, rise);
            var ys = GableYs(eave, h2, Math.Min(st.GableSteps, 4), hole.Y1);
            for (int k = 0; k + 1 < ys.Count; k++)
            {
                float y0 = ys[k], y1 = ys[k + 1];
                float half = Math.Min(hx, (h2 - drop - y1) * hx / rise);
                if (half < 0.15f) break;
                foreach (var r in CutOut(new Rect { X0 = -half, X1 = half, Y0 = y0, Y1 = y1 }, hole)) AddRect(L, "collider", Fit.Panel, r, hz - t / 2f, t);
                Add(L, "collider", Fit.Panel, 0f, (y0 + y1) / 2f, -hz + t / 2f, 2f * half, y1 - y0, t);
            }
            // Floor: between the wall slabs, FloorT thick from the base; its top is the sill every size's doorway starts at.
            Add(L, "collider", Fit.Panel, 0f, FloorT / 2f, 0f, w - 2f * t, FloorT, d - 2f * t);
            float a = (float)Math.Atan2(rise, hx), ca = (float)Math.Cos(a), sa = (float)Math.Sin(a), len = hx / ca, deg = a * 180f / (float)Math.PI;
            foreach (var side in new[] { 1f, -1f })
            {
                float cx = side * hx / 2f - side * sa * RoofT / 2f, cy = h2 - rise / 2f - ca * RoofT / 2f;
                Add(L, "collider", Fit.Slope, cx, cy, 0f, d, RoofT, len, side > 0 ? -90f : 90f, -deg);
            }
            return L;
        }

        static void Add(List<PartBox> L, string n, Fit fit, float cx, float cy, float cz, float sx, float sy, float sz, float yaw = 0f, float pitch = 0f)
            => L.Add(new PartBox { Name = n, Fit = fit, Cx = cx, Cy = cy, Cz = cz, Sx = sx, Sy = sy, Sz = sz, Yaw = yaw, Pitch = pitch });

        // An upright box on the front face (z = at, thickness t) filling the rectangle r in x/y.
        static void AddRect(List<PartBox> L, string n, Fit fit, Rect r, float at, float t)
            => Add(L, n, fit, (r.X0 + r.X1) / 2f, (r.Y0 + r.Y1) / 2f, at, r.X1 - r.X0, r.Y1 - r.Y0, t);

        // A run of upright pieces (Run) over each rectangle of r minus the doorway hole, along x on the front face.
        static void RunCut(List<PartBox> L, string n, Fit fit, Rect r, Rect hole, float at, float t, float piece = 2f)
        {
            foreach (var p in CutOut(r, hole)) Run(L, n, fit, true, p.X0, p.X1, at, t, p.Y0, p.Y1, piece);
        }

        // 0.7.0: the visible floor, FallbackRoof (wood_floor) slabs of about 2 m inside the walls, top at the sill (FloorT).
        static void Floor(List<PartBox> L, float hx, float hz)
        {
            float x0 = -hx + Inset + WallT, x1 = hx - Inset - WallT, z0 = -hz + Inset + WallT, z1 = hz - Inset - WallT;
            int nx = Count(x1 - x0, 2f), nz = Count(z1 - z0, 2f);
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                    Add(L, FallbackRoof, Fit.Panel, x0 + (i + 0.5f) * (x1 - x0) / nx, FloorT / 2f, z0 + (j + 0.5f) * (z1 - z0) / nz, (x1 - x0) / nx, FloorT, (z1 - z0) / nz);
        }

        static int Count(float len, float target) => Math.Max(1, (int)Math.Round(len / target));

        // A straight run of upright boxes from a to b along x (alongX) or z, split into pieces of about `piece` metres, and into rows
        // of about 2 m between y0 and y1. `at` = the fixed other horizontal coordinate, t = thickness.
        static void Run(List<PartBox> L, string n, Fit fit, bool alongX, float a, float b, float at, float t, float y0, float y1, float piece = 2f)
        {
            float len = b - a, hgt = y1 - y0;
            if (len <= 0.01f || hgt <= 0.01f) return;
            int nl = Count(len, piece), nh = Count(hgt, 2f);
            for (int i = 0; i < nl; i++)
                for (int j = 0; j < nh; j++)
                {
                    float c = a + (i + 0.5f) * len / nl, cy = y0 + (j + 0.5f) * hgt / nh;
                    if (alongX) Add(L, n, fit, c, cy, at, len / nl, hgt / nh, t);
                    else Add(L, n, fit, at, cy, c, t, hgt / nh, len / nl);
                }
        }

        static void Posts(List<PartBox> L, Style st, float hx, float hz, float eave)
        {
            float px = hx - PostT / 2f, pz = hz - PostT / 2f, f = st.Footing != null ? st.FootingH : 0f, cy = (f + eave) / 2f, ph = eave - f;
            foreach (var sx in new[] { -1f, 1f })
                foreach (var sz in new[] { -1f, 1f })
                    Add(L, st.Post, Fit.Post, sx * px, cy, sz * pz, PostT, ph, PostT);
            float dj = st.DoorW / 2f + PostT / 2f;   // door jambs on the front face
            if (dj < px - PostT) { Add(L, st.Post, Fit.Post, -dj, cy, pz, PostT, ph, PostT); Add(L, st.Post, Fit.Post, dj, cy, pz, PostT, ph, PostT); }
            if (st.PostEvery <= 0f) return;
            int nz = Count(2f * pz, st.PostEvery), nx = Count(2f * px, st.PostEvery);
            for (int i = 1; i < nz; i++)
            {
                float z = -pz + i * 2f * pz / nz;
                Add(L, st.Post, Fit.Post, px, cy, z, PostT, ph, PostT);
                Add(L, st.Post, Fit.Post, -px, cy, z, PostT, ph, PostT);
            }
            for (int i = 1; i < nx; i++) Add(L, st.Post, Fit.Post, -px + i * 2f * px / nx, cy, -pz, PostT, ph, PostT);
        }

        // Top plate round the eave (the front one cut round the doorway when the doorway passes the eave), a sill when there is no
        // footing, and a lintel over the doorway, no wider than the roof underside allows where it stands above the eave.
        static void Beams(List<PartBox> L, Style st, float hx, float hz, float f, float eave, float rise)
        {
            float bx = hx - BeamT / 2f, bz = hz - BeamT / 2f, y0 = eave - BeamT;
            var hole = DoorHole(st);
            Run(L, st.Beam, Fit.Beam, false, -hz, hz, bx, BeamT, y0, eave, 3f);
            Run(L, st.Beam, Fit.Beam, false, -hz, hz, -bx, BeamT, y0, eave, 3f);
            RunCut(L, st.Beam, Fit.Beam, new Rect { X0 = -hx + BeamT, X1 = hx - BeamT, Y0 = y0, Y1 = eave }, hole, bz, BeamT, 3f);
            Run(L, st.Beam, Fit.Beam, true, -hx + BeamT, hx - BeamT, -bz, BeamT, y0, eave, 3f);
            if (st.Footing == null)
            {
                Run(L, st.Beam, Fit.Beam, false, -hz, hz, bx, BeamT, 0f, BeamT, 3f);
                Run(L, st.Beam, Fit.Beam, false, -hz, hz, -bx, BeamT, 0f, BeamT, 3f);
            }
            // Lintel: over the doorway, as long as the jamb posts allow, narrowed to the roof underside where it stands above the eave.
            float top = hole.Y1, h = eave + rise, lx = st.DoorW / 2f + PostT;
            if (top + BeamT > eave) lx = Math.Min(lx, (h - RoofDrop(hx, rise) - top - BeamT) * hx / rise);
            lx = Math.Min(lx, hx - BeamT);
            if (lx >= st.DoorW / 2f && top + BeamT <= h) Add(L, st.Beam, Fit.Beam, 0f, top + BeamT / 2f, bz, 2f * lx, BeamT, BeamT);
        }

        // Roof top surface runs from the eave line at x = +-hx (y = eave) to the ridge (x = 0, y = H), extended Overhang outward.
        static float RoofDrop(float hx, float rise) => RoofT * (float)Math.Sqrt(hx * hx + rise * rise) / hx;   // RoofT / cos(a)

        // Gable triangles front and back, as horizontal strips of wall; each strip as wide as the roof underside allows at its top.
        // 0.7.0: the front strips are cut round the doorway where it passes the eave (the shed), with a strip boundary at its top.
        static void Gables(List<PartBox> L, Style st, float hx, float hz, float eave, float rise)
        {
            float h = eave + rise, drop = RoofDrop(hx, rise), z = hz - Inset - WallT / 2f;
            var hole = DoorHole(st);
            var ys = GableYs(eave, h, st.GableSteps, hole.Y1);
            for (int k = 0; k + 1 < ys.Count; k++)
            {
                float y0 = ys[k], y1 = ys[k + 1];
                float half = Math.Min(hx - Inset, (h - drop - y1) * hx / rise);
                if (half < 0.15f) break;
                RunCut(L, st.Wall, Fit.Panel, new Rect { X0 = -half, X1 = half, Y0 = y0, Y1 = y1 }, hole, z, WallT);
                Run(L, st.Wall, Fit.Panel, true, -half, half, -z, WallT, y0, y1);
            }
        }

        // Two slopes. Box local axes: x along the ridge (world z), y = thickness, z = up the slope.
        // Right slope (x > 0) rises toward -x: yaw -90, pitch -a. Left: yaw +90, pitch -a.
        static void Roof(List<PartBox> L, Style st, float hx, float hz, float eave, float rise)
        {
            float h = eave + rise, a = (float)Math.Atan2(rise, hx), ca = (float)Math.Cos(a), sa = (float)Math.Sin(a);
            float xo = hx + Overhang, len = xo / ca, along = 2f * (hz + Overhang), deg = a * 180f / (float)Math.PI;
            int ns = Count(len, 2f), nr = Count(along, 2f);
            foreach (var side in new[] { 1f, -1f })
            {
                // Slab centre: midpoint of the top line, pushed RoofT/2 down its normal (side*sin a, cos a).
                for (int j = 0; j < ns; j++)
                {
                    float t = (j + 0.5f) / ns;                         // 0 = outer edge, 1 = ridge
                    float tx = side * xo * (1f - t), ty = h - rise * xo * (1f - t) / hx;
                    float cx = tx - side * sa * RoofT / 2f, cy = ty - ca * RoofT / 2f;
                    for (int i = 0; i < nr; i++)
                    {
                        float cz = -hz - Overhang + (i + 0.5f) * along / nr;
                        Add(L, st.Roof, Fit.Slope, cx, cy, cz, along / nr, RoofT, len / ns, side > 0 ? -90f : 90f, -deg);
                    }
                }
            }
        }

        static void Footing(List<PartBox> L, Style st, float hx, float hz, float f)
        {
            if (st.Footing == null) return;
            float t = WallT + 0.1f;
            Run(L, st.Footing, Fit.Panel, false, -hz, hz, hx - t / 2f, t, 0f, f);
            Run(L, st.Footing, Fit.Panel, false, -hz, hz, -hx + t / 2f, t, 0f, f);
            RunCut(L, st.Footing, Fit.Panel, new Rect { X0 = -hx + t, X1 = hx - t, Y0 = 0f, Y1 = f }, DoorHole(st), hz - t / 2f, t);
            Run(L, st.Footing, Fit.Panel, true, -hx + t, hx - t, -hz + t / 2f, t, 0f, f);
        }

        // Walls stand Inset inside the footprint so posts and footing show proud of them. Front (+z) has the door opening.
        static void Walls(List<PartBox> L, Style st, float hx, float hz, float f, float eave)
        {
            float sx = hx - Inset - WallT / 2f, sz = hz - Inset - WallT / 2f;
            Run(L, st.Wall, Fit.Panel, false, -hz + Inset, hz - Inset, sx, WallT, f, eave);
            Run(L, st.Wall, Fit.Panel, false, -hz + Inset, hz - Inset, -sx, WallT, f, eave);
            float x0 = -hx + Inset + WallT, x1 = hx - Inset - WallT;
            Run(L, st.Wall, Fit.Panel, true, x0, x1, -sz, WallT, f, eave);
            // 0.7.0: the front wall is cut round the doorway (jambs, and a strip above it when the doorway ends below the eave); the
            // door leaf is not a layout part any more (it hangs on the hinge, src/Door.cs).
            var hole = DoorHole(st);
            RunCut(L, st.Wall, Fit.Panel, new Rect { X0 = x0, X1 = x1, Y0 = f, Y1 = eave }, hole, sz, WallT);
            if (st.Band == null) return;
            // Iron bands: a strip half sunk into each wall at a third and two thirds of the wall height (warehouse).
            float bt = 0.1f, bh = 0.18f, ox = hx - bt / 2f, oz = hz - bt / 2f;
            foreach (float k in new[] { 1f / 3f, 2f / 3f })
            {
                float y = f + k * (eave - f);
                if (y + bh / 2f > eave - BeamT) continue;
                Run(L, st.Band, Fit.Beam, false, -hz + PostT, hz - PostT, ox, bt, y - bh / 2f, y + bh / 2f, 3f);
                Run(L, st.Band, Fit.Beam, false, -hz + PostT, hz - PostT, -ox, bt, y - bh / 2f, y + bh / 2f, 3f);
                Run(L, st.Band, Fit.Beam, true, -hx + PostT, hx - PostT, -oz, bt, y - bh / 2f, y + bh / 2f, 3f);
                RunCut(L, st.Band, Fit.Beam, new Rect { X0 = -hx + PostT, X1 = hx - PostT, Y0 = y - bh / 2f, Y1 = y + bh / 2f }, hole, oz, bt, 3f);
            }
        }
    }
}
