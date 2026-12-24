// PILES THAT SETTLED, worked out once instead of simulated (pure, no Unity; tests/R13Tests.cs). The other mod's heaps were dropped with rigid bodies in a
// modelling program, batch by batch, each batch frozen before the next, and the resting places are stamped in the game: no physics runs there either
// (its jeweller_r1.py; the idea is borrowed, no code). Here the same is done by a small settle on a height field, in the player's own game, when a
// tray is drawn: the pieces are dropped one after another; each falls where it comes to lie LOWEST among a few seeded tries, rolls down while a
// neighbouring place is lower, leans to the slope it lies on, and rests touching what is under it. Then its top is written into the field for the next.
// The same kind and place give the same pile on every client and every load; nothing moves afterwards; no body, no script, no per-frame cost.
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    // One settled piece: its middle from the cell's centre (y up), a turn about up, then a lean (Unity Euler x and z, degrees) in the turned frame.
    public struct SettledCopy { public float X, Y, Z, Yaw, LeanX, LeanZ; }

    public static class Settle
    {
        public const int MaxPieces = RealSize.GemCap, Tries = 14, Rolls = 6, Grid = 22;
        public const float MaxLean = 38f, Bulge = 0.35f;

        // A piece is a lozenge (sx, sy, sz): thick in the middle, thin at its rim (Bulge of the thickness), as a cut gem, a coin or a pearl is nearly
        // enough. The floor is w x d around the cell's centre at `floor`; nothing of a piece's middle leaves it by more than the walls allow.
        public static List<SettledCopy> Pile(int n, float sx, float sy, float sz, float w, float d, float floor, float top, uint seed)
        {
            var L = new List<SettledCopy>();
            if (n <= 0 || sx <= 0f || sy <= 0f || sz <= 0f || w <= 0f || d <= 0f) return L;
            n = Math.Min(MaxPieces, n);
            var h = new float[Grid * Grid]; for (int i = 0; i < h.Length; i++) h[i] = floor;
            float cx = w / Grid, cz = d / Grid; int ch = 400;
            float U() => 0.5f + 0.5f * ScrollRack.Jit(seed, ch++);
            for (int k = 0; k < n; k++)
            {
                float yaw = 360f * U(), best = float.MaxValue, bx = 0f, bz = 0f; Pose bp = default;
                double yr = yaw * Math.PI / 180.0; float co = Math.Abs((float)Math.Cos(yr)), si = Math.Abs((float)Math.Sin(yr));
                float rx = Math.Max(0f, w / 2f - (sx * co + sz * si) / 2f), rz = Math.Max(0f, d / 2f - (sx * si + sz * co) / 2f);
                for (int t = 0; t < Tries; t++)
                {
                    // Dropped near the middle more often than at the rim: a heap, not a layer.
                    float a = (2f * U() - 1f), b = (2f * U() - 1f), x = rx * a * Math.Abs(a) * 0.6f + rx * a * 0.4f, z = rz * b * Math.Abs(b) * 0.6f + rz * b * 0.4f;
                    var p = Rests(h, x, z, sx, sy, sz, yaw, w, d);
                    for (int s = 0; s < Rolls; s++)
                    {
                        bool moved = false;
                        foreach (var (ox, oz) in new[] { (1f, 0f), (-1f, 0f), (0f, 1f), (0f, -1f) })
                        {
                            float nx = Math.Max(-rx, Math.Min(rx, x + ox * sx * 0.25f)), nz = Math.Max(-rz, Math.Min(rz, z + oz * sz * 0.25f));
                            var q = Rests(h, nx, nz, sx, sy, sz, yaw, w, d);
                            if (q.Y < p.Y - 0.05f * sy) { x = nx; z = nz; p = q; moved = true; }
                        }
                        if (!moved) break;
                    }
                    float cost = p.Y + 0.02f * sy * (Math.Abs(x) / Math.Max(1e-4f, rx) + Math.Abs(z) / Math.Max(1e-4f, rz));
                    if (cost < best) { best = cost; bx = x; bz = z; bp = p; }
                }
                if (bp.Y + sy / 2f > top && k > 0) continue;   // the tray is full: the rest would lie over its rim
                L.Add(new SettledCopy { X = bx, Y = bp.Y, Z = bz, Yaw = yaw, LeanX = bp.LeanX, LeanZ = bp.LeanZ });
                Stamp(h, bx, bz, bp, sx, sy, sz, yaw, w, d);
            }
            return L;
        }

        struct Pose { public float Y, LeanX, LeanZ, Gx, Gz; }   // Gx, Gz: the slope along the piece's own x and z

        // Half the piece's thickness at (u, v) of its half sizes: full in the middle, Bulge at the rim, nothing outside.
        static float Half(float u, float v, float sy) { float r = (float)Math.Sqrt(u * u + v * v); return r > 1f ? -1f : sy / 2f * (1f - (1f - Bulge) * r * r); }

        static float At(float[] h, float x, float z, float w, float d)
        {
            int i = Math.Max(0, Math.Min(Grid - 1, (int)((x + w / 2f) / w * Grid))), j = Math.Max(0, Math.Min(Grid - 1, (int)((z + d / 2f) / d * Grid)));
            return h[j * Grid + i];
        }

        // How the piece lies at (x, z): leaning with the ground's slope under it, as low as it goes without going through anything.
        static Pose Rests(float[] h, float x, float z, float sx, float sy, float sz, float yaw, float w, float d)
        {
            double r = yaw * Math.PI / 180.0; float c = (float)Math.Cos(r), s = (float)Math.Sin(r);
            (float px, float pz) To(float lx, float lz) => (x + c * lx + s * lz, z - s * lx + c * lz);   // Unity's turn about up
            float G(float lx, float lz) { var q = To(lx, lz); return At(h, q.px, q.pz, w, d); }
            float gx = (G(sx * 0.35f, 0f) - G(-sx * 0.35f, 0f)) / (sx * 0.7f), gz = (G(0f, sz * 0.35f) - G(0f, -sz * 0.35f)) / (sz * 0.7f);
            float lim = (float)Math.Tan(MaxLean * Math.PI / 180.0); gx = Math.Max(-lim, Math.Min(lim, gx)); gz = Math.Max(-lim, Math.Min(lim, gz));
            float y = float.MinValue;
            for (int i = -3; i <= 3; i++) for (int j = -3; j <= 3; j++)
            {
                float u = i / 3f, v = j / 3f, half = Half(u, v, sy); if (half < 0f) continue;
                y = Math.Max(y, G(u * sx / 2f, v * sz / 2f) + half - gx * u * sx / 2f - gz * v * sz / 2f);
            }
            return new Pose { Y = y, Gx = gx, Gz = gz, LeanZ = (float)(Math.Atan(gx) * 180.0 / Math.PI), LeanX = -(float)(Math.Atan(gz) * 180.0 / Math.PI) };
        }

        static void Stamp(float[] h, float x, float z, Pose p, float sx, float sy, float sz, float yaw, float w, float d)
        {
            double r = yaw * Math.PI / 180.0; float c = (float)Math.Cos(r), s = (float)Math.Sin(r);
            for (int j = 0; j < Grid; j++) for (int i = 0; i < Grid; i++)
            {
                float dx = (i + 0.5f) / Grid * w - w / 2f - x, dz = (j + 0.5f) / Grid * d - d / 2f - z, lx = c * dx - s * dz, lz = s * dx + c * dz;
                float half = Half(lx / (sx / 2f), lz / (sz / 2f), sy); if (half < 0f) continue;
                h[j * Grid + i] = Math.Max(h[j * Grid + i], p.Y + half + p.Gx * lx + p.Gz * lz);
            }
        }

        // The piles already worked out: the shape of the pile depends only on the count, the piece's size, the room and one of Variants seeds, so many
        // trays of like pieces share a few piles, each worked out once a session (at most CacheMax kept, then the cache starts over).
        public const int Variants = 8, CacheMax = 600;
        static readonly Dictionary<(int, int, int, int, int, int, int, int), List<SettledCopy>> cache = new Dictionary<(int, int, int, int, int, int, int, int), List<SettledCopy>>();
        public static int Worked { get; private set; }   // piles worked out so far (the rest came from the cache)
        public static List<SettledCopy> Shared(int n, float sx, float sy, float sz, float w, float d, float high, uint seed)
        {
            int Mm(float v) => (int)Math.Round(v * 1000f);
            var key = (n, Mm(sx), Mm(sy), Mm(sz), Mm(w), Mm(d), Mm(high), (int)(seed % Variants));
            if (cache.TryGetValue(key, out var hit)) return hit;
            if (cache.Count >= CacheMax) cache.Clear();
            Worked++;
            return cache[key] = Pile(n, key.Item2 / 1000f, Math.Max(1, key.Item3) / 1000f, key.Item4 / 1000f, key.Item5 / 1000f, key.Item6 / 1000f, 0f, key.Item7 / 1000f, (uint)key.Item8 * 2654435761u + 7u);
        }
    }
}
