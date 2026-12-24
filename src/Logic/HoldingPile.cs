// A SETTLED HEAP OF UNLIKE THINGS, worked out once instead of simulated (pure, no Unity; tests/R14Tests.cs): what lies in the holding place (HoldingSite).
// Each piece is a box lying on its broadest face. They are let down one after another, the bulky ones first (so blades and staves fall on the heap, not under it), on a height field of the surface. A piece comes
// to rest on the two highest supports on EITHER side of its own middle (the upper hull of the ground along its length), so a long sword bridges a heap of
// ore, one end up; it never lies on one support alone, never leans past MaxLean, never sinks into what is under or beside it. Among a few seeded tries the
// lowest is taken. A piece that finds no rest is left out and counted. The same contents give the same heap on every load and for every player; nothing
// moves afterwards: no body, no physics step, no script.
using System;
using System.Collections.Generic;
using System.Linq;

namespace StorageStructures.Logic
{
    // One piece: A along the site's length, C across, Y up from the surface: the box's MIDDLE. Yaw turns the length from A toward C; Lean lifts its far end.
    public struct HeapPiece { public int Item; public float A, C, Y, Yaw, Lean, L, B, T; }

    public static class HoldingPile
    {
        public const int MaxCopies = 40, Tries = 160, PerKind = 6;
        public const float Cell = 0.03f, MaxLean = 35f, Spread = 0.3f, None = -1000f;

        // Which items get a copy, in turns: one of every kind, then a second of each that has more stacks, up to PerKind and MaxCopies in all.
        public static List<int> Pick(IReadOnlyList<int> stacks)
        {
            var L = new List<int>();
            for (int round = 0; round < PerKind; round++) for (int i = 0; i < stacks.Count && L.Count < MaxCopies; i++) if (stacks[i] > round) L.Add(i);
            return L;
        }

        // Whether a thing of this size may lie here at all: its length within the surface and its end room, its breadth within the width.
        public static bool Fits(HoldingSite t, float x, float y, float z)
        {
            if (t == null) return false; var s = Sizes(x, y, z);
            return s.l <= t.Len + 2f * t.Over - 0.02f - (t.Mode == UnsortedMode.Table ? 2f * HoldingSite.EdgeIn : 0f) && s.b <= t.Wid - 0.02f - (t.Mode == UnsortedMode.OpenCrate ? 2f * HoldingSite.RimT : t.Mode == UnsortedMode.Table ? 2f * HoldingSite.EdgeIn : 0f) && s.t <= 0.8f;
        }
        public static (float l, float b, float t) Sizes(float x, float y, float z) { var a = new[] { x, y, z }; Array.Sort(a); return (a[2], a[1], a[0]); }

        // Where a piece is in the building, and its turn there: `yaw` about up, then `lean` about its own z, its length along its own x.
        public static (float x, float y, float z, float yaw, float lean) At(HoldingSite t, HeapPiece p)
            => t.AlongZ ? (t.Cx + p.C, t.Top + p.Y, t.Cz + p.A, p.Yaw - 90f, p.Lean) : (t.Cx + p.A, t.Top + p.Y, t.Cz + p.C, -p.Yaw, p.Lean);

        // The boxes the crosshair finds a piece by: the piece in short lengths, so a long thing lying aslant does not name the air beside it.
        public static List<CopyBox> Boxes(HoldingSite t, HeapPiece p)
        {
            var L = new List<CopyBox>(); var q = At(t, p); int n = Math.Max(1, Math.Min(6, (int)Math.Ceiling(p.L / 0.3f)));
            double y = q.yaw * Math.PI / 180.0, le = q.lean * Math.PI / 180.0; float co = (float)Math.Cos(y), si = (float)Math.Sin(y), cl = (float)Math.Cos(le), sl = (float)Math.Sin(le), d = p.L / n;
            for (int i = 0; i < n; i++)
            {
                float u = (i + 0.5f) * d - p.L / 2f, fx = d * cl + p.T * Math.Abs(sl);
                L.Add(new CopyBox { Cx = q.x + u * cl * co, Cy = q.y + u * sl, Cz = q.z - u * cl * si, Sx = Math.Abs(co) * fx + Math.Abs(si) * p.B, Sz = Math.Abs(si) * fx + Math.Abs(co) * p.B, Sy = d * Math.Abs(sl) + p.T * cl });
            }
            return L;
        }

        // What the sign says: `more` = the waiting stacks that have no copy in the heap.
        public static string SignText(int more) => more <= 0 ? "Unsorted" : $"Unsorted\n+ {more} more";

        // The dev log's line for a heap as drawn: how many pieces of how many kinds, and each kind with its longest piece in cm.
        public static string Line(UnsortedMode mode, IReadOnlyList<HeapPiece> heap, Func<int, string> name)
            => $"Shown unsorted: {heap.Count} pieces of {heap.Select(p => p.Item).Distinct().Count()} kinds lie there ({mode}): " + string.Join(", ", heap.GroupBy(p => p.Item).Select(g => $"{name(g.Key)} {(g.Max(p => p.L) * 100f).ToString("F1", System.Globalization.CultureInfo.InvariantCulture)} cm")) + ".";

        // The true turn (3 x 3, rows) that lays a model down: its longest axis along x, its thinnest up.
        public static float[] Lay(float x, float y, float z)
        {
            var (l, b, t) = TwinWeapons.Axes(x, y, z); var m = new float[9]; m[l] = 1f; m[3 + t] = 1f;
            float[] X = { m[0], m[1], m[2] }, Y = { m[3], m[4], m[5] };
            m[6] = X[1] * Y[2] - X[2] * Y[1]; m[7] = X[2] * Y[0] - X[0] * Y[2]; m[8] = X[0] * Y[1] - X[1] * Y[0];
            return m;
        }

        public sealed class Field
        {
            public readonly int Nx, Nz; public readonly float[] H; public readonly float W, D;
            public Field(HoldingSite t)
            {
                W = t.Len + 2f * t.Over; D = t.Wid; Nx = (int)Math.Ceiling(W / Cell); Nz = (int)Math.Ceiling(D / Cell); H = new float[Nx * Nz];
                for (int i = 0; i < Nx; i++) for (int j = 0; j < Nz; j++)
                {
                    float a = Math.Abs(A(i)), c = Math.Abs(C(j)); bool past = a > t.Len / 2f, rim = t.Mode == UnsortedMode.OpenCrate && !past && (a > t.Len / 2f - HoldingSite.RimT - Cell || c > t.Wid / 2f - HoldingSite.RimT - Cell);
                    H[i * Nz + j] = past && t.Mode != UnsortedMode.FloorPile ? None : rim ? HoldingSite.RimH - HoldingSite.RimT : 0f;
                }
            }
            public float A(int i) => (i + 0.5f) * Cell - W / 2f;
            public float C(int j) => (j + 0.5f) * Cell - D / 2f;
            // Every cell a turned rectangle touches: its number and its place along the piece (u), into the shared lists.
            public readonly List<int> At = new List<int>(); public readonly List<float> U = new List<float>();
            public void Under(float a, float c, float yaw, float u0, float u1, float b)
            {
                At.Clear(); U.Clear(); double r = yaw * Math.PI / 180.0; float co = (float)Math.Cos(r), si = (float)Math.Sin(r), m = Cell * 0.71f, um = (u0 + u1) / 2f, hu = (u1 - u0) / 2f + m, hv = b / 2f + m;
                float ma = a + um * co, mc = c + um * si, ea = hu * Math.Abs(co) + hv * Math.Abs(si), ec = hu * Math.Abs(si) + hv * Math.Abs(co);
                int i0 = Math.Max(0, (int)((ma - ea + W / 2f) / Cell)), i1 = Math.Min(Nx - 1, (int)((ma + ea + W / 2f) / Cell)), j0 = Math.Max(0, (int)((mc - ec + D / 2f) / Cell)), j1 = Math.Min(Nz - 1, (int)((mc + ec + D / 2f) / Cell));
                for (int i = i0; i <= i1; i++)
                {
                    float da = (i + 0.5f) * Cell - W / 2f - ma, uu = da * co, vv = -da * si;
                    for (int j = j0; j <= j1; j++)
                    {
                        float dc = (j + 0.5f) * Cell - D / 2f - mc, u = uu + dc * si, v = vv + dc * co;
                        if (u >= -hu && u <= hu && v >= -hv && v <= hv) { At.Add(i * Nz + j); U.Add(u + um); }
                    }
                }
            }
        }

        public static List<HeapPiece> Settle(HoldingSite t, IReadOnlyList<(int item, float x, float y, float z, uint seed)> pieces)
        {
            var L = new List<HeapPiece>(); if (t == null || pieces == null) return L;
            var f = new Field(t); float inA = t.Mode == UnsortedMode.OpenCrate ? HoldingSite.RimT + Cell : t.Mode == UnsortedMode.Table ? HoldingSite.EdgeIn : 0f;
            foreach (var p in pieces.OrderByDescending(q => { var s = Sizes(q.x, q.y, q.z); return s.l * s.b * s.t; }).ThenBy(q => q.seed).ThenBy(q => q.item))
            {
                var (l, b, th) = Sizes(p.x, p.y, p.z); int ch = 500; float U() => 0.5f + 0.5f * ScrollRack.Jit(p.seed, ch++);
                float best = float.MaxValue, bm = 0f, bk = 0f, footA = 0f, footC = 0f; HeapPiece at = default;
                bool over = l > t.Len - 2f * inA;   // too long for the surface: lies along it, out over both ends
                for (int k = 0; k < Tries; k++)
                {
                    float free = t.Wid - 2f * inA - b, most = over || l > free + b ? (float)(Math.Asin(Math.Max(0f, Math.Min(1f, free / l))) * 180.0 / Math.PI) : 180f;
                    float yaw = (2f * U() - 1f) * most; double r = yaw * Math.PI / 180.0; float co = Math.Abs((float)Math.Cos(r)), si = Math.Abs((float)Math.Sin(r));
                    float ra = (over ? t.Len / 2f + t.Over : t.Len / 2f - inA) - (l * co + b * si) / 2f, rc = t.Wid / 2f - inA - (l * si + b * co) / 2f;
                    float ua = 2f * U() - 1f, uc = 2f * U() - 1f; if (ra < 0f || rc < 0f) continue;
                    float a = ra * ua * (0.35f + 0.65f * Math.Abs(ua)), c = rc * uc * (0.35f + 0.65f * Math.Abs(uc));
                    if (!Rest(f, a, c, yaw, l, b, th, out float m, out float y0)) continue;
                    // Aslant, its low end leans out past its foot: that stays inside the place too.
                    float lo = l / 2f + th * Math.Abs((float)Math.Sin(Math.Atan(m))), sg = m > 0f ? -1f : 1f, ea = a + sg * lo * (float)Math.Cos(r), ec = c + sg * lo * (float)Math.Sin(r);
                    if (Math.Abs(ea) + b * si / 2f > (over ? t.Len / 2f + t.Over : t.Len / 2f - inA) + 1e-3f || Math.Abs(ec) + b * co / 2f > t.Wid / 2f - inA + 1e-3f) continue;
                    float cost = y0 + th / 2f + 0.05f * (Math.Abs(ua) + Math.Abs(uc)) - 0.22f * Math.Min(1f, Math.Abs(m) / 0.3f) * Math.Min(1f, l);   // as things fall: propped on a neighbour rather than laid flat on top
                    if (cost >= best || y0 + th + l / 2f * Math.Abs(m) > t.High) continue;
                    float le = (float)Math.Atan(m), s = (float)Math.Sin(le), o = (float)Math.Cos(le);
                    best = cost; bm = m; bk = y0;
                    at = new HeapPiece { Item = p.item, A = a - s * th / 2f * (float)Math.Cos(r), C = c - s * th / 2f * (float)Math.Sin(r), Y = y0 + o * th / 2f, Yaw = yaw, Lean = (float)(le * 180.0 / Math.PI), L = l, B = b, T = th };
                    // The foot's middle is remembered with the slope: the stamp below is worked from it.
                    footA = a; footC = c;
                }
                if (best == float.MaxValue) continue;
                L.Add(at); Stamp(f, footA, footC, at.Yaw, l, b, th, bm, bk);
            }
            return L;
        }

        // How a piece rests with its middle at (a, c): the line over all the ground along its length that is lowest at its middle: y = y0 + m u.
        static bool Rest(Field f, float a, float c, float yaw, float l, float b, float th, out float m, out float y0)
        {
            m = 0f; y0 = 0f; int n = Math.Max(3, (int)Math.Ceiling(l / Cell) | 1); var h = new float[n]; for (int i = 0; i < n; i++) h[i] = None;
            float At(int i) => ((i + 0.5f) / n - 0.5f) * l;
            f.Under(a, c, yaw, -l / 2f, l / 2f, b);
            for (int k = 0; k < f.At.Count; k++)
            {
                int g = f.At[k]; float u = f.U[k];
                int i0 = Math.Max(0, Math.Min(n - 1, (int)((u - Cell * 0.71f + l / 2f) / l * n))), i1 = Math.Max(0, Math.Min(n - 1, (int)((u + Cell * 0.71f + l / 2f) / l * n)));
                for (int i = i0; i <= i1; i++) h[i] = Math.Max(h[i], f.H[g]);
            }
            // The upper hull of that ground, walked once from end to end; the edge that passes over the middle is the one the piece lies on.
            var hull = new List<int>();
            for (int i = 0; i < n; i++)
            {
                if (h[i] <= None) continue;
                while (hull.Count > 1) { int p = hull[hull.Count - 2], q = hull[hull.Count - 1]; if ((h[q] - h[p]) * (i - p) <= (h[i] - h[p]) * (q - p) + 1e-7f) hull.RemoveAt(hull.Count - 1); else break; }
                hull.Add(i);
            }
            int li = -1, ri = -1; float top = 0f, half = (n - 1) / 2f;
            for (int k = 0; k + 1 < hull.Count; k++) if (hull[k] <= half && hull[k + 1] >= half) { li = hull[k]; ri = hull[k + 1]; top = h[li] + (h[ri] - h[li]) * (half - li) / (ri - li); break; }
            if (li < 0 || At(ri) - At(li) < Spread * l) return false;
            m = (h[ri] - h[li]) / (At(ri) - At(li)); y0 = top;
            if (Math.Abs(m) > Math.Tan(MaxLean * Math.PI / 180.0)) return false;
            for (int i = 0; i < n; i++) if (h[i] > y0 + m * At(i) + 2e-3f) return false;
            // The box's low end leans out past its foot as it rises: nothing may stand higher there than that end face.
            float outBy = th * Math.Abs((float)Math.Sin(Math.Atan(m)));
            if (outBy > 0.002f)
            {
                f.Under(a, c, yaw, m > 0f ? -l / 2f - outBy : l / 2f, m > 0f ? -l / 2f : l / 2f + outBy, b);
                for (int k = 0; k < f.At.Count; k++) { float past = Math.Max(0f, Math.Abs(f.U[k]) - l / 2f - Cell); if (f.H[f.At[k]] > y0 - Math.Abs(m) * l / 2f + past / Math.Abs(m) + 5e-3f) return false; }
            }
            return true;
        }

        static void Stamp(Field f, float a, float c, float yaw, float l, float b, float th, float m, float y0)
        {
            double le = Math.Atan(m); float up = th / (float)Math.Cos(le), outBy = th * Math.Abs((float)Math.Sin(le));
            f.Under(a, c, yaw, -l / 2f - (m > 0f ? outBy : 0f), l / 2f + (m < 0f ? outBy : 0f), b);
            for (int k = 0; k < f.At.Count; k++) { int g = f.At[k]; f.H[g] = Math.Max(f.H[g], y0 + m * f.U[k] + up); }
        }
    }
}
