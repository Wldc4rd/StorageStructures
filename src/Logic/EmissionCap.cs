// THE EMISSION CAP on shown copies, as pure logic (no Unity; tests/R9Tests.cs). READ (src/Display/ItemLook.cs Build): a shown copy
// is only ever a MeshFilter and a MeshRenderer with the item's own shared materials; no Light, ParticleSystem or any other component
// of the prefab is copied, so no copy carries a light or a particle effect (nothing to remove: said plainly). What a copy DOES keep
// is its material's EMISSION (the standard shader's _EmissionColor under the _EMISSION keyword, or the game's own _EmissiveColor),
// which draws at full strength in a dark room: a white bar pile or a red core glows far brighter than its lit neighbours. The cap:
// each emissive material's own emission colour, scaled by [Display] Emission cap (0..1; 0 = no glow, 1 = as the game has it), set
// on the renderer through a MaterialPropertyBlock, so no material is duplicated and unlit kinds get no block at all.
using System;
using System.Collections.Generic;
using System.Linq;

namespace StorageStructures.Logic
{
    public static class EmissionCap
    {
        public const float Default = 0.25f;
        public const string EmissionProp = "_EmissionColor", EmissiveProp = "_EmissiveColor";
        public static readonly string[] Props = { EmissionProp, EmissiveProp };

        // The cap as a factor: clamped to 0..1; a cap of exactly 1 means "leave the material alone".
        public static float Factor(float cap) => Math.Max(0f, Math.Min(1f, cap));
        public static bool Active(float cap) => Factor(cap) < 1f - 1e-6f;

        // Whether a material's emission colour needs a block: only when the cap is active and the colour is not already black (an unlit
        // kind keeps batching with no block).
        public static bool Needs(float cap, float r, float g, float b) => Active(cap) && (r > 1e-4f || g > 1e-4f || b > 1e-4f);

        // The capped colour: each channel times the factor (HDR values above 1 scale the same way; never negative).
        public static (float r, float g, float b) Scale(float cap, float r, float g, float b)
        {
            float f = Factor(cap);
            return (Math.Max(0f, r) * f, Math.Max(0f, g) * f, Math.Max(0f, b) * f);
        }

        // Which kinds carry an emissive material: counted per kind (not per copy) for the dev line. `emissive` = any of the kind's
        // materials has a non-black emission colour under a property the shader has.
        public static string CountLine(int emissiveKinds, int kinds, float cap)
            => string.Format(System.Globalization.CultureInfo.InvariantCulture, "Shown emission: {0} of {1} kinds carry an emissive material (capped to {2:F2} of the game's value); lights and particle effects on copies: 0 (never copied).", emissiveKinds, kinds, Factor(cap));

        // Which colour-typed shader properties the cap covers: every one whose name contains "Emis" or "Glow" (walked over the shader's
        // own property list by type, not a fixed list: the game's shaders carry _EmissionColor, _EmissiveColor and _EdgeGlow among
        // others, and a modded shader may name its glow as it likes).
        public static bool IsGlowProp(string name)
            => name != null && (name.IndexOf("emis", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("glow", StringComparison.OrdinalIgnoreCase) >= 0);

        // The glow properties among a shader's colour-typed property names, in the shader's order.
        public static List<string> GlowProps(IReadOnlyList<string> colourProps)
        {
            var L = new List<string>();
            if (colourProps != null) foreach (var n in colourProps) if (IsGlowProp(n)) L.Add(n);
            return L;
        }
    }

    // THE BRIGHTNESS CAP: what the emission cap cannot reach. A copy whose brightness is its ALBEDO (a near-white main texture, or a
    // main colour over 1 in a channel on a shader that multiplies it in) is bright in a dark room under the game's bloom with no
    // emission at all; nor can either cap reach the room's own lights. [Display] Brightness cap (0..1; 1 = off): a shown copy whose
    // brightness (its main colour's strongest channel times the measured average of its main texture, 1 when there is none) is over
    // the cap has its main colour scaled so that product equals the cap, through the same per-material property block.
    public static class BrightCap
    {
        public const float Default = 0.6f;
        public const int TexturesMax = 200;   // texture averages measured a session (one 16x16 readback each), then 1 is assumed
        public static float Factor(float cap) => Math.Max(0f, Math.Min(1f, cap));
        public static bool Active(float cap) => Factor(cap) < 1f - 1e-6f;
        // The brightness of a material: its main colour's strongest channel times its texture's average (1 without a texture).
        public static float Brightness(float r, float g, float b, float? texAverage)
            => Math.Max(0f, Math.Max(r, Math.Max(g, b))) * (texAverage ?? 1f);
        public static bool Needs(float cap, float brightness) => Active(cap) && brightness > Factor(cap) + 1e-4f;
        // The factor the main colour is scaled by so the brightness equals the cap (1 when nothing is needed).
        public static float Scale(float cap, float brightness) => Needs(cap, brightness) ? Factor(cap) / brightness : 1f;
        // Whether a texture average may still be measured (the bound).
        public static bool MayMeasure(int measuredSoFar) => measuredSoFar < TexturesMax;

        // The "Shown bright detail:" trigger: a kind whose first material has a non-black glow-named colour, a shader not named like the
        // standard one, a main colour over 1 in a channel, or an emission map.
        public static bool StandardLike(string shaderName) => shaderName != null && shaderName.IndexOf("standard", StringComparison.OrdinalIgnoreCase) >= 0;
        public static bool Suspicious(bool glowNonBlack, string shaderName, float r, float g, float b, bool emissionMap)
            => glowNonBlack || !StandardLike(shaderName) || r > 1f + 1e-4f || g > 1f + 1e-4f || b > 1f + 1e-4f || emissionMap;

        // The line FORCED whatever Suspicious says, from the cap pass where the FINAL colour is known: the copy's brightness after the
        // cap (main colour as drawn x texture average) is still over the cap; or the material has no main colour the cap can reach
        // (texAverage null stands for "no _Color or no texture" here when hasColor is false); or the texture could not be measured
        // (texAverage null) while the main colour alone is over the cap. Never with the cap off.
        public static bool ForceDetail(bool hasColor, float? texAverage, float finalBrightness, float cap)
        {
            if (!Active(cap)) return false;
            if (!hasColor) return true;
            if (texAverage == null) return finalBrightness > Factor(cap) + 1e-4f;
            return finalBrightness > Factor(cap) + 1e-4f;
        }

        // Float properties named like metal, gloss or smooth: a reflective surface reads bright under the sky with a dark albedo,
        // which no colour cap reaches; they are listed in the line so the cause can be read from the log.
        public static bool IsReflectProp(string name)
            => name != null && (name.IndexOf("metal", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("gloss", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("smooth", StringComparison.OrdinalIgnoreCase) >= 0);

        public static string DetailLine(string prefab, string part, string shader, int materials, IReadOnlyList<(string name, float r, float g, float b, float a)> colours, IReadOnlyList<string> keywords, float? texAverage, float brightness, float cap, IReadOnlyList<(string name, float v)> floats, bool forced)
        {
            string line = DetailLine(prefab, part, shader, materials, colours, keywords, texAverage, brightness, cap);
            var fl = floats == null || floats.Count == 0 ? "" : "; reflect " + string.Join(" ", floats.Select(f => string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}={1:F2}", f.name, f.v)));
            return line.TrimEnd('.') + fl + (forced ? "; FORCED (final colour over the cap, or no main colour)" : "") + ".";
        }

        // The line: prefab, part, shader, material count, every colour-typed property as name=r,g,b,a (the shader's order), the
        // keywords enabled, the measured texture average, and the brightness (main colour x texture) against the cap.
        public static string DetailLine(string prefab, string part, string shader, int materials, IReadOnlyList<(string name, float r, float g, float b, float a)> colours, IReadOnlyList<string> keywords, float? texAverage, float brightness, float cap)
        {
            var sb = new System.Text.StringBuilder();
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            sb.Append("Shown bright detail: '").Append(prefab).Append("' ").Append(part).Append(" [shader ").Append(shader ?? "none").Append("; ").Append(materials).Append(" material(s); colours:");
            if (colours == null || colours.Count == 0) sb.Append(" none");
            else foreach (var c in colours) sb.Append(' ').Append(c.name).Append('=').Append(string.Format(ci, "{0:F2},{1:F2},{2:F2},{3:F2}", c.r, c.g, c.b, c.a)).Append(EmissionCap.IsGlowProp(c.name) && (c.r > 1e-4f || c.g > 1e-4f || c.b > 1e-4f) ? " GLOW" : "");
            sb.Append("; keywords ").Append(keywords == null || keywords.Count == 0 ? "none" : string.Join(",", keywords));
            sb.Append(string.Format(ci, "; texture average {0}; brightness {1:F2} (cap {2:F2}{3})]", texAverage.HasValue ? texAverage.Value.ToString("F2", ci) : "none", brightness, Factor(cap), Needs(cap, brightness) ? ", SCALED" : ""));
            return sb.ToString();
        }
    }
}
