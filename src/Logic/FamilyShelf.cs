// FAMILY SHELVES, as pure logic (no Unity; tests/R7Tests.cs). Many small kinds of one family (seeds, berries, creature parts,
// trinkets and rings, meads and potions) were drawn as one or two loose copies a shelf place, evenly spaced, level after level:
// the planner gives a group the unit type that needs the fewest bays, and the one-kind-a-level crates and racks lose to the
// two-kinds-a-level shelf whenever a family has many kinds of one or two stacks each. A family shelf holds FOUR kinds a level
// (pigeonhole cells, ShelfLayout.CellPlace), so it needs half the bays of the shelf, and each kind sits in a household vessel:
// - Tub: a low round tub (one upright log part cut short) per kind, the copies heaped in it.
// - Tray: one shallow tray the level's length (two low rims on the board), the copies laid in it at loose turns.
// - Bottle crate: an open crate the level's length (higher front and back sides), a divider between the kinds' places, the
//   bottles standing in rows.
// Irregularity: every size, offset and turn comes from ScrollRack.Seed (FNV-1a over the kind, the bay and the cell) and ScrollRack.Jit,
// never an unseeded random source, so every client draws the same and a redraw does not move anything. Every part and copy box is
// inside its cell (tests over the full warehouse), and cells never overlap, so nothing reaches a neighbour's pick box.
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public static class FamilyShelf
    {
        public const string Tub = "tub", Tray = "trayrow", Bottles = "bottles";
        // Food and arrows: a board of cooked food, meat hung from a rail, arrows standing in a quiver tub.
        public const string Board = "foodboard", Hooks = "meathooks", Quiver = "quiver";
        public const float BoardT = 0.02f, BoardMinA = 0.17f, BoardMaxA = 0.23f, BoardMinC = 0.16f, BoardMaxC = 0.22f;
        public const float RailT = 0.04f, RailIn = 0.10f, HungMaxW = 0.14f, HungMaxH = 0.30f, HungDrop = 0.02f;
        public const float QuiverMinD = 0.11f, QuiverMaxD = 0.14f, QuiverMinH = 0.16f, QuiverMaxH = 0.20f, ArrowW = 0.07f, ArrowH = 0.34f, ArrowLean = 0.25f;
        public const string TubPart = "wood_pole_log";
        public const float TubMaxD = 0.22f, TubMinD = 0.16f, TubH = 0.09f;   // a tub 0.16-0.22 m across, 0.08-0.10 m high
        public const float FrontUse = 0.55f;    // the part of the depth from the front the vessel uses (the back holds the posts' line)
        public const float DividerT = 0.015f, DividerH = 0.10f;
        public const float BottleRimH = 0.12f, TrayRimH = 0.035f, RimT = 0.02f;
        public const float JitTurn = 25f;       // a copy in a tub or tray turns within +-25 degrees of a base turn
        public const int MaxCopies = 6;

        // A family shelf is the SECOND choice of a crate or rack only for a group of small kinds: at most SmallStacks stacks a kind on
        // average. Three seed kinds of 40 stacks are bulk and keep their wide crates.
        public const int SmallStacks = 3;
        public static bool Small(int kinds, int stacks) => kinds > 0 && stacks <= SmallStacks * kinds;

        public static bool IsFamily(string arrange) => arrange == Tub || arrange == Tray || arrange == Bottles || arrange == Board || arrange == Hooks || arrange == Quiver;
        // Copies hung by their top (meat from the rail) or stood up longest axis vertical (arrows in a quiver): the presenter fits them
        // hung (ShownOrient.FitHung), the copy's top at its box's top.
        public static bool Hung(string arrange) => arrange == Hooks || arrange == Quiver;
        // The meat rail's copies hang from the rail under the board above, so they use the cell's FULL box (its top is the level's top);
        // every other family uses the cell box shrunk to 0.9 as round 7.
        public static bool FullCell(string arrange) => arrange == Hooks;
        // The meat rail's cell reaches up to the rail's underside (the rail lies RailT under the board above), so a hung copy's top is
        // at most HungDrop under the rail: it hangs from it, never in the air.
        public static float HooksFillH => 1f - RailT / ShelfLayout.SlotH;

        // The cell's frame: run along footprint x (back racks) or z; `f` = the room side's sign on the across axis.
        static (bool alongX, float f, float len, float dep) Frame(float sx, float sz, float faceYaw)
        {
            bool alongX = CabinetArrange.RunAlongX(faceYaw);
            double r = faceYaw * Math.PI / 180.0;
            float f = alongX ? (float)Math.Round(Math.Cos(r)) : (float)Math.Round(Math.Sin(r));
            if (f == 0f) f = 1f;
            return (alongX, f, alongX ? sx : sz, alongX ? sz : sx);
        }

        static PartBox Part(string name, Fit fit, bool alongX, float a, float c, float u, float sa, float sc, float su)
            => alongX ? new PartBox { Name = name, Fit = fit, Cx = a, Cy = u, Cz = c, Sx = sa, Sy = su, Sz = sc }
                      : new PartBox { Name = name, Fit = fit, Cx = c, Cy = u, Cz = a, Sx = sc, Sy = su, Sz = sa };
        static CopyBox Copy(bool alongX, float a, float c, float u, float sa, float sc, float su, float yaw)
            => alongX ? new CopyBox { Cx = a, Cy = u, Cz = c, Sx = sa, Sy = su, Sz = sc, Yaw = yaw }
                      : new CopyBox { Cx = c, Cy = u, Cz = a, Sx = sc, Sy = su, Sz = sa, Yaw = yaw };

        // The vessel parts drawn WITH a kind's cell (relative to the cell's centre; the cell box sx x sy x sz, its floor at -sy/2):
        // the tub, or the bottle crate's divider. The tray has none (its rims are the bay's furniture).
        public static List<PartBox> Vessel(string arrange, float sx, float sy, float sz, float faceYaw, uint seed)
        {
            var L = new List<PartBox>();
            if (sx <= 0f || sy <= 0f || sz <= 0f) return L;
            var (ax, f, len, dep) = Frame(sx, sz, faceYaw);
            float floor = -sy / 2f;
            if (arrange == Tub)
            {
                var t = TubPlace(sx, sy, sz, faceYaw, seed);
                L.Add(Part(TubPart, Fit.Post, ax, t.a, t.c, floor + t.h / 2f, t.d, t.d, t.h));
            }
            else if (arrange == Board)
            {
                var b = BoardPlace(sx, sy, sz, faceYaw, seed);
                L.Add(Part(Layout.FallbackRoof, Fit.Panel, ax, b.a, b.c, floor + BoardT / 2f, b.sa, b.sc, BoardT));
            }
            else if (arrange == Quiver)
            {
                var t = QuiverPlace(sx, sy, sz, faceYaw, seed);
                L.Add(Part(TubPart, Fit.Post, ax, t.a, t.c, floor + t.h / 2f, t.d, t.d, t.h));
            }
            else if (arrange == Bottles)
            {
                float use = dep * FrontUse, c = f * (dep / 2f - use / 2f), h = Math.Min(DividerH, sy * 0.5f);
                // One divider a kind, at the end of its place toward the run's start; the next kind's divider (or the bay's post) closes
                // the other end.
                L.Add(Part(Layout.FallbackRoof, Fit.Panel, ax, -(len / 2f - DividerT / 2f - 0.005f), c, floor + h / 2f, DividerT, use - 2 * RimT, h));
            }
            return L;
        }

        public struct TubAt { public float a, c, d, h; }
        // The tub's place and size in a cell: seeded diameter and height, toward the front, a seeded nudge along and across.
        public static TubAt TubPlace(float sx, float sy, float sz, float faceYaw, uint seed)
        {
            var (_, f, len, dep) = Frame(sx, sz, faceYaw);
            float d = Math.Min(Math.Min(len * 0.9f, dep * 0.45f), TubMinD + (TubMaxD - TubMinD) * (0.5f + 0.5f * ScrollRack.Jit(seed, 11)));
            float h = Math.Min(sy * 0.3f, TubH + 0.01f * ScrollRack.Jit(seed, 12));
            float a = 0.8f * (len - d) / 2f * ScrollRack.Jit(seed, 13);
            float c0 = dep / 2f - d / 2f - 0.04f - 0.03f * (0.5f + 0.5f * ScrollRack.Jit(seed, 14));
            return new TubAt { a = a, c = f * Math.Max(0f, c0), d = d, h = h };
        }

        public struct BoardAt { public float a, c, sa, sc; }
        // A food board: a plank of seeded size toward the front of the cell, nudged along the run.
        public static BoardAt BoardPlace(float sx, float sy, float sz, float faceYaw, uint seed)
        {
            var (_, f, len, dep) = Frame(sx, sz, faceYaw);
            float sa = Math.Min(len * 0.92f, BoardMinA + (BoardMaxA - BoardMinA) * (0.5f + 0.5f * ScrollRack.Jit(seed, 15)));
            float sc = Math.Min(dep * 0.6f, BoardMinC + (BoardMaxC - BoardMinC) * (0.5f + 0.5f * ScrollRack.Jit(seed, 16)));
            float a = 0.8f * (len - sa) / 2f * ScrollRack.Jit(seed, 17);
            float c = f * Math.Max(0f, dep / 2f - sc / 2f - 0.03f - 0.02f * (0.5f + 0.5f * ScrollRack.Jit(seed, 18)));
            return new BoardAt { a = a, c = c, sa = sa, sc = sc };
        }
        // A quiver tub: narrower and taller than a tub, toward the front, nudged along.
        public static TubAt QuiverPlace(float sx, float sy, float sz, float faceYaw, uint seed)
        {
            var (_, f, len, dep) = Frame(sx, sz, faceYaw);
            float d = Math.Min(Math.Min(len * 0.8f, dep * 0.4f), QuiverMinD + (QuiverMaxD - QuiverMinD) * (0.5f + 0.5f * ScrollRack.Jit(seed, 11)));
            float h = Math.Min(sy * 0.45f, QuiverMinH + (QuiverMaxH - QuiverMinH) * (0.5f + 0.5f * ScrollRack.Jit(seed, 12)));
            float a = 0.7f * (len - d) / 2f * ScrollRack.Jit(seed, 13);
            float c0 = dep / 2f - d / 2f - 0.05f - 0.03f * (0.5f + 0.5f * ScrollRack.Jit(seed, 14));
            return new TubAt { a = a, c = f * Math.Max(0f, c0), d = d, h = h };
        }

        // The round stand of a kind's cell (a tub, an arrow stump); false: a board, a tray, a crate.
        public static bool StandIn(string arrange, float sx, float sy, float sz, float faceYaw, uint seed, out StandAt s)
        {
            s = default; if (arrange != Tub && arrange != Quiver) return false;
            var t = arrange == Tub ? TubPlace(sx, sy, sz, faceYaw, seed) : QuiverPlace(sx, sy, sz, faceYaw, seed);
            s = new StandAt { A = t.a, C = t.c, D = t.d, H = t.h }; return true;
        }

        // What a kind's copies stand on, from the cell's centre: the tub's mouth (a cut log's face, the goods a little sunk), the food board's
        // top, else the shelf board (a tray, a bottle crate).
        public static float SurfaceOf(string arrange, float sx, float sy, float sz, float faceYaw, uint seed)
            => -sy / 2f + (arrange == Tub ? Math.Max(0f, TubPlace(sx, sy, sz, faceYaw, seed).h - StoreUnits.Sink) : arrange == Board ? BoardT : 0f);

        // The copies of one kind in its vessel: n (1..MaxCopies) boxes, each with a seeded turn, all inside the cell box.
        public static List<CopyBox> Copies(string arrange, int n, float sx, float sy, float sz, float faceYaw, uint seed)
        {
            var L = new List<CopyBox>();
            if (sx <= 0f || sy <= 0f || sz <= 0f || n <= 0) return L;
            n = Math.Min(MaxCopies, n);
            var (ax, f, len, dep) = Frame(sx, sz, faceYaw);
            float floor = -sy / 2f;
            float baseYaw = 180f * ScrollRack.Jit(seed, 20);
            if (arrange == Tub)
            {
                // A heap: up to four on the tub, sunk a little into it, then the rest on them, each nudged and turned.
                var t = TubPlace(sx, sy, sz, faceYaw, seed);
                float s = t.d * 0.5f, h = Math.Min(0.11f, (sy - t.h) * 0.45f), y0 = floor + t.h * 0.6f;
                for (int k = 0; k < n; k++)
                {
                    int layer = k < 4 ? 0 : 1, j = k < 4 ? k : k - 4;
                    float ra = (j % 2 - 0.5f) * t.d * (layer == 0 ? 0.42f : 0.2f), rc = (j / 2 - 0.5f) * t.d * (layer == 0 ? 0.42f : 0.2f);
                    ra += 0.04f * t.d * ScrollRack.Jit(seed, 30 + k); rc += 0.04f * t.d * ScrollRack.Jit(seed, 40 + k);
                    float u = y0 + layer * h * 0.55f + h / 2f;
                    L.Add(Copy(ax, t.a + ra, t.c + rc, u, s, s, h, baseYaw + 90f * k + JitTurn * ScrollRack.Jit(seed, 50 + k)));
                }
                return L;
            }
            if (arrange == Tray)
            {
                // Laid in the tray in front, two by two, each turned loosely.
                float use = dep * FrontUse, s = Math.Min(Math.Min(len * 0.45f, use * 0.42f), 0.12f), h = Math.Min(0.08f, sy * 0.4f);
                float cMid = f * (dep / 2f - use / 2f);
                for (int k = 0; k < n; k++)
                {
                    float a = (k % 2 - 0.5f) * len * 0.48f + 0.15f * (len * 0.5f - s) * ScrollRack.Jit(seed, 30 + k);
                    float c = cMid + ((k / 2) % 3 - 1f) * use * 0.3f + 0.1f * s * ScrollRack.Jit(seed, 40 + k);
                    L.Add(Copy(ax, Clamp(a, len, s), Clamp(c, dep, s), floor + h / 2f + 0.002f * (k / 2), s, s, h, baseYaw + 70f * k + JitTurn * ScrollRack.Jit(seed, 50 + k)));
                }
                return L;
            }
            if (arrange == Board)
            {
                // Laid on the board, side by side along it, each nudged and turned loosely (cooked food is set down, not stacked).
                var bd = BoardPlace(sx, sy, sz, faceYaw, seed);
                int cols = Math.Min(3, n);
                float s = Math.Min(Math.Min(bd.sa / cols * 1.3f, bd.sc * 0.8f), 0.14f), h = Math.Min(0.10f, (sy - BoardT) * 0.5f);
                for (int k = 0; k < n; k++)
                {
                    int col = k % cols, layer = k / cols;
                    float a = bd.a + (col - (cols - 1) / 2f) * (bd.sa - s) / Math.Max(1, cols - 1) * (cols > 1 ? 1f : 0f) + 0.1f * s * ScrollRack.Jit(seed, 30 + k);
                    float c = bd.c + 0.15f * (bd.sc - s) * ScrollRack.Jit(seed, 40 + k);
                    L.Add(Copy(ax, Clamp(a, len, s), Clamp(c, dep, s), floor + BoardT + h / 2f + layer * h * 0.5f, s, s, h, baseYaw + 80f * k + JitTurn * ScrollRack.Jit(seed, 50 + k)));
                }
                return L;
            }
            if (arrange == Hooks)
            {
                // Hung in a loose row from the rail (RailIn from the front, its underside the cell's top): each copy's top just under the
                // rail, a seeded drop and turn, spread along the cell.
                float w = Math.Min(len * 0.55f, HungMaxW), h = Math.Min(HungMaxH, sy * 0.7f), d = Math.Min(HungMaxW, dep * 0.4f);
                float cRail = f * (dep / 2f - RailIn);
                cRail = Math.Max(-(dep / 2f - d / 2f), Math.Min(dep / 2f - d / 2f, cRail));
                for (int k = 0; k < n; k++)
                {
                    float t = n == 1 ? 0f : k / (float)(n - 1) - 0.5f;
                    float a = t * (len - w) + 0.15f * (len - w) / Math.Max(1, n) * ScrollRack.Jit(seed, 30 + k);
                    float drop = HungDrop * (0.5f + 0.5f * ScrollRack.Jit(seed, 40 + k));
                    float u = sy / 2f - drop - h / 2f;
                    L.Add(Copy(ax, Clamp(a, len, w), cRail, u, w, d, h, JitTurn * 1.4f * ScrollRack.Jit(seed, 50 + k)));
                }
                return L;
            }
            if (arrange == Quiver)
            {
                // Standing in the quiver tub, longest axis up, the feet at the tub's floor, bunched in the tub's mouth and nudged apart.
                var t = QuiverPlace(sx, sy, sz, faceYaw, seed);
                float w = Math.Min(ArrowW, t.d * 0.45f), h = Math.Min(ArrowH, sy - 0.02f);
                float y0 = floor + 0.01f;
                for (int k = 0; k < n; k++)
                {
                    double ang = (k * 2.0 * Math.PI / Math.Max(1, n)) + Math.PI * ScrollRack.Jit(seed, 20);
                    float r = (t.d - w) / 2f * (0.35f + 0.25f * (0.5f + 0.5f * ScrollRack.Jit(seed, 30 + k)));
                    float a = t.a + r * (float)Math.Cos(ang), c = t.c + r * (float)Math.Sin(ang);
                    L.Add(Copy(ax, Clamp(a, len, w), Clamp(c, dep, w), y0 + h / 2f, w, w, h, 180f * ScrollRack.Jit(seed, 50 + k)));
                }
                return L;
            }
            if (arrange == Bottles)
            {
                // Standing in rows between the dividers: up to three along, two deep, the front row first.
                float inner = len - 2 * DividerT - 0.02f, use = dep * FrontUse - 2 * RimT;
                int cols = Math.Min(3, n), rows = (n + cols - 1) / cols;
                float sa = inner / 3f, sc = Math.Min(use / 2f, 0.14f), h = Math.Min(0.34f, sy * 0.9f);
                float cFront = f * (dep / 2f - RimT - sc / 2f);
                for (int k = 0; k < n; k++)
                {
                    int col = k % cols, row = k / cols;
                    float a = (col - (cols - 1) / 2f) * sa + 0.15f * sa * ScrollRack.Jit(seed, 30 + k);
                    float c = cFront - f * row * sc + 0.1f * sc * ScrollRack.Jit(seed, 40 + k);
                    L.Add(Copy(ax, Clamp(a, inner, sa), Clamp(c, dep, sc), floor + h / 2f, sa, sc, h, 12f * ScrollRack.Jit(seed, 50 + k)));
                }
                return L;
            }
            return L;
        }

        static float Clamp(float v, float room, float s) { float m = Math.Max(0f, (room - s) / 2f); return Math.Max(-m, Math.Min(m, v)); }
    }
}
