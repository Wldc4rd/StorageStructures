// THE FELT RING TRAY, as pure logic (no Unity; tests/R14Tests.cs). A shallow tray leaning toward the room: a felt bed, felt ridges across it with a slit
// between each two, and the rings pushed upright into the slits: the lower third in the felt, the head up. The bed leans Lean degrees about the run, its
// front edge low, so every row is seen over the one before it. All of it is worked out in the tray's own frame (s up the slope from the front edge, the
// normal out of the felt) and turned into the cell or the building by Point.
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public static class RingBed
    {
        public const string Felt = "sstruct_felt";   // not a game part: the presenter draws it with the felt material
        public const float FeltR = 0.035f, FeltG = 0.035f, FeltB = 0.045f;
        public const float Lean = 35f, BaseT = 0.012f, Sunk = 1f / 3f, RimT = 0.012f, RimH = 0.045f, FrontIn = 0.03f, BackIn = ShelfLayout.BoardT + 0.03f, Foot = 0.03f, SlitW = 0.032f;
        public const int Rows = 5, Across = 3, Full = Rows * Across;
        static readonly float Co = (float)Math.Cos(Lean * Math.PI / 180.0), Si = (float)Math.Sin(Lean * Math.PI / 180.0);

        // The bed's length up the slope in a rack this deep, and the pitch of its rows.
        public static float Slope(float dep) => (dep - FrontIn - BackIn) / Co;
        public static float RowPitch(float dep) => (Slope(dep) - 2f * RimT) / Rows;
        // A point `s` up the slope and `n` out of the felt's base: toward the room from the rack's middle, and up from the level's floor.
        public static (float room, float up) Point(float dep, float s, float n) => (dep / 2f - FrontIn - s * Co + n * Si, Foot + s * Si + n * Co);

        // The ring's middle for place i (the front row first) of a cell `len` wide: along the run, toward the room, up from the level's floor.
        public static (float a, float room, float up) Ring(int i, int count, float len, float dep, float high)
        {
            int row = i / Across, col = i % Across;
            var p = Point(dep, RimT + (row + 0.5f) * RowPitch(dep), high / 2f);
            return ((col + 0.5f) * len / Across - len / 2f, p.room, p.up);
        }

        // The felt of one metre of tray on a level, as boxes in the building's frame: the base, a ridge either side of every slit, four rims.
        public static List<PartBox> FeltParts(Rack r, int bay, int level, float high)
        {
            var L = new List<PartBox>(); float used = ShelfLayout.ColsPerBay * ShelfLayout.SlotW, a0, a1;
            if (r.AlongZ) { a1 = r.Z1 - bay * used; a0 = a1 - used; } else { a0 = r.X0 + bay * used; a1 = a0 + used; }
            float am = (a0 + a1) / 2f, w = used, dep = r.Depth, y = ShelfLayout.LevelY(r, level), S = Slope(dep), pitch = RowPitch(dep);
            float yaw = r.FaceX > 0 ? 90f : r.FaceX < 0 ? -90f : r.FaceZ > 0 ? 0f : 180f; int f = r.AlongZ ? r.FaceX : r.FaceZ; float mid = r.AlongZ ? (r.X0 + r.X1) / 2f : (r.Z0 + r.Z1) / 2f;
            void Add(float a, float s, float n, float sa, float ss, float sn)
            {
                var p = Point(dep, s, n); float c = mid + f * p.room;
                L.Add(new PartBox { Name = Felt, Fit = Fit.Panel, Cx = r.AlongZ ? c : a, Cz = r.AlongZ ? a : c, Cy = y + p.up, Sx = sa, Sy = sn, Sz = ss, Yaw = yaw, Pitch = Lean });
            }
            Add(am, S / 2f, -BaseT / 2f, w, S, BaseT);
            for (int k = 0; k <= Rows; k++)
            {
                float s0 = k == 0 ? RimT : RimT + (k - 0.5f) * pitch + SlitW / 2f, s1 = k == Rows ? S - RimT : RimT + (k + 0.5f) * pitch - SlitW / 2f;
                Add(am, (s0 + s1) / 2f, high * Sunk / 2f, w - 2f * RimT, s1 - s0, high * Sunk);
            }
            foreach (float s in new[] { RimT / 2f, S - RimT / 2f }) Add(am, s, RimH / 2f, w, RimT, RimH);
            foreach (float a in new[] { am - w / 2f + RimT / 2f, am + w / 2f - RimT / 2f }) Add(a, S / 2f, RimH / 2f, RimT, S - 2f * RimT, RimH);
            return L;
        }

        // Which way up a ring stands: its thin axis is the band's axle; of the four ends of the other two axes the head (stone, skull, seal) is the one with the
        // most of the model's points in its last fifth. Returns the true turn (3 x 3, rows) that puts the head up (+y) and the axle to the front (z).
        // No points (an unreadable mesh): the end of the longer of the two axes.
        public static float[] HeadUp(IReadOnlyList<float> pts, float sx, float sy, float sz)
        {
            var size = new[] { sx, sy, sz }; int thin = sx <= sy && sx <= sz ? 0 : sy <= sz ? 1 : 2, best = -1; float sign = 1f; int most = -1;
            for (int ax = 0; ax < 3; ax++)
            {
                if (ax == thin) continue;
                if (pts == null || pts.Count < 24) { if (best < 0 || size[ax] >= size[best]) best = ax; continue; }
                float lo = float.MaxValue, hi = float.MinValue; for (int i = ax; i < pts.Count; i += 3) { lo = Math.Min(lo, pts[i]); hi = Math.Max(hi, pts[i]); }
                int a = 0, b = 0; for (int i = ax; i < pts.Count; i += 3) { if (pts[i] >= hi - 0.2f * (hi - lo)) a++; if (pts[i] <= lo + 0.2f * (hi - lo)) b++; }
                if (a > most) { most = a; best = ax; sign = 1f; }
                if (b > most) { most = b; best = ax; sign = -1f; }
            }
            // Rows: x' = up x front, y' = the head's axis, z' = the axle.
            float[] up = new float[3], z = new float[3]; up[best] = sign; z[thin] = 1f;
            return new[] { up[1] * z[2] - up[2] * z[1], up[2] * z[0] - up[0] * z[2], up[0] * z[1] - up[1] * z[0], up[0], up[1], up[2], z[0], z[1], z[2] };
        }
    }
}
