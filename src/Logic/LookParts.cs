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
    }
}
