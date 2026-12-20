// Cabinets r1 step 4. How the copies of one kind sit in ONE cabinet cell, as pure logic (no Unity), so every copy is proven inside its
// cell (tests/CabinetUnitTests.cs). Output: one sub-box per copy, centre relative to the cell's centre, sizes in footprint axes. The
// presenter builds each copy in its sub-box with ItemLook.Build, which turns and scales the look by ShownOrient.Fit to fit that box
// (a long look lies along the run), standing on the sub-box's floor.
// Arrangements, in (along the run, across the run, up) terms:
// - Lie  (metal rack, timber crib): copies lying along the run, side by side across the depth (two across), in layers.
// - Heap (ore and stone bin): a mound: up to four on the floor, three on them, then one, each layer centred.
// - Rows (mead rack, larder): standing in rows, up to four along the run, then a second row behind.
// - Hang (hide rack): side by side along the run, each the full height (hung from the rail above).
// - Rack (weapon rack, weapon racks r1): hung one above another, lying along the run: n tiers from the cell's floor up, each the
//   cell's full length and the middle half of its depth (the back quarter holds the back board, the rails and the posts), 1/n of its
//   height. The idea of a horizontal wall mount is the game's item stand's; nothing of it is used.
// - anything else (null): not a cabinet; the presenter's own grid is used.
// n is clamped to 1..8 (the presenter's per-cell bound); n copies in -> n sub-boxes out.
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public struct CopyBox { public float Cx, Cy, Cz, Sx, Sy, Sz; }

    public static class CabinetArrange
    {
        public const string Lie = "lie", Heap = "heap", Rows = "rows", Hang = "hang", Rack = "rack";
        public const int MaxCopies = 8;

        // Whether a cell on a slot facing `faceYaw` runs along footprint x (0/180: back racks) or z (+-90: side racks, islands, lean-tos).
        public static bool RunAlongX(float faceYaw) => Math.Abs(Math.IEEERemainder(faceYaw, 180.0)) < 45.0;

        public static List<CopyBox> Boxes(string arrange, int n, float sx, float sy, float sz, bool runAlongX)
        {
            var L = new List<CopyBox>();
            if (arrange == null || sx <= 0f || sy <= 0f || sz <= 0f) return L;
            n = Math.Max(1, Math.Min(MaxCopies, n));
            float len = runAlongX ? sx : sz, dep = runAlongX ? sz : sx, H = sy;
            // (along, across, up) centres and sizes, then mapped to footprint axes.
            var raw = new List<(float a, float c, float u, float sa, float sc, float su)>();
            switch (arrange)
            {
                case Lie:
                {
                    int cols = n == 1 ? 1 : 2, layers = (n + cols - 1) / cols;
                    for (int k = 0; k < n; k++)
                    {
                        int c = k % cols, l = k / cols;
                        raw.Add((0f, (c + 0.5f) * dep / cols - dep / 2f, (l + 0.5f) * H / layers - H / 2f, len, dep / cols, H / layers));
                    }
                    break;
                }
                case Heap:
                {
                    int k0 = Math.Min(4, n), k1 = Math.Min(3, n - k0), k2 = n - k0 - k1;
                    int[] per = { k0, k1, k2 };
                    int layers = k2 > 0 ? 3 : k1 > 0 ? 2 : 1;
                    float w = len / k0, h = H / layers;
                    for (int l = 0; l < layers; l++)
                        for (int j = 0; j < per[l]; j++)
                            raw.Add(((j - (per[l] - 1) / 2f) * w, 0f, (l + 0.5f) * h - H / 2f, w, dep, h));
                    break;
                }
                case Rows:
                {
                    int cols = Math.Min(4, n), rows = (n + cols - 1) / cols;
                    for (int k = 0; k < n; k++)
                    {
                        int c = k % cols, r = k / cols;
                        raw.Add(((c + 0.5f) * len / cols - len / 2f, (r + 0.5f) * dep / rows - dep / 2f, 0f, len / cols, dep / rows, H));
                    }
                    break;
                }
                case Hang:
                {
                    for (int k = 0; k < n; k++)
                        raw.Add(((k + 0.5f) * len / n - len / 2f, 0f, 0f, len / n, dep * 0.8f, H));
                    break;
                }
                case Rack:
                {
                    for (int k = 0; k < n; k++)
                        raw.Add((0f, 0f, (k + 0.5f) * H / n - H / 2f, len, dep / 2f, H / n));
                    break;
                }
                default: return L;
            }
            foreach (var b in raw)
                L.Add(runAlongX
                    ? new CopyBox { Cx = b.a, Cy = b.u, Cz = b.c, Sx = b.sa, Sy = b.su, Sz = b.sc }
                    : new CopyBox { Cx = b.c, Cy = b.u, Cz = b.a, Sx = b.sc, Sy = b.su, Sz = b.sa });
            return L;
        }
    }
}
