// WHICH END IS UP, as pure logic (no Unity; tests/R20Tests.cs). A hung thing was turned so that its longest side is upright and nothing asked which END is
// up: a model long in its x hung with +x up, one long in its z with +z DOWN (Unity: a pitch of 90 takes +z to -y), so the way a modeller laid it decided,
// and on one rack some axes hung head up, others head down, some swords point up, others point down.
// THE RULE: one choice per kind, by the game's item type and skill (never a list of names), as such a thing hangs on a real wall rack:
// - HeadUp:     what has a haft (axe, mace, club, hammer, pick, tool, torch, spear, polearm, staff, crossbow): the head rests on two pegs, the haft down.
// - GripUp:     swords and knives: they hang by the guard, the point down.
// - NarrowDown: shields: a kite shield's point is down. A thing with the game type of a shield that is SLENDER (a parrying dagger, a stave) is none by its
//               shape: it hangs as that shape does, hilt up, or head up where its points show a head away from the hand.
// - None:       bows (both ends alike), fist weapons (worn on the hand, no haft), and everything that is no weapon: as before.
// Which END is the head is asked of four witnesses, the surest first (Head):
//   1. The hand. VisEquipment.AttachItem puts the origin of the item's "attach" child (moved by "equipoffset") on the hand's joint. Held CLEARLY off its
//      middle (GripClear), the nearer end is the handle. Held near its middle (staffs, spears, crossbows, a signal pole) that says nothing: a pole held a
//      little above its middle was taken for one held by its head.
//   2. The model's points, when the game lets them be read: the clearly broader end is the head (of a sword the guard's end; of a shield the top).
//   3. Its parts, each by its own points: two crossed maces are as broad at the hafts as at the heads, but each mace has a clear head.
//   4. The joint's direction. A weapon points along the joint's +z out of the fist: true of every held model of the game that has a clear head, but the
//      spears, which are held point back (their attack is a spear's: Reversed). This one is there even when the points may not be read.
// A thing whose worn mesh is bound to the body ("attach_skin" comes first) is never put on the joint: 1 and 4 say nothing about it. Its ground model lies
//      with the heads toward the prefab's own +z (the game's five pairs of axes, whose points may not be read): asked last, of hafted things only.
// None speaks: 0, and it hangs as before. The numbers behind this: tests/HeldModels.cs.
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public enum EndRule { None, HeadUp, GripUp, NarrowDown }

    public static class HungEnds
    {
        // Held in the hand, but no weapon: a lantern hangs from its ring, a mug stands on its foot, as they are.
        public static readonly string[] NoHaft = { "Lantern", "Tankard", "Mug", "Bucket", "Horn" };
        public static EndRule RuleFor(string itemType, string skill, string prefab)
        {
            foreach (var w in StoreUnits.Words(prefab)) foreach (var n in NoHaft) if (string.Equals(w, n, StringComparison.OrdinalIgnoreCase)) return EndRule.None;
            if (itemType == "Shield") return skill == "Blocking" ? EndRule.NarrowDown : skill == "Knives" ? EndRule.GripUp : Array.IndexOf(HaftSkills, skill) >= 0 ? EndRule.HeadUp : EndRule.None;   // a javelin or knife for the other hand has the type of a shield, not its shape
            if (Array.IndexOf(Held, itemType) < 0 || skill == "Unarmed") return EndRule.None;
            if (skill == "Bows") return EndRule.None;
            if (skill == "Swords" && itemType != "Tool" && itemType != "Torch" || skill == "Knives") return EndRule.GripUp;   // Swords is also the default of a thing with no skill of its own
            return itemType == "Bow" && skill != "Crossbows" ? EndRule.None : EndRule.HeadUp;
        }
        static readonly string[] HaftSkills = { "Spears", "Polearms", "Axes", "Clubs", "Pickaxes" };
        static readonly string[] Held = { "OneHandedWeapon", "TwoHandedWeapon", "TwoHandedWeaponLeft", "Bow", "Tool", "Torch", "Attach_Atgeir" };

        // The end (-1 the low one, +1 the high one along the long axis) nearer the grip; 0 = held near its middle.
        // A squat thing (its long side under Squat times the next) says less by its ends: it must be held further off, and its outline is not asked.
        public const float GripClear = 0.15f, GripClearSquat = 0.2f, Squat = 1.5f;
        public static int GripEnd(float lo, float hi, float grip, bool squat = false)
        {
            float off = grip - (lo + hi) / 2f;
            return hi <= lo || Math.Abs(off) < (squat ? GripClearSquat : GripClear) * (hi - lo) ? 0 : off < 0f ? -1 : 1;
        }

        // The end whose outline (across the long axis) is clearly the larger, from the model's points (x, y, z triples); 0 = alike, or no points.
        // A head sits in the outer quarter; of a shield the tip itself is asked.
        public const float Quarter = 0.25f, Tip = 0.12f, Clear = 1.5f;
        public static int BroadEnd(IReadOnlyList<float> p, int axis, float slice)
        {
            if (p == null || p.Count < 24) return 0;
            float lo = float.MaxValue, hi = float.MinValue;
            for (int i = axis; i < p.Count; i += 3) { lo = Math.Min(lo, p[i]); hi = Math.Max(hi, p[i]); }
            float a = Outline(p, axis, lo, lo + slice * (hi - lo)), b = Outline(p, axis, hi - slice * (hi - lo), hi);
            return a >= Clear * b && a > 0f ? -1 : b >= Clear * a && b > 0f ? 1 : 0;
        }
        static float Outline(IReadOnlyList<float> p, int axis, float from, float to)
        {
            int u = (axis + 1) % 3, v = (axis + 2) % 3; float u0 = float.MaxValue, u1 = float.MinValue, v0 = float.MaxValue, v1 = float.MinValue; bool any = false;
            for (int i = 0; i + 2 < p.Count; i += 3) if (p[i + axis] >= from - 1e-6f && p[i + axis] <= to + 1e-6f) { any = true; u0 = Math.Min(u0, p[i + u]); u1 = Math.Max(u1, p[i + u]); v0 = Math.Min(v0, p[i + v]); v1 = Math.Max(v1, p[i + v]); }
            return any ? Math.Max(u1 - u0, v1 - v0) : 0f;
        }

        // One part by its own points (x, y, z triples in the frame of its own mesh, at its drawn scale): the way its broad end points in the look's frame, by
        // the part's turn (rows, 3 x 3). Its outer quarters are asked first, then its halves (a guard sits a third of the way up a sword). Null = alike.
        public static float[] PartHead(IReadOnlyList<float> p, float[] turn)
        {
            if (p == null || p.Count < 24) return null;
            var d = new float[3];
            for (int k = 0; k < 3; k++) { float lo = float.MaxValue, hi = float.MinValue; for (int i = k; i < p.Count; i += 3) { lo = Math.Min(lo, p[i]); hi = Math.Max(hi, p[i]); } d[k] = hi - lo; }
            int ax = d[0] >= d[1] && d[0] >= d[2] ? 0 : d[1] >= d[2] ? 1 : 2, e = BroadEnd(p, ax, Quarter); if (e == 0) e = BroadEnd(p, ax, 0.5f);
            return e == 0 ? null : new[] { e * turn[ax], e * turn[3 + ax], e * turn[6 + ax] };
        }
        // The end all parts that speak point their broad ends to; 0 = none speaks, they lie across the axis, or they point apart (a pair laid head to tail).
        public const float Along = 0.5f;
        public static int PartsEnd(IReadOnlyList<float[]> heads, int axis)
        {
            int end = 0;
            if (heads != null) foreach (var h in heads)
            {
                if (h == null) continue;
                int e = h[axis] >= Along ? 1 : h[axis] <= -Along ? -1 : 0;
                if (e == 0 || (end != 0 && e != end)) return 0;
                end = e;
            }
            return end;
        }

        // Whether a kind is held with its head behind the fist: the game's own spears, told by their attack (another mod's spear swung like an axe is not), and a
        // javelin for the other hand (type Shield), held to be thrown (all six measured ones).
        public static bool Reversed(string skill, string attack, string itemType = null) => skill == "Spears" && (itemType == "Shield" || attack != null && attack.StartsWith("spear", StringComparison.OrdinalIgnoreCase));

        // At least this many times as long as broad, a "shield" is a blade or a stave: the measured shields reach 2.6, the parrying daggers start at 3.3.
        public const float Slender = 3f;

        // What is known of one model, all in the frame it is drawn in. Null = not known.
        public struct Model
        {
            public float[] Lo, Hi;                    // its box
            public float[] Grip, Forward;             // the hand's place; the way the joint's +z points
            public float[] Ground;                    // the way the prefab's own +z points; only of a thing bound to the body
            public bool Reversed;
            public IReadOnlyList<float> Points;       // x, y, z triples
            public IReadOnlyList<float[]> PartHeads;  // PartHead of each part
        }

        // The end of the long axis that belongs up; 0 = not known, or no rule.
        public static int UpEnd(EndRule rule, Model m)
        {
            if (rule == EndRule.None) return 0;
            float[] lo = m.Lo, hi = m.Hi; int ax = ShownOrient.HungAxis(hi[0] - lo[0], hi[1] - lo[1], hi[2] - lo[2]);
            float len = hi[ax] - lo[ax], next = Math.Max(hi[(ax + 1) % 3] - lo[(ax + 1) % 3], hi[(ax + 2) % 3] - lo[(ax + 2) % 3]);
            int Way(float[] v) => v == null ? 0 : v[ax] >= Along ? 1 : v[ax] <= -Along ? -1 : 0;
            int fore = Way(m.Forward);
            // A shield by its outline. Points that say "alike" leave it as it is; none to read: held upright, the joint's +z is up.
            if (rule == EndRule.NarrowDown && len >= Slender * next)
            {
                // No shield by its shape. The hand's end, else the end behind the joint's direction, is the hilt; a clearly broader OTHER end is a head.
                int hilt = m.Grip == null ? 0 : GripEnd(lo[ax], hi[ax], m.Grip[ax]); if (hilt == 0) hilt = -fore;
                if (hilt != 0) return BroadEnd(m.Points, ax, Quarter) == -hilt ? -hilt : hilt;   // nothing known of the hand: by its outline, below
            }
            if (rule == EndRule.NarrowDown) return m.Points != null && m.Points.Count >= 24 ? BroadEnd(m.Points, ax, Tip) : fore;
            bool squat = len < Squat * next; int up = rule == EndRule.GripUp ? -1 : 1;   // up = whether the head is up
            int hand = m.Grip == null ? 0 : GripEnd(lo[ax], hi[ax], m.Grip[ax], squat);
            if (hand != 0) return -hand * up;
            // The broad end is a head, or a sword's guard: the end that belongs up either way.
            int broad = squat ? 0 : BroadEnd(m.Points, ax, Quarter); if (broad == 0 || m.Forward == null) { int parts = PartsEnd(m.PartHeads, ax); if (parts != 0) broad = parts; }
            return broad != 0 ? broad : m.Forward != null ? (m.Reversed ? -fore : fore) * up : rule == EndRule.HeadUp ? Way(m.Ground) : 0;
        }
    }

    // A material the game would draw magenta: none at all, one without a shader, Unity's own error shader, or a shader this graphics card cannot run.
    // Null = it can be drawn; else what is wrong, for the log.
    public static class DrawableMaterial
    {
        public const string ErrorShader = "Hidden/InternalErrorShader";
        public static string Fault(bool material, string shader, bool supported)
            => !material ? "no material" : string.IsNullOrEmpty(shader) ? "no shader" : shader == ErrorShader ? "the error shader" : !supported ? "shader '" + shader + "' not supported here" : null;
        public static string Line(string prefab, string part, string fault)
            => $"Shown contents: '{prefab}' would be drawn magenta or as a bare effect (part '{part}': {fault}); it is shown as a small crate with its picture.";
    }
}
