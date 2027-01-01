// real-r5 step C. ONE POSE PER PART for both the measure and the drawing, pure (no Unity; tests/R5Tests.cs).
// THE MISMATCH (READ, ItemLook before this step): a shown copy's size was fitted from bounds B measured through each part's full
// matrix M (prefab root <- renderer), but the part was DRAWN as a Transform set from M's translation, M.rotation and M.lossyScale.
// A Transform holds only translation, rotation and a per-axis scale; when M also has a SKEW (a child turned under an unevenly scaled
// parent, common in imported models) or a mirror, the drawn part is not the measured part, so a copy could be drawn larger (or
// smaller) than the box it was fitted to. THE RULE NOW: M is decomposed here once (translation; scale = the length of each of M's
// columns, x negative for a mirror; rotation = M's columns made orthonormal, x first), the copy is drawn from exactly that pose,
// and B is measured through the SAME pose (Apply). For a matrix without skew the pose reproduces M exactly (tests).
using System;

namespace StorageStructures.Logic
{
    public struct PartPose
    {
        public float Px, Py, Pz;                 // translation
        public float Sx, Sy, Sz;                 // per-axis scale (Sx negative for a mirror)
        public float R00, R01, R02, R10, R11, R12, R20, R21, R22;   // rotation, rows; orthonormal, determinant +1

        // M as 3 x 4, rows: m[r * 4 + c] (c = 3 is the translation).
        public static PartPose From(float[] m)
        {
            var p = new PartPose { Px = m[3], Py = m[7], Pz = m[11] };
            float ax = m[0], ay = m[4], az = m[8], bx = m[1], by = m[5], bz = m[9], cx = m[2], cy = m[6], cz = m[10];
            float sa = Len(ax, ay, az), sb = Len(bx, by, bz), sc = Len(cx, cy, cz);
            if (sa < 1e-9f || sb < 1e-9f || sc < 1e-9f)
            {
                // A flattened part (a zero column): drawn and measured flat the same way: identity turn, the column lengths as scale.
                p.R00 = p.R11 = p.R22 = 1f; p.Sx = sa; p.Sy = sb; p.Sz = sc;
                return p;
            }
            // Gram-Schmidt, x first: u = a/|a|; v = b minus its u part, normalised; w = u x v (right-handed).
            float ux = ax / sa, uy = ay / sa, uz = az / sa;
            float d = bx * ux + by * uy + bz * uz;
            float vx = bx - d * ux, vy = by - d * uy, vz = bz - d * uz, lv = Len(vx, vy, vz);
            if (lv < 1e-9f) { Any(ux, uy, uz, out vx, out vy, out vz); } else { vx /= lv; vy /= lv; vz /= lv; }
            float wx = uy * vz - uz * vy, wy = uz * vx - ux * vz, wz = ux * vy - uy * vx;
            // A mirror: M's three columns are left-handed. The x column is turned round and its scale made negative (R x S still maps x to a).
            float det = ax * (by * cz - bz * cy) - bx * (ay * cz - az * cy) + cx * (ay * bz - az * by);
            p.Sx = sa; p.Sy = sb; p.Sz = sc;
            // With the mirror, w = u x v is recomputed from the turned u so R stays right-handed.
            if (det < 0f) { ux = -ux; uy = -uy; uz = -uz; p.Sx = -sa; wx = uy * vz - uz * vy; wy = uz * vx - ux * vz; wz = ux * vy - uy * vx; }
            p.R00 = ux; p.R10 = uy; p.R20 = uz;
            p.R01 = vx; p.R11 = vy; p.R21 = vz;
            p.R02 = wx; p.R12 = wy; p.R22 = wz;
            return p;
        }

        // A point of the part's mesh as the DRAWN copy places it (translation + rotation x scale), in the prefab root's space.
        public (float x, float y, float z) Apply(float x, float y, float z)
        {
            float a = x * Sx, b = y * Sy, c = z * Sz;
            return (Px + R00 * a + R01 * b + R02 * c, Py + R10 * a + R11 * b + R12 * c, Pz + R20 * a + R21 * b + R22 * c);
        }

        // The extent of a mesh bounds box (centre, half sizes) as drawn by this pose: min and max per axis of its eight corners.
        public (float x0, float y0, float z0, float x1, float y1, float z1) Bounds(float cx, float cy, float cz, float ex, float ey, float ez)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue, z1 = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var q = Apply(cx + ((i & 1) == 0 ? -ex : ex), cy + ((i & 2) == 0 ? -ey : ey), cz + ((i & 4) == 0 ? -ez : ez));
                x0 = Math.Min(x0, q.x); y0 = Math.Min(y0, q.y); z0 = Math.Min(z0, q.z);
                x1 = Math.Max(x1, q.x); y1 = Math.Max(y1, q.y); z1 = Math.Max(z1, q.z);
            }
            return (x0, y0, z0, x1, y1, z1);
        }

        // The same box through the raw matrix M (what the measure used before this step).
        public static (float x0, float y0, float z0, float x1, float y1, float z1) RawBounds(float[] m, float cx, float cy, float cz, float ex, float ey, float ez)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue, z1 = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                float x = cx + ((i & 1) == 0 ? -ex : ex), y = cy + ((i & 2) == 0 ? -ey : ey), z = cz + ((i & 4) == 0 ? -ez : ez);
                float qx = m[0] * x + m[1] * y + m[2] * z + m[3], qy = m[4] * x + m[5] * y + m[6] * z + m[7], qz = m[8] * x + m[9] * y + m[10] * z + m[11];
                x0 = Math.Min(x0, qx); y0 = Math.Min(y0, qy); z0 = Math.Min(z0, qz);
                x1 = Math.Max(x1, qx); y1 = Math.Max(y1, qy); z1 = Math.Max(z1, qz);
            }
            return (x0, y0, z0, x1, y1, z1);
        }

        // SQUARED UP. Many models are authored a few to forty-five degrees off their root, so the box round the TURNED box is larger than the model
        // and its lowest corner lies under it: the copy hung in the air by that much and was fitted too small. The turn that brings this part's own
        // axes onto the nearest root axes (3 x 3, rows): the look is measured and drawn in that frame when it is tighter there (Tighter).
        public float[] Square()
        {
            float[] r = { R00, R01, R02, R10, R11, R12, R20, R21, R22 };
            var p = new float[9]; var rowUsed = new bool[3]; var colUsed = new bool[3];
            for (int k = 0; k < 3; k++)
            {
                int bi = -1, bj = -1; float best = -1f;
                for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) if (!rowUsed[i] && !colUsed[j] && Math.Abs(r[i * 3 + j]) > best + 1e-6f) { best = Math.Abs(r[i * 3 + j]); bi = i; bj = j; }
                rowUsed[bi] = colUsed[bj] = true; p[bi * 3 + bj] = r[bi * 3 + bj] < 0f ? -1f : 1f;
            }
            float det = p[0] * (p[4] * p[8] - p[5] * p[7]) - p[1] * (p[3] * p[8] - p[5] * p[6]) + p[2] * (p[3] * p[7] - p[4] * p[6]);
            if (det < 0f)
            {
                // The nearest signed axes came out left-handed: the weakest one is turned round.
                int wi = 0, wj = 0; float weak = 2f;
                for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) if (p[i * 3 + j] != 0f && Math.Abs(r[i * 3 + j]) < weak) { weak = Math.Abs(r[i * 3 + j]); wi = i; wj = j; }
                p[wi * 3 + wj] = -p[wi * 3 + wj];
            }
            var a = new float[9];   // P x R transposed
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) { float v = 0f; for (int k = 0; k < 3; k++) v += p[i * 3 + k] * r[j * 3 + k]; a[i * 3 + j] = v; }
            return a;
        }
        // The matrix M (3 x 4, rows) seen in the turned frame.
        public static float[] Turned(float[] a, float[] m)
        {
            var q = new float[12];
            for (int i = 0; i < 3; i++) for (int j = 0; j < 4; j++) q[i * 4 + j] = a[i * 3] * m[j] + a[i * 3 + 1] * m[4 + j] + a[i * 3 + 2] * m[8 + j];
            return q;
        }
        // Two like weapons laid across each other (long axes 30 to 150 degrees apart, the shorter at least three quarters of the longer) have no one frame to be
        // squared up to: turned by the axes of one, that one lies level and the other slants. `size` = each part's mesh box, `m` its matrix.
        public static bool Crossed(System.Collections.Generic.IReadOnlyList<float[]> m, System.Collections.Generic.IReadOnlyList<float[]> size)
        {
            float l0 = 0f, l1 = 0f; float[] d0 = null, d1 = null;   // the two longest parts
            for (int k = 0; k < m.Count; k++)
            {
                var p = From(m[k]); float a = Math.Abs(size[k][0] * p.Sx), b = Math.Abs(size[k][1] * p.Sy), c = Math.Abs(size[k][2] * p.Sz), l = Math.Max(a, Math.Max(b, c));
                var d = l == a ? new[] { p.R00, p.R10, p.R20 } : l == b ? new[] { p.R01, p.R11, p.R21 } : new[] { p.R02, p.R12, p.R22 };
                if (l > l0) { l1 = l0; d1 = d0; l0 = l; d0 = d; } else if (l > l1) { l1 = l; d1 = d; }
            }
            return d1 != null && l1 >= 0.75f * l0 && Math.Abs(d0[0] * d1[0] + d0[1] * d1[1] + d0[2] * d1[2]) < 0.866f;
        }

        // The turn (3 x 3, rows; quarter turns only) that brings the root axis nearest to `v` onto +z: a crossbow's stock runs along its look's z, the bow at +z.
        public static float[] ToFront(float[] v)
        {
            float x = Math.Abs(v[0]), y = Math.Abs(v[1]), z = Math.Abs(v[2]);
            if (z >= x && z >= y) return v[2] >= 0f ? new[] { 1f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f } : new[] { -1f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, -1f };
            if (x >= y) { float s = v[0] >= 0f ? 1f : -1f; return new[] { 0f, 0f, -s, 0f, 1f, 0f, s, 0f, 0f }; }
            { float s = v[1] >= 0f ? 1f : -1f; return new[] { 1f, 0f, 0f, 0f, 0f, -s, 0f, s, 0f }; }
        }

        public const float TighterBy = 0.93f;   // the squared frame is taken only when its box is at least 7 % smaller by volume
        public static bool Tighter(float x, float y, float z, float sx, float sy, float sz) => sx * sy * sz < TighterBy * x * y * z;

        static float Len(float x, float y, float z) => (float)Math.Sqrt(x * x + y * y + z * z);
        static void Any(float ux, float uy, float uz, out float vx, out float vy, out float vz)
        {
            // Any unit vector at right angles to u (b was parallel to a: a fully sheared part).
            if (Math.Abs(ux) < 0.9f) { vx = 0f; vy = -uz; vz = uy; } else { vx = -uy; vy = ux; vz = 0f; }
            float l = Len(vx, vy, vz); vx /= l; vy /= l; vz /= l;
        }
    }
}
