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
        // real-r5 step D: solid furniture the label must not see through (the bay posts: no collider, so the game's physics ray passes them).
        public readonly List<PickBox> Blocks = new List<PickBox>();
        public int Revision;                   // the plan revision it was built from (the glue compares, never rebuilds)
        public void Clear() { Boxes.Clear(); Blocks.Clear(); }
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
            => Nearest(boxes, ox, oy, oz, dx, dy, dz, limit, 0f, out dist);

        // real-r1: `minDist` = how far along the ray the pick starts (the third-person CAMERA's distance to the player's head, so a
        // box the camera sits inside or passes between itself and the player, in a packed warehouse, never wins: the label named the
        // cell around the camera in a full warehouse). 0 = from the camera, as before.
        public static int Nearest(IReadOnlyList<PickBox> boxes, float ox, float oy, float oz, float dx, float dy, float dz, float limit, float minDist, out float dist)
        {
            dist = float.MaxValue;
            int best = -1;
            if (boxes == null || limit <= 0f) return -1;
            for (int i = 0; i < boxes.Count; i++)
            {
                var b = boxes[i];
                if (!Enter(b, ox, oy, oz, dx, dy, dz, out float t)) continue;
                if (t > limit || t < 0f) continue;
                if (t < minDist && !Exits(b, ox, oy, oz, dx, dy, dz, minDist)) continue;   // wholly behind the player: skipped
                if (t < dist) { dist = t; best = i; }
            }
            return best;
        }

        // real-r3 step 1 (the stuck label, seen in a client on round 2's file: one name for twelve minutes through a full turn). CAUSE
        // (tests/LabelTests.cs, red on the parent): the racks have no collider, so a player walks into the shelves; the eye is then
        // inside a cell box, the ray at the player's distance is inside it in EVERY direction, so round 1's "reaches past the player"
        // clause (Exits) kept it, and its entry distance (behind the player) beat every box ahead. THE RULE NOW: a box wins only when
        // (1) the ray ENTERS it at or after the player (t >= minDist: in front of the player, never behind the view), (2) it does not
        // contain the eye point (ex, ey, ez), (3) it does not contain the ray's point at the player, and (4) it is entered within
        // Reach of the player. Nothing qualifying = -1, and the glue then shows NO label (Label: no last value kept).
        public const float Reach = 5f;             // metres past the player (the game's own interact reach, Player.m_maxInteractDistance = 5, READ)
        public static int Nearest(IReadOnlyList<PickBox> boxes, float ox, float oy, float oz, float dx, float dy, float dz, float limit, float minDist, float ex, float ey, float ez, out float dist)
        {
            dist = float.MaxValue;
            int best = -1;
            if (boxes == null || limit <= 0f) return -1;
            float far = Math.Min(limit, minDist + Reach);
            for (int i = 0; i < boxes.Count; i++)
            {
                var b = boxes[i];
                if (!Enter(b, ox, oy, oz, dx, dy, dz, out float t)) continue;
                if (t > far || t < minDist) continue;                                   // past reach, or entered behind the player
                if (Contains(b, ex, ey, ez)) continue;                                  // the eye is inside it
                if (Exits(b, ox, oy, oz, dx, dy, dz, minDist)) continue;                // the ray at the player is inside it
                if (t < dist) { dist = t; best = i; }
            }
            return best;
        }

        // real-r5 step D. READ (seen in a client: crosshair on a dark post, label naming a weapon): the label is the nearest pick box on
        // the ray, and the racks' posts are drawn without a collider and were in no table, so a ray stopped by a post in the picture
        // named the cell box behind it. THE RULE NOW: a bay post (PickTable.Blocks) the ray enters before the picked box, by the same
        // admission rules as a box (at or past the player, not around the eye, not around the ray's point at the player, within Reach),
        // hides the pick: nothing is named. Drawn item copies are still not occluders (their drawn shapes are not known in pure code).
        public static bool Blocked(IReadOnlyList<PickBox> blocks, float ox, float oy, float oz, float dx, float dy, float dz, float limit, float minDist, float ex, float ey, float ez, float pickDist)
        {
            if (blocks == null || blocks.Count == 0) return false;
            int i = Nearest(blocks, ox, oy, oz, dx, dy, dz, limit, minDist, ex, ey, ez, out float t);
            return i >= 0 && t < pickDist;
        }

        public static bool Contains(PickBox b, float x, float y, float z)
            => Math.Abs(x - b.Cx) <= b.Sx / 2f && Math.Abs(y - b.Cy) <= b.Sy / 2f && Math.Abs(z - b.Cz) <= b.Sz / 2f;

        // The label string after a pick: nothing picked = null (EMPTY: no last value is kept); the same box as last time keeps its
        // string (nothing remade); otherwise the new text.
        public static string Label(int picked, bool sameBox, string kept, string fresh)
            => picked < 0 ? null : sameBox && kept != null ? kept : fresh;

        // Whether the ray is still inside the box at distance `at` (the box reaches past the player; it is then a fair pick).
        public static bool Exits(PickBox b, float ox, float oy, float oz, float dx, float dy, float dz, float at)
        {
            float px = ox + dx * at, py = oy + dy * at, pz = oz + dz * at;
            return Math.Abs(px - b.Cx) <= b.Sx / 2f && Math.Abs(py - b.Cy) <= b.Sy / 2f && Math.Abs(pz - b.Cz) <= b.Sz / 2f;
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
        // real-r2 step 1: the label never shows markup: a modded name's rich-text tags (seen in a client: "<#BE0505>Assassin Blood
        // Hood") are stripped by Clean before the fallback chain, so an emptied name falls through to the token.
        public static string Text(string localizedName, string token, string prefab, string key, long total)
        {
            string name = First(Clean(localizedName), Clean(token), Clean(prefab), key) ?? "?";
            return name + " x " + Math.Max(0L, total).ToString("#,0", CultureInfo.InvariantCulture);
        }

        static string First(params string[] s) { foreach (var x in s) if (!string.IsNullOrEmpty(x)) return x; return null; }

        // real-r2 step 1: strips TextMeshPro rich-text tags from a name. WHAT COUNTS AS A TAG: '<', an optional '/', then either '#'
        // followed by one or more hex digits (TMP's short colour <#BE0505>), or one of TMP's tag names (TagNames, case-insensitive)
        // followed directly by '>', '=' or a space (an attribute runs to the next '>'). The tag ends at the next '>'; an unclosed tag
        // runs to the end of the string, or to the next '<' if one comes first. Anything else after '<' is TEXT and stays
        // ("<3", "a < b", "<of>"). The result is trimmed. Rich text is NOT switched on on the label; this is the only treatment.
        public static readonly string[] TagNames =
        {
            "color", "b", "i", "u", "s", "size", "alpha", "font", "material", "sprite", "link", "nobr", "sup", "sub", "mark", "style",
            "gradient", "cspace", "mspace", "indent", "line-height", "line-indent", "margin", "pos", "space", "voffset", "width",
            "rotate", "align", "allcaps", "smallcaps", "lowercase", "uppercase", "noparse", "page", "br", "font-weight", "strikethrough", "underline",
        };

        public static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf('<') < 0) return s;
            var sb = new System.Text.StringBuilder(s.Length);
            int i = 0;
            while (i < s.Length)
            {
                char c = s[i];
                if (c != '<' || !TagAt(s, i, out int end)) { sb.Append(c); i++; continue; }
                i = end;
            }
            return sb.ToString().Trim();
        }

        // Whether a tag starts at s[at] == '<'; `end` = the index just past it (past the closing '>', or the string's end / the next '<').
        static bool TagAt(string s, int at, out int end)
        {
            end = at;
            int j = at + 1;
            if (j < s.Length && s[j] == '/') j++;
            if (j >= s.Length) return false;
            bool named;
            if (s[j] == '#')
            {
                int k = j + 1;
                while (k < s.Length && Uri.IsHexDigit(s[k])) k++;
                if (k == j + 1) return false;                       // '#' with no hex digit: text
                if (k < s.Length && s[k] != '>' && s[k] != ' ' && s[k] != '=' && s[k] != '<') return false;   // "<#12345G": text
                named = true; j = k;
            }
            else
            {
                int k = j;
                while (k < s.Length && (char.IsLetter(s[k]) || s[k] == '-')) k++;
                if (k == j) return false;                           // no name: "< ", "<3", "<->"
                if (k < s.Length && s[k] != '>' && s[k] != '=' && s[k] != ' ') return false;
                named = Array.IndexOf(TagNames, s.Substring(j, k - j).ToLowerInvariant()) >= 0;
                j = k;
            }
            if (!named) return false;
            // the tag runs to the next '>' (an attribute may sit between); unclosed = to the end, or the next '<'.
            int gt = s.IndexOf('>', j), lt = s.IndexOf('<', j);
            if (gt >= 0 && (lt < 0 || gt < lt)) end = gt + 1;
            else end = lt >= 0 ? lt : s.Length;
            return true;
        }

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
