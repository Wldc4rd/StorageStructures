// wow-r1 step 5. Produce and seeds hung from HOOKS under the tie beams (RafterPlan.Ties), as pure data (no Unity; tests/ExtrasTests.cs).
// Chosen from the live stock: the big storehouse holds about 60,000 units of barley, carrots, flax, turnips, onions and their seeds
// (STOCK.md), far more than hides (80 units) or bars. A hook is a HookW square, HookH tall place hanging from a tie's underside
// (a short peg of the style's beam between), in a row along the tie from the centre outward, HookW + HookGap apart, only where the
// place is clear of every inside rack (expanded by RackClear), outside the entry (ShelfLayout.EntryDepth from the door) and with its
// bottom at least HeadClear above the floor (so nothing hangs in a player's face: the shed gets none and keeps its baskets). The
// planner gives one hook per kind of the produce and seeds sections, most plentiful first; a kind with no hook keeps its basket.
// real-r1 step 2 ("one giant raspberry hanging from the ceiling is weird"; hooks were seen over the walkway at head
// height): a hook now hangs a BUNCH of several copies (BunchArrange) of a Bunch-class kind only (StoreKinds: onions, carrots,
// turnips, flax, barley, herbs; never berries, mushrooms, eggs or seeds, which go in crates); HeadClear is 1.9 m above the floor top
// (the peg shorter, the bunch box 0.35 m, so the storehouse keeps its hooks at 1.92 m); and no hook hangs within AisleCentreClear of
// the centre line of the aisle it is over (the walkway's middle stays free; bunches hang at the sides, by the racks).
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public struct Hook
    {
        public float Cx, Cy, Cz, Sx, Sy, Sz;   // the hung item's box (footprint space); the peg sits above it under the tie
        public int Tie;                        // which tie (RafterPlan.TieZs index)
    }

    public static class HookPlan
    {
        public const float HookW = 0.35f, HookH = 0.35f, HookGap = 0.1f, PegH = 0.08f, PegT = 0.06f, RackClear = 0.1f, HeadClear = 1.9f;
        public const float AisleCentreClear = 0.25f;   // real-r1: no hook within this of an aisle's centre line
        public static readonly string[] Sections = { "produce", "seeds" };

        public static List<Hook> Hooks(Size s, float w, float h, float d, float topShelfLid)
        {
            var L = new List<Hook>();
            float tieY = RafterPlan.TieY(w, h, topShelfLid);              // the ties' underside
            float top = tieY - PegH, bottom = top - HookH;
            if (!HeadRoom(bottom)) return L;
            var racks = ShelfLayout.Racks(s, w, h, d);
            float zEntry = d / 2f - Layout.ColT - ShelfLayout.EntryDepth;
            float half = RafterPlan.HalfAt(w, h, tieY) - HookW / 2f;
            var zs = RafterPlan.TieZs(d);
            int n = (int)Math.Floor((2f * half + HookGap) / (HookW + HookGap) + 1e-4f);
            var order = new List<int>();
            for (int i = 0; i < n; i++) order.Add(i);
            order.Sort((a, b) => { float da = Math.Abs(a - (n - 1) / 2f), db = Math.Abs(b - (n - 1) / 2f); return da != db ? da.CompareTo(db) : b.CompareTo(a); });
            // Ties nearest the door first (the strings greet a player coming in), then the centre of each tie outward.
            for (int t = zs.Count - 1; t >= 0; t--)
            {
                float z = zs[t];
                if (z + HookW / 2f > zEntry) continue;
                foreach (int i in order)
                {
                    float x = (i - (n - 1) / 2f) * (HookW + HookGap);
                    if (Blocked(racks, x, z)) continue;
                    if (OverAisleCentre(racks, x, z, w)) continue;
                    L.Add(new Hook { Cx = x, Cy = (top + bottom) / 2f, Cz = z, Sx = HookW, Sy = HookH, Sz = HookW, Tie = t });
                }
            }
            return L;
        }

        // A hook's bottom must be at least HeadClear above the floor top (a 1.8 m player walks under it).
        public static bool HeadRoom(float bottom) => bottom >= Layout.FloorT + HeadClear - 1e-4f;

        // real-r1: the aisle a point (x, z) is over runs between the nearest rack face (or wall) on each side in x; the hook is refused
        // within AisleCentreClear of that aisle's centre. Back-wall racks (across the width) and racks not overlapping z are ignored.
        public static bool OverAisleCentre(List<Rack> racks, float x, float z, float w)
        {
            float wall = w / 2f - Layout.ColT;
            float left = -wall, right = wall;
            foreach (var r in racks)
            {
                if (!r.AlongZ || z < r.Z0 || z > r.Z1) continue;
                if (r.X1 <= x + 1e-4f) left = Math.Max(left, r.X1);
                if (r.X0 >= x - 1e-4f) right = Math.Min(right, r.X0);
            }
            return Math.Abs(x - (left + right) / 2f) < AisleCentreClear - 1e-4f;
        }

        static bool Blocked(List<Rack> racks, float x, float z)
        {
            float hw = HookW / 2f + RackClear;
            foreach (var r in racks)
                if (x + hw > r.X0 && x - hw < r.X1 && z + hw > r.Z0 && z - hw < r.Z1) return true;
            return false;
        }

        // The peg between the tie's underside and the item: the style's beam, upright, PegT square, PegH tall.
        public static PartBox Peg(Hook k, Style st)
            => new PartBox { Name = st.Beam, Fit = Fit.Post, Cx = k.Cx, Cy = k.Cy + k.Sy / 2f + PegH / 2f, Cz = k.Cz, Sx = PegT, Sy = PegH, Sz = PegT };
    }
}
