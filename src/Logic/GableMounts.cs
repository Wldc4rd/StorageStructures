// wow-r1 step 3. Trophies on the gables, as pure data (no Unity; tests/GableTests.cs). The gable walls are the triangles above the
// eave at the back (inside face, z = -D/2 + Inset + WallT) and the front (outside face above the doorway, z = +D/2, under the roof
// overhang). Each holds rows of MOUNTS: a MountW x MountH place, MountD deep, with a small board (wood_floor, the style's look is
// not needed) behind the trophy. Rows run upward from a base height in steps of MountH + MountGap; a row holds as many mounts as the
// roof underside allows at the row's TOP (Layout's gable rule: half-width = (H - drop - y) * (W/2) / rise), centred on x = 0, with
// MountGap between them. Order of filling = order in the list: inside rows bottom first, each row centre outward (so the biggest
// counts hang lowest and in the middle), then the outside rows the same way. The planner (UnitPlan.Extras) gives one mount per
// trophy kind, most plentiful first, and whatever does not fit stays on the shelf as today: never a kind unshown because of this.
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public struct Mount
    {
        public float Cx, Cy, Cz;     // the place's centre (footprint space)
        public float Sx, Sy, Sz;     // the place's box (the trophy is fitted inside it, standing on its floor)
        public bool Outside;         // on the front gable, outside above the door
        public float Yaw;            // the trophy faces +z (inside, toward the door: 0) or +z outward on the front (0 as well)
    }

    public static class GableMounts
    {
        public const float MountW = 0.45f, MountH = 0.45f, MountD = 0.35f, MountGap = 0.05f, BoardT = 0.05f, BoardS = 0.36f;
        public const float ClearAbove = 0.05f;   // above the top shelf lid (inside) or the lintel (outside)
        public const float RoofClear = 0.05f;    // below the roof underside

        // Where the places begin in front of the wall's plane: past the outermost stone (Layout.StoneOut); on a wooden wall at the plane, as ever.
        public static float Off(Size s) => Layout.StoneWall(s) ? Layout.StoneOut : 0f;
        // Outside the board hangs under the roof's edge; a head may look out past that edge by this much (it keeps the size it had).
        public const float NoseOut = 0.10f, CleatS = 0.22f, CleatIn = 0.02f;

        // Every mount of a size, in filling order. `topShelfLid` = the inside racks' top slot lid (ShelfLayout: the top board + SlotH).
        public static List<Mount> For(Size s, float w, float h, float d, float topShelfLid)
        {
            var L = new List<Mount>();
            var st = Layout.StyleOf(s);
            float eave = Layout.Eave(w, h), rise = Layout.Rise(w, h), hx = w / 2f, hz = d / 2f;
            float drop = Layout.RoofT * (float)Math.Sqrt(hx * hx + rise * rise) / hx;
            // Inside, back gable: the wall's inner face is at -hz + Inset + WallT; the place stands in front of it.
            float zIn = -hz + Layout.Inset + Layout.WallT + Off(s) + MountD / 2f;
            Rows(L, hx, h, rise, drop, Math.Max(eave, topShelfLid) + ClearAbove, zIn, false, 0f);
            // Outside, front gable above the doorway: the wall's outer face is at hz - Inset; the place hangs outside it, within the
            // roof overhang (MountD is cut to Layout.Overhang so nothing stands past the roof's edge).
            float dOut = Math.Min(MountD, Layout.Overhang);
            float zOut = hz - Layout.Inset + Off(s) + dOut / 2f;
            float lintelTop = Layout.FloorT + st.DoorH + Layout.BeamT;
            Rows(L, hx, h, rise, drop, Math.Max(eave, lintelTop) + ClearAbove, zOut, true, 0f, dOut);
            return L;
        }

        static void Rows(List<Mount> L, float hx, float h, float rise, float drop, float yBase, float z, bool outside, float yaw, float depth = MountD)
        {
            for (float y0 = yBase; y0 + MountH <= h - drop - RoofClear + 1e-4f; y0 += MountH + MountGap)
            {
                float yTop = y0 + MountH;
                float half = Math.Min(hx - Layout.Inset - Layout.WallT, (h - drop - RoofClear - yTop) * hx / rise);
                int n = (int)Math.Floor((2f * half + MountGap) / (MountW + MountGap) + 1e-4f);
                if (n <= 0) break;
                // Centre outward: the row's n places are at (i - (n-1)/2) x pitch for i = 0..n-1; they are listed nearest the centre first
                // (ties: the +x one first), so the first kinds hang in the middle.
                var order = new List<int>();
                for (int i = 0; i < n; i++) order.Add(i);
                order.Sort((a, b) => { float da = Math.Abs(a - (n - 1) / 2f), db = Math.Abs(b - (n - 1) / 2f); return da != db ? da.CompareTo(db) : b.CompareTo(a); });
                foreach (int i in order)
                    L.Add(new Mount { Cx = (i - (n - 1) / 2f) * (MountW + MountGap), Cy = y0 + MountH / 2f, Cz = z, Sx = MountW, Sy = MountH, Sz = depth, Outside = outside, Yaw = yaw });
            }
        }

        // The board behind one mount (vanilla wood_floor as an upright panel, BoardS square, BoardT thick) against the wall side of the place.
        public static PartBox Board(Mount m)
            => new PartBox { Name = Layout.FallbackRoof, Fit = Fit.Panel, Cx = m.Cx, Cy = m.Cy, Cz = m.Cz - m.Sz / 2f + BoardT / 2f, Sx = BoardS, Sy = BoardS, Sz = BoardT };

        // The block that carries the board off uneven stone, from just inside the wall to the board's back, hidden behind it: the board never floats where the
        // stone lies low. Null on a wall the board lies against.
        public static PartBox? Cleat(Size s, Mount m)
        {
            float off = Off(s); if (off <= 0f) return null;
            float back = m.Cz - m.Sz / 2f, len = off + CleatIn;
            return new PartBox { Name = Layout.FallbackRoof, Fit = Fit.Panel, Cx = m.Cx, Cy = m.Cy, Cz = back - len / 2f, Sx = CleatS, Sy = CleatS, Sz = len };
        }

        // The box the trophy itself is fitted into: the place less the board and a little air.
        public static Mount ItemBox(Mount m)
        {
            var b = m;
            b.Sz = Math.Max(0.05f, m.Sz - BoardT - 0.02f);
            b.Cz = m.Cz + (BoardT + 0.02f) / 2f;
            b.Sx = m.Sx - 0.04f; b.Sy = m.Sy - 0.04f;
            return b;
        }

        public static int Count(Size s, float w, float h, float d, float topShelfLid, bool outside)
        {
            int n = 0;
            foreach (var m in For(s, w, h, d, topShelfLid)) if (m.Outside == outside) n++;
            return n;
        }
    }
}
