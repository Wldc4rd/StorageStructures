// FOLDED GARMENTS, as pure logic (no Unity; tests/R9Tests.cs). READ from the game's own code (VisEquipment.SetChestEquipped /
// SetLegEquipped / AttachArmor): a worn chest or legs piece is a TEXTURE painted on the player's body mesh (the body material's
// _ChestTex / _LegsTex, taken from the item's armour material) plus any "attach_*" children of the item prefab put on the body's
// bones; those children are inactive in the prefab. The item's DROP model (what a shown copy is built from) is whatever renderers
// are enabled in the prefab: for chest, legs and cape pieces a generic bundle mesh shared by many kinds (the size log measures the
// same box for every legs kind and every cape kind), with no part of the garment's real colour in it. So such a copy hung from a peg
// is a dark placeholder, not the garment. Honest fallback: a kind whose worn look lives in its armour material or an attach_skin
// child (and whose type is a body garment: chest, legs, shoulder) is shown FOLDED: a small flat stack of cloth slabs on a plank under
// the pegs, tinted from the armour texture's average colour (or the icon's; a neutral cloth when neither can be read), never darker
// than MinBright. Helmets, and pieces with a real drop mesh of their own, keep their peg. Seeded (ScrollRack.Seed / Jit): the same on
// every client, nothing moves on a redraw.
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public static class GarmentFold
    {
        public static readonly string[] BodyTypes = { "Chest", "Legs", "Shoulder" };
        // A lower, wider stack than at first (thinner slabs, a larger footprint): a bundle of cloth, not a ream of paper.
        public const float SlabT = 0.022f, PlankT = 0.02f;
        public const float StackMaxA = 0.32f, StackMaxC = 0.24f;   // a folded garment's footprint along and across the run (metres)
        public const float Nudge = 0.015f, Turn = 8f;              // per-slab seeded offset and turn
        // Brightness: never black, and never brighter than the plank it lies on by more than OverPlankMax (the board's albedo is taken as
        // PlankAlbedo, an assumed mid wood; MaxBright = PlankAlbedo x OverPlankMax is the bound the tint is held to).
        public const float MinBright = 0.30f, PlankAlbedo = 0.50f, OverPlankMax = 1.4f, MaxBright = 0.70f;
        // The fold line between two layers: a thin, darker slab at their junction, a little wider than the layers so it shows at the edge
        // (a shadow in the fold); one shared dark cloth colour, FoldDark of the neutral cloth.
        public const float FoldT = 0.005f, FoldOut = 0.004f, FoldDark = 0.45f;
        // Per-kind cloth materials (the tint is baked into each one's small texture, since a property-block colour is not read by every
        // shader): at most KindMaterialsMax a session; a kind past the bound takes the one shared neutral cloth. The baked texture is
        // BakeSize x BakeSize pixels of the one tint.
        public const int KindMaterialsMax = 48, BakeSize = 2;
        public const float ClothR = 0.45f, ClothG = 0.40f, ClothB = 0.33f;   // the neutral cloth when no colour can be read
        public const int MinSlabs = 2, MaxSlabs = 3;
        public const string PlankPart = Layout.FallbackRoof;

        // Whether a kind is shown folded: the switch on, a body garment by the game's item type, and its worn look held in an armour
        // material or an attach_skin child (so the drop model is a placeholder). Anything else keeps the peg.
        public static bool Folded(string itemType, bool hasArmorMaterial, bool hasAttachSkin, bool on)
            => on && itemType != null && Array.IndexOf(BodyTypes, itemType) >= 0 && (hasArmorMaterial || hasAttachSkin);

        // How many slabs a stack shows: two for a kind of one copy, three for more (a count a player cannot read).
        public static int Slabs(int models) => models > 1 ? MaxSlabs : MinSlabs;

        // The cloth tint from an average colour (null = none read): brightened so its strongest channel is at least MinBright, dimmed so
        // it is at most MaxBright; the neutral cloth when nothing was read or the colour is black.
        public static (float r, float g, float b) Tint(float? r, float? g, float? b)
        {
            if (r == null || g == null || b == null) return (ClothR, ClothG, ClothB);
            float cr = Math.Max(0f, r.Value), cg = Math.Max(0f, g.Value), cb = Math.Max(0f, b.Value);
            float m = Math.Max(cr, Math.Max(cg, cb));
            if (m <= 1e-4f) return (ClothR, ClothG, ClothB);
            float k = m < MinBright ? MinBright / m : m > MaxBright ? MaxBright / m : 1f;
            return (Math.Min(1f, cr * k), Math.Min(1f, cg * k), Math.Min(1f, cb * k));
        }

        static (bool alongX, float f, float len, float dep) Frame(float sx, float sz, float faceYaw)
        {
            bool alongX = CabinetArrange.RunAlongX(faceYaw);
            double r = faceYaw * Math.PI / 180.0;
            float f = alongX ? (float)Math.Round(Math.Cos(r)) : (float)Math.Round(Math.Sin(r));
            if (f == 0f) f = 1f;
            return (alongX, f, alongX ? sx : sz, alongX ? sz : sx);
        }

        public struct At { public float a, c, sa, sc; }
        // The plank's place in the cell (relative to the cell's centre; the cell box sx x sy x sz, its floor at -sy/2): toward the front
        // of the cell (under the peg pole's side), a seeded nudge along the run, a little larger than the stack.
        public static At PlankPlace(float sx, float sy, float sz, float faceYaw, uint seed)
        {
            var (_, f, len, dep) = Frame(sx, sz, faceYaw);
            float sa = Math.Min(len * 0.92f, StackMaxA + 0.04f), sc = Math.Min(dep * 0.55f, StackMaxC + 0.04f);
            float a = 0.6f * (len - sa) / 2f * ScrollRack.Jit(seed, 60);
            float c = f * Math.Max(0f, dep / 2f - sc / 2f - 0.03f - 0.02f * (0.5f + 0.5f * ScrollRack.Jit(seed, 61)));
            return new At { a = a, c = c, sa = sa, sc = sc };
        }

        public static PartBox Plank(float sx, float sy, float sz, float faceYaw, uint seed)
        {
            var (ax, _, _, _) = Frame(sx, sz, faceYaw);
            var p = PlankPlace(sx, sy, sz, faceYaw, seed);
            float u = -sy / 2f + PlankT / 2f;
            return ax ? new PartBox { Name = PlankPart, Fit = Fit.Panel, Cx = p.a, Cy = u, Cz = p.c, Sx = p.sa, Sy = PlankT, Sz = p.sc }
                      : new PartBox { Name = PlankPart, Fit = Fit.Panel, Cx = p.c, Cy = u, Cz = p.a, Sx = p.sc, Sy = PlankT, Sz = p.sa };
        }

        // The slabs of one folded garment: `slabs` boxes on the plank, each a little smaller than the one under it, nudged and turned from
        // the seed, every box inside the cell and on the plank. Sizes in footprint axes (Sx/Sz follow the run), Yaw the slab's turn.
        // THE CLOTH SHADER'S SOURCE, chosen by an explicit check. The first material was cloned from the first MeshRenderer found under
        // the board piece, inactive children included; that was the piece's snow-cover renderer (the game switches it on when snow
        // builds up), whose shader draws its own white and reads no tint, so every slab drew plain white. Now, over the piece's
        // renderers in order, the first whose renderer and parent names do not say snow (Layout.IsSnowMesh, as every mesh reader here),
        // whose shader name does not contain "Snow", and whose shader has _MainTex and _Color; failing that the first non-snow one with
        // _MainTex; else none (-1: pegs are used and the log says so).
        public struct MatCandidate { public string Renderer, Parent, Shader; public bool HasMainTex, HasColor; }
        public static bool SnowShader(string shaderName) => (shaderName ?? "").IndexOf("snow", StringComparison.OrdinalIgnoreCase) >= 0;
        public static int PickClothSource(IReadOnlyList<MatCandidate> cands)
        {
            if (cands == null) return -1;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < cands.Count; i++)
                {
                    var c = cands[i];
                    if (Layout.IsSnowMesh(c.Renderer, c.Parent) || SnowShader(c.Shader) || !c.HasMainTex) continue;
                    if (pass == 0 && !c.HasColor) continue;
                    return i;
                }
            return -1;
        }

        // Whether a kind may have its own baked material (count = kind materials made so far), else the shared neutral cloth.
        public static bool OwnMaterial(int madeSoFar) => madeSoFar < KindMaterialsMax;

        // The baked texture's pixels for a tint: BakeSize x BakeSize of the one colour (row-major r, g, b per pixel).
        public static float[][] Bake(float r, float g, float b)
        {
            var px = new float[BakeSize * BakeSize][];
            for (int i = 0; i < px.Length; i++) px[i] = new[] { r, g, b };
            return px;
        }

        // The fold line's colour: the neutral cloth darkened by FoldDark (one shared material for every fold line).
        public static (float r, float g, float b) FoldColour() => (ClothR * FoldDark, ClothG * FoldDark, ClothB * FoldDark);

        // The dev line naming a kind's tint and where it came from ("armour texture", "icon", "neutral"), and the kind-material count.
        public static string TintLine(string prefab, float r, float g, float b, string source, int kindMaterials)
            => string.Format(System.Globalization.CultureInfo.InvariantCulture, "Shown fold tint: '{0}' {1:F2},{2:F2},{3:F2} from {4} ({5} of {6} kind materials).", prefab, r, g, b, source, kindMaterials, KindMaterialsMax);

        // How many fold lines a stack shows: ONE, under the top layer (a line at every junction put the full warehouse's renderer rise
        // over its bound; the layers' differing sizes and turns mark the other junctions).
        public static int Lines(int slabs) => Math.Max(MinSlabs, Math.Min(MaxSlabs, slabs)) >= 2 ? 1 : 0;

        // The fold line of a stack (from Stack): between the top layer and the one under it, a slab FoldT thick centred on their
        // junction, as wide as the larger of the two plus FoldOut each side, the lower layer's turn and the mean of their centres.
        public static List<CopyBox> FoldLines(List<CopyBox> stack)
        {
            var L = new List<CopyBox>();
            if (stack == null) return L;
            for (int k = stack.Count - 2; k >= 0 && k == stack.Count - 2; k--)
            {
                var lo = stack[k]; var hi = stack[k + 1];
                float top = lo.Cy + lo.Sy / 2f;
                L.Add(new CopyBox { Cx = (lo.Cx + hi.Cx) / 2f, Cy = top, Cz = (lo.Cz + hi.Cz) / 2f,
                    Sx = Math.Max(lo.Sx, hi.Sx) + 2f * FoldOut, Sy = Math.Min(FoldT, lo.Sy / 2f), Sz = Math.Max(lo.Sz, hi.Sz) + 2f * FoldOut, Yaw = lo.Yaw });
            }
            return L;
        }

        public static List<CopyBox> Stack(int slabs, float sx, float sy, float sz, float faceYaw, uint seed)
        {
            var L = new List<CopyBox>();
            if (sx <= 0f || sy <= 0f || sz <= 0f) return L;
            slabs = Math.Max(MinSlabs, Math.Min(MaxSlabs, slabs));
            var (ax, _, _, _) = Frame(sx, sz, faceYaw);
            var p = PlankPlace(sx, sy, sz, faceYaw, seed);
            float sa0 = p.sa - 0.04f, sc0 = p.sc - 0.04f;
            float t = Math.Min(SlabT, (sy - PlankT) / (slabs + 1));
            float floor = -sy / 2f + PlankT;
            for (int k = 0; k < slabs; k++)
            {
                float shrink = 1f - 0.08f * k;
                float sa = sa0 * shrink, sc = sc0 * shrink;
                float room = Math.Min((p.sa - sa) / 2f, (p.sc - sc) / 2f);
                float na = Math.Min(room, Nudge) * ScrollRack.Jit(seed, 70 + k), nc = Math.Min(room, Nudge) * ScrollRack.Jit(seed, 80 + k);
                float yaw = Turn * ScrollRack.Jit(seed, 90 + k);
                float u = floor + t * k + t / 2f;
                L.Add(ax ? new CopyBox { Cx = p.a + na, Cy = u, Cz = p.c + nc, Sx = sa, Sy = t, Sz = sc, Yaw = yaw }
                         : new CopyBox { Cx = p.c + nc, Cy = u, Cz = p.a + na, Sx = sc, Sy = t, Sz = sa, Yaw = yaw });
            }
            return L;
        }
    }
}
