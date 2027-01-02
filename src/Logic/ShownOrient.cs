// How ONE shown item copy is turned and scaled in its cell, as pure logic (no Unity), so the rule is
// tested (tests/OrientTests.cs). Inputs: the item look's measured bounds in its prefab root's space (ItemLook.B.size: bx, by, bz), the
// cell's box in footprint space (sx, sy, sz) and the slot's facing yaw (ShelfLayout.Places: 0/180 on the back rack, +-90 on side
// racks, islands and the outside lean-tos). The presenter (src/Display/ShelfPresenter.cs) and ItemLook.Build use only this.
// THE FAULT (0.9.0, ItemLook.Build + ShelfPresenter.RebuildBay): the holder was turned by the slot's facing yaw alone, which points
// the item's own +z at the walkway, so a look that is long in its own z (a log, a bar) lay ACROSS the shelf, perpendicular to the
// rails; and the scale compared the UNTURNED bounds with the cell box in footprint axes, so at yaw +-90 x and z were swapped (the look
// shrank to fit the wrong side, or poked out of the cell).
// THE RULE NOW: start from the facing yaw; if the look's longer horizontal side would then lie across the run, add a quarter turn so
// it lies ALONG the run (on the rails); a square look keeps the facing. The scale is taken from the TURNED footprint. Yaw only: a look
// whose longest side is vertical in its prefab stays upright (laying it down needs a pitch and a look in a client; not guessed).
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public struct ShownPose
    {
        public float Yaw;          // degrees about up, applied to the item's holder
        public float Pitch, Roll;  // real-r1 step 3: degrees about the item's x (pitch) and z (roll); 0 for every standing or lying pose
        public float Scale;        // uniform
        public float FootX, FootZ; // the item's horizontal extent in footprint axes after the turn, before scaling
        public float Height;       // real-r1: the item's vertical extent after the turn, before scaling
    }

    public static class ShownOrient
    {
        // real-r1 step 1: NATURAL SIZE. A shown copy is never drawn larger than the item's own ground model: the drop prefab at
        // quality 1 has root scale exactly 1 (decomp/ItemDrop.cs 1325 SetQuality -> 1852 localScale = 1 + (q - 1) * scaleByQuality),
        // and ItemLook.B measures that model in the root's space, so scale 1 IS the ground size. Every Fit clamps to MaxNatural
        // whatever a caller asks (tests/OrientTests.cs); a copy may only ever shrink to fit its place.
        public const float MaxNatural = 1f;

        public static ShownPose Fit(float bx, float by, float bz, float sx, float sy, float sz, float faceYaw, float maxScale)
        {
            bool runAlongX = Math.Abs(Math.IEEERemainder(faceYaw, 180.0)) < 45.0;   // 0/180: back rack (run along x); +-90: along z
            float yaw = faceYaw;
            var (fx, fz) = Footprint(bx, bz, yaw);
            bool across = runAlongX ? fz > fx + 1e-4f : fx > fz + 1e-4f;
            if (across) { yaw = faceYaw + 90f; (fx, fz) = Footprint(bx, bz, yaw); }
            float s = Math.Min(sx / Math.Max(1e-6f, fx), Math.Min(sy / Math.Max(1e-6f, by), sz / Math.Max(1e-6f, fz)));
            s = Math.Min(s, Math.Min(maxScale, MaxNatural));
            return new ShownPose { Yaw = yaw, Scale = s, FootX = fx, FootZ = fz, Height = by };
        }

        // real-r1 step 3: a HUNG copy (a bunch on a hook). A hung thing hangs by its top with its length DOWN: the look's longest axis
        // is turned vertical (its own y already: no turn; its z: pitch 90, the +z end DOWN; its x: roll 90, the +x end up; ties: y, then
        // z), then yaw as given (a bunch copy faces outward from its ring), then the uniform fit of the turned extents into the box,
        // never above MaxNatural. Which end of a prefab is its "top" (leaves or root) cannot be judged without a look in a game; the
        // rule here is only "longest axis vertical".
        public static ShownPose FitHung(float bx, float by, float bz, float sx, float sy, float sz, float yaw)
        {
            float pitch = 0f, roll = 0f, h = by, fx0 = bx, fz0 = bz;
            if (bz > by + 1e-4f && bz >= bx - 1e-4f) { pitch = 90f; h = bz; fz0 = by; }
            else if (bx > by + 1e-4f && bx > bz + 1e-4f) { roll = 90f; h = bx; fx0 = by; }
            var (fx, fz) = Footprint(fx0, fz0, yaw);
            float s = Math.Min(sx / Math.Max(1e-6f, fx), Math.Min(sy / Math.Max(1e-6f, h), sz / Math.Max(1e-6f, fz)));
            s = Math.Min(s, MaxNatural);
            return new ShownPose { Yaw = yaw, Pitch = pitch, Roll = roll, Scale = s, FootX = fx, FootZ = fz, Height = h };
        }

        // The axis FitHung turns upright (0 x, 1 y, 2 z), and the end of it that is then up: +x, +y, but the LOW end of z.
        public static int HungAxis(float bx, float by, float bz) => bz > by + 1e-4f && bz >= bx - 1e-4f ? 2 : bx > by + 1e-4f && bx > bz + 1e-4f ? 0 : 1;
        public static int HungUp(int axis) => axis == 2 ? -1 : 1;
        // The hung pose with the end `up` of its long axis up (HungEnds; 0 = as it is): turned half round about the axis that points into the room, so the
        // same face stays to the room and no size changes.
        public static ShownPose EndUp(ShownPose p, int up)
        {
            int axis = p.Pitch != 0f ? 2 : p.Roll != 0f ? 0 : 1;
            if (up == 0 || up == HungUp(axis)) return p;
            if (axis == 2) { p.Pitch = -90f; p.Roll = 180f; }
            else if (axis == 0) { p.Roll = -90f; p.Yaw += 180f; }
            else p.Roll = 180f;
            return p;
        }

        // A HUNG GARMENT shows its broad face to the room. FitHung turns the longest axis vertical; when that is the look's x (a roll about
        // z), the thin y then lies ALONG the run and the garment hangs edge-on to the aisle (READ from the size log: legs, belts and
        // some helmets measure longest in x). A quarter turn more about up brings the thin side to the room: the face the look shows
        // upward when it lies on the ground (its +y) then faces the room, as it does for the pitched (z-longest) garments.
        public static ShownPose FitHungFace(float bx, float by, float bz, float sx, float sy, float sz, float yaw)
        {
            var p = FitHung(bx, by, bz, sx, sy, sz, yaw);
            return p.Roll != 0f ? FitHung(bx, by, bz, sx, sy, sz, yaw + 90f) : p;
        }

        // ALONG THE WALL: a long broad thing (a great bow) flat on a wall: its longest axis along the run, its thinnest away from the wall.
        public static ShownPose FitAlongWall(float bx, float by, float bz, float sx, float sy, float sz, float faceYaw)
        {
            // Thin in y (as things lie on the ground): z along (roll 90 stands x up, then a quarter turn) or x along (pitch 90 stands z up).
            // Thin in x or z: it is upright already, only turned.
            float pitch = 0f, roll = 0f, yaw = faceYaw, ex = bx, ey = by, ez = bz;
            if (by <= bx && by <= bz) { if (bz >= bx) { roll = 90f; ex = by; ey = bx; yaw += 90f; } else { pitch = 90f; ey = bz; ez = by; } }
            else if (bx < bz) yaw += 90f;
            var (fx, fz) = Footprint(ex, ez, yaw);
            float s = Math.Min(MaxNatural, Math.Min(sx / Math.Max(1e-6f, fx), Math.Min(sy / Math.Max(1e-6f, ey), sz / Math.Max(1e-6f, fz))));
            return new ShownPose { Yaw = yaw, Pitch = pitch, Roll = roll, Scale = s, FootX = fx, FootZ = fz, Height = ey };
        }

        // LEVEL: a crossbow, whose look has the stock along z and the bow at +z (PartPose.ToFront): the stock along the run, its upper side (y) to the room, the bow
        // end always to the same hand. By its direction, never by its longest side: some bows are broader than their stock is long.
        public static ShownPose FitLevel(float bx, float by, float bz, float sx, float sy, float sz, float faceYaw)
        {
            float yaw = faceYaw + 90f; var (fx, fz) = Footprint(by, bz, yaw);
            float s = Math.Min(MaxNatural, Math.Min(sx / Math.Max(1e-6f, fx), Math.Min(sy / Math.Max(1e-6f, bx), sz / Math.Max(1e-6f, fz))));
            return new ShownPose { Yaw = yaw, Roll = 90f, Scale = s, FootX = fx, FootZ = fz, Height = bx };
        }

        // AS WORN: a thing measured in the wearer's own frame (a helmet: y up, z to the front): its front to the room, never turned a quarter to lie along the run.
        public static ShownPose FitFacing(float bx, float by, float bz, float sx, float sy, float sz, float faceYaw)
        {
            var (fx, fz) = Footprint(bx, bz, faceYaw);
            float s = Math.Min(MaxNatural, Math.Min(sx / Math.Max(1e-6f, fx), Math.Min(sy / Math.Max(1e-6f, by), sz / Math.Max(1e-6f, fz))));
            return new ShownPose { Yaw = faceYaw, Scale = s, FootX = fx, FootZ = fz, Height = by };
        }

        // The direction the look's own +y (its upward face on the ground) points after a hung pose, in footprint axes (x, z): Unity's
        // Euler(pitch, 0, roll) then the yaw. Pure; tests check it points to the room for every armour shape.
        public static (float x, float z) UpFaceDir(ShownPose p)
        {
            double pr = p.Pitch * Math.PI / 180.0, rr = p.Roll * Math.PI / 180.0, yr = p.Yaw * Math.PI / 180.0;
            // Euler(x=pitch, y=0, z=roll) applied to (0,1,0): Unity applies z, then x, then y.
            double x = -Math.Sin(rr), y = Math.Cos(rr), z = 0.0;
            double y1 = y * Math.Cos(pr) - z * Math.Sin(pr), z1 = y * Math.Sin(pr) + z * Math.Cos(pr);
            double x2 = x * Math.Cos(yr) + z1 * Math.Sin(yr), z2 = -x * Math.Sin(yr) + z1 * Math.Cos(yr);
            return ((float)x2, (float)z2);
        }

        // Where a point of a look, from the middle of its box, is once the look is turned so (Unity's order: roll, pitch, yaw), not scaled.
        public static (float x, float y, float z) Posed(ShownPose p, float x, float y, float z)
        {
            double r = p.Roll * Math.PI / 180.0, t = p.Pitch * Math.PI / 180.0, w = p.Yaw * Math.PI / 180.0;
            double x1 = x * Math.Cos(r) - y * Math.Sin(r), y1 = x * Math.Sin(r) + y * Math.Cos(r), y2 = y1 * Math.Cos(t) - z * Math.Sin(t), z2 = y1 * Math.Sin(t) + z * Math.Cos(t);
            return ((float)(x1 * Math.Cos(w) + z2 * Math.Sin(w)), (float)y2, (float)(-x1 * Math.Sin(w) + z2 * Math.Cos(w)));
        }

        // real-r3 step 3: FLAT THINGS STAND ON EDGE. A look whose height (its y) is under FlatRatio of its SMALLER horizontal side (against
        // the larger one a bar, 0.31 x 0.12 x 0.62 m, was "flat" and stood on its end; a long thing lies) (a
        // shield, a ward, a plate, a map, a flat gem slab: MEASURED in a full warehouse's size log) lies across a shelf like a spill;
        // a person stands such a thing on edge in a rack, broad face to the aisle. IsFlat is the rule; FitOnEdge turns the look 90
        // degrees about its x (pitch: its z becomes its height, its thin y goes across the shelf), its x along the run (the slot's
        // facing yaw, no quarter turn), then the uniform fit, never above MaxNatural. Applied on SHELF cells with [Display] Size cap on
        // (FlatOnEdge); off = Fit as round 2. Which face shows (front or back of a one-sided mesh) cannot be judged without a game.
        public const float FlatRatio = 0.2f;
        public static bool IsFlat(float bx, float by, float bz) => by > 0f && by < FlatRatio * Math.Min(bx, bz) - 1e-6f;
        public static ShownPose FitOnEdge(float bx, float by, float bz, float sx, float sy, float sz, float faceYaw)
        {
            var (fx, fz) = Footprint(bx, by, faceYaw);
            float s = Math.Min(sx / Math.Max(1e-6f, fx), Math.Min(sy / Math.Max(1e-6f, bz), sz / Math.Max(1e-6f, fz)));
            s = Math.Min(s, MaxNatural);
            return new ShownPose { Yaw = faceYaw, Pitch = 90f, Scale = s, FootX = fx, FootZ = fz, Height = bz };
        }
        // UPSIDE DOWN. A tall model whose top is a broad flat face and whose foot is a tip was made or turned head down (a totem dressed on a held
        // item's axes): on a shelf it is turned over and stands on the broad face. From the model's own points (x, y, z triples in its root
        // space): the outline of the points in the lowest and the highest EndSlice of the height. All must hold: taller than wide; the top
        // outline at least FlipRatio times the foot's; the points at the very top (FaceSlice) already span FaceShare of that outline (a flat
        // face: a mushroom's dome or a flower does not). No points (a mesh the game does not let us read) = left as it is.
        public const float EndSlice = 0.12f, FaceSlice = 0.03f, FlipRatio = 2.5f, FaceShare = 0.6f;
        public static bool HeadDown(IReadOnlyList<float> p)
        {
            if (p == null || p.Count < 24) return false;
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            for (int i = 0; i + 2 < p.Count; i += 3) { x0 = Math.Min(x0, p[i]); x1 = Math.Max(x1, p[i]); y0 = Math.Min(y0, p[i + 1]); y1 = Math.Max(y1, p[i + 1]); z0 = Math.Min(z0, p[i + 2]); z1 = Math.Max(z1, p[i + 2]); }
            float h = y1 - y0;
            if (h <= Math.Max(x1 - x0, z1 - z0)) return false;
            float foot = Outline(p, y0 - 1f, y0 + EndSlice * h), top = Outline(p, y1 - EndSlice * h, y1 + 1f), face = Outline(p, y1 - FaceSlice * h, y1 + 1f);
            return top > 0f && top >= FlipRatio * foot && face >= FaceShare * top;
        }
        // Where a thing simply stands as itself (never a mounted trophy, a hung or a worn thing).
        public static bool MayTurnOver(string place) => place == FlatPlace || place == HolePlace || place == SizeCap.SamplePlace || place == StoreUnits.IdolCab + " cell";
        static float Outline(IReadOnlyList<float> p, float lo, float hi)
        {
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue; bool any = false;
            for (int i = 0; i + 2 < p.Count; i += 3) if (p[i + 1] >= lo && p[i + 1] <= hi) { any = true; x0 = Math.Min(x0, p[i]); x1 = Math.Max(x1, p[i]); z0 = Math.Min(z0, p[i + 2]); z1 = Math.Max(z1, p[i + 2]); }
            return any ? (x1 - x0) * (z1 - z0) : 0f;
        }

        public const string FlatPlace = "shelf cell", HolePlace = UnitTypes.Pigeonhole + " cell";   // a pigeonhole draws its goods as the plain shelf does
        public static bool FlatOnEdge(float bx, float by, float bz, string place, bool on) => on && (place == FlatPlace || place == HolePlace) && IsFlat(bx, by, bz);
        // THE SIZE AND TURN AT A PLACE where a thing simply stands or lies: the place's box cut by its size cap (SizeCap), then on edge when flat, else as it is.
        // The presenter draws by it (ItemLook.PoseIn) and the heap of unsorted goods takes its sizes from it (RealSize.LooseScale): one rule, no copy.
        public static ShownPose AtPlace(float bx, float by, float bz, float sx, float sy, float sz, float faceYaw, string place, bool cap, bool onEdge = false)
        {
            var c = SizeCap.Apply(sx, sy, sz, place, cap);
            return onEdge || FlatOnEdge(bx, by, bz, place, cap) ? FitOnEdge(bx, by, bz, c.x, c.y, c.z, faceYaw) : Fit(bx, by, bz, c.x, c.y, c.z, faceYaw, MaxNatural);
        }
        public const string RuleOnEdge = "on edge: a flat thing on a shelf stands on its edge, broad face to the aisle";

        // real-r1 step 3: the orientation rules as data, one line each, so the tests and the design note say the same thing.
        // Lying (shelf, crib, metal rack, rafter): longest horizontal side along the run, upright as the prefab (Fit).
        // Standing (mead rack, larder, crate heap): yaw only, upright as the prefab (Fit; the crate adds a small per-copy yaw).
        // Hung (hook bunch): longest axis vertical, hung by its top (FitHung).
        // Mounted (gable trophy): faces +z, upright (GableMounts.Mount.Yaw = 0).
        public const string RuleLying = "lying: longest horizontal side along the run, upright", RuleStanding = "standing: yaw only, upright",
            RuleHung = "hung: longest axis vertical, hung by its top", RuleMounted = "mounted: faces +z (into the room / out over the door), as on the game's item stand (TrophyPose)";

        // The horizontal extent in footprint x and z of a box bx (its x) by bz (its z) turned `yaw` degrees about up (Unity: Euler(0,
        // yaw, 0) takes x to (cos, 0, -sin) and z to (sin, 0, cos)). Exact for multiples of 90; a bounding extent otherwise.
        public static (float x, float z) Footprint(float bx, float bz, float yaw)
        {
            double r = yaw * Math.PI / 180.0, c = Math.Abs(Math.Cos(r)), si = Math.Abs(Math.Sin(r));
            if (c < 1e-6) c = 0; if (si < 1e-6) si = 0;
            return ((float)(c * bx + si * bz), (float)(si * bx + c * bz));
        }

        // Whether a grid of copies in a cell spreads its columns along footprint x. A look with a long side (after its turn) has its
        // copies laid SIDE BY SIDE across that side (logs in a crib, bars in a rack), so each copy keeps the cell's full length; before
        // this the split followed the cell's longer side, which cut a lying log's room in half. A square look: as before.
        public static bool GridAlongX(float boxX, float boxZ, ShownPose pose)
            => Math.Abs(pose.FootX - pose.FootZ) > 1e-4f ? pose.FootX < pose.FootZ : boxX >= boxZ;
    }
}
