// GOODS ON A STAND, as pure logic (no Unity; tests/R26Tests.cs). A stand is a cut log: a tub, a crock, a keg, a barrel, an arrow stump. It is SOLID: nothing lies in it.
// THE FAULTS (read in the code, seen in the look of 0.9.29):
// - Ammunition: every kind in an arrow stump was hung by its TOP at the height an arrow's top has. An arrow is long enough to reach down into the stump; a cannonball is not, and
//   hung a hand's breadth or more over it.
// - Mushrooms, berries, flour: the places on a tub were made for four in a square, taken back row first, so one or two stood at the back rim; and because their boxes overlapped by
//   a sixth the second was set down ON the first (Rest), beside it, in the air.
// THE RULE: every thing on a stand rests on its top, side by side about its middle, none over the rim, none on another. As many as find room there (one always does). Only a LONG
// thing (an arrow, a bolt) is stuck into it, its foot at least Stuck under the top.
// Round 27: the top is smaller than the log's box and a low cone (On, Fall), and the log's material lets the building shader move its surface (the presenter draws it with that at 0).
// A model's box can be larger than the model (a part that lies askew in its own box): where the model's own points may be read, its lowest point and its middle are what counts (Off).
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    // A stand in a cell: its middle along the run and across it, how wide its top is, how high it stands over the cell's floor.
    public struct StandAt { public float A, C, D, H; }

    public static class StandTop
    {
        public const float Sunk = 0.004f, Stuck = 0.03f, Long = 2.5f, Tolerance = 0.005f;   // Sunk: a log's face is not quite even

        // Long enough to be stuck upright into a stump: its longest side against the next one.
        public static bool IsLong(float bx, float by, float bz)
        {
            float a = Math.Max(bx, Math.Max(by, bz)), c = Math.Min(bx, Math.Min(by, bz)), b = bx + by + bz - a - c;
            return a >= Long * Math.Max(1e-6f, b);
        }

        // THE LOG'S OWN TOP, read from the game's model of it (wood_pole_log). The box it is fitted by is that of its BELLY: the top is smaller, eight-sided, its flats TopIn of the box's half width
        // from the middle, its corners TopOut; and it is a low cone: at the rim lower than in the middle by Cone of the log's height. Round 26 took the top for as wide as the box and flat.
        public const float TopIn = 0.72f, TopOut = 0.829f, Cone = 0.037f;
        // Where up to `n` copies stand on a stand, from its middle: each takes up a round of `radius`, all of it on the top, none on another. As many as find room; one always does, in the middle.
        public static List<(float a, float c)> On(int n, float radius, StandAt st, uint seed)
        {
            var L = new List<(float, float)>(); if (n <= 0) return L;
            float room = TopIn * st.D / 2f, r = Math.Max(1e-4f, radius), need; int m = Math.Min(n, 7);
            // In a ring about the middle (from five on one more in it): the ring's own radius, in radii of a copy.
            float Ring(int k) => k == 1 ? 0f : k >= 5 ? 2f : 1f / (float)Math.Sin(Math.PI / k);
            while (m > 1 && (Ring(m) + 1f) * r > room * 1.0001f) m--;
            need = (Ring(m) + 1f) * r; int ring = m >= 5 ? m - 1 : m; if (m >= 5) L.Add((0f, 0f));
            double turn = Math.PI * ScrollRack.Jit(seed, 31), off = Math.PI * ScrollRack.Jit(seed, 32); float free = 0.5f * Math.Max(0f, room - need) * Math.Abs(ScrollRack.Jit(seed, 33));
            for (int i = 0; i < ring; i++) { double t = turn + i * 2.0 * Math.PI / (m >= 5 ? 6 : ring); L.Add((Ring(m) * r * (float)Math.Cos(t), Ring(m) * r * (float)Math.Sin(t))); }
            for (int i = 0; i < L.Count; i++) L[i] = (L[i].Item1 + free * (float)Math.Cos(off), L[i].Item2 + free * (float)Math.Sin(off));
            return L;
        }
        // How much lower than its middle the top is at a place on it.
        public static float Fall(StandAt st, float a, float c) => Cone * st.H * Math.Min(1f, (float)Math.Sqrt(a * a + c * c) / (TopOut * st.D / 2f));

        // How far a copy has to be moved so that the model's OWN lowest point and middle are where its box's are: `lo`, `hi` = the box it is drawn by, `rlo`, `rhi` = the box round its own
        // points (null = not known: no move), turned `yaw` about up and drawn at `scale`.
        public static (float x, float y, float z) Off(float[] lo, float[] hi, float[] rlo, float[] rhi, float yaw, float scale)
        {
            if (rlo == null || rhi == null) return (0f, 0f, 0f);
            float dx = ((lo[0] + hi[0]) - (rlo[0] + rhi[0])) / 2f, dz = ((lo[2] + hi[2]) - (rlo[2] + rhi[2])) / 2f, dy = lo[1] - rlo[1];
            double r = yaw * Math.PI / 180.0; float c = (float)Math.Cos(r), s = (float)Math.Sin(r);
            return ((c * dx + s * dz) * scale, dy * scale, (-s * dx + c * dz) * scale);
        }

        // SET DOWN LEVEL. A hat's model lies in its file as it sat on a head or as its maker left it: set on a board so, it touched with one edge, its crown in the air. A thing that is let go tips
        // until its middle is as low as it gets; that is worked out here once a kind, from the model's own points: from the pose it has, in ever smaller steps, never further than MostTip.
        // Returns the turn (3 x 3, rows); null = it lies already, or there are too few points to tell.
        public const float MostTip = 60f, LeastTip = 2f;
        public static float[] Level(IReadOnlyList<float> p)
        {
            int n = p == null ? 0 : p.Count / 3; if (n < 12) return null; int step = Math.Max(1, n / 400);
            double mx = 0, my = 0, mz = 0; int m = 0; for (int i = 0; i < n; i += step) { mx += p[3 * i]; my += p[3 * i + 1]; mz += p[3 * i + 2]; m++; } mx /= m; my /= m; mz /= m;
            // How high the middle is over the lowest point when `up` (x, y, z) points up.
            double High(double x, double y, double z) { double lo = double.MaxValue; for (int i = 0; i < n; i += step) lo = Math.Min(lo, x * (p[3 * i] - mx) + y * (p[3 * i + 1] - my) + z * (p[3 * i + 2] - mz)); return -lo; }
            double a = 0, b = 0;   // the lean along x and along z, degrees
            (double x, double y, double z) Up(double q, double r) { double t = Math.Sqrt(q * q + r * r), s = t < 1e-9 ? 0 : Math.Sin(t * Math.PI / 180) / t; return (q * s, Math.Cos(t * Math.PI / 180), r * s); }
            double At(double q, double r) { var u = Up(q, r); return High(u.x, u.y, u.z); }
            double best = At(0, 0);
            foreach (double d in new[] { 4.0, 1.0, 0.25 })
                for (int k = 0; k < 200; k++)
                {
                    double q0 = a, r0 = b, h0 = best;
                    for (int s = 0; s < 8; s++) { double q = a + d * Math.Cos(s * Math.PI / 4), r = b + d * Math.Sin(s * Math.PI / 4); if (q * q + r * r > MostTip * MostTip) continue; double h = At(q, r); if (h < h0 - 1e-7) { h0 = h; q0 = q; r0 = r; } }
                    if (h0 >= best - 1e-7) break; a = q0; b = r0; best = h0;
                }
            double tip = Math.Sqrt(a * a + b * b); if (tip < LeastTip) return null;
            // The turn that brings that `up` onto +y, by the shortest way.
            var w = Up(a, b); double c = w.y, ax = -w.z, az = w.x, l = Math.Sqrt(ax * ax + az * az), si = l; ax /= l; az /= l; double v = 1 - c;
            return new[] { (float)(c + ax * ax * v), (float)(-az * si), (float)(ax * az * v), (float)(az * si), (float)c, (float)(-ax * si), (float)(ax * az * v), (float)(ax * si), (float)(c + az * az * v) };
        }

        // How far a long thing hung by its top (at `top`, `high` long) goes down so that its foot is Stuck under the stump's top; 0 = it reaches down already.
        public static float Lower(float top, float high, float stumpTop) => Math.Min(0f, stumpTop - Stuck - (top - high));
    }
}
