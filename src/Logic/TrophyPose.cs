// HOW A TROPHY HANGS, as pure logic (no Unity; tests/R15Tests.cs). A trophy's drop model lies on the ground FACE UP, and until round 14 that model was put on
// the wall as it lies (and turned a quarter more when it was longer than wide), so most heads looked at the roof or along the wall. The game itself knows how
// each kind hangs: its wall item stand puts the item's "attach" child on the stand's attach point, by that child's own turn and the kind's own offsets for an
// upright stand (ItemStand.SetVisualItem). So the per-kind data is read from the running game, for its own kinds and for other mods' alike; there is
// no table here. Frame of a hung look: x along the wall, y up, z out of the wall into the room, the origin at the stand's attach point.
using System;

namespace StorageStructures.Logic
{
    public struct HungFit { public float Scale, X, Y, Z; }   // where the look's origin goes from the middle of its place, in the wall's frame

    public static class TrophyPose
    {
        public const float SinkMax = 0.03f;   // how far what lies behind the attach point may sink into the board

        // What turns a model's own frame into the wall's (3 x 4, rows): wall turn x move x the child's turn x the kind's offset turn x scale, the order the
        // game applies them in. Quaternions are x, y, z, w; `offEuler` in degrees.
        public static float[] Hung(float[] wall, float[] pos, float[] turn, float[] scale, float[] offPos, float[] offEuler, float[] offScale)
        {
            float[] w = Rot(wall), r = Mul(w, Mul(Rot(turn), Euler(offEuler[0], offEuler[1], offEuler[2])));
            float[] t = { pos[0] + offPos[0], pos[1] + offPos[1], pos[2] + offPos[2] };
            var m = new float[12];
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 3; j++) m[i * 4 + j] = r[i * 3 + j] * scale[j] * offScale[j];
                m[i * 4 + 3] = w[i * 3] * t[0] + w[i * 3 + 1] * t[1] + w[i * 3 + 2] * t[2];
            }
            return m;
        }

        // A kind that cannot be hung on a stand (no attach child) or a game without the stand: the drop model as it lies, face up with its nose toward its own
        // -z: half a turn about up, then tipped forward a quarter: the face to the room, the crown up.
        public static float[] Lying()
        {
            var r = Mul(Euler(90f, 0f, 0f), Euler(0f, 180f, 0f));
            return new[] { r[0], r[1], r[2], 0f, r[3], r[4], r[5], 0f, r[6], r[7], r[8], 0f };
        }

        // Fitted into a place w wide, h high and d deep whose back is the board: never larger than the look, its middle on the middle of the place, its back
        // on the board. What reaches behind the attach point (a neck's end) sinks into the board, by SinkMax at most. `stands` = on a plain shelf (it waits there
        // for its board): the same way round, its lowest point on the shelf, in the middle of its place.
        public static HungFit Fit(float x0, float y0, float z0, float x1, float y1, float z1, float w, float h, float d, bool stands = false)
        {
            float sx = Math.Max(1e-6f, x1 - x0), sy = Math.Max(1e-6f, y1 - y0), sz = Math.Max(1e-6f, z1 - z0);
            float s = Math.Min(ShownOrient.MaxNatural, Math.Min(w / sx, Math.Min(h / sy, d / sz)));
            if (stands) return new HungFit { Scale = s, X = -(x0 + x1) / 2f * s, Y = -h / 2f - y0 * s, Z = -(z0 + z1) / 2f * s };
            float sink = Math.Min(SinkMax, Math.Max(0f, -z0 * s));
            return new HungFit { Scale = s, X = -(x0 + x1) / 2f * s, Y = -(y0 + y1) / 2f * s, Z = -d / 2f - sink - z0 * s };
        }

        public static float[] Rot(float[] q)
        {
            float x = q[0], y = q[1], z = q[2], w = q[3], n = (float)Math.Sqrt(x * x + y * y + z * z + w * w);
            if (n < 1e-6f) return new[] { 1f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f };
            x /= n; y /= n; z /= n; w /= n;
            return new[] { 1f - 2f * (y * y + z * z), 2f * (x * y - z * w), 2f * (x * z + y * w), 2f * (x * y + z * w), 1f - 2f * (x * x + z * z), 2f * (y * z - x * w), 2f * (x * z - y * w), 2f * (y * z + x * w), 1f - 2f * (x * x + y * y) };
        }
        // Unity's Euler: z first, then x, then y.
        public static float[] Euler(float x, float y, float z)
        {
            double k = Math.PI / 180.0; float cx = (float)Math.Cos(x * k), sx = (float)Math.Sin(x * k), cy = (float)Math.Cos(y * k), sy = (float)Math.Sin(y * k), cz = (float)Math.Cos(z * k), sz = (float)Math.Sin(z * k);
            return Mul(new[] { cy, 0f, sy, 0f, 1f, 0f, -sy, 0f, cy }, Mul(new[] { 1f, 0f, 0f, 0f, cx, -sx, 0f, sx, cx }, new[] { cz, -sz, 0f, sz, cz, 0f, 0f, 0f, 1f }));
        }
        static float[] Mul(float[] a, float[] b)
        {
            var c = new float[9];
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) c[i * 3 + j] = a[i * 3] * b[j] + a[i * 3 + 1] * b[3 + j] + a[i * 3 + 2] * b[6 + j];
            return c;
        }
    }
}
