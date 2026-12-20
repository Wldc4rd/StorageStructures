// storehouse-r1 (Part A). How ONE shown item copy is turned and scaled in its cell, as pure logic (no Unity), so the rule is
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

namespace StorageStructures.Logic
{
    public struct ShownPose
    {
        public float Yaw;          // degrees about up, applied to the item's holder
        public float Scale;        // uniform
        public float FootX, FootZ; // the item's horizontal extent in footprint axes after the turn, before scaling
    }

    public static class ShownOrient
    {
        public static ShownPose Fit(float bx, float by, float bz, float sx, float sy, float sz, float faceYaw, float maxScale)
        {
            bool runAlongX = Math.Abs(Math.IEEERemainder(faceYaw, 180.0)) < 45.0;   // 0/180: back rack (run along x); +-90: along z
            float yaw = faceYaw;
            var (fx, fz) = Footprint(bx, bz, yaw);
            bool across = runAlongX ? fz > fx + 1e-4f : fx > fz + 1e-4f;
            if (across) { yaw = faceYaw + 90f; (fx, fz) = Footprint(bx, bz, yaw); }
            float s = Math.Min(sx / Math.Max(1e-6f, fx), Math.Min(sy / Math.Max(1e-6f, by), sz / Math.Max(1e-6f, fz)));
            s = Math.Min(s, maxScale);
            return new ShownPose { Yaw = yaw, Scale = s, FootX = fx, FootZ = fz };
        }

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
