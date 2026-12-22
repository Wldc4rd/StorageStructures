// real-r5 step B. The BUILT-SIZE CHECK, pure (no Unity; tests/R5Tests.cs). The dev size log says what a kind's ground model measures
// and the box it was fitted into, but not what was really drawn; shapes far larger than any size rule allows were seen in a client
// with no matching log line. After a copy is built (ItemLook.Build, dev commands on only) the glue measures every built mesh's
// corners through Unity's own matrices, expressed in the frame of the box the copy was fitted into (so a building's turn does not
// inflate it), and hands the parts here. When any side of the whole copy exceeds the box's side by more than Tolerance, one line
// says so: the kind, the place, where it is, the box, the built size, and the parts that stick out.
// A part STICKS OUT when it reaches past the box placed centred on the copy's own centre by more than half the tolerance of that
// side, on any axis (a part inside that box is never named; a copy within tolerance names nothing).
using System;
using System.Collections.Generic;
using System.Globalization;

namespace StorageStructures.Logic
{
    public struct BuiltPart
    {
        public string Name;
        public float X0, Y0, Z0, X1, Y1, Z1;   // the part's extent in the box's frame (min and max per axis)
    }

    public static class BuiltSize
    {
        public const float Tolerance = 0.10f;   // more than 10 % over a side

        // The size of the union of the parts (0 when none).
        public static (float x, float y, float z, float cx, float cy, float cz) Union(IReadOnlyList<BuiltPart> parts)
        {
            if (parts == null || parts.Count == 0) return (0f, 0f, 0f, 0f, 0f, 0f);
            float x0 = float.MaxValue, y0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue, z1 = float.MinValue;
            foreach (var p in parts)
            {
                x0 = Math.Min(x0, p.X0); y0 = Math.Min(y0, p.Y0); z0 = Math.Min(z0, p.Z0);
                x1 = Math.Max(x1, p.X1); y1 = Math.Max(y1, p.Y1); z1 = Math.Max(z1, p.Z1);
            }
            return (x1 - x0, y1 - y0, z1 - z0, (x0 + x1) / 2f, (y0 + y1) / 2f, (z0 + z1) / 2f);
        }

        // Whether a built size is over its box: any side more than Tolerance over the box's side.
        public static bool Over(float ex, float ey, float ez, float bx, float by, float bz)
            => Side(ex, bx) || Side(ey, by) || Side(ez, bz);
        static bool Side(float e, float b) => b > e * (1f + Tolerance) + 1e-5f;

        // The names of the parts reaching past the box (centred on the copy's centre) by more than half the tolerance of that side.
        public static List<string> Sticking(IReadOnlyList<BuiltPart> parts, float ex, float ey, float ez)
        {
            var L = new List<string>();
            if (parts == null || parts.Count == 0) return L;
            var u = Union(parts);
            foreach (var p in parts)
            {
                bool outside = Past(p.X0, p.X1, u.cx, ex) || Past(p.Y0, p.Y1, u.cy, ey) || Past(p.Z0, p.Z1, u.cz, ez);
                if (outside && !L.Contains(p.Name ?? "?")) L.Add(p.Name ?? "?");
            }
            return L;
        }
        static bool Past(float lo, float hi, float c, float e)
        {
            float half = e / 2f * (1f + Tolerance);
            return lo < c - half - 1e-5f || hi > c + half + 1e-5f;
        }

        // The dev line, or null when the copy is within its box.
        public static string Check(string prefab, string place, string where, float ex, float ey, float ez, IReadOnlyList<BuiltPart> parts)
        {
            var u = Union(parts);
            if (!Over(ex, ey, ez, u.x, u.y, u.z)) return null;
            return Line(prefab, place, where, ex, ey, ez, u.x, u.y, u.z, Sticking(parts, ex, ey, ez));
        }

        public static string Line(string prefab, string place, string where, float ex, float ey, float ez, float bx, float by, float bz, IReadOnlyList<string> sticking)
        {
            var c = CultureInfo.InvariantCulture;
            string parts = sticking == null || sticking.Count == 0 ? "none alone" : string.Join(", ", sticking);
            return string.Format(c, "Shown built: {0} on a {1} at {2} is drawn {3:F3} x {4:F3} x {5:F3} m, its box is {6:F2} x {7:F2} x {8:F2} m (more than {9:F0} % over); parts sticking out: {10}.",
                prefab, place ?? "place", where ?? "?", bx, by, bz, ex, ey, ez, Tolerance * 100f, parts);
        }

        // One line per kind and place a session (a full warehouse builds the same kind in many cells).
        public static bool Take(HashSet<string> said, string prefab, string place)
            => said != null && !string.IsNullOrEmpty(prefab) && said.Add(prefab + "|" + (place ?? ""));
    }
}
