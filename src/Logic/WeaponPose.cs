// WEAPONS STORED AS PEOPLE STORE THEM, as pure logic (no Unity; tests/R9Tests.cs). Until now a weapon rack cell laid every copy flat
// on a tier of the back board's rails (CabinetArrange.Rack), one above another, which reads as single weapons on the battens of a
// ladder. Now, per KIND, by its section first and then its name (StoreKinds' rule: never a list of item names, so modded kinds fall
// in), with the item's measured box deciding which axis stands up (the longest):
// - Long (spears, atgeirs, polearms, staffs, battleaxes, sledges): STANDING in the cell's corner, head up, leaning back LeanDeg against
//   the back board, several together at slightly different turns (seeded).
// - Blades (swords, axes, maces, knives, clubs): HUNG from the back board by the guard or head, blade down, the top at a peg height,
//   unevenly spaced along the cell, each a little askew (seeded).
// - Bows and crossbows: HUNG from a peg at the cell's top by the upper limb, flat to the wall, broad face to the room.
// - Shields: LEANING against the back board on the cell floor, on edge, tilted back, two or three overlapping along the run (seeded).
// Every box is inside its cell; the copies' count per cell is the plan's (unchanged); the pick box is the cell's (unchanged); the
// furniture is the rack's (unchanged). Seeded from ScrollRack.Seed / Jit: the same on every client, nothing moves on a redraw.
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public enum WeaponKind { None, Long, Blade, Bow, Shield }

    public static class WeaponPose
    {
        public const string LongSection = "long", BladeSection = "onehanded", BowSection = "bows", ShieldSection = "shields";
        public static readonly string[] LongPatterns = { "Spear*", "*Spear", "*Spear_*", "Atgeir*", "*Atgeir*", "*Polearm*", "*Halberd*", "*Pike*", "*Glaive*", "*Staff*", "Battleaxe*", "*Battleaxe*", "Sledge*", "*Sledge*", "*Scythe*", "*Trident*" };
        public static readonly string[] BladePatterns = { "Sword*", "*Sword*", "Axe*", "*Axe", "*Axe_*", "Mace*", "*Mace*", "Knife*", "*Knife*", "*Dagger*", "Club*", "*Club*", "*Hammer*", "*Cleaver*", "*Blade*" };
        public static readonly string[] BowPatterns = { "Bow*", "*Bow", "*Bow_*", "*Crossbow*" };
        public static readonly string[] ShieldPatterns = { "Shield*", "*Shield*", "*Buckler*" };

        static bool Any(string[] pats, string name) { foreach (var p in pats) if (Display.Wild.Match(p, name)) return true; return false; }

        // SECTION first (the game's item type and skill decide the section), then the name for a kind of another section (a modded
        // weapon that fell into a catch-all): long before blade (a battleaxe is long, not an axe; a sledge is not a hammer).
        public static WeaponKind Classify(string sectionId, string prefab)
        {
            if (string.IsNullOrEmpty(prefab)) return WeaponKind.None;
            if (sectionId == LongSection) return WeaponKind.Long;
            if (sectionId == BladeSection) return WeaponKind.Blade;
            if (sectionId == BowSection) return WeaponKind.Bow;
            if (sectionId == ShieldSection) return WeaponKind.Shield;
            if (!CombinedKinds.Loose(sectionId)) return WeaponKind.None;
            if (Any(ShieldPatterns, prefab)) return WeaponKind.Shield;
            if (Any(BowPatterns, prefab)) return WeaponKind.Bow;
            if (Any(LongPatterns, prefab)) return WeaponKind.Long;
            if (Any(BladePatterns, prefab)) return WeaponKind.Blade;
            return WeaponKind.None;
        }

        public const float LeanDeg = 8f, LeanJit = 3f;        // a standing weapon or shield leans back against the board
        public const float TurnJit = 10f;                      // standing weapons differ a little in turn
        public const float BladeHang = 0.92f;                  // a hung blade's top at this part of the cell's height (the peg)
        public const float BladeRoll = 6f;                     // a hung blade a little askew
        public const float BladeW = 0.16f, BowW = 0.22f;       // the width a hung blade / bow may take across the run (its box)
        public const float BackUse = 0.45f;                    // the part of the depth, from the back, the copies use (they stand or hang against the back board)
        public const float ShieldOverlap = 0.45f;              // each next shield covers this much of the one before it
        public const float ShieldMaxW = 0.40f;
        // A shield LEANS visibly: the rack gives every cell one copy (StacksPerCell 1, ModelsFull 1), so the 8-degree lean of a lone
        // shield as tall as its cell read as a shield hung flat on the board. Now its height is at most ShieldH of the cell (the board
        // shows above it), it leans back ShieldLeanDeg (+- ShieldLeanJit) with its foot forward on the cell floor and its top on the
        // board (the lean is cut where the cell's depth has no room for the reach), and when the level's other cell holds a shield too
        // both stand toward their shared border (PairIn from it), the second at a lean ShieldPairLean less than the first (two shields
        // leaning together, not a parade); a lone shield stands off-centre on a seeded side, never centred like a hung thing. The
        // rack's depth (BackUse of the cell) leaves no room for a pair to differ in depth, so they differ in lean.
        public const float ShieldLeanDeg = 24f, ShieldLeanJit = 4f, ShieldH = 0.8f, ShieldPairIn = 0.02f, ShieldPairLean = 7f, ShieldLoneOff = 0.5f;

        static (bool alongX, float f, float len, float dep) Frame(float sx, float sz, float faceYaw)
        {
            bool alongX = CabinetArrange.RunAlongX(faceYaw);
            double r = faceYaw * Math.PI / 180.0;
            float f = alongX ? (float)Math.Round(Math.Cos(r)) : (float)Math.Round(Math.Sin(r));
            if (f == 0f) f = 1f;
            return (alongX, f, alongX ? sx : sz, alongX ? sz : sx);
        }
        static CopyBox Copy(bool alongX, float a, float c, float u, float sa, float sc, float su, float yaw, float tilt)
            => alongX ? new CopyBox { Cx = a, Cy = u, Cz = c, Sx = sa, Sy = su, Sz = sc, Yaw = yaw, Tilt = tilt }
                      : new CopyBox { Cx = c, Cy = u, Cz = a, Sx = sc, Sy = su, Sz = sa, Yaw = yaw, Tilt = tilt };
        static float Clamp(float v, float room, float s) { float m = Math.Max(0f, (room - s) / 2f); return Math.Max(-m, Math.Min(m, v)); }

        // Whether the kind hangs (its top at the box's top) or stands (its foot on the box's floor).
        public static bool Hangs(WeaponKind k) => k == WeaponKind.Blade || k == WeaponKind.Bow;
        // Whether the broad face is turned to the room (bows and shields are flat things).
        public static bool Faces(WeaponKind k) => k == WeaponKind.Bow || k == WeaponKind.Shield;
        // What a box's Tilt means: a standing kind LEANS back across the run toward the board (its top moves across); a hung kind SWINGS
        // in the board's plane (its foot moves along the run). The presenter turns about the matching axis at the foot or the peg.
        public static bool SwingsAlong(WeaponKind k) => Hangs(k);

        // The copies' boxes for n (1..MaxCopies) copies of one kind in a cell (relative to the cell's centre; the cell box sx x sy x sz,
        // its floor at -sy/2, the back board behind -f on the across axis). Tilt = the lean back toward the board, degrees (0 = upright).
        public static List<CopyBox> Boxes(WeaponKind k, int n, float sx, float sy, float sz, float faceYaw, uint seed)
        {
            var L = new List<CopyBox>();
            if (k == WeaponKind.None || n <= 0 || sx <= 0f || sy <= 0f || sz <= 0f) return L;
            n = Math.Min(CabinetArrange.MaxCopies, n);
            var (ax, f, len, dep) = Frame(sx, sz, faceYaw);
            float use = dep * BackUse, cBack = -f * (dep / 2f - use / 2f);   // the centre of the back part of the cell
            float floor = -sy / 2f;
            if (k == WeaponKind.Long)
            {
                // Standing in the corner: the first at the cell's start, the next each a little further along, bunched (a few together);
                // each the cell's height less the lean's loss; leaning back LeanDeg (+- LeanJit); turned +- TurnJit.
                float w = Math.Min(len * 0.6f / Math.Max(1, n), 0.12f), d = Math.Min(use, 0.12f);
                float a0 = -(len / 2f - w / 2f - 0.02f);
                for (int i = 0; i < n; i++)
                {
                    float a = a0 + i * w * 1.1f + 0.3f * w * ScrollRack.Jit(seed, 30 + i);
                    float lean = LeanDeg + LeanJit * ScrollRack.Jit(seed, 40 + i);
                    float h = sy * (float)Math.Cos(lean * Math.PI / 180.0) - 0.01f;
                    // The foot stands forward of the board by the lean's reach, so the leaning top meets the board, not the wall beyond it.
                    float reach = h * (float)Math.Sin(lean * Math.PI / 180.0);
                    float c = -f * (dep / 2f - d / 2f - reach);
                    L.Add(Copy(ax, Clamp(a, len, w), c, floor + h / 2f, w, d, h, TurnJit * ScrollRack.Jit(seed, 50 + i), f * lean));
                }
                return L;
            }
            if (k == WeaponKind.Blade)
            {
                // Hung by the head from the back board: the top at BladeHang of the height, spread unevenly along the cell, a seeded roll.
                float w = Math.Min(BladeW, len / Math.Max(1, n) * 0.9f), h = sy * BladeHang - 0.01f, d = Math.Min(use, 0.12f);
                for (int i = 0; i < n; i++)
                {
                    float t = n == 1 ? 0f : i / (float)(n - 1) - 0.5f;
                    float a = t * (len - w) * 0.9f + 0.2f * (len - w) / Math.Max(1, n) * ScrollRack.Jit(seed, 30 + i);
                    float top = floor + sy * BladeHang - 0.01f * (0.5f + 0.5f * ScrollRack.Jit(seed, 40 + i));
                    // The askew hang (Tilt) is a turn in the board's plane: the blade's foot swings a little ALONG the board, never into it,
                    // so its reach (h sin tilt) is kept free along the run; the box lies against the board.
                    float roll = BladeRoll * ScrollRack.Jit(seed, 50 + i);
                    float reach = h * (float)Math.Abs(Math.Sin(roll * Math.PI / 180.0));
                    float c = -f * (dep / 2f - d / 2f);
                    L.Add(Copy(ax, Clamp(a, len - 2f * reach, w), c, top - h / 2f, w, d, h, 0f, roll));
                }
                return L;
            }
            if (k == WeaponKind.Bow)
            {
                // Hung from a peg at the top by the upper limb, flat to the wall, side by side along the cell.
                float w = Math.Min(BowW, len / Math.Max(1, n) * 0.9f), h = sy - 0.02f, d = Math.Min(use, 0.12f);
                for (int i = 0; i < n; i++)
                {
                    float t = n == 1 ? 0f : i / (float)(n - 1) - 0.5f;
                    float a = t * (len - w) * 0.9f + 0.15f * (len - w) / Math.Max(1, n) * ScrollRack.Jit(seed, 30 + i);
                    float top = floor + sy - 0.01f * (0.5f + 0.5f * ScrollRack.Jit(seed, 40 + i));
                    float roll = BladeRoll * 0.5f * ScrollRack.Jit(seed, 50 + i);
                    float reach = h * (float)Math.Abs(Math.Sin(roll * Math.PI / 180.0));
                    float c = -f * (dep / 2f - d / 2f);
                    L.Add(Copy(ax, Clamp(a, len - 2f * reach, w), c, top - h / 2f, w, d, h, 0f, roll));
                }
                return L;
            }
            if (k == WeaponKind.Shield) return ShieldLean(n, sx, sy, sz, faceYaw, seed, 0, false);
            return L;
        }

        // Which side (-1, +1 along the run, 0 = none) of a cell at (cx, cz) another cell at (ox, oz) lies on, in the cell's own
        // footprint axes (the run along x when RunAlongX(faceYaw), else along z).
        public static int PairSide(float cx, float cz, float ox, float oz, float faceYaw)
        {
            bool alongX = CabinetArrange.RunAlongX(faceYaw);
            float d = alongX ? ox - cx : oz - cz;
            return Math.Abs(d) < 1e-4f ? 0 : Math.Sign(d);
        }

        // The shields' boxes for a cell: `pairSide` = the side of the level's other shield (0 = none), `second` = this cell is the pair's
        // second (a hand nearer the room). One shield (the plan's count) leans as described above; more than one (never from the plan
        // today; kept for a rack that could show several) lean overlapping along the run as before, at the new lean.
        public static List<CopyBox> ShieldLean(int n, float sx, float sy, float sz, float faceYaw, uint seed, int pairSide, bool second)
        {
            var L = new List<CopyBox>();
            if (n <= 0 || sx <= 0f || sy <= 0f || sz <= 0f) return L;
            n = Math.Min(CabinetArrange.MaxCopies, n);
            var (ax, f, len, dep) = Frame(sx, sz, faceYaw);
            float use = dep * BackUse, cBack = -f * (dep / 2f - use / 2f);
            float floor = -sy / 2f;
            {
                float w = Math.Min(ShieldMaxW, len * 0.8f);
                float step = w * (1f - ShieldOverlap);
                float span = w + step * (n - 1);
                if (span > len * 0.95f) { step = Math.Max(0.02f, (len * 0.95f - w) / Math.Max(1, n - 1)); span = w + step * (n - 1); }
                float a0 = -span / 2f + w / 2f;
                // Each shield's box is thin (a shield on edge), its foot forward of the board by the lean's reach (h sin lean) so its top
                // rests on the board; the second of a pair leans ShieldPairLean less; each next of several a little further toward the
                // room; the reach is kept inside the back part of the cell (the lean cut where the depth has no room).
                float thick = Math.Min(0.06f, use / 4f);
                for (int i = 0; i < n; i++)
                {
                    float lean = ShieldLeanDeg - (second ? ShieldPairLean : 0f) + ShieldLeanJit * ScrollRack.Jit(seed, 40 + i);
                    float hFull = Math.Min(sy * ShieldH, w);
                    float roomOut = use - thick - 0.005f;
                    float maxLean = roomOut > 0f && roomOut < hFull ? (float)(Math.Asin(roomOut / hFull) * 180.0 / Math.PI) : (roomOut <= 0f ? 0f : lean);
                    lean = Math.Max(0f, Math.Min(lean, maxLean));
                    float h = hFull * (float)Math.Cos(lean * Math.PI / 180.0);
                    float reach = hFull * (float)Math.Sin(lean * Math.PI / 180.0);
                    float a;
                    if (n == 1)
                    {
                        // Toward the pair's shared border, or a seeded side when alone (never centred).
                        float edge = len / 2f - w / 2f;
                        if (pairSide != 0) a = pairSide * Math.Max(0f, edge - ShieldPairIn);
                        else { float side = ScrollRack.Jit(seed, 30) >= 0f ? 1f : -1f; a = side * ShieldLoneOff * edge; }
                    }
                    else a = a0 + i * step + 0.2f * step * ScrollRack.Jit(seed, 30 + i);
                    float cMin = -f * (dep / 2f - thick / 2f - reach), cMax = cBack + f * use / 2f - f * thick / 2f;
                    float c = -f * (dep / 2f - thick / 2f - reach - (n > 1 ? 0.03f * i : 0f));
                    c = f > 0 ? Math.Max(cMin, Math.Min(cMax, c)) : Math.Min(cMin, Math.Max(cMax, c));
                    L.Add(Copy(ax, Clamp(a, len, w), c, floor + h / 2f, w, thick, h, 0f, f * lean));
                }
                return L;
            }
        }

        // The dev line naming a kind's pose on the rack, once per kind: class, copies, the first copy's box and tilt.
        public static string PoseLine(string prefab, WeaponKind k, int copies, CopyBox first)
            => string.Format(System.Globalization.CultureInfo.InvariantCulture, "Shown weapon pose: '{0}' class {1}, {2} copies, first box {3:F2} x {4:F2} x {5:F2} at {6:F2},{7:F2},{8:F2}, tilt {9:F1}, yaw {10:F1}, {11}.",
                prefab, k.ToString().ToLowerInvariant(), copies, first.Sx, first.Sy, first.Sz, first.Cx, first.Cy, first.Cz, first.Tilt, first.Yaw, k == WeaponKind.None ? "flat on the rail" : Hangs(k) ? "hung" : "standing");

        // Round 8's rack boxes for a kind of no weapon class, or with the switch off (CabinetArrange.Rack, unchanged).
        public static List<CopyBox> RackBoxes(int n, float sx, float sy, float sz, float faceYaw)
            => CabinetArrange.Boxes(CabinetArrange.Rack, n, sx, sy, sz, CabinetArrange.RunAlongX(faceYaw));
    }
}
