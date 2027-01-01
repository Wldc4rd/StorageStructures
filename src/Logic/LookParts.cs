// real-r4 step 5. WHICH PARTS OF AN ITEM'S DROP MODEL A SHOWN COPY KEEPS, as pure logic (no Unity; tests/R4Tests.cs).
// READ (src/Display/ItemLook.cs Read): a copy is built ONLY from MeshRenderer + MeshFilter and SkinnedMeshRenderer meshes; particle
// systems, trails, lines, lights, animators and audio are never added to a copy (no component of the prefab is copied). So no live
// effect can run on a shelf. What CAN be copied is a MESH that belongs to an effect: a glow shell, a flare or halo quad, a shadow
// or ground-decal plane a modded drop carries under itself. Rule: a renderer whose own name, or the name of a parent below the
// prefab's root, is an effect name (EffectWords, whole word in a name split at '_', ' ', '-', '.', '(' and case changes) is not
// copied; and if that would leave the look with no part at all, every part is kept (never worse: nothing that was shown vanishes).
using System;
using System.Collections.Generic;

namespace StorageStructures.Logic
{
    public static class LookParts
    {
        public static readonly string[] EffectWords = { "fx", "vfx", "sfx", "effect", "effects", "glow", "flare", "halo", "shadow", "blob", "decal", "projector", "particle", "particles", "sparkle", "sparks", "aura", "beam", "trail" };

        // The words of a transform name: split at separators and at lower->upper case changes ("GlowFX" -> glow, fx).
        public static List<string> Words(string name)
        {
            var L = new List<string>();
            if (string.IsNullOrEmpty(name)) return L;
            var cur = new System.Text.StringBuilder();
            for (int i = 0; i < name.Length; i++)
            {
                char ch = name[i];
                bool sep = !char.IsLetterOrDigit(ch);
                bool caseBreak = i > 0 && char.IsUpper(ch) && char.IsLower(name[i - 1]);
                if ((sep || caseBreak) && cur.Length > 0) { L.Add(cur.ToString().ToLowerInvariant()); cur.Clear(); }
                if (!sep) cur.Append(ch);
            }
            if (cur.Length > 0) L.Add(cur.ToString().ToLowerInvariant());
            return L;
        }

        public static bool IsEffectName(string name)
        {
            foreach (var w in Words(name)) foreach (var e in EffectWords) if (w == e) return true;
            return false;
        }

        // `chain` = the renderer's own name first, then each parent's name up to (not including) the prefab root.
        public static bool IsEffectPart(IReadOnlyList<string> chain)
        {
            if (chain == null) return false;
            foreach (var n in chain) if (IsEffectName(n)) return true;
            return false;
        }

        // Which of a look's parts are kept: those not effect parts; all of them when none would be left.
        public static bool[] Keep(IReadOnlyList<IReadOnlyList<string>> chains, bool on)
        {
            int n = chains?.Count ?? 0;
            var keep = new bool[n];
            int kept = 0;
            for (int i = 0; i < n; i++) { keep[i] = !on || !IsEffectPart(chains[i]); if (keep[i]) kept++; }
            if (kept == 0) for (int i = 0; i < n; i++) keep[i] = true;
            return keep;
        }

        // SHEETS AND FAULTS. What a part is called says only so much: a ground glow, a shadow blob or a flare can have any name. What it IS can be read: a flat mesh, and the material it is
        // drawn with. A shown copy leaves out
        // - a part with a material the game would draw magenta (DrawableMaterial.Fault);
        // - a flat part drawn with an effect shader (EffectShader: particles, additive, glow, decal ...);
        // - a flat part that lies at the model's foot, blended, glowing or unlit, and as broad as all the rest: a glow on the ground.
        // A map, a leaf or a feather is flat too, but drawn as a solid thing, or not under another one: it stays. When nothing is left, or the largest solid part is one that cannot be
        // drawn (a haft without its blade), the kind is shown as a closed crate with its picture.
        public sealed class Seen
        {
            public float[] Own, Lo, Hi;        // its size along its own axes as drawn; its box in the model's frame (y up)
            public string Shader, Fault;       // Fault: why it would be drawn magenta; null = it would not
            public bool Blended, Glows;        // drawn over what is behind it (render queue 3000 and up); a glow colour that is not black
        }
        public const float FlatShare = 0.08f, FootShare = 0.25f, BroadShare = 0.9f;
        public static readonly string[] ShaderWords = { "additive", "distortion", "distort", "heat", "multiply" };   // beside EffectWords
        public static bool EffectShader(string shader)
        {
            foreach (var w in Words(shader)) { if (Array.IndexOf(ShaderWords, w) >= 0) return true; foreach (var e in EffectWords) if (w == e && e != "blob") return true; }   // Custom/Blob is the skin of a creature
            return false;
        }
        static float Mid(float[] s) => s[0] + s[1] + s[2] - Math.Max(s[0], Math.Max(s[1], s[2])) - Math.Min(s[0], Math.Min(s[1], s[2]));
        public static bool Flat(Seen p) => Math.Min(p.Own[0], Math.Min(p.Own[1], p.Own[2])) <= FlatShare * Mid(p.Own);
        static bool GroundGlow(IReadOnlyList<Seen> parts, bool[] keep, int i)
        {
            var p = parts[i]; if (!p.Blended && !p.Glows && !Words(p.Shader).Contains("unlit")) return false;
            if (p.Hi[1] - p.Lo[1] > 2f * FlatShare * Math.Min(p.Hi[0] - p.Lo[0], p.Hi[2] - p.Lo[2])) return false;   // it does not lie
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue; bool any = false;
            for (int k = 0; k < parts.Count; k++) if (k != i && keep[k] && !Flat(parts[k])) { any = true; var q = parts[k]; x0 = Math.Min(x0, q.Lo[0]); x1 = Math.Max(x1, q.Hi[0]); y0 = Math.Min(y0, q.Lo[1]); y1 = Math.Max(y1, q.Hi[1]); z0 = Math.Min(z0, q.Lo[2]); z1 = Math.Max(z1, q.Hi[2]); }
            return any && (p.Lo[1] + p.Hi[1]) / 2f <= y0 + FootShare * (y1 - y0) && p.Hi[0] - p.Lo[0] >= BroadShare * (x1 - x0) && p.Hi[2] - p.Lo[2] >= BroadShare * (z1 - z0);
        }
        // `keep` = what the names left (Keep); it is taken down further here. Returns why the kind cannot be shown by its model; null = it can.
        public static string Drop(IReadOnlyList<Seen> parts, bool[] keep, out int faulty)
        {
            faulty = -1; int n = parts.Count, big = -1; float vol = -1f; if (n == 0) return null;
            for (int i = 0; i < n; i++) if (keep[i] && !Flat(parts[i])) { float v = parts[i].Own[0] * parts[i].Own[1] * parts[i].Own[2]; if (v > vol) { vol = v; big = i; } }
            var flat = new bool[n]; for (int i = 0; i < n; i++) flat[i] = keep[i] && ((Flat(parts[i]) && EffectShader(parts[i].Shader)) || GroundGlow(parts, keep, i));
            bool any = false; int sheet = -1;
            for (int i = 0; i < n; i++)
            {
                if (!keep[i]) continue;
                if (parts[i].Fault != null) { keep[i] = false; if (faulty < 0 || i == big) faulty = i; } else if (flat[i]) { keep[i] = false; sheet = i; } else any = true;
            }
            if (big >= 0 && !keep[big] && parts[big].Fault != null) return parts[big].Fault;
            if (any) return null;
            if (faulty < 0) faulty = sheet;
            return faulty < 0 ? null : parts[faulty].Fault ?? "a flat effect sheet and nothing else";
        }
    }
}
