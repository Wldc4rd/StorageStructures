// real-r1 step 2. A BUNCH on a hook, as pure logic (no Unity; tests/RealTests.cs): n copies of one kind hung close together from the
// same peg, each at natural size or smaller (ShownOrient.MaxNatural), tops to the peg. Each copy gets a sub-box the hook box's full
// height and Share of its width, its centre on a ring of radius Ring x the box's half-width, turned to face outward from the ring
// (Yaw), so the copies overlap like a tied bunch rather than standing in a row. n is clamped to StoreKinds.BunchMin..BunchMax.
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public static class BunchArrange
    {
        public const float Share = 0.6f, Ring = 0.35f;

        public static List<CopyBox> Boxes(int n, float sx, float sy, float sz)
        {
            var L = new List<CopyBox>();
            if (sx <= 0f || sy <= 0f || sz <= 0f) return L;
            n = Math.Max(StoreKinds.BunchMin, Math.Min(StoreKinds.BunchMax, n));
            float rx = Ring * sx / 2f, rz = Ring * sz / 2f;
            for (int k = 0; k < n; k++)
            {
                double a = 2 * Math.PI * k / n;
                L.Add(new CopyBox { Cx = (float)(rx * Math.Sin(a)), Cy = 0f, Cz = (float)(rz * Math.Cos(a)), Sx = sx * Share, Sy = sy, Sz = sz * Share, Yaw = (float)(a * 180 / Math.PI) });
            }
            return L;
        }
    }
}
