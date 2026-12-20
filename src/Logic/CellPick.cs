// wow-r1 step 2. Naming the item under the crosshair, as pure logic (no Unity), checked in tests/PickTests.cs. The presenter already
// knows every drawn cell's box (centre and size in the building's own space) and the kind it shows; it keeps them in a PickTable.
// A few times a second the Unity glue (src/Display/ItemNameHover.cs) turns the camera ray into the building's space and asks
// `Nearest`: the first box the ray enters, no farther than `maxDist` and no farther than the first solid thing the game's own physics
// ray hit (so a kind is named through the open door or the doorway and never through a wall). The text is the kind's localized name
// and the BUILDING's total of that kind ("Iron x 1,240"), shown in the game's own hover line. Nothing here reads or writes storage;
// nothing allocates per call: the table is reused until the display is rebuilt, and the ray test is arithmetic.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace StorageStructures.Logic
{
    public struct PickBox
    {
        public float Cx, Cy, Cz, Sx, Sy, Sz;   // the cell's box, building space
        public string Key, Prefab, Token;      // the kind drawn there (Key = the index's model key)
        public long Total;                     // the building's units of the kind
    }

    public sealed class PickTable
    {
        public readonly List<PickBox> Boxes = new List<PickBox>();
        public int Revision;                   // the plan revision it was built from (the glue compares, never rebuilds)
        public void Clear() => Boxes.Clear();
        public void Add(PickBox b) => Boxes.Add(b);
    }

    public static class CellPick
    {
        public const float MaxDistance = 10f;      // metres from the camera; past that nothing is named
        public const float Period = 0.2f;          // seconds between picks (five a second at most)

        // The off switch, as one rule: on only when the setting is on, contents are drawn, the storage window is closed, there is a
        // local player and the camera is within the contents distance of this building.
        public static bool Active(bool namesOn, bool showContents, bool windowOpen, bool hasPlayer, bool near)
            => namesOn && showContents && !windowOpen && hasPlayer && near;

        // The ray (origin o, unit direction d, both in the building's space) against the boxes: the index of the box with the smallest
        // entry distance in (0, limit], or -1. `limit` = min(MaxDistance, the distance to the first solid hit, when there is one).
        // Slab test per axis; a ray starting inside a box enters it at 0 and is taken only when nothing nearer exists (t > 0 wins).
        public static int Nearest(IReadOnlyList<PickBox> boxes, float ox, float oy, float oz, float dx, float dy, float dz, float limit, out float dist)
        {
            dist = float.MaxValue;
            int best = -1;
            if (boxes == null || limit <= 0f) return -1;
            for (int i = 0; i < boxes.Count; i++)
            {
                var b = boxes[i];
                if (!Enter(b, ox, oy, oz, dx, dy, dz, out float t)) continue;
                if (t > limit || t < 0f) continue;
                if (t < dist) { dist = t; best = i; }
            }
            return best;
        }

        // Entry distance of the ray into the box (0 when the origin is inside); false when it misses.
        public static bool Enter(PickBox b, float ox, float oy, float oz, float dx, float dy, float dz, out float t)
        {
            float tmin = 0f, tmax = float.MaxValue;
            if (!Slab(ox, dx, b.Cx - b.Sx / 2f, b.Cx + b.Sx / 2f, ref tmin, ref tmax)) { t = 0f; return false; }
            if (!Slab(oy, dy, b.Cy - b.Sy / 2f, b.Cy + b.Sy / 2f, ref tmin, ref tmax)) { t = 0f; return false; }
            if (!Slab(oz, dz, b.Cz - b.Sz / 2f, b.Cz + b.Sz / 2f, ref tmin, ref tmax)) { t = 0f; return false; }
            t = tmin;
            return tmax >= tmin;
        }

        static bool Slab(float o, float d, float lo, float hi, ref float tmin, ref float tmax)
        {
            if (Math.Abs(d) < 1e-7f) return o >= lo && o <= hi;
            float t1 = (lo - o) / d, t2 = (hi - o) / d;
            if (t1 > t2) { float s = t1; t1 = t2; t2 = s; }
            if (t1 > tmin) tmin = t1;
            if (t2 < tmax) tmax = t2;
            return tmax >= tmin;
        }

        // The limit for Nearest: the camera distance cap, cut to the first solid hit when the physics ray hit something.
        public static float Limit(bool solidHit, float solidDist) => solidHit ? Math.Min(MaxDistance, Math.Max(0f, solidDist)) : MaxDistance;

        // "Iron x 1,240": the localized name (the token when there is no localizer; never empty: the prefab, then the key) and the
        // building's total of the kind with thousands separators. A total under 1 is shown as 0, never hidden.
        public static string Text(string localizedName, string token, string prefab, string key, long total)
        {
            string name = First(localizedName, token, prefab, key) ?? "?";
            return name + " x " + Math.Max(0L, total).ToString("#,0", CultureInfo.InvariantCulture);
        }

        static string First(params string[] s) { foreach (var x in s) if (!string.IsNullOrEmpty(x)) return x; return null; }

        // wow-r2: our own label is shown only for a picked kind, and only while the game hovers OUR building or nothing at all (never
        // over another thing's name).
        public const float LabelUp = 46f;          // pixels above the crosshair (the game's hover text sits below and right of it)
        public static bool Show(string ours, bool gameHoversSomething, bool gameHoversOurBuilding)
            => !string.IsNullOrEmpty(ours) && (!gameHoversSomething || gameHoversOurBuilding);

        // The label is hidden while any full-screen UI is up (seen in a client: it stayed over the Esc menu) or the player hid the HUD.
        public static bool Covered(bool inventory, bool menu, bool console, bool map, bool hudHidden) => inventory || menu || console || map || hudHidden;

        // What the hover line shows (round 1's composition; kept for its rule and tests, no longer written into the game's text): our line above the game's text when the game hovers OUR building (its "[E] Open" line stays) or
        // nothing at all; when the game hovers something else, the game's text alone (we never cover another thing's name).
        public static string Compose(string ours, string games, bool gameHoversOurBuilding)
        {
            if (string.IsNullOrEmpty(ours)) return games ?? "";
            if (string.IsNullOrEmpty(games)) return ours;
            return gameHoversOurBuilding ? ours + "\n" + games : games;
        }
    }
}
