// GOODS REST ON SOMETHING, as pure logic (no Unity; tests/R13Tests.cs). The arrangements give each copy a BOX; the copy is fitted into it and is
// usually smaller (a bar 0.07 m high in a 0.20 m layer), so upper layers spaced by box heights stood in the air. One rule for every arrangement whose
// goods stand: after the final turn and scale, a copy's lowest point is on the highest thing under it: the surface the arrangement
// stands on (the board, the drawer's bottom, a vessel's mouth), or the top of a copy already set down that it overlaps. Copies are set down from the
// lowest box up, so the order of the list does not matter.
using System;
using System.Collections.Generic;
using System.Linq;

namespace StorageStructures.Logic
{
    // One copy as it is DRAWN: its box's centre in the cell, and the size of the turned, scaled model (across x, up, across z).
    public struct RestItem { public float Cx, Cz, Bottom, Sx, Sy, Sz; }

    public static class Rest
    {
        // Two copies count as over each other when their footprints overlap by more than this part of the smaller one on both axes (a corner
        // that only grazes a neighbour does not carry it).
        public const float Graze = 0.15f;

        // The upright size of a drawn copy (dx, dy, dz) after a tip of `tilt` degrees about the run's axis (along x, or along z).
        public static (float x, float y, float z) Tipped(float dx, float dy, float dz, float tilt, bool runAlongX)
        {
            double r = Math.Abs(tilt) * Math.PI / 180.0; float c = (float)Math.Cos(r), s = (float)Math.Sin(r);
            return runAlongX ? (dx, dy * c + dz * s, dz * c + dy * s) : (dx * c + dy * s, dy * c + dx * s, dz);
        }

        static bool Over(RestItem a, RestItem b)
        {
            float ox = Math.Min(a.Cx + a.Sx / 2f, b.Cx + b.Sx / 2f) - Math.Max(a.Cx - a.Sx / 2f, b.Cx - b.Sx / 2f);
            float oz = Math.Min(a.Cz + a.Sz / 2f, b.Cz + b.Sz / 2f) - Math.Max(a.Cz - a.Sz / 2f, b.Cz - b.Sz / 2f);
            return ox > Graze * Math.Min(a.Sx, b.Sx) && oz > Graze * Math.Min(a.Sz, b.Sz);
        }

        // The height of each copy's lowest point, in the order given. `surface` = what the lowest copies stand on.
        public static float[] Down(IReadOnlyList<RestItem> items, float surface)
        {
            var y = new float[items.Count];
            var order = Enumerable.Range(0, items.Count).OrderBy(i => items[i].Bottom).ThenBy(i => i).ToList();
            for (int k = 0; k < order.Count; k++)
            {
                int i = order[k]; float on = surface;
                for (int j = 0; j < k; j++) if (Over(items[i], items[order[j]])) on = Math.Max(on, y[order[j]] + items[order[j]].Sy);
                y[i] = on;
            }
            return y;
        }
    }
}
