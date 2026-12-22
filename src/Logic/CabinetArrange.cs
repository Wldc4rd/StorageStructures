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
    public struct CopyBox { public float Cx, Cy, Cz, Sx, Sy, Sz; public float Yaw; public float Tilt; }   // Tilt: a turn in the picture's own plane (a pinned tag hangs a little askew)   // Yaw: real-r1, a per-copy turn added to the slot's facing (a heap is not a parade)

    public static class CabinetArrange
    {
        public const string Lie = "lie", Heap = "heap", Rows = "rows", Hang = "hang", Rack = "rack";
        // real-r1 step 2: an open produce crate: copies heaped INSIDE the crate's sides (the box is the crate's inner room above its
        // bottom board): up to four on the floor two by two, then up to four more on them on the same grid, each turned a little
        // differently (CrateYaws) so the heap reads as loose produce, never as one scaled-up fruit (the natural-size rule caps each).
        public const string Crate = "crate";
        // The scroll rack's pigeonholes: rolls drawn as furniture parts (ScrollRack.RollParts), never item copies; Boxes gives none.
        public const string Scroll = "scroll";
        // ARMOUR PEGS at the front: the pole sits PegIn from the rack's front edge (not mid-depth behind the post line), and the pieces
        // hang from it in the front of the cell, so the aisle lanterns light their faces. The hang boxes of Boxes(Hang), moved toward the
        // room and PegDepth deep, still inside the cell.
        public const float PegIn = 0.16f, PegDepth = 0.24f;
        public static List<CopyBox> FrontHang(int n, float sx, float sy, float sz, float faceYaw)
        {
            bool ax = RunAlongX(faceYaw);
            double r = faceYaw * Math.PI / 180.0;
            float f = ax ? (float)Math.Round(Math.Cos(r)) : (float)Math.Round(Math.Sin(r));
            if (f == 0f) f = 1f;
            float dep = ax ? sz : sx, d = Math.Min(PegDepth, dep);
            var L = Boxes(Hang, n, ax ? sx : d / 0.8f, sy, ax ? d / 0.8f : sz, ax);
            float c = f * Math.Max(0f, Math.Min(dep / 2f - PegIn, (dep - d) / 2f));
            for (int i = 0; i < L.Count; i++) { var q = L[i]; if (ax) q.Cz += c; else q.Cx += c; L[i] = q; }
            return L;
        }

        public static readonly float[] CrateYaws = { 0f, 25f, -20f, 40f, -35f, 15f, -10f, 30f };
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
                case Crate:
                {
                    int k0 = Math.Min(4, n), k1 = n - k0;
                    int layers = k1 > 0 ? 2 : 1;
                    float h = H / layers;
                    for (int k = 0; k < k0; k++)
                        raw.Add(((k % 2 - 0.5f) * len / 2f, (k / 2 - 0.5f) * dep / 2f, h / 2f - H / 2f, len / 2f, dep / 2f, h));
                    for (int k = 0; k < k1; k++)
                        raw.Add(((k % 2 - 0.5f) * len / 2f, (k / 2 - 0.5f) * dep / 2f, 1.5f * h - H / 2f, len / 2f, dep / 2f, h));
                    break;
                }
                default: return L;
            }
            int i = 0;
            foreach (var b in raw)
            {
                float yaw = arrange == Crate ? CrateYaws[i % CrateYaws.Length] : 0f;
                i++;
                L.Add(runAlongX
                    ? new CopyBox { Cx = b.a, Cy = b.u, Cz = b.c, Sx = b.sa, Sy = b.su, Sz = b.sc, Yaw = yaw }
                    : new CopyBox { Cx = b.c, Cy = b.u, Cz = b.a, Sx = b.sc, Sy = b.su, Sz = b.sa, Yaw = yaw });
            }
            return L;
        }
    }
}
