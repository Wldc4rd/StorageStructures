// real-r1 step 1. The dev-only SIZE LOG, pure (tests/OrientTests.cs): one line per item kind on its first build, so the measured
// ground-model bounds, the box it was fitted into, the scale used and the place type can be read from a client log ([Dev] Console
// commands on, the existing dev switch). Capped at Cap lines a session so a big warehouse cannot flood the log.
using System.Collections.Generic;
using System.Globalization;

namespace StorageStructures.Logic
{
    public static class SizeLog
    {
        // real-r5 step B: 300 -> 10,000. One warehouse session drew 369 kinds and 69 were not logged, so the kinds that looked wrong could
        // not be named. The log is dev-only ([Dev] Console commands); 10,000 is above any building's stack count, so no real session
        // reaches it, and it still bounds a broken session.
        public const int Cap = 10000;

        // Whether this kind gets a line: not seen before and under the cap. `seen` is the session's set (the caller keeps it).
        public static bool Take(HashSet<string> seen, string prefab)
        {
            if (seen == null || string.IsNullOrEmpty(prefab) || seen.Count >= Cap) return false;
            return seen.Add(prefab);
        }

        // real-r4 step 6: the log is no longer cut silently. A kind refused only because the cap is reached goes in `over`; after a
        // drawing pass the presenter writes Tail once whenever that number grew, so the log ends with how many kinds were not logged.
        public static bool Take(HashSet<string> seen, HashSet<string> over, string prefab)
        {
            if (Take(seen, prefab)) return true;
            if (over != null && seen != null && !string.IsNullOrEmpty(prefab) && !seen.Contains(prefab)) over.Add(prefab);
            return false;
        }
        public static string Tail(int logged, int notLogged)
            => string.Format(CultureInfo.InvariantCulture, "Shown size: {0} kinds logged, {1} more kinds NOT logged (the size log stops at {2} kinds a session).", logged, notLogged, Cap);

        // real-r4 step 6: a line for each crate card (one per kind), with its place, so the card sizes can be read from a client log too.
        public static string CardLine(string prefab, float size, string place)
            => string.Format(CultureInfo.InvariantCulture, "Shown size: {0} card {1:F3} m square on a {2}.", prefab, size, place ?? "place");
        public const string CardPlace = "crate front";

        // real-r4 step 5: the line ends with "stripped: <names>" when effect-named mesh parts were not copied (LookParts).
        public static string Line(string prefab, float bx, float by, float bz, float sx, float sy, float sz, float scale, string place, IReadOnlyList<string> stripped)
        {
            string line = Line(prefab, bx, by, bz, sx, sy, sz, scale, place);
            if (stripped == null || stripped.Count == 0) return line;
            return line.Substring(0, line.Length - 1) + "; stripped: " + string.Join(", ", stripped) + ".";
        }

        public static string Line(string prefab, float bx, float by, float bz, float sx, float sy, float sz, float scale, string place)
        {
            var c = CultureInfo.InvariantCulture;
            return string.Format(c, "Shown size: {0} measures {1:F3} x {2:F3} x {3:F3} m (x/y/z, ground model at quality 1); fitted into {4:F2} x {5:F2} x {6:F2} m at scale {7:F3} on a {8}.",
                prefab, bx, by, bz, sx, sy, sz, scale, place ?? "place");
        }

        // The dev-only "Shown hung:" description of ONE material of a hung copy's part, so a dark garment can be named from a client log:
        // its name and shader, its main texture's name (or "no texture"), its _Color, whether the part is a skinned mesh drawn in its
        // bind pose and whether its matrix is mirrored, and DARK when the colour's brightest channel is under DarkMax.
        public const float DarkMax = 0.2f;
        public static bool Dark(float r, float g, float b) => System.Math.Max(r, System.Math.Max(g, b)) < DarkMax;
        public static string HungMat(string mat, string shader, string tex, bool hasColor, float r, float g, float b, bool skinned, bool mirrored)
        {
            var c = CultureInfo.InvariantCulture;
            string col = hasColor ? string.Format(c, "colour {0:F2},{1:F2},{2:F2}{3}", r, g, b, Dark(r, g, b) ? " DARK" : "") : "no colour";
            return string.Format(c, "{0}/{1} ({2}; {3}{4}{5})", mat ?? "none", shader ?? "?", string.IsNullOrEmpty(tex) ? "no texture" : "texture " + tex, col,
                skinned ? "; skinned, bind pose" : "", mirrored ? "; mirrored" : "");
        }

        // The dev-only "Shown hung detail:" line (grep that start), one per hung kind: which model the copy came from (the ground / drop
        // model, or an attach model), then each renderer part: shader name, main colour, whether a main texture is present, whether a
        // property block or a skinned mesh was involved; then the game's own worn-look facts: the item type, whether an armour material
        // (the texture the game paints on the body) and an attach_skin child exist, and whether the kind is shown folded instead.
        public const string DetailStart = "Shown hung detail:";
        public const string ModelDrop = "drop", ModelAttach = "attach";
        public static string HungPart(string part, string shader, bool hasTex, bool hasColor, float r, float g, float b, bool block, bool skinned)
        {
            var c = CultureInfo.InvariantCulture;
            return string.Format(c, "{0} [shader {1}; colour {2}; texture {3}; block {4}; skinned {5}]", part ?? "part", shader ?? "?",
                hasColor ? string.Format(c, "{0:F2},{1:F2},{2:F2}{3}", r, g, b, Dark(r, g, b) ? " DARK" : "") : "none", hasTex ? "yes" : "no", block ? "yes" : "no", skinned ? "yes" : "no");
        }
        public static string HungDetail(string prefab, string model, IReadOnlyList<string> parts, string itemType, bool armorMaterial, string armorShader, bool attachSkin, bool folded)
        {
            var c = CultureInfo.InvariantCulture;
            return string.Format(c, "{0} '{1}' model {2}, {3} part(s): {4}; type {5}; armour material {6}; attach_skin {7}; shown {8}.",
                DetailStart, prefab, model ?? ModelDrop, parts?.Count ?? 0, parts == null || parts.Count == 0 ? "none" : string.Join(" | ", parts),
                itemType ?? "?", armorMaterial ? "yes (" + (armorShader ?? "?") + ": the game paints it on the body, the drop model is a placeholder)" : "no",
                attachSkin ? "yes" : "no", folded ? "folded on the shelf" : "hung");
        }
    }
}
