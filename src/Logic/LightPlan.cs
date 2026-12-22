// real-r1 step 4. INTERIOR LIGHTS, as pure data (no Unity; tests/RealTests.cs). 12/20: "We should consider lighting as well";
// the interiors in the pictures are very dark. Design: a few warm client-side point lights on our own
// display objects (no ZDO, no fuel, no network object, no new prefab), no shadows, small range, each with a visible source (a lantern
// look: the vanilla Torch ITEM's meshes through ItemLook, no flame, no behaviour) hanging from a short peg under a tie beam over the
// CENTRE of an aisle (the walkway's middle, which the hooks now leave free), spread evenly along the building; where a size's ties are
// too low for head room (the shed) the lights are wall lamps inside the front wall, one either side of the door, on a short bracket.
// Switched on only while the camera is near (On/OffDistance with hysteresis, checked on the presenter's 1 Hz pass: no rebuild, nothing
// allocated per frame) and off past it; [Display] Interior lights off = none made.
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public struct LampPlace
    {
        public float Cx, Cy, Cz, Sx, Sy, Sz;   // the lantern's box (footprint space); the light sits at its centre
        public bool Wall;                      // a wall lamp (bracket from the front wall) rather than hung from a tie
    }

    public static class LightPlan
    {
        // Count per size: enough to read the aisles, few enough that the frame cost stays small (NOT MEASURED).
        // real-r3 step 4: this is now the SHED's wall-lamp count and the old zigzag (Round2For, kept for the tests' comparison); the
        // hung lanterns of the storehouse and warehouse come from the aisle-coverage rule in For (AisleCover).
        public static int Count(Size s) => s == Size.Shed ? 2 : s == Size.Storehouse ? 3 : 4;
        // real-r3 step 4 (third look; seen in a client at game noon on round 2: one warm glow low down, dark elsewhere, no lantern seen):
        // EVERY AISLE gets its own lanterns. Rule: every point on an aisle's centre line, sampled every Sample m along it at 1 m above
        // the floor, has a lantern hanging IN THAT AISLE (over the same gap between racks) within ReachTarget. Lanterns hang under the
        // ties (bottom at least 1.9 m: head height or above), chosen greedily from the tie x aisle-centre candidates (most uncovered
        // points first, ties broken toward the door then the middle), so the count follows the geometry and is pinned by tests:
        // shed 2 (wall lamps), storehouse and warehouse by the rule (RESULTS). Cost bound: MaxLamps per building, on only within
        // OnDistance, no shadows, nothing per frame; the count per size is fixed at load (ShownPart). NOT MEASURED in a game.
        public const float ReachTarget = 4.5f;   // a lantern lights its own aisle to 4.5 m (inside the 6 m range, where the falloff still reads)
        public const float Sample = 0.5f;
        public const int MaxLamps = 12;          // never more per building, whatever the geometry
        // real-r2 step 3 (second look, pictures of round 1: lit near the lanterns, dim at the rack ends and the back wall; the farthest
        // floor point of the warehouse was 6.2 m from its nearest lantern, outside a 6 m range): range 6 -> 7.5 m so every floor point
        // of every size is within one lantern's range (tests/RealTests.cs: reach), intensity 1.2 -> 1.4 for the middle of the aisles.
        // Count unchanged (2/3/4): a fifth light adds a forward pass per renderer in its sphere and risks the game's per-object
        // pixel-light limit; a longer range costs the same kind of pass only for the renderers newly inside the sphere. NOT MEASURED.
        // real-r3 step 4: with a lantern in every aisle the range comes back to 6 m (its own aisle and the rack faces either side, with
        // margin over ReachTarget) and the intensity up to 1.6 (round 2's 1.4 read as one glow; still under 2, a fireplace's order).
        public const float Range = 6f;
        public const float Intensity = 1.6f;
        public const float ColorR = 1.0f, ColorG = 0.82f, ColorB = 0.6f;   // a flame's colour
        public const float OnDistance = 20f, OffDistance = 25f;             // on when the camera comes within 20 m, off past 25 (no flicker at the edge)
        public const float LampW = 0.22f, LampH = 0.3f, PegH = 0.05f, BracketL = 0.3f, BracketT = 0.06f;

        // On/off with hysteresis: a lit set stays lit until OffDistance; an unlit one lights within OnDistance. Off whenever the switch is off.
        public static bool Lit(bool wasLit, float distance, bool switchOn)
        {
            if (!switchOn) return false;
            return wasLit ? distance <= OffDistance : distance <= OnDistance;
        }

        public static List<LampPlace> Round2For(Size s, float w, float h, float d, float topShelfLid)
        {
            var L = new List<LampPlace>();
            int n = Count(s);
            float tieY = RafterPlan.TieY(w, h, topShelfLid);
            float top = tieY - PegH, bottom = top - LampH;
            var racks = ShelfLayout.Racks(s, w, h, d);
            float hz = d / 2f;
            if (HookPlan.HeadRoom(bottom))
            {
                var zs = RafterPlan.TieZs(d);
                for (int k = 0; k < n; k++)
                {
                    // Evenly along z (door end last), each at the nearest tie; the aisle centres at that z, the middle one first, then
                    // alternating sides so the lights zigzag down the hall.
                    float zWant = -hz + (k + 0.5f) * d / n;
                    var near = new List<float>(zs);
                    near.Sort((a, b) => Math.Abs(a - zWant).CompareTo(Math.Abs(b - zWant)));
                    foreach (float z in near)
                    {
                        var aisles = AisleCentres(racks, z, w);
                        if (aisles.Count == 0) continue;
                        float x = aisles[k % aisles.Count];
                        if (InRack(racks, x, z, bottom, topShelfLid)) continue;   // a tie over the back rack: the lamp would hang into the shelves
                        L.Add(new LampPlace { Cx = x, Cy = (top + bottom) / 2f, Cz = z, Sx = LampW, Sy = LampH, Sz = LampW });
                        break;
                    }
                }
                if (L.Count > 0) return L;
            }
            // Wall lamps inside the front wall either side of the door, hung from a bracket, bottom at head clearance.
            var st = Layout.StyleOf(s);
            float cy = Layout.FloorT + HookPlan.HeadClear + LampH / 2f + 0.05f;
            float cz = hz - Layout.Inset - Layout.WallT - BracketL + LampW / 2f;
            for (int k = 0; k < n; k++)
            {
                float x = (k % 2 == 0 ? -1f : 1f) * (st.DoorW / 2f + 0.35f + 0.5f * (k / 2));
                L.Add(new LampPlace { Cx = x, Cy = cy, Cz = cz, Sx = LampW, Sy = LampH, Sz = LampW, Wall = true });
            }
            return L;
        }

        public static List<LampPlace> For(Size s, float w, float h, float d, float topShelfLid)
        {
            float tieY = RafterPlan.TieY(w, h, topShelfLid);
            float top = tieY - PegH, bottom = top - LampH;
            if (!HookPlan.HeadRoom(bottom)) return Round2For(s, w, h, d, topShelfLid);   // the shed: its two wall lamps as before
            var racks = ShelfLayout.Racks(s, w, h, d);
            var cands = new List<LampPlace>();
            var zs = RafterPlan.TieZs(d);
            for (int t = zs.Count - 1; t >= 0; t--)
                foreach (float x in AisleCentres(racks, zs[t], w))
                    if (!InRack(racks, x, zs[t], bottom, topShelfLid)) cands.Add(new LampPlace { Cx = x, Cy = (top + bottom) / 2f, Cz = zs[t], Sx = LampW, Sy = LampH, Sz = LampW });
            var pts = AislePoints(racks, w, d);
            var covered = new bool[pts.Count];
            var L = new List<LampPlace>();
            while (L.Count < MaxLamps)
            {
                int best = -1, bestN = 0;
                for (int c = 0; c < cands.Count; c++)
                {
                    int n = 0;
                    for (int i = 0; i < pts.Count; i++) if (!covered[i] && Covers(cands[c], pts[i], racks, w)) n++;
                    if (n > bestN) { bestN = n; best = c; }
                }
                if (best < 0) break;
                L.Add(cands[best]);
                for (int i = 0; i < pts.Count; i++) if (Covers(cands[best], pts[i], racks, w)) covered[i] = true;
                cands.RemoveAt(best);
            }
            // Never fewer than round 2's count (never darker): add the candidates farthest from every lantern already hung.
            while (L.Count < Count(s) && cands.Count > 0)
            {
                int far = 0; float farD = -1f;
                for (int c = 0; c < cands.Count; c++)
                {
                    float m = float.MaxValue;
                    foreach (var l in L) m = Math.Min(m, (cands[c].Cx - l.Cx) * (cands[c].Cx - l.Cx) + (cands[c].Cz - l.Cz) * (cands[c].Cz - l.Cz));
                    if (m > farD + 1e-4f) { farD = m; far = c; }
                }
                L.Add(cands[far]); cands.RemoveAt(far);
            }
            return L;
        }

        // The aisle centre-line points (x, z) at 1 m: every Sample m along z inside the room, at each aisle centre there.
        public static List<(float x, float z)> AislePoints(List<Rack> racks, float w, float d)
        {
            var P = new List<(float, float)>();
            float hz = d / 2f - Layout.ColT;
            for (float z = -hz + Sample / 2f; z < hz; z += Sample)
                foreach (float x in AisleCentres(racks, z, w)) P.Add((x, z));
            return P;
        }

        // A lantern lights a point of an aisle when it hangs over the SAME gap between racks (at the point's z) and is within ReachTarget
        // (3D, the point 1 m above the floor top).
        public static bool Covers(LampPlace l, (float x, float z) p, List<Rack> racks, float w)
        {
            var (g0, g1) = Gap(racks, p.x, p.z, w);
            if (l.Cx < g0 - 1e-4f || l.Cx > g1 + 1e-4f) return false;
            if (Blocked(racks, l.Cx, l.Cz, p.z)) return false;
            float dx = l.Cx - p.x, dy = l.Cy - (Layout.FloorT + 1f), dz = l.Cz - p.z;
            return dx * dx + dy * dy + dz * dz <= ReachTarget * ReachTarget + 1e-4f;
        }

        // The gap (x0, x1) between the racks running along z (or the walls) that holds x at z.
        public static (float x0, float x1) Gap(List<Rack> racks, float x, float z, float w)
        {
            float wall = w / 2f - Layout.ColT, left = -wall, right = wall;
            foreach (var r in racks)
            {
                if (!r.AlongZ || z < r.Z0 || z > r.Z1) continue;
                if (r.X1 <= x + 1e-4f) left = Math.Max(left, r.X1);
                if (r.X0 >= x - 1e-4f) right = Math.Min(right, r.X0);
            }
            return (left, right);
        }

        // Whether a rack running along z stands at x between z0 and z1 (the lantern and the point are in one gap only if none does).
        static bool Blocked(List<Rack> racks, float x, float z0, float z1)
        {
            float a = Math.Min(z0, z1), b = Math.Max(z0, z1);
            foreach (var r in racks) if (r.AlongZ && x > r.X0 + 1e-4f && x < r.X1 - 1e-4f && r.Z1 > a && r.Z0 < b) return true;
            return false;
        }

        static bool InRack(List<Rack> racks, float x, float z, float bottom, float lid)
        {
            if (bottom >= lid) return false;
            float hw = LampW / 2f;
            foreach (var r in racks) if (x + hw > r.X0 && x - hw < r.X1 && z + hw > r.Z0 && z - hw < r.Z1) return true;
            return false;
        }

        // The centres of the aisles at z: the gaps of at least MinAisle between the racks that run along z (and the side walls),
        // ordered by distance from x = 0 (the middle aisle first), ties +x first.
        public static List<float> AisleCentres(List<Rack> racks, float z, float w)
        {
            float wall = w / 2f - Layout.ColT;
            var edges = new List<(float x0, float x1)>();
            foreach (var r in racks) if (r.AlongZ && z >= r.Z0 && z <= r.Z1) edges.Add((r.X0, r.X1));
            edges.Sort((a, b) => a.x0.CompareTo(b.x0));
            var L = new List<float>();
            float left = -wall;
            foreach (var e in edges)
            {
                if (e.x0 - left >= ShelfLayout.MinAisle - 1e-4f) L.Add((left + e.x0) / 2f);
                left = Math.Max(left, e.x1);
            }
            if (wall - left >= ShelfLayout.MinAisle - 1e-4f) L.Add((left + wall) / 2f);
            L.Sort((a, b) => { float da = Math.Abs(a), db = Math.Abs(b); return Math.Abs(da - db) > 1e-4f ? da.CompareTo(db) : b.CompareTo(a); });
            return L;
        }

        // The peg (hung) or bracket (wall) the lantern hangs from: the style's beam, no collider.
        public static PartBox Peg(LampPlace p, Style st)
            => p.Wall
                ? new PartBox { Name = st.Beam, Fit = Fit.Beam, Cx = p.Cx, Cy = p.Cy + p.Sy / 2f + BracketT / 2f, Cz = p.Cz + BracketL / 2f - LampW / 2f, Sx = BracketT, Sy = BracketT, Sz = BracketL }
                : new PartBox { Name = st.Beam, Fit = Fit.Post, Cx = p.Cx, Cy = p.Cy + p.Sy / 2f + PegH / 2f, Cz = p.Cz, Sx = HookPlan.PegT, Sy = PegH, Sz = HookPlan.PegT };
    }
}
