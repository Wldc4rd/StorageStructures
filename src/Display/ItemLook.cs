// 0.9.0 (shown contents, round 1). The LOOK of one item kind: the meshes and materials of its drop prefab, read once per
// prefab name and kept, as Storehouse's ItemVisual.Measure does (storehouse/Storehouse.cs 8725-8790, MIT, (c) 2026 Joost
// Liebregts; the idea and the LOD-0 / enabled-chain rules are borrowed, no code is copied). Why the drop prefab: every stored item
// is rebuilt from it (the save writes m_dropPrefab's name hash, decomp/ItemDrop.cs 505; the load looks it up in ObjectDB,
// decomp/Inventory.cs 1040-1061) and the world object IS an instance of it (ItemDrop.cs 1831), so its renderers are the item's
// own look. Quality only scales it (ItemDrop.cs 790-793), a variant only sets the shader's _Style (decomp/ItemStyle.cs), so one
// look per prefab name serves every stack of the kind.
// NOTHING of the prefab's behaviour is copied: only Mesh and Material references and a matrix per renderer (a SkinnedMeshRenderer's
// mesh in its bind pose). No ItemDrop, ZNetView, Rigidbody or Collider ever exists on a shown copy, so it cannot be picked up, cannot
// despawn and is never saved. Not seen running.
using System.Collections.Generic;
using StorageStructures.Logic;
using UnityEngine;

namespace StorageStructures.Display
{
    public sealed class ItemLook
    {
        public sealed class Part { public Mesh Mesh; public Material[] Mats; public Matrix4x4 M; public int Layer; public PartPose Pose; }

        public string Prefab;
        public readonly List<Part> Parts = new List<Part>();
        public Bounds B;                 // around every part, in the prefab root's space
        public int Triangles;
        public readonly List<string> PartNames = new List<string>();   // real-r5 step B: the source renderer's name per part (same order as Parts)
        public readonly List<bool> Skinned = new List<bool>();          // per part: the source was a SkinnedMeshRenderer (drawn in its bind pose)
        public readonly List<string> Stripped = new List<string>();   // real-r4 step 5: effect-named mesh parts not copied (LookParts)
        public bool Drawable => Parts.Count > 0 && B.size.x > 0.005f && B.size.y > 0.005f && B.size.z > 0.005f;
        // The game's own worn-look facts of the kind, read once with the look (ItemDrop.m_itemData.m_shared, public fields, read only):
        // the item type's name; whether an armour material exists (the texture the game paints on the player's body for a chest or
        // legs piece: VisEquipment.SetChestEquipped / SetLegEquipped) and its shader; whether the prefab has an "attach_skin" child
        // (the worn mesh, bound to the body's bones when equipped; inactive in the prefab, so never part of a copy).
        public string ItemType;
        public bool ArmorMaterial, AttachSkin;
        public string ArmorShader;
        public Material ArmorMat;
        // Which model the parts came from: a renderer under an "attach_*" child that is enabled in the prefab counts as the attach model.
        public bool FromAttach;
        // Whether the kind is drawn folded on a plank instead of hung (GarmentFold.Folded, with the switch).
        public static bool FoldOn = true;
        public bool Folded => GarmentFold.Folded(ItemType, ArmorMaterial, AttachSkin, FoldOn);

        static readonly Dictionary<string, ItemLook> cache = new Dictionary<string, ItemLook>();
        static readonly HashSet<string> warned = new HashSet<string>(), smallWarned = new HashSet<string>();
        static readonly HashSet<string> sized = new HashSet<string>();   // real-r1 step 1: kinds already in the dev size log
        public static readonly HashSet<string> NotLogged = new HashSet<string>();   // real-r4 step 6: kinds refused by the cap (Tail)
        public static int Logged => sized.Count;
        static int tailSaid;
        // real-r4 step 6: after a drawing pass, one line saying how many kinds the capped size log left out (only when that number grew).
        public static void SizeTail()
        {
            if (!Plugin.DevCommandsOn || NotLogged.Count <= tailSaid) return;
            tailSaid = NotLogged.Count;
            Plugin.Log.LogInfo(SizeLog.Tail(sized.Count, NotLogged.Count));
        }
        static readonly HashSet<string> carded = new HashSet<string>();
        public static void CardSize(string prefab, float size)
        {
            if (Plugin.DevCommandsOn && SizeLog.Take(carded, "card:" + prefab)) Plugin.Log.LogInfo(SizeLog.CardLine(prefab, size, SizeLog.CardPlace));
        }

        public static void Forget() => cache.Clear();

        public static ItemLook Get(string prefabName)
        {
            if (string.IsNullOrEmpty(prefabName)) return null;
            if (cache.TryGetValue(prefabName, out var l)) return l;
            GameObject prefab = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(prefabName) : null;
            l = prefab ? Read(prefab) : null;
            if (l != null) ReadWorn(prefab, l);
            if (l == null || !l.Drawable)
            {
                if (warned.Add(prefabName)) Plugin.Log.LogInfo($"Shown contents: item '{prefabName}' has no drawable mesh; it is counted on the sign only.");
                l = null;
            }
            cache[prefabName] = l;
            return l;
        }

        // LOD 0 of every LOD group (a renderer listed in LOD 0 and a lower level counts as LOD 0), renderers outside any group as they
        // are; disabled renderers and inactive chains skipped; snow caps (Layout.IsSnowMesh) skipped.
        static ItemLook Read(GameObject prefab)
        {
            var look = new ItemLook { Prefab = prefab.name };
            var skip = new HashSet<Renderer>();
            foreach (var g in prefab.GetComponentsInChildren<LODGroup>(true))
            {
                var lods = g.GetLODs();
                if (lods.Length == 0) continue;
                var lod0 = new HashSet<Renderer>();
                foreach (var r in lods[0].renderers) if (r) lod0.Add(r);
                for (int i = 1; i < lods.Length; i++) foreach (var r in lods[i].renderers) if (r && !lod0.Contains(r)) skip.Add(r);
            }
            var toRoot = prefab.transform.worldToLocalMatrix;
            bool first = true;
            // real-r4 step 5: the candidate mesh parts first, then LookParts.Keep drops the ones named as effects (a glow shell, a flare
            // quad, a shadow plane), keeping all when nothing would be left. Only meshes are ever copied (no particle system, light,
            // animator or any other component of the prefab), as before.
            var cands = new List<(Renderer r, Mesh mesh)>();
            var chains = new List<IReadOnlyList<string>>();
            foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
            {
                if (skip.Contains(r) || !r.enabled || !ActiveChain(r.transform, prefab.transform)) continue;
                if (Layout.IsSnowMesh(r.name, r.transform.parent ? r.transform.parent.name : "")) continue;
                Mesh mesh = null;
                if (r is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;
                else if (r is MeshRenderer) { var mf = r.GetComponent<MeshFilter>(); if (mf) mesh = mf.sharedMesh; }
                if (!mesh) continue;
                var chain = new List<string>();
                for (var t = r.transform; t && t != prefab.transform; t = t.parent) chain.Add(t.name);
                cands.Add((r, mesh)); chains.Add(chain);
            }
            var keep = LookParts.Keep(chains, true);
            for (int ci = 0; ci < cands.Count; ci++)
            {
                var r = cands[ci].r; var mesh = cands[ci].mesh;
                if (!keep[ci]) { look.Stripped.Add(r.name); continue; }
                var m = toRoot * r.transform.localToWorldMatrix;
                // real-r5 step C: ONE pose per part (PartPose, pure): the copy is drawn from it (Build) and B is measured through it
                // here, so a part with a skew or a mirror in its matrix is drawn exactly as large as it was measured.
                var pose = PartPose.From(new[] { m.m00, m.m01, m.m02, m.m03, m.m10, m.m11, m.m12, m.m13, m.m20, m.m21, m.m22, m.m23 });
                look.Parts.Add(new Part { Mesh = mesh, Mats = r.sharedMaterials, M = m, Layer = r.gameObject.layer, Pose = pose });
                look.PartNames.Add(r.name);
                look.Skinned.Add(r is SkinnedMeshRenderer);
                var mb = mesh.bounds;
                var pb = pose.Bounds(mb.center.x, mb.center.y, mb.center.z, mb.extents.x, mb.extents.y, mb.extents.z);
                var lo = new Vector3(pb.x0, pb.y0, pb.z0); var hi = new Vector3(pb.x1, pb.y1, pb.z1);
                if (first) { look.B = new Bounds(lo, Vector3.zero); first = false; } else look.B.Encapsulate(lo);
                look.B.Encapsulate(hi);
                for (int s = 0; s < mesh.subMeshCount; s++) look.Triangles += (int)(mesh.GetIndexCount(s) / 3);
            }
            return look;
        }

        // The worn-look facts (above); never throws into the build.
        static void ReadWorn(GameObject prefab, ItemLook l)
        {
            try
            {
                var drop = prefab.GetComponent<ItemDrop>();
                var shared = drop != null && drop.m_itemData != null ? drop.m_itemData.m_shared : null;
                if (shared != null)
                {
                    l.ItemType = shared.m_itemType.ToString();
                    l.ArmorMaterial = shared.m_armorMaterial != null;
                    l.ArmorMat = shared.m_armorMaterial;
                    l.ArmorShader = l.ArmorMaterial && shared.m_armorMaterial.shader ? shared.m_armorMaterial.shader.name : null;
                }
                for (int i = 0; i < prefab.transform.childCount; i++)
                {
                    var ch = prefab.transform.GetChild(i);
                    if (ch.name == "attach_skin") l.AttachSkin = true;
                    if (ch.name.StartsWith("attach_") && ch.gameObject.activeSelf && ch.GetComponentInChildren<Renderer>(false)) l.FromAttach = true;
                }
            }
            catch (System.Exception e) { if (warned.Add("worn:" + l.Prefab)) Plugin.Log.LogInfo($"Shown contents: worn-look read of '{l.Prefab}' skipped ({e.GetType().Name})."); }
        }

        static bool ActiveChain(Transform t, Transform root)
        {
            for (; t && t != root; t = t.parent) if (!t.gameObject.activeSelf) return false;
            return true;
        }

        // Builds the copies of this look under `parent`, turned and scaled by ShownOrient.Fit (`yaw` = the slot's facing; the look's
        // longer side along the run; uniform scale so the TURNED bounds fit `box`, never above the ground model's size:
        // ShownOrient.MaxNatural, real-r1 step 1; no caller can ask for more), standing on the box's floor, centred. `place` names
        // the place type for the dev size log. Returns renderers made.
        // real-r1 step 2: `hang` = the copy hangs from the box's TOP (its top at the peg) instead of standing on its floor.
        // real-r2 step 2: `cap` = [Display] Size cap: the box is first cut by the place's drawn-size cap (SizeCap.Apply, pure: a fraction
        // of the cell and an absolute size per place type; no cap for racks, hides, mounts, rafters, hooks, lanterns), so a copy
        // leaves visible shelf around it. The plan and the pick table never see this; off = round 1's box exactly.
        public static bool Cap = true;
        // The emission cap ([Display] Emission cap): 1 = the game's own emission; below 1 every shown copy's emissive material is dimmed
        // through a property block (EmissionCap).
        public static float Emission = EmissionCap.Default;
        // Whether any material of this look has a non-black emission colour (read once per kind; for the dev count line).
        public bool Emissive
        {
            get
            {
                if (emissiveRead) return emissive;
                emissiveRead = true;
                foreach (var p in Parts) if (p.Mats != null) foreach (var mt in p.Mats)
                {
                    if (!mt) continue;
                    var sh = mt.shader; if (!sh) continue;
                    for (int i = 0; i < sh.GetPropertyCount(); i++)
                    {
                        if (sh.GetPropertyType(i) != UnityEngine.Rendering.ShaderPropertyType.Color) continue;
                        string name = sh.GetPropertyName(i);
                        if (!EmissionCap.IsGlowProp(name)) continue;
                        var e = mt.GetColor(name); if (e.r > 1e-4f || e.g > 1e-4f || e.b > 1e-4f) emissive = true;
                    }
                }
                return emissive;
            }
        }
        bool emissive, emissiveRead;
        // The dev count line after a drawing pass: how many kinds read so far carry an emissive material (once, and again only when the
        // count of kinds grew).
        static int emissionSaid = -1;
        public static void EmissionTail()
        {
            if (!Plugin.DevCommandsOn || cache.Count == emissionSaid) return;
            emissionSaid = cache.Count;
            int kinds = 0, em = 0;
            foreach (var kv in cache) { if (kv.Value == null) continue; kinds++; if (kv.Value.Emissive) em++; }
            Plugin.Log.LogInfo(EmissionCap.CountLine(em, kinds, Emission));
        }
        // `face` (with hang): a garment shows its broad face to the room (ShownOrient.FitHungFace).
        // `onEdge`: a flat look stands on its edge whatever the place (a shield leaning on a weapon rack: ShownOrient.FitOnEdge).
        public int Build(Transform parent, Vector3 boxSize, float yaw, int variant, string place, bool hang = false, bool face = false, bool onEdge = false)
        {
            var capped = SizeCap.Apply(boxSize.x, boxSize.y, boxSize.z, place, Cap);
            float dropY = boxSize.y - capped.y;   // the capped box keeps the original floor (standing) or top (hung)
            boxSize = new Vector3(capped.x, capped.y, capped.z);
            // storehouse-r1 Part A: the turn and the scale come from ShownOrient (pure, tests/OrientTests.cs): the facing yaw, plus a
            // quarter turn when the look's longer side would lie across the run; the scale from the TURNED footprint.
            // real-r1 step 3: a hung copy is turned so its longest axis is vertical (ShownOrient.FitHung: pitch / roll), then hung by its top.
            // real-r3 step 3: a flat look on a shelf cell stands on edge (ShownOrient.FlatOnEdge; with Size cap on only).
            var pose = hang && face ? ShownOrient.FitHungFace(B.size.x, B.size.y, B.size.z, boxSize.x, boxSize.y, boxSize.z, yaw)
                     : hang ? ShownOrient.FitHung(B.size.x, B.size.y, B.size.z, boxSize.x, boxSize.y, boxSize.z, yaw)
                     : onEdge || ShownOrient.FlatOnEdge(B.size.x, B.size.y, B.size.z, place, Cap) ? ShownOrient.FitOnEdge(B.size.x, B.size.y, B.size.z, boxSize.x, boxSize.y, boxSize.z, yaw)
                            : ShownOrient.Fit(B.size.x, B.size.y, B.size.z, boxSize.x, boxSize.y, boxSize.z, yaw, ShownOrient.MaxNatural);
            float s = pose.Scale;
            // Dev only: a hung garment's parts and their shaders, once per kind, so a client log says what the copy is drawn from.
            if (hang && face && Plugin.DevCommandsOn && hungSaid.Add(Prefab)) { Plugin.Log.LogInfo(HungLine()); Plugin.Log.LogInfo(DetailLine(variant != 0)); }
            // real-r1 step 1: dev-only size log, one line per kind on its first build, capped (SizeLog), so real sizes can be read from a client log.
            if (Plugin.DevCommandsOn && SizeLog.Take(sized, NotLogged, Prefab)) Plugin.Log.LogInfo(SizeLog.Line(Prefab, B.size.x, B.size.y, B.size.z, boxSize.x, boxSize.y, boxSize.z, s, place, Stripped));
            // Round 2: an item drawn under half its natural size is logged once per prefab (design-shown-r2.md section 4 names 0.5 as the
            // floor below which a model stops reading as itself), so the author's session lists which kinds the cells are too small for.
            if (s < 0.5f && smallWarned.Add(Prefab)) Plugin.Log.LogInfo($"Shown contents: '{Prefab}' ({B.size.x:F2} x {B.size.y:F2} x {B.size.z:F2} m) is drawn at {s:F2} of its size in a {boxSize.x:F2} x {boxSize.y:F2} x {boxSize.z:F2} m cell.");
            var holder = new GameObject("item_" + Prefab);
            holder.transform.SetParent(parent, false);
            holder.transform.localRotation = Quaternion.Euler(0f, pose.Yaw, 0f);
            holder.transform.localScale = Vector3.one * s;
            // Centre the look's bounds on the holder in x/z, its bottom at the holder's origin (the shelf board); a hung copy's top at
            // the box's top. With a pitch or roll the look's bounds are turned first (a pivot under the holder carries the turn, so the
            // bounds centre is turned with it and the top stays the top).
            holder.transform.localPosition = new Vector3(0f, hang ? boxSize.y / 2f + dropY / 2f : -boxSize.y / 2f - dropY / 2f, 0f);
            Transform under = holder.transform;
            var offset = new Vector3(-B.center.x, hang ? -B.max.y : -B.min.y, -B.center.z);
            if (pose.Pitch != 0f || pose.Roll != 0f)
            {
                var turn = Quaternion.Euler(pose.Pitch, 0f, pose.Roll);
                var pivot = new GameObject("turn");
                pivot.transform.SetParent(holder.transform, false);
                pivot.transform.localRotation = turn;
                // The turned bounds: centre the look in x/z after the turn and put its turned top at the holder's origin.
                var c = turn * B.center;
                float halfH = pose.Height / 2f;
                pivot.transform.localPosition = new Vector3(-c.x, (hang ? -halfH : halfH) - c.y, -c.z);
                offset = Vector3.zero;
                under = pivot.transform;
            }
            int made = 0;
            // real-r5 step B: with dev commands on, the built meshes are kept for the built-size check after the loop (nothing otherwise).
            var built = Plugin.DevCommandsOn ? new List<(Transform t, Mesh m, string n)>() : null;
            for (int pi = 0; pi < Parts.Count; pi++)
            {
                var p = Parts[pi];
                var go = new GameObject("mesh");
                go.layer = p.Layer;
                go.transform.SetParent(under, false);
                // real-r5 step C: drawn from the same pose B was measured through (PartPose), not from M.rotation / M.lossyScale.
                var ps = p.Pose;
                go.transform.localPosition = offset + new Vector3(ps.Px, ps.Py, ps.Pz);
                go.transform.localRotation = Quaternion.LookRotation(new Vector3(ps.R02, ps.R12, ps.R22), new Vector3(ps.R01, ps.R11, ps.R21));
                go.transform.localScale = new Vector3(ps.Sx, ps.Sy, ps.Sz);
                go.AddComponent<MeshFilter>().sharedMesh = p.Mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = p.Mats;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = true;
                // Property blocks, the shared material never duplicated: the variant's _Style (the game paints a variant by that shader
                // value, ItemStyle.Setup) on the renderer's block; the emission cap and the brightness cap on a block PER MATERIAL INDEX
                // (SetPropertyBlock(block, i): a renderer with a plain first material and a glowing second one was never dimmed when
                // only the first was read). The glow properties are walked over the material's shader by type (every colour-typed
                // property named like emission or glow: EmissionCap.IsGlowProp), not a fixed pair of names. No Light or ParticleSystem is
                // ever added to a copy (nothing to remove).
                if (variant != 0) { var vb = new MaterialPropertyBlock(); mr.GetPropertyBlock(vb); vb.SetFloat("_Style", variant); mr.SetPropertyBlock(vb); }
                if (p.Mats != null) for (int mi = 0; mi < p.Mats.Length; mi++) CapMaterial(mr, p.Mats[mi], mi);
                if (Plugin.DevCommandsOn && p.Mats != null && p.Mats.Length > 0 && brightSaid.Add(Prefab)) BrightDetail(PartNames.Count > pi ? PartNames[pi] : "part" + pi, p.Mats);
                made++;
                if (built != null) built.Add((go.transform, p.Mesh, PartNames.Count > pi ? PartNames[pi] : "part" + pi));
            }
            if (Plugin.DevCommandsOn) BuiltCheck(parent, boxSize, place, built);
            return made;
        }

        // The brightness cap ([Display] Brightness cap): 1 = off; below 1 a copy whose main colour times its texture's average is over the
        // cap has its main colour scaled down (BrightCap, pure) on the same per-material block.
        public static float Bright = BrightCap.Default;
        static readonly Dictionary<Texture, float> texAverages = new Dictionary<Texture, float>();
        public static int TexturesMeasured => texAverages.Count;

        // The cap on one material of a renderer: every glow-named colour property scaled by the emission cap, and the main colour
        // scaled by the brightness cap, in one block set at that material index (none when nothing needs it, so unlit kinds keep batching).
        void CapMaterial(MeshRenderer mr, Material mt, int index)
        {
            if (!mt || !mt.shader) return;
            MaterialPropertyBlock block = null;
            var sh = mt.shader;
            if (EmissionCap.Active(Emission))
            {
                int count = sh.GetPropertyCount();
                for (int i = 0; i < count; i++)
                {
                    if (sh.GetPropertyType(i) != UnityEngine.Rendering.ShaderPropertyType.Color) continue;
                    string name = sh.GetPropertyName(i);
                    if (!EmissionCap.IsGlowProp(name)) continue;
                    var e = mt.GetColor(name);
                    if (!EmissionCap.Needs(Emission, e.r, e.g, e.b)) continue;
                    var sc = EmissionCap.Scale(Emission, e.r, e.g, e.b);
                    if (block == null) { block = new MaterialPropertyBlock(); mr.GetPropertyBlock(block, index); }
                    block.SetColor(name, new Color(sc.r, sc.g, sc.b, e.a));
                }
            }
            bool hasColor = mt.HasProperty("_Color");
            float? avg = hasColor ? TexAverage(mt) : null;
            float finalBright = 0f;
            if (BrightCap.Active(Bright) && hasColor)
            {
                var c = mt.GetColor("_Color");
                float bright = BrightCap.Brightness(c.r, c.g, c.b, avg);
                float f = BrightCap.Needs(Bright, bright) ? BrightCap.Scale(Bright, bright) : 1f;
                if (f < 1f)
                {
                    if (block == null) { block = new MaterialPropertyBlock(); mr.GetPropertyBlock(block, index); }
                    block.SetColor("_Color", new Color(c.r * f, c.g * f, c.b * f, c.a));
                }
                finalBright = BrightCap.Brightness(c.r * f, c.g * f, c.b * f, avg);
            }
            if (block != null) mr.SetPropertyBlock(block, index);
            // Dev only: the detail line FORCED for a kind whose copy is still bright after the cap (or has no main colour to cap), once
            // per kind, whatever the Suspicious trigger said: the one place the final colour is known.
            if (Plugin.DevCommandsOn && index == 0 && BrightCap.ForceDetail(hasColor, avg, finalBright, Bright) && brightForce.Add(Prefab)) BrightDetail("capped", new[] { mt }, true);
        }
        static readonly HashSet<string> brightForce = new HashSet<string>();

        // The average brightness of a material's main texture, measured once per texture through a 16x16 readback (bounded:
        // BrightCap.TexturesMax a session, then null = 1 assumed); null when there is no texture or the read fails.
        static float? TexAverage(Material mt)
        {
            try
            {
                var tex = mt.HasProperty("_MainTex") ? mt.GetTexture("_MainTex") : null;
                if (!tex) return null;
                if (texAverages.TryGetValue(tex, out var known)) return known;
                if (!BrightCap.MayMeasure(texAverages.Count)) return null;
                var rt = RenderTexture.GetTemporary(16, 16, 0, RenderTextureFormat.ARGB32);
                var prev = RenderTexture.active;
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                var small = new Texture2D(16, 16, TextureFormat.RGBA32, false);
                small.ReadPixels(new Rect(0, 0, 16, 16), 0, 0);
                small.Apply();
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                var px = small.GetPixels();
                Object.Destroy(small);
                float sum = 0f; int n = 0;
                foreach (var c in px) { sum += Mathf.Max(c.r, Mathf.Max(c.g, c.b)); n++; }
                float avg = n > 0 ? sum / n : 1f;
                texAverages[tex] = avg;
                return avg;
            }
            catch { return null; }
        }

        // The "Shown bright detail:" line (BrightCap.DetailLine, pure), once per kind whose first material looks bright by BrightCap.Suspicious:
        // every colour-typed property of its shader with its value (walked by type), the keywords enabled, the texture average, the brightness.
        static readonly HashSet<string> brightSaid = new HashSet<string>();
        static int brightLines;
        public const int BrightLinesMax = 400;
        void BrightDetail(string part, Material[] mats, bool forced = false)
        {
            try
            {
                var mt = mats[0];
                if (!mt || !mt.shader || brightLines >= BrightLinesMax) return;
                var sh = mt.shader;
                var colours = new List<(string name, float r, float g, float b, float a)>();
                var floats = new List<(string name, float v)>();
                bool glow = false;
                for (int i = 0; i < sh.GetPropertyCount(); i++)
                {
                    var pt = sh.GetPropertyType(i);
                    string name = sh.GetPropertyName(i);
                    if ((pt == UnityEngine.Rendering.ShaderPropertyType.Float || pt == UnityEngine.Rendering.ShaderPropertyType.Range) && BrightCap.IsReflectProp(name)) { floats.Add((name, mt.GetFloat(name))); continue; }
                    if (pt != UnityEngine.Rendering.ShaderPropertyType.Color) continue;
                    var c = mt.GetColor(name);
                    colours.Add((name, c.r, c.g, c.b, c.a));
                    if (EmissionCap.IsGlowProp(name) && (c.r > 1e-4f || c.g > 1e-4f || c.b > 1e-4f)) glow = true;
                }
                var main = mt.HasProperty("_Color") ? mt.GetColor("_Color") : Color.white;
                bool emap = mt.HasProperty("_EmissionMap") && mt.GetTexture("_EmissionMap");
                if (!forced && !BrightCap.Suspicious(glow, sh.name, main.r, main.g, main.b, emap)) return;
                var avg = TexAverage(mt);
                brightLines++;
                Plugin.Log.LogInfo(BrightCap.DetailLine(Prefab, part, sh.name, mats.Length, colours, mt.shaderKeywords, avg, BrightCap.Brightness(main.r, main.g, main.b, avg), Bright, floats, forced));
            }
            catch (System.Exception e) { if (warned.Add("bright:" + Prefab)) Plugin.Log.LogInfo($"Shown bright detail: '{Prefab}' skipped ({e.GetType().Name})."); }
        }

        // real-r5 step B: the BUILT copy measured. Every built mesh's eight bounds corners through Unity's own matrices, into the frame of
        // `parent` (the box the copy was fitted into is centred on it, in its axes: a building's turn does not inflate the size), and
        // BuiltSize (pure) decides whether the copy is more than 10 % over its capped box on any side and writes the line, once per kind
        // and place a session. Dev commands on only; never throws into the build.
        static readonly HashSet<string> builtSaid = new HashSet<string>();
        void BuiltCheck(Transform parent, Vector3 box, string place, List<(Transform t, Mesh m, string n)> built)
        {
            try
            {
                if (built == null || built.Count == 0 || !parent || builtSaid.Contains(Prefab + "|" + (place ?? ""))) return;
                var toBox = parent.worldToLocalMatrix;
                var parts = new List<BuiltPart>(built.Count);
                foreach (var b in built)
                {
                    if (!b.t || !b.m) continue;
                    var m = toBox * b.t.localToWorldMatrix;
                    var mb = b.m.bounds;
                    var bp = new BuiltPart { Name = b.n, X0 = float.MaxValue, Y0 = float.MaxValue, Z0 = float.MaxValue, X1 = float.MinValue, Y1 = float.MinValue, Z1 = float.MinValue };
                    for (int i = 0; i < 8; i++)
                    {
                        var q = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                        bp.X0 = Mathf.Min(bp.X0, q.x); bp.Y0 = Mathf.Min(bp.Y0, q.y); bp.Z0 = Mathf.Min(bp.Z0, q.z);
                        bp.X1 = Mathf.Max(bp.X1, q.x); bp.Y1 = Mathf.Max(bp.Y1, q.y); bp.Z1 = Mathf.Max(bp.Z1, q.z);
                    }
                    parts.Add(bp);
                }
                string line = BuiltSize.Check(Prefab, place, Where(parent), box.x, box.y, box.z, parts);
                if (line != null && BuiltSize.Take(builtSaid, Prefab, place)) Plugin.Log.LogInfo(line);
            }
            catch (System.Exception e) { if (warned.Add("built:" + Prefab)) Plugin.Log.LogInfo($"Shown built: check of '{Prefab}' skipped ({e.GetType().Name})."); }
        }

        static readonly HashSet<string> hungSaid = new HashSet<string>();
        string HungLine()
        {
            var sb = new System.Text.StringBuilder($"Shown hung: '{Prefab}' {Parts.Count} part(s):");
            for (int i = 0; i < Parts.Count && i < 8; i++)
            {
                var p = Parts[i];
                sb.Append(' ').Append(PartNames.Count > i ? PartNames[i] : "part" + i).Append(" [");
                if (p.Mats != null) for (int m = 0; m < p.Mats.Length; m++)
                {
                    var mt = p.Mats[m];
                    if (!mt) { sb.Append(m > 0 ? ", " : "").Append("none"); continue; }
                    bool hc = mt.HasProperty("_Color"); var col = hc ? mt.GetColor("_Color") : Color.white;
                    var tx = mt.HasProperty("_MainTex") ? mt.GetTexture("_MainTex") : null;
                    sb.Append(m > 0 ? ", " : "").Append(SizeLog.HungMat(mt.name, mt.shader ? mt.shader.name : null, tx ? tx.name : null, hc, col.r, col.g, col.b, Skinned.Count > i && Skinned[i], p.Pose.Sx < 0f));
                }
                sb.Append(']');
            }
            return sb.ToString();
        }

        // The "Shown hung detail:" line (SizeLog.HungDetail, pure): per part the shader, main colour, texture present, property block,
        // skinned source; then the worn-look facts. `block` = a property block is set on the copy (a variant's _Style or the emission cap).
        string DetailLine(bool block)
        {
            var parts = new List<string>();
            for (int i = 0; i < Parts.Count && i < 8; i++)
            {
                var p = Parts[i];
                var mt = p.Mats != null && p.Mats.Length > 0 ? p.Mats[0] : null;
                bool hc = mt && mt.HasProperty("_Color"); var col = hc ? mt.GetColor("_Color") : Color.white;
                bool tex = mt && mt.HasProperty("_MainTex") && mt.GetTexture("_MainTex");
                parts.Add(SizeLog.HungPart(PartNames.Count > i ? PartNames[i] : "part" + i, mt && mt.shader ? mt.shader.name : null, tex, hc, col.r, col.g, col.b, block, Skinned.Count > i && Skinned[i]));
            }
            return SizeLog.HungDetail(Prefab, FromAttach ? SizeLog.ModelAttach : SizeLog.ModelDrop, parts, ItemType, ArmorMaterial, ArmorShader, AttachSkin, Folded);
        }
        // The detail line for a kind drawn folded (no hung copy is built for it, so Build never writes it).
        public void SayFolded()
        {
            if (Plugin.DevCommandsOn && hungSaid.Add(Prefab)) Plugin.Log.LogInfo(DetailLine(false));
        }

        // Where a copy is: its object path below the shown root (bay, cell, copy) and its world position, for finding it in a game.
        static string Where(Transform t)
        {
            var names = new List<string>();
            for (var x = t; x && x.name != ShelfPresenter.RootName && names.Count < 5; x = x.parent) names.Insert(0, x.name);
            var w = t.position;
            return string.Join("/", names) + string.Format(System.Globalization.CultureInfo.InvariantCulture, " (world {0:F1}, {1:F1}, {2:F1})", w.x, w.y, w.z);
        }
    }
}
