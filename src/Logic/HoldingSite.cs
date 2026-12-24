// THE HOLDING PLACE, where it stands: pure logic (no Unity; tests/R14Tests.cs). Goods that came in since the last re-sort may wait on a table, in a heap on
// the floor or in an open crate instead of on the plain shelves (the server's "Unsorted goods"). The place is SEARCHED on the free floor of the building:
// the larger sizes first, then the one nearest the middle. It counts only when a player can still walk from the door to every rack: a flood over a 0.1 m grid
// with a body 0.7 m wide, past the racks (with what may stand out of them) and past the place, comes within reach of every metre of every inside rack. No
// place found = no site, and the goods wait on the plain shelves. Nothing here has a collider: the rule keeps the way open to the eye.
using System;
using System.Collections.Generic;
using System.Linq;

namespace StorageStructures.Logic
{
    public enum UnsortedMode { Shelves, Table, FloorPile, OpenCrate }

    public sealed class HoldingSite
    {
        public UnsortedMode Mode;
        public float Cx, Cz, Len, Wid, Over;   // the middle; the surface along its length and across; how far a long thing may lie past each end
        public bool AlongZ;                    // its length runs along z
        public const float TableH = 0.78f, TopT = 0.06f, RimH = 0.40f, RimT = 0.04f, EdgeIn = 0.02f;   // EdgeIn: how far inside the table's edge everything stays
        // The height the goods lie at, and how high the heap may go over it.
        public float Top => Layout.FloorT + (Mode == UnsortedMode.Table ? TableH : Mode == UnsortedMode.OpenCrate ? RimT : 0f);
        public float High => Mode == UnsortedMode.Table ? 0.7f : 1.0f;
        // Everything the place may cover on the floor, ends included.
        public (float x0, float x1, float z0, float z1) Box
        {
            get { float a = Len / 2f + Over, c = Wid / 2f; return AlongZ ? (Cx - c, Cx + c, Cz - a, Cz + a) : (Cx - a, Cx + a, Cz - c, Cz + c); }
        }
    }

    public static class HoldingSites
    {
        public const float Body = 0.35f, Step = 0.1f, Reach = 1.3f;
        // Length, width and end room of the sizes tried, the largest first. A table has no end room: what lies on it lies inside its top (it was 1.8 m long
        // with 0.6 m of air past each end for long things; the top now takes most of that floor itself).
        static readonly (float len, float wid, float over)[] tables = { (2.6f, 0.9f, 0f), (2.2f, 0.8f, 0f), (1.8f, 0.8f, 0f), (1.4f, 0.7f, 0f), (1.1f, 0.6f, 0f), (0.9f, 0.5f, 0f) };
        static readonly (float len, float wid, float over)[] piles = { (1.8f, 1.0f, 0.3f), (1.4f, 0.8f, 0f), (1.1f, 0.6f, 0f), (0.9f, 0.5f, 0f) };
        static readonly (float len, float wid, float over)[] crates = { (1.4f, 0.9f, 0.6f), (1.2f, 0.8f, 0.3f), (1.1f, 0.7f, 0f), (0.9f, 0.5f, 0f) };

        // The racks as a walker meets them: each with what may stand out of it, as if floor stands stood all along the side walls.
        public static List<(float x0, float x1, float z0, float z1)> Obstacles(Size s, float w, float h, float d)
        {
            var L = new List<(float, float, float, float)>();
            foreach (var r in ShelfLayout.Racks(s, w, h, d))
            {
                float by = (r.Name == "left" || r.Name == "right") ? WornUnits.BigOut : WornUnits.Out;
                L.Add((r.FaceX < 0 ? r.X0 - by : r.X0, r.FaceX > 0 ? r.X1 + by : r.X1, r.FaceZ < 0 ? r.Z0 - by : r.Z0, r.FaceZ > 0 ? r.Z1 + by : r.Z1));
            }
            return L;
        }

        // The site of a mode in a building size, searched once a session (null = none).
        static readonly Dictionary<(UnsortedMode, Size), HoldingSite> cache = new Dictionary<(UnsortedMode, Size), HoldingSite>();
        public static HoldingSite For(UnsortedMode mode, Size s, float w, float h, float d)
        {
            if (mode == UnsortedMode.Shelves) return null;
            if (cache.TryGetValue((mode, s), out var t)) return t;
            return cache[(mode, s)] = Find(mode, s, w, h, d);
        }

        static HoldingSite Find(UnsortedMode mode, Size s, float w, float h, float d)
        {
            var obs = Obstacles(s, w, h, d); float hx = w / 2f - Layout.ColT, hz = d / 2f - Layout.ColT;
            float door = Layout.StyleOf(s).DoorW, entry = hz - ShelfLayout.EntryDepth, leaf = hz - door;
            bool Meet((float x0, float x1, float z0, float z1) a, float x0, float x1, float z0, float z1) => a.x0 < x1 && a.x1 > x0 && a.z0 < z1 && a.z1 > z0;
            foreach (var (len, wid, over) in mode == UnsortedMode.Table ? tables : mode == UnsortedMode.FloorPile ? piles : crates)
            {
                var at = new List<HoldingSite>();
                foreach (bool alongZ in new[] { true, false })
                    for (int i = -(int)(hx / 0.1f); i <= (int)(hx / 0.1f); i++) for (int j = -(int)(hz / 0.1f); j <= (int)(hz / 0.1f); j++)
                    {
                        var t = new HoldingSite { Mode = mode, Cx = i * 0.1f, Cz = j * 0.1f, Len = len, Wid = wid, Over = over, AlongZ = alongZ }; var b = t.Box;
                        if (b.x0 < -hx || b.x1 > hx || b.z0 < -hz || b.z1 > hz) continue;
                        // Clear of the entry, and of the door's leaf where it stands when opened inward (along z at the hinge jamb).
                        if (Meet(b, -door / 2f, door / 2f, entry, hz) || Meet(b, -door / 2f - 0.1f, -door / 2f + 0.1f, leaf, hz)) continue;
                        if (obs.Any(o => Meet(b, o.x0, o.x1, o.z0, o.z1))) continue;
                        at.Add(t);
                    }
                foreach (var t in at.OrderBy(t => t.Cx * t.Cx + t.Cz * t.Cz).ThenBy(t => t.AlongZ ? 0 : 1).ThenBy(t => -t.Cx).ThenBy(t => -t.Cz))
                    if (Unreached(s, w, h, d, obs, t.Box) == 0) return t;
            }
            return null;
        }

        // How many metres of inside rack a player who came in at the door cannot get within Reach of, with `place` on the floor (null = nothing there).
        public static int Unreached(Size s, float w, float h, float d, List<(float x0, float x1, float z0, float z1)> obs, (float x0, float x1, float z0, float z1)? place)
        {
            float hx = w / 2f - Layout.ColT, hz = d / 2f - Layout.ColT; int nx = (int)Math.Round(2f * hx / Step) + 1, nz = (int)Math.Round(2f * hz / Step) + 1;
            var free = new bool[nx * nz]; const float b = Body - 1e-3f;
            for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++)
            {
                float x = -hx + i * Step, z = -hz + j * Step; bool ok = x >= -hx + b && x <= hx - b && z >= -hz + b;
                for (int k = 0; ok && k < obs.Count; k++) if (x > obs[k].x0 - b && x < obs[k].x1 + b && z > obs[k].z0 - b && z < obs[k].z1 + b) ok = false;
                if (ok && place != null) { var p = place.Value; if (x > p.x0 - b && x < p.x1 + b && z > p.z0 - b && z < p.z1 + b) ok = false; }
                free[i * nz + j] = ok;
            }
            var seen = new bool[nx * nz]; var q = new Queue<int>(); float half = Layout.StyleOf(s).DoorW / 2f - Body;
            void Go(int n) { if (free[n] && !seen[n]) { seen[n] = true; q.Enqueue(n); } }
            for (int i = 0; i < nx; i++) if (Math.Abs(-hx + i * Step) <= half) Go(i * nz + nz - 1);
            while (q.Count > 0)
            {
                int n = q.Dequeue(), i = n / nz, j = n % nz;
                if (i > 0) Go(n - nz); if (i < nx - 1) Go(n + nz); if (j > 0) Go(n - 1); if (j < nz - 1) Go(n + 1);
            }
            int missed = 0;
            foreach (var r in ShelfLayout.Racks(s, w, h, d))
                for (int m = 0; m < r.Cols / ShelfLayout.ColsPerBay; m++)
                {
                    // The middle of the metre's front; a player stands before it, not behind.
                    float fx = r.AlongZ ? (r.FaceX > 0 ? r.X1 : r.X0) : r.X0 + m + 0.5f, fz = r.AlongZ ? r.Z1 - m - 0.5f : (r.FaceZ > 0 ? r.Z1 : r.Z0); bool got = false;
                    int i0 = Math.Max(0, (int)((fx - Reach + hx) / Step)), i1 = Math.Min(nx - 1, (int)((fx + Reach + hx) / Step) + 1), j0 = Math.Max(0, (int)((fz - Reach + hz) / Step)), j1 = Math.Min(nz - 1, (int)((fz + Reach + hz) / Step) + 1);
                    for (int i = i0; !got && i <= i1; i++) for (int j = j0; !got && j <= j1; j++)
                    {
                        if (!seen[i * nz + j]) continue;
                        float x = -hx + i * Step - fx, z = -hz + j * Step - fz;
                        got = x * x + z * z <= Reach * Reach && x * r.FaceX + z * r.FaceZ > 0f;
                    }
                    if (!got) missed++;
                }
            return missed;
        }

        // The furniture of the place in the building's frame, vanilla parts: a table on four legs with a rail; an open crate of planks; nothing under a heap but
        // the floor; and the sign's board, toward the door.
        public static List<PartBox> Parts(HoldingSite t, Style st)
        {
            var L = new List<PartBox>(); if (t == null) return L;
            void Add(string n, Fit fit, float a, float c, float y, float sa, float sc, float sy)
                => L.Add(t.AlongZ ? new PartBox { Name = n, Fit = fit, Cx = t.Cx + c, Cz = t.Cz + a, Cy = y, Sx = sc, Sz = sa, Sy = sy } : new PartBox { Name = n, Fit = fit, Cx = t.Cx + a, Cz = t.Cz + c, Cy = y, Sx = sa, Sz = sc, Sy = sy });
            float f = Layout.FloorT, ha = t.Len / 2f, hc = t.Wid / 2f;
            if (t.Mode == UnsortedMode.Table)
            {
                float leg = 0.10f, lh = HoldingSite.TableH - HoldingSite.TopT;
                Add(StoreUnits.Plank, Fit.Panel, 0f, 0f, t.Top - HoldingSite.TopT / 2f, t.Len, t.Wid, HoldingSite.TopT);
                foreach (float a in new[] { -1f, 1f }) foreach (float c in new[] { -1f, 1f }) Add(StoreUnits.Log, Fit.Post, a * (ha - leg), c * (hc - leg), f + lh / 2f, leg, leg, lh);
                Add(st.Beam, Fit.Beam, 0f, 0f, f + 0.18f, t.Len - 2f * leg, 0.08f, 0.08f);
            }
            if (t.Mode == UnsortedMode.OpenCrate)
            {
                float rt = HoldingSite.RimT, rh = HoldingSite.RimH;
                Add(StoreUnits.Plank, Fit.Panel, 0f, 0f, f + rt / 2f, t.Len, t.Wid, rt);
                foreach (float a in new[] { -1f, 1f }) Add(StoreUnits.Plank, Fit.Panel, a * (ha - rt / 2f), 0f, f + rh / 2f, rt, t.Wid, rh);
                foreach (float c in new[] { -1f, 1f }) Add(StoreUnits.Plank, Fit.Panel, 0f, c * (hc - rt / 2f), f + rh / 2f, t.Len - 2f * rt, rt, rh);
            }
            var s = Sign(t);
            L.Add(new PartBox { Name = StoreUnits.Plank, Fit = Fit.Panel, Cx = s.Cx, Cy = s.Cy, Cz = s.Cz - 0.012f, Sx = s.Sx, Sy = s.Sy, Sz = 0.02f });
            if (t.Mode == UnsortedMode.FloorPile) L.Add(new PartBox { Name = StoreUnits.Log, Fit = Fit.Post, Cx = s.Cx, Cy = f + (s.Cy - f) / 2f, Cz = s.Cz - 0.04f, Sx = 0.04f, Sz = 0.03f, Sy = s.Cy - f });
            return L;
        }
        // The sign's face (its text), turned to the door: on the edge of the table or the crate, or on a short stake by the heap.
        public static CopyBox Sign(HoldingSite t)
        {
            float half = (t.AlongZ ? t.Len : t.Wid) / 2f, w = Math.Min(0.5f, (t.AlongZ ? t.Wid : t.Len) * 0.8f), h = 0.16f;
            float y = t.Mode == UnsortedMode.Table ? t.Top - HoldingSite.TopT - h / 2f : Layout.FloorT + (t.Mode == UnsortedMode.OpenCrate ? HoldingSite.RimH - h / 2f - 0.04f : 0.36f);
            return new CopyBox { Cx = t.Cx, Cy = y, Cz = t.Cz + half + 0.024f, Sx = w, Sy = h, Sz = 0.02f, Yaw = 180f };
        }
    }
}
