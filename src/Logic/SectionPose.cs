// Section units, step 2: the two arrangements the new units need, pure (tests/R11Tests.cs).
// ROLLED CLOTH (the dresser's top): a garment is shown as two or three ROLLED BUNDLES lying side by side along the run on the top
// board, each a short cylinder (the engine's built-in cylinder in the kind's baked cloth material, as the parchment rolls are drawn)
// of unequal girth and length, seeded turn and nudge: cloth reads as cloth by its round soft edge, where a flat slab read as a board.
// SHIELDS IN A FOOT RAIL (the weapon stand): shields stand ON EDGE SIDE-ON to the room (their broad face along the run, so a player
// in the aisle sees the rim and the curve, not a disc hung flat), their feet in a rail on the stand's floor, leaning on each other
// toward the back post at a seeded tilt, spaced a little unevenly. Long weapons stand upright and blades hang as the weapon rack
// already poses them (WeaponPose).
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    // The arrangement ids of the section units (UnitType.Arrange): the presenter draws these two by SectionPose.
    public static class SectionArrange
    {
        public const string Rolled = "rolled", Stand = "stand";
    }

    public static class SectionPose
    {
        // Rolled bundles: girth RollDMin..RollDMax of the box's height (never over the height), length LenMin..1 of the box's depth
        // less the clears, RollsMin..RollsMax rolls by the models count, along the run with Gap between, never outside the box.
        public const int RollsMin = 2, RollsMax = 3;
        public const float RollDMax = 0.14f, RollDMin = 0.09f, LenMin = 0.6f, Gap = 0.015f, RollTurn = 10f, FrontClear = 0.03f, BackClear = 0.03f;

        public static int Rolls(int models) => Math.Max(RollsMin, Math.Min(RollsMax, models));

        public static List<CopyBox> RolledCloth(int models, float sx, float sy, float sz, float faceYaw, uint seed)
        {
            var L = new List<CopyBox>();
            if (sx <= 0f || sy <= 0f || sz <= 0f) return L;
            int n = Rolls(models);
            bool ax = CabinetArrange.RunAlongX(faceYaw);
            float len = ax ? sx : sz, dep = ax ? sz : sx;
            float dMax = Math.Min(RollDMax, Math.Min(sy, (len - (n - 1) * Gap) / n)), dMin = Math.Min(RollDMin, dMax * 0.7f);
            float full = Math.Max(dMax, dep - FrontClear - BackClear);
            // Girths first, so the row is centred on its true span.
            var d = new float[n]; float span = (n - 1) * Gap;
            for (int k = 0; k < n; k++) { d[k] = dMin + (dMax - dMin) * (0.5f + 0.5f * ScrollRack.Jit(seed, 110 + k)); span += d[k]; }
            float a = -span / 2f;
            for (int k = 0; k < n; k++)
            {
                float rl = full * (LenMin + (1f - LenMin) * (0.5f + 0.5f * ScrollRack.Jit(seed, 120 + k)));
                float yaw = RollTurn * ScrollRack.Jit(seed, 130 + k);
                // The roll's own axis lies across the run (its length along the depth): the cylinder's long axis is its y (2 tall), so the
                // presenter pitches it 90 and yaws it to the run; the box here is (girth, girth, length) in (along, up, across) before the yaw.
                float ca = a + d[k] / 2f, cu = -sy / 2f + d[k] / 2f;
                L.Add(ax ? new CopyBox { Cx = ca, Cy = cu, Cz = 0f, Sx = d[k], Sy = d[k], Sz = rl, Yaw = yaw }
                         : new CopyBox { Cx = 0f, Cy = cu, Cz = ca, Sx = rl, Sy = d[k], Sz = d[k], Yaw = yaw });
                a += d[k] + Gap;
            }
            return L;
        }

        // Shields on edge side-on in the foot rail. Box = the cell (along, up, across). Each shield's box: Thick along the run (a shield
        // seen from the side), its diameter up and across (at most the cell's across room RailUse and ShieldHMax of the height), its
        // foot at the rail (the front part of the cell, RailIn from the front), leaning toward the back by SideLeanDeg (+- jitter) about
        // its foot along the run axis (Tilt; the presenter turns about the run axis). Several stand in a row along the run, each resting
        // on the one before (overlap in the lean), the row centred, a little uneven; never outside the cell.
        public const float Thick = 0.07f, ShieldHMax = 0.9f, RailUse = 0.8f, SideLeanDeg = 14f, SideLeanJit = 5f, RowGap = 0.03f, FootIn = 0.12f;

        public static List<CopyBox> ShieldRail(int n, float sx, float sy, float sz, float faceYaw, uint seed)
        {
            var L = new List<CopyBox>();
            if (n <= 0 || sx <= 0f || sy <= 0f || sz <= 0f) return L;
            n = Math.Min(CabinetArrange.MaxCopies, n);
            bool ax = CabinetArrange.RunAlongX(faceYaw);
            double r = faceYaw * Math.PI / 180.0;
            float f = ax ? (float)Math.Round(Math.Cos(r)) : (float)Math.Round(Math.Sin(r));   // the room side along the across axis
            if (f == 0f) f = 1f;
            float len = ax ? sx : sz, dep = ax ? sz : sx;
            float dia = Math.Min(sy * ShieldHMax, dep * RailUse);
            float lean0 = SideLeanDeg;
            // Each leaning shield's run-wise reach is dia x sin(lean): the row's pitch is Thick + that reach's share, so they rest on each other.
            float reach = dia * (float)Math.Sin(lean0 * Math.PI / 180.0);
            float pitch = Thick + Math.Max(RowGap, reach * 0.5f);
            float span = Thick + (n - 1) * pitch + reach;
            if (span > len * 0.95f) { pitch = Math.Max(Thick + 0.01f, (len * 0.95f - Thick - reach) / Math.Max(1, n - 1)); span = Thick + (n - 1) * pitch + reach; }
            float a0 = -span / 2f + Thick / 2f;
            // Across: the disc's front edge FootIn behind the cell's front (just behind the foot rail), the whole disc inside the depth.
            float cMax = Math.Max(0f, dep / 2f - dia / 2f);
            float c = f * Math.Min(cMax, Math.Max(-cMax, dep / 2f - FootIn - dia / 2f));
            for (int i = 0; i < n; i++)
            {
                float lean = lean0 + SideLeanJit * ScrollRack.Jit(seed, 140 + i);
                float h = dia * (float)Math.Cos(lean * Math.PI / 180.0);
                float a = a0 + i * pitch + 0.3f * RowGap * ScrollRack.Jit(seed, 150 + i);
                // The lean's reach along the run must stay inside the cell: cut the lean where it would not.
                float room = len / 2f - Math.Abs(a) - Thick / 2f;
                float maxLean = room < dia ? (float)(Math.Asin(Math.Max(0f, room) / dia) * 180.0 / Math.PI) : lean;
                lean = Math.Max(0f, Math.Min(lean, maxLean));
                h = dia * (float)Math.Cos(lean * Math.PI / 180.0);
                float cu = -sy / 2f + h / 2f;
                // All lean the same way along the run (toward the row's end, resting on the neighbour), the tilt sign by the run axis.
                L.Add(ax ? new CopyBox { Cx = a, Cy = cu, Cz = c, Sx = Thick, Sy = h, Sz = dia, Yaw = 90f, Tilt = lean }
                         : new CopyBox { Cx = c, Cy = cu, Cz = a, Sx = dia, Sy = h, Sz = Thick, Yaw = 90f, Tilt = lean });
            }
            return L;
        }
    }
}
