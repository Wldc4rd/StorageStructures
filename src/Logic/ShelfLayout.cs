// 0.9.0 (shown contents, round 1; design: internal design note design-shown-r1.md). The shelves and
// racks inside each building as pure data (no Unity), checked in tests/ShelfTests.cs. Everything here is derived from Layout's own
// numbers: the clear interior is the footprint minus the collider slab (Layout.ColT) on every side, the floor top is Layout.FloorT,
// the racks may rise to the eave (Layout.Eave). A RACK is a straight run of shelving against a wall (one face toward the walkway)
// or a free-standing island (two faces back to back). A SLOT is one place on one shelf level: SlotW wide along the run, SlotH tall,
// the rack's depth deep. A BAY is ColsPerBay neighbouring columns on every level: the unit a section of the display index is given
// (ShelfPlan), so a one-stack change moves nothing unless a section crosses a bay boundary. Slot order is fixed: rack by rack, bay by
// bay, level (bottom first), column; the plan fills it in that order and the presenter reads a slot's place from its index alone.
// Nothing here knows about items; the plan (src/Display/UnitPlan.cs, round 2) decides what each slot shows.
// ROUND 2 (design-shown-r2.md): a bay is a storage UNIT whose type (shelf, crib, bin, basket, rail) the planner picks from its
// contents; `BayParts` gives the furniture of one bay. OUTSIDE lean-to runs (`OutsideRacks`) hang on the two side walls, LeanDepth
// deep, under a sloped roof strip, with no floor slab (their levels start at the ground). Round 2 builds NO colliders: every unit is
// client-side visual only (Models.cs builds nothing for them), so `Colliders` below is now only the racks' occupied ENVELOPE, used by
// tests to prove every place lies inside its rack; nothing physical changes for a player against 0.8.3.
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public sealed class Rack
    {
        public string Name;                 // "left", "right", "back", "island0-", "island0+" ...
        public float X0, X1, Z0, Z1;        // the rack's footprint (this face's half, for an island)
        public int FaceX, FaceZ;            // unit normal toward the walkway (one of them 0)
        public int Cols, Levels;
        public bool Outside;                // round 2: a lean-to run outside the side wall (levels from the ground, no floor slab)
        // Section units: a UNIT RUN is a rack over one placed unit's rectangle with its own base, level pitch and slot height
        // (SectionPacker.UnitRun); the building's runs keep today's values (Pitch and SlotH 0 = the constants, Base unset = the
        // floor top inside or a board on the ground outside), so with the switch off every number is round 10's.
        public float Pitch, SlotHeight;     // 0 = ShelfLayout.LevelPitch / SlotH
        public float? Base;
        public float Lift;                  // section units: the first board's height above the unit's bottom (a dresser's body); 0 for every building run
        public float LevelPitch => Pitch > 0f ? Pitch : ShelfLayout.LevelPitch;
        public float SlotH => SlotHeight > 0f ? SlotHeight : ShelfLayout.SlotH;
        public float BaseY => Base ?? (Outside ? ShelfLayout.BoardT : Layout.FloorT);   // the lowest board's top (outside: a board lying on the ground)
        public bool AlongZ => FaceX != 0;   // columns run along z (side walls and islands) or along x (back wall)
        public float Length => AlongZ ? Z1 - Z0 : X1 - X0;
        public float Depth => AlongZ ? X1 - X0 : Z1 - Z0;
    }

    public struct SlotPlace
    {
        public int Index, RackIndex, Bay, Level, Col;
        public float Cx, Cy, Cz;            // the slot box's centre in footprint space (Cy = the shelf board's top + SlotH/2)
        public float Sx, Sy, Sz;            // the box: along x, up, along z (the item fits inside it)
        public float Yaw;                   // turns the item's +z toward the walkway (0 = facing +z)
    }

    public static class ShelfLayout
    {
        public const float SlotW = 0.5f, SlotH = 0.55f, LevelPitch = 0.6f, BoardT = 0.05f, RackPostT = 0.12f;
        public const int ColsPerBay = 2, MaxLevels = 6;   // round 2: 5 -> 6 (the warehouse eave at 3.75 m takes a sixth board at 3.1 m)
        public const float ShedDepth = 0.5f, WarehouseDepth = 0.6f;
        public const float LeanDepth = 0.5f, LeanEnd = 0.5f, LeanRoofDrop = 0.3f;   // outside lean-to: depth, clear of each corner, roof drop at the wall
        public const float BeamT = 0.15f;   // round 2: crib and rail beams

        // Round 2: the lean-to roof over one outside run (side -1 = left, +1 = right): one sloped strip from the wall at the eave minus
        // LeanRoofDrop, falling outward over LeanDepth + Layout.Overhang, the run's length. Drawn (client only) when any bay of that
        // run is in use. Its corners lie outside the footprint by at most LeanDepth + Overhang in x (CheckOutside).
        public static PartBox OutsideRoof(Size s, float w, float h, float d, int side)
        {
            var st = Layout.StyleOf(s);
            float hx = w / 2f, len = d - 2f * LeanEnd, run = LeanDepth + Layout.Overhang - 0.1f, drop = LeanRoofDrop;   // 0.7 m out: 0.2 m past the rack, inside the overhang
            float yTop = Layout.Eave(w, h) - 0.05f, yLow = yTop - drop;
            float cx = side * (hx + run / 2f), cy = (yTop + yLow) / 2f;
            float a = (float)Math.Atan2(drop, run), deg = a * 180f / (float)Math.PI;
            // Rising toward the wall: local +z points at the wall, i.e. toward -side x: yaw -90 for the right side, +90 for the left.
            return new PartBox { Name = st.Roof, Fit = Fit.Slope, Cx = cx, Cy = cy, Cz = 0f, Sx = len, Sy = Layout.RoofT, Sz = (float)Math.Sqrt(run * run + drop * drop), Yaw = side > 0 ? -90f : 90f, Pitch = -deg };
        }

        // Layout.Check for parts that may stand outside the side walls by up to LeanDepth (+ Overhang for a slope) in x only.
        public static List<string> CheckOutside(List<PartBox> L, float w, float h, float d)
            => Layout.Check(L, w + 2f * (LeanDepth + Layout.RackClear), h, d);
        public const int RackBudget = 240;        // visual parts for the racks of one size (tests)
        public const int RackColliderBudget = 8;  // one box per rack (an island's two faces share one)

        // Levels that fit between the floor top and the eave: a board every LevelPitch, the top slot's lid under the eave.
        public static int Levels(float w, float h)
        {
            float eave = Layout.Eave(w, h);
            int n = (int)Math.Floor((eave - Layout.FloorT - SlotH + 1e-4f) / LevelPitch) + 1;
            return Math.Max(1, Math.Min(MaxLevels, n));
        }

        public static float LevelY(int level) => Layout.FloorT + level * LevelPitch;   // the board's top at that level (inside)
        public static float LevelY(Rack r, int level) => r.BaseY + level * r.LevelPitch;  // round 2: outside runs start at the ground; a unit run has its own pitch

        // Outside levels: from the ground to the lean-to roof's wall edge (eave - LeanRoofDrop).
        public static int OutsideLevels(float w, float h)
        {
            float top = Layout.Eave(w, h) - LeanRoofDrop;
            int n = (int)Math.Floor((top - BoardT - SlotH + 1e-4f) / LevelPitch) + 1;
            return Math.Max(1, Math.Min(MaxLevels, n));
        }

        // Round 2: the two lean-to runs outside the side walls: x from W/2 to W/2 + LeanDepth (mirrored), the depth minus LeanEnd at
        // each corner, facing away from the wall. They stand on the ground (no floor slab) under a roof strip (OutsideParts).
        public static List<Rack> OutsideRacks(Size s, float w, float h, float d)
        {
            var L = new List<Rack>();
            float hx = w / 2f + Layout.RackBack(s), hz = d / 2f - LeanEnd;   // clear of uneven stone
            int levels = OutsideLevels(w, h);
            Add(L, "lean-left", -hx - LeanDepth, -hx, -hz, hz, -1, 0, levels, outside: true);
            Add(L, "lean-right", hx, hx + LeanDepth, -hz, hz, 1, 0, levels, outside: true);
            return L;
        }

        // Every run the planner may use, inside first (bay order = plan order), then the outside lean-tos.
        public static List<Rack> Runs(Size s, float w, float h, float d)
        {
            var L = Racks(s, w, h, d);
            L.AddRange(OutsideRacks(s, w, h, d));
            return L;
        }

        // The racks of a size. Clear interior: footprint minus Layout.ColT each side. Side racks run the whole depth; the back rack
        // sits between them; islands stand centred on x = 0 (storehouse) or at a quarter of the clear width (warehouse), from 1 m
        // short of the back rack to about 2 m inside the door, so the door walkway (DoorW wide) is never crossed by a rack.
        public static List<Rack> Racks(Size s, float w, float h, float d)
        {
            var L = new List<Rack>();
            float hx = w / 2f - Layout.ColT - Layout.RackBack(s), hz = d / 2f - Layout.ColT - Layout.RackBack(s);
            float depth = s == Size.Warehouse ? WarehouseDepth : ShedDepth;
            int levels = Levels(w, h);
            Add(L, "left", -hx, -hx + depth, -hz, hz, 1, 0, levels);
            Add(L, "right", hx - depth, hx, -hz, hz, -1, 0, levels);
            Add(L, "back", -hx + depth, hx - depth, -hz, -hz + depth, 0, 1, levels);
            int islands = s == Size.Shed ? 0 : s == Size.Storehouse ? 1 : 2;
            float z0 = -hz + depth + 1f, z1 = hz - 2f;
            for (int i = 0; i < islands; i++)
            {
                float cx = islands == 1 ? 0f : (i == 0 ? -1f : 1f) * (hx - depth) / 2f;
                Add(L, $"island{i}-", cx - depth, cx, z0, z1, -1, 0, levels);
                Add(L, $"island{i}+", cx, cx + depth, z0, z1, 1, 0, levels);
            }
            return L;
        }

        static void Add(List<Rack> L, string name, float x0, float x1, float z0, float z1, int fx, int fz, int levels, bool outside = false)
        {
            var r = new Rack { Name = name, X0 = x0, X1 = x1, Z0 = z0, Z1 = z1, FaceX = fx, FaceZ = fz, Levels = levels, Outside = outside };
            r.Cols = Math.Max(0, (int)Math.Floor(r.Length / SlotW + 1e-4f));
            r.Cols -= r.Cols % ColsPerBay;   // whole bays only
            if (r.Cols > 0) L.Add(r);
        }

        public static int Slots(List<Rack> racks) { int n = 0; foreach (var r in racks) n += r.Cols * r.Levels; return n; }
        public static int Bays(List<Rack> racks) { int n = 0; foreach (var r in racks) n += r.Cols / ColsPerBay; return n; }
        public static int SlotsPerBay(List<Rack> racks) => racks.Count == 0 ? 0 : ColsPerBay * racks[0].Levels;

        // Round 2: the bays in plan order with their first slot index, slot count and rack: what the planner packs into. Outside runs
        // have fewer levels, so slots per bay are per bay, not one number.
        public struct BayInfo { public int Bay, RackIndex, FirstSlot, Slots; public bool Outside; }
        public static List<BayInfo> BayInfos(List<Rack> racks)
        {
            var L = new List<BayInfo>();
            int slot = 0;
            for (int ri = 0; ri < racks.Count; ri++)
            {
                var r = racks[ri];
                for (int b = 0; b < r.Cols / ColsPerBay; b++)
                {
                    L.Add(new BayInfo { Bay = L.Count, RackIndex = ri, FirstSlot = slot, Slots = ColsPerBay * r.Levels, Outside = r.Outside });
                    slot += ColsPerBay * r.Levels;
                }
            }
            return L;
        }

        // Round 2: the box one CELL of a bay occupies, from the bay's slot places: a shelf cell (cellsPerLevel 2) is one slot; a bulk
        // cell (cellsPerLevel 1) is the two slots of its level joined (the bay's whole width), CellFillH of the slot height tall.
        public static SlotPlace CellPlace(List<SlotPlace> places, BayInfo bay, int cellsPerLevel, int cell, float fillH)
        {
            int level = cell / Math.Max(1, cellsPerLevel), col = cell % Math.Max(1, cellsPerLevel);
            var a = places[bay.FirstSlot + level * ColsPerBay + (cellsPerLevel == ColsPerBay ? col : 0)];
            var p = a;
            if (cellsPerLevel < ColsPerBay)
            {
                var b = places[bay.FirstSlot + level * ColsPerBay + ColsPerBay - 1];
                p.Cx = (a.Cx + b.Cx) / 2f; p.Cz = (a.Cz + b.Cz) / 2f;
                if (Math.Abs(a.Cx - b.Cx) > 1e-4f) p.Sx = Math.Abs(a.Cx - b.Cx) + a.Sx; else p.Sz = Math.Abs(a.Cz - b.Cz) + a.Sz;
            }
            // Pigeonholes (cellsPerLevel above ColsPerBay, the scroll rack): the bay's level split into equal holes along the run,
            // counted from the bay's first slot towards its last, as the slots are.
            if (cellsPerLevel > ColsPerBay)
            {
                var b = places[bay.FirstSlot + level * ColsPerBay + ColsPerBay - 1];
                bool alongX = Math.Abs(a.Cx - b.Cx) > 1e-4f;
                float len = (alongX ? Math.Abs(a.Cx - b.Cx) + a.Sx : Math.Abs(a.Cz - b.Cz) + a.Sz) / cellsPerLevel;
                float start = alongX ? a.Cx - Math.Sign(b.Cx - a.Cx) * a.Sx / 2f : a.Cz - Math.Sign(b.Cz - a.Cz) * a.Sz / 2f;
                float dir = alongX ? Math.Sign(b.Cx - a.Cx) : Math.Sign(b.Cz - a.Cz);
                float c = start + dir * (col + 0.5f) * len;
                if (alongX) { p.Cx = c; p.Sx = len; } else { p.Cz = c; p.Sz = len; }
            }
            p.Cy = a.Cy - a.Sy / 2f + a.Sy * fillH / 2f;
            p.Sy = a.Sy * fillH;
            return p;
        }

        // A cell's box in a UNIT's own run: as CellPlace; a type whose cells span the unit runs the box over the run's whole length.
        public static SlotPlace CellPlaceIn(Rack run, List<SlotPlace> places, BayInfo bay, UnitType t, int cell)
        {
            var p = CellPlace(places, bay, t.CellsPerLevel, cell, t.CellFillH);
            if (t.FrontDeep > 0f && t.FrontDeep < run.Depth)
            {
                float fwd = (run.Depth - t.FrontDeep) / 2f;
                if (run.AlongZ) { p.Cx += run.FaceX * fwd; p.Sx = t.FrontDeep; } else { p.Cz += run.FaceZ * fwd; p.Sz = t.FrontDeep; }
            }
            if (t.Span <= 0) return p;
            if (run.AlongZ) { p.Cz = (run.Z0 + run.Z1) / 2f; p.Sz = run.Length; } else { p.Cx = (run.X0 + run.X1) / 2f; p.Sx = run.Length; }
            return p;
        }

        // GOODS REST ON THEIR BOARD. Most arrangements draw inside the cell's box shrunk to FillBox about its CENTRE, which left everything
        // standing (1 - FillBox) / 2 of the cell's height above the board. The shrunk box now stands on the cell's floor: this is how far it
        // is lowered. Not for what hangs (it hangs from the top) nor for an arrangement that uses the whole cell.
        public const float FillBox = 0.9f;
        public static float RestDrop(bool stands, bool wholeCell, float sy) => stands && !wholeCell ? sy * (1f - FillBox) / 2f : 0f;

        // Every slot in plan order: rack, bay, level (bottom first), column within the bay. Index = position in the list.
        public static List<SlotPlace> Places(List<Rack> racks)
        {
            var L = new List<SlotPlace>();
            for (int ri = 0; ri < racks.Count; ri++)
            {
                var r = racks[ri];
                int bays = r.Cols / ColsPerBay;
                for (int b = 0; b < bays; b++)
                    for (int lv = 0; lv < r.Levels; lv++)
                        for (int c = 0; c < ColsPerBay; c++)
                        {
                            int col = b * ColsPerBay + c;
                            // Columns are counted from the door end (+z) on the racks that run along z, so slot 0 is by the door.
                            float along = r.AlongZ ? r.Z1 - (col + 0.5f) * SlotW : r.X0 + (col + 0.5f) * SlotW;
                            float across = r.AlongZ ? (r.X0 + r.X1) / 2f : (r.Z0 + r.Z1) / 2f;
                            var p = new SlotPlace { Index = L.Count, RackIndex = ri, Bay = b, Level = lv, Col = col, Cy = LevelY(r, lv) + r.SlotH / 2f, Sy = r.SlotH };
                            if (r.AlongZ) { p.Cx = across; p.Cz = along; p.Sx = r.Depth; p.Sz = SlotW; p.Yaw = r.FaceX > 0 ? 90f : -90f; }
                            else { p.Cx = along; p.Cz = across; p.Sx = SlotW; p.Sz = r.Depth; p.Yaw = r.FaceZ > 0 ? 0f : 180f; }
                            L.Add(p);
                        }
            }
            return L;
        }

        // The racks' look from vanilla parts (Layout.Parts only): one board per level per rack (wood_floor, BoardT thick, pieces of
        // about 2 m), posts (the size's post part, RackPostT square) at the run's ends and about every 2 m, from the floor to the top
        // board. An island's two faces share their posts (placed on the shared centre line, once).
        public static List<PartBox> Parts(Size s, float w, float h, float d)
        {
            var racks = Racks(s, w, h, d);
            var st = Layout.StyleOf(s);
            var L = new List<PartBox>();
            var postKeys = new HashSet<string>();
            foreach (var r in racks)
            {
                int n = Math.Max(1, (int)Math.Round(r.Length / 2f));
                float topY = LevelY(r.Levels - 1);
                for (int lv = 0; lv < r.Levels; lv++)
                {
                    float y = LevelY(lv) - BoardT / 2f;
                    float used = r.Cols * SlotW;      // boards cover the columns in use, from the run's start (the door end along z)
                    for (int i = 0; i < n; i++)
                    {
                        float a0 = r.AlongZ ? r.Z1 - (i + 1) * used / n : r.X0 + i * used / n, a1 = a0 + used / n;
                        if (r.AlongZ) L.Add(Box(Layout.FallbackRoof, Fit.Panel, (r.X0 + r.X1) / 2f, y, (a0 + a1) / 2f, r.Depth, BoardT, a1 - a0));
                        else L.Add(Box(Layout.FallbackRoof, Fit.Panel, (a0 + a1) / 2f, y, (r.Z0 + r.Z1) / 2f, a1 - a0, BoardT, r.Depth));
                    }
                }
                // Posts at the rack's back edge (the wall side; an island's two faces share posts on their centre line), at both
                // ends of each ~2 m piece.
                bool island = r.Name.StartsWith("island");
                float ph = topY - 0f, pcy = ph / 2f;
                for (int i = 0; i <= n; i++)
                {
                    float a = r.AlongZ ? r.Z1 - i * (r.Cols * SlotW) / n : r.X0 + i * (r.Cols * SlotW) / n;
                    float bx, bz;
                    if (r.AlongZ)
                    {
                        bx = island ? (r.FaceX > 0 ? r.X0 : r.X1) : (r.FaceX > 0 ? r.X0 + RackPostT / 2f : r.X1 - RackPostT / 2f);
                        bz = Math.Min(Math.Max(a, r.Z0 + RackPostT / 2f), r.Z1 - RackPostT / 2f);
                    }
                    else { bz = r.FaceZ > 0 ? r.Z0 + RackPostT / 2f : r.Z1 - RackPostT / 2f; bx = Math.Min(Math.Max(a, r.X0 + RackPostT / 2f), r.X1 - RackPostT / 2f); }
                    if (!postKeys.Add($"{bx:F2}|{bz:F2}")) continue;
                    L.Add(Box(st.Post, Fit.Post, bx, pcy, bz, RackPostT, ph, RackPostT));
                }
            }
            return L;
        }

        // One envelope box per rack (an island's two faces as one), from the floor top to the top board. Round 2 builds no
        // colliders from these (the units are client-side drawing only); tests use them to prove every place lies inside its rack.
        public static List<PartBox> Colliders(Size s, float w, float h, float d)
        {
            var L = new List<PartBox>();
            var seen = new Dictionary<string, PartBox>();
            foreach (var r in Racks(s, w, h, d))
            {
                float top = LevelY(r.Levels - 1);
                string key = r.Name.StartsWith("island") ? r.Name.Substring(0, r.Name.Length - 1) : r.Name;
                float x0 = r.X0, x1 = r.X1, z0 = r.Z0, z1 = r.Z1;
                if (r.AlongZ) z0 = r.Z1 - r.Cols * SlotW; else x1 = r.X0 + r.Cols * SlotW;
                if (seen.TryGetValue(key, out var b))
                {
                    float bx0 = Math.Min(b.Cx - b.Sx / 2f, x0), bx1 = Math.Max(b.Cx + b.Sx / 2f, x1), bz0 = Math.Min(b.Cz - b.Sz / 2f, z0), bz1 = Math.Max(b.Cz + b.Sz / 2f, z1);
                    seen[key] = Box("collider", Fit.Panel, (bx0 + bx1) / 2f, b.Cy, (bz0 + bz1) / 2f, bx1 - bx0, b.Sy, bz1 - bz0);
                    continue;
                }
                seen[key] = Box("collider", Fit.Panel, (x0 + x1) / 2f, (Layout.FloorT + top) / 2f, (z0 + z1) / 2f, x1 - x0, top - Layout.FloorT, z1 - z0);
            }
            foreach (var kv in seen) L.Add(kv.Value);
            return L;
        }

        static PartBox Box(string n, Fit fit, float cx, float cy, float cz, float sx, float sy, float sz)
            => new PartBox { Name = n, Fit = fit, Cx = cx, Cy = cy, Cz = cz, Sx = sx, Sy = sy, Sz = sz };

        // The entry: DoorW wide, centred on x = 0, EntryDepth in from the door. No rack may stand in it (tests), so a player
        // steps in and turns into an aisle.
        public const float EntryDepth = 2f;
        public static bool InEntry(Rack r, Size s, float d)
        {
            float half = Layout.StyleOf(s).DoorW / 2f, zEntry = d / 2f - Layout.ColT - EntryDepth;
            return r.X0 < half - 1e-3f && r.X1 > -half + 1e-3f && r.Z1 > zEntry + 1e-3f;
        }

        // The narrowest aisle: the smallest x gap between two racks that run along z and overlap in z, and the smallest z gap
        // between the back rack and an island. A player needs about 1 m (tests ask for MinAisle).
        public const float MinAisle = 1.0f;
        public static float NarrowestAisle(List<Rack> racks)
        {
            float best = float.MaxValue;
            for (int i = 0; i < racks.Count; i++)
                for (int j = 0; j < racks.Count; j++)
                {
                    if (i == j) continue;
                    Rack a = racks[i], b = racks[j];
                    if (a.Name.StartsWith("island") && b.Name.StartsWith("island") && a.Name.Substring(0, a.Name.Length - 1) == b.Name.Substring(0, b.Name.Length - 1)) continue;
                    if (a.AlongZ && b.AlongZ && a.Z0 < b.Z1 && b.Z0 < a.Z1 && b.X0 >= a.X1 - 1e-3f) best = Math.Min(best, b.X0 - a.X1);
                    if (!a.AlongZ && b.AlongZ && b.Z0 >= a.Z1 - 1e-3f) best = Math.Min(best, b.Z0 - a.Z1);
                }
            return best;
        }
    }
}
