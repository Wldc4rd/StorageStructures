// TWIN WEAPONS, as pure logic (no Unity; tests/R14Tests.cs). The game attaches an item to ONE joint (VisEquipment.AttachItem); one item is seen in both
// hands only when its worn mesh is an "attach_skin" bound to the body's bones, and it is swung with a dual attack animation. Such a mesh has no free
// model, so the shown copy comes from the ground model, which may hold both weapons or only one. IsPair says from the item's own data whether the game
// draws the kind in both hands; Holds says how many the model holds; a model that holds one is shown twice, side by side (Placed), so the pair's own size
// picks its rack. Never a list of names.
using System;
using System.Collections.Generic;
using System.Linq;

namespace StorageStructures.Logic
{
    public static class TwinWeapons
    {
        public static readonly string[] HeldTypes = { "OneHandedWeapon", "TwoHandedWeapon", "TwoHandedWeaponLeft", "Tool" };
        static bool Dual(string s) => s != null && s.IndexOf("dual", StringComparison.OrdinalIgnoreCase) >= 0;

        // itemType, animationState, attack, secondary: the names in the item's shared data; skin: its worn mesh is bound to the body.
        public static bool IsPair(string itemType, string animationState, string attack, string secondary, bool skin)
            => Array.IndexOf(HeldTypes, itemType) >= 0 && (skin || Dual(animationState) || Dual(attack) || Dual(secondary));

        // One part (or one triangle) of the model as an interval along the model's broad axis and along its long axis.
        public struct Span { public float A0, A1, L0, L1; }
        public const float Like = 0.75f, LongShare = 0.6f, GapShare = 0.02f, BroadShare = 0.45f;

        // How many weapons the model holds. Two when it has exactly two like long parts; or when its triangles fall into two like halves with clear air
        // between them along the broad axis; or when it is broad for its length (two weapons laid across each other). Else one. `triangles` null = the
        // game keeps the mesh unreadable: parts and breadth only.
        public static int Holds(IReadOnlyList<Span> parts, IReadOnlyList<Span> triangles, float broad, float len)
        {
            if (len <= 0f) return 1;
            var big = (parts ?? new Span[0]).Where(p => p.L1 - p.L0 >= LongShare * len).ToList();
            if (big.Count == 2 && Alike(big[0].L1 - big[0].L0, big[1].L1 - big[1].L0) && Alike(big[0].A1 - big[0].A0, big[1].A1 - big[1].A0)) return 2;
            if (broad >= BroadShare * len) return 2;
            if (triangles == null || triangles.Count < 8) return 1;
            var t = triangles.OrderBy(x => x.A0).ToList(); float end = t[0].A1; int cut = -1, cuts = 0;
            for (int i = 1; i < t.Count; i++) { if (t[i].A0 > end + GapShare * broad) { cut = i; cuts++; } end = Math.Max(end, t[i].A1); }
            if (cuts != 1) return 1;
            float Len(IEnumerable<Span> s) => s.Max(x => x.L1) - s.Min(x => x.L0);
            var one = t.Take(cut).ToList(); var two = t.Skip(cut).ToList();
            return Len(one) >= LongShare * len && Len(two) >= LongShare * len && Alike(Len(one), Len(two)) && Alike(one.Max(x => x.A1) - one.Min(x => x.A0), two.Max(x => x.A1) - two.Min(x => x.A0)) ? 2 : 1;
        }
        static bool Alike(float a, float b) => Math.Min(a, b) >= Like * Math.Max(a, b);

        // The model's axes by size: the longest, the broad one and the thinnest (0 x, 1 y, 2 z).
        public static (int len, int broad, int thin) Axes(float x, float y, float z)
        {
            var o = new[] { (x, 0), (y, 1), (z, 2) }.OrderByDescending(a => a.Item1).ThenBy(a => a.Item2).Select(a => a.Item2).ToArray();
            return (o[0], o[1], o[2]);
        }

        // The matrix (3 x 4, rows) of a part of the first (which 0) or second (1) weapon of a pair made from one model with this middle and size: moved half a
        // breadth to its side; the second turned half round about its length, so the two mirror each other as a pair does. A true turn, never a mirror.
        public const float Gap = 0.02f;
        public static float[] Placed(float[] m, float[] mid, float[] size, int which)
        {
            var (len, broad, _) = Axes(size[0], size[1], size[2]);
            var q = (float[])m.Clone(); float shift = (size[broad] + Gap) / 2f * (which == 0 ? -1f : 1f);
            if (which == 1) for (int r = 0; r < 3; r++) if (r != len) { for (int c = 0; c < 3; c++) q[r * 4 + c] = -m[r * 4 + c]; q[r * 4 + 3] = 2f * mid[r] - m[r * 4 + 3]; }
            q[broad * 4 + 3] += shift;
            return q;
        }
    }
}
