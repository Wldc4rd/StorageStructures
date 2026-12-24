// wow-r1 step 4. Lumber in the rafters, as pure data (no Unity; tests/RafterTests.cs). TIE BEAMS (the style's beam, Layout.BeamT
// square) run across the width every TiePitch along z between the gables, their underside at `tieY` = max(eave - BeamT, the inside
// racks' top slot lid), so they never cut a shelf; where that puts them above the eave their length is cut to the roof underside
// (collar ties, the warehouse). On the ties lie BUNDLE SEGMENTS: SegL long along z, SegW x SegH across and up, in rows across x spaced
// SegW + SegGap from the centre outward, each row where the roof underside at the segments' top is wide enough; along z, one
// segment between each pair of neighbouring ties (resting on both). The planner (UnitPlan.Extras) gives the wood section's kinds
// segments by SegmentsFor: every kind one while segments last, then each kind in order up to ceil(units / UnitsPerSegment); a kind
// with no segment keeps its crib / shelf place as today. Ties are drawn only while a segment lies on them.
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public struct Segment
    {
        public float Cx, Cy, Cz, Sx, Sy, Sz;   // the bundle's box (footprint space); the copy is fitted inside, its long side along z
        public int Row;                        // 0 = the centre row
    }

    public static class RafterPlan
    {
        public const float TiePitch = 2.0f, SegW = 0.4f, SegH = 0.4f, SegGap = 0.1f, RoofClear = 0.05f, EndClear = 0.65f;   // EndClear: the bundles end clear of the heads on the gable
        public const int UnitsPerSegment = 100;

        // The tie beams' underside: never below the top slot lid, never above the eave minus the beam (so a tie meets the walls at the eave).
        public static float TieY(float w, float h, float topShelfLid) => Math.Max(Layout.Eave(w, h) - Layout.BeamT, topShelfLid);

        // The z of each tie: EndClear + half a beam inside the gable walls, then every TiePitch (the last pitch shortened), at least two.
        public static List<float> TieZs(float d)
        {
            var L = new List<float>();
            float hz = d / 2f - Layout.Inset - Layout.WallT - EndClear;
            int n = Math.Max(2, (int)Math.Round(2f * hz / TiePitch) + 1);
            for (int i = 0; i < n; i++) L.Add(-hz + i * 2f * hz / (n - 1));
            return L;
        }

        // Half-width of the clear room at height y: below the eave the walls, above it the roof underside (RoofClear under it).
        public static float HalfAt(float w, float h, float y)
        {
            float hx = w / 2f, rise = Layout.Rise(w, h), eave = Layout.Eave(w, h);
            float drop = Layout.RoofT * (float)Math.Sqrt(hx * hx + rise * rise) / hx;
            float wall = hx - Layout.Inset - Layout.WallT;
            if (y <= eave) return wall;
            return Math.Min(wall, (h - drop - RoofClear - y) * hx / rise);
        }

        // The tie beams of a size: one box each, across x, cut to the room at their top.
        public static List<PartBox> Ties(Size s, float w, float h, float d, float topShelfLid)
        {
            var st = Layout.StyleOf(s);
            var L = new List<PartBox>();
            float y0 = TieY(w, h, topShelfLid), bt = Layout.BeamT;
            float half = HalfAt(w, h, y0 + bt);
            if (half < 0.5f) return L;
            foreach (float z in TieZs(d))
                L.Add(new PartBox { Name = st.Beam, Fit = Fit.Beam, Cx = 0f, Cy = y0 + bt / 2f, Cz = z, Sx = 2f * half, Sy = bt, Sz = bt });
            return L;
        }

        // Every segment of a size, in filling order: centre row first (then +x, -x, ...), door end first within a row.
        public static List<Segment> Segments(Size s, float w, float h, float d, float topShelfLid)
        {
            var L = new List<Segment>();
            float y0 = TieY(w, h, topShelfLid) + Layout.BeamT;   // the ties' top: the bundles lie on it
            float half = HalfAt(w, h, y0 + SegH);
            if (half < 0.5f) return L;
            var zs = TieZs(d);
            if (zs.Count < 2) return L;
            int rows = (int)Math.Floor((2f * half + SegGap) / (SegW + SegGap) + 1e-4f);
            var order = new List<int>();
            for (int i = 0; i < rows; i++) order.Add(i);
            order.Sort((a, b) => { float da = Math.Abs(a - (rows - 1) / 2f), db = Math.Abs(b - (rows - 1) / 2f); return da != db ? da.CompareTo(db) : b.CompareTo(a); });
            int rowNo = 0;
            foreach (int i in order)
            {
                float cx = (i - (rows - 1) / 2f) * (SegW + SegGap);
                for (int k = zs.Count - 1; k >= 1; k--)   // door end (+z) first
                {
                    float z0 = zs[k - 1], z1 = zs[k];
                    L.Add(new Segment { Cx = cx, Cy = y0 + SegH / 2f, Cz = (z0 + z1) / 2f, Sx = SegW, Sy = SegH, Sz = z1 - z0 + Layout.BeamT, Row = rowNo });
                }
                rowNo++;
            }
            return L;
        }

        // Segments per kind (kinds most plentiful first, as the index orders them): one each while segments last, then in order up to
        // ceil(units / UnitsPerSegment) each, capped by what is left. Sum never exceeds `segments`; a kind gets 0 only when none are left.
        public static int[] SegmentsFor(IReadOnlyList<long> totals, int segments)
        {
            var per = new int[totals?.Count ?? 0];
            if (totals == null || segments <= 0) return per;
            int left = segments;
            for (int i = 0; i < per.Length && left > 0; i++) { per[i] = 1; left--; }
            for (int i = 0; i < per.Length && left > 0; i++)
            {
                if (per[i] == 0) break;
                long want = Math.Max(1L, (Math.Max(0L, totals[i]) + UnitsPerSegment - 1) / UnitsPerSegment);
                int more = (int)Math.Min(left, Math.Max(0L, want - per[i]));
                per[i] += more; left -= more;
            }
            return per;
        }
    }
}
