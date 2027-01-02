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

        // A LOW ROOF (the shed: beams at the eave hang 1.8 m over the floor, and a 0.4 m bundle on them filled the view from the door). There the bundles lie near the ridge: two thin COLLAR TIES,
        // their underside LowClear over the floor, LowPitch apart about the middle of the room, and on them at most LowRows rows of bundles LowSegW x LowSegH x LowSegL. So the underside of the wood
        // is 2.22 m over the floor (it was 2.00), the bundle 0.25 m high and 1.6 m long (it was 0.4 and 2.4). The ties stand nearer together than the shortest wood drawn is long (elder bark: 0.86 m).
        public const float LowClear = 2.10f, LowBeamT = 0.12f, LowPitch = 0.70f, LowSegW = 0.30f, LowSegH = 0.25f, LowSegL = 1.60f;
        public const int LowRows = 3;
        public static bool LowRoof(float w, float h, float topShelfLid) => !HookPlan.HeadRoom(TieY(w, h, topShelfLid));
        // The underside of the beams the lumber lies on.
        public static float LumberY(float w, float h, float topShelfLid) => LowRoof(w, h, topShelfLid) ? Math.Max(Layout.FloorT + LowClear, topShelfLid) : TieY(w, h, topShelfLid);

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
            bool low = LowRoof(w, h, topShelfLid);
            float y0 = LumberY(w, h, topShelfLid), bt = low ? LowBeamT : Layout.BeamT;
            float half = HalfAt(w, h, y0 + bt);
            if (half < 0.5f) return L;
            foreach (float z in low ? new List<float> { -LowPitch / 2f, LowPitch / 2f } : TieZs(d))
                L.Add(new PartBox { Name = st.Beam, Fit = Fit.Beam, Cx = 0f, Cy = y0 + bt / 2f, Cz = z, Sx = 2f * half, Sy = bt, Sz = bt });
            return L;
        }

        // Every segment of a size, in filling order: centre row first (then +x, -x, ...), door end first within a row.
        public static List<Segment> Segments(Size s, float w, float h, float d, float topShelfLid)
        {
            var L = new List<Segment>();
            float y0 = TieY(w, h, topShelfLid) + Layout.BeamT;   // the ties' top: the bundles lie on it
            if (LowRoof(w, h, topShelfLid)) return Low(w, h, topShelfLid);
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

        // The bundles under a low roof: one segment a row, the centre row first, each row where the roof leaves it room.
        static List<Segment> Low(float w, float h, float topShelfLid)
        {
            var L = new List<Segment>(); float y0 = LumberY(w, h, topShelfLid) + LowBeamT, half = HalfAt(w, h, y0 + LowSegH);
            int rows = Math.Min(LowRows, (int)Math.Floor((2f * half + SegGap) / (LowSegW + SegGap) + 1e-4f));
            for (int i = 0; i < rows; i++)
            {
                int k = (i + 1) / 2 * (i % 2 == 1 ? 1 : -1);   // 0, +1, -1
                float cx = (rows % 2 == 1 ? k : i == 0 ? 0.5f : -0.5f) * (LowSegW + SegGap);
                L.Add(new Segment { Cx = cx, Cy = y0 + LowSegH / 2f, Cz = 0f, Sx = LowSegW, Sy = LowSegH, Sz = LowSegL, Row = i });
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
