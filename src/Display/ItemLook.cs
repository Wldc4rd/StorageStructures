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
        public sealed class Part { public Mesh Mesh; public Material[] Mats; public Matrix4x4 M; public int Layer; }

        public string Prefab;
        public readonly List<Part> Parts = new List<Part>();
        public Bounds B;                 // around every part, in the prefab root's space
        public int Triangles;
        public bool Drawable => Parts.Count > 0 && B.size.x > 0.005f && B.size.y > 0.005f && B.size.z > 0.005f;

        static readonly Dictionary<string, ItemLook> cache = new Dictionary<string, ItemLook>();
        static readonly HashSet<string> warned = new HashSet<string>(), smallWarned = new HashSet<string>();

        public static void Forget() => cache.Clear();

        public static ItemLook Get(string prefabName)
        {
            if (string.IsNullOrEmpty(prefabName)) return null;
            if (cache.TryGetValue(prefabName, out var l)) return l;
            GameObject prefab = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(prefabName) : null;
            l = prefab ? Read(prefab) : null;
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
            foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
            {
                if (skip.Contains(r) || !r.enabled || !ActiveChain(r.transform, prefab.transform)) continue;
                if (Layout.IsSnowMesh(r.name, r.transform.parent ? r.transform.parent.name : "")) continue;
                Mesh mesh = null;
                if (r is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;
                else if (r is MeshRenderer) { var mf = r.GetComponent<MeshFilter>(); if (mf) mesh = mf.sharedMesh; }
                if (!mesh) continue;
                var m = toRoot * r.transform.localToWorldMatrix;
                look.Parts.Add(new Part { Mesh = mesh, Mats = r.sharedMaterials, M = m, Layer = r.gameObject.layer });
                var mb = mesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (first) { look.B = new Bounds(p, Vector3.zero); first = false; } else look.B.Encapsulate(p);
                }
                for (int s = 0; s < mesh.subMeshCount; s++) look.Triangles += (int)(mesh.GetIndexCount(s) / 3);
            }
            return look;
        }

        static bool ActiveChain(Transform t, Transform root)
        {
            for (; t && t != root; t = t.parent) if (!t.gameObject.activeSelf) return false;
            return true;
        }

        // Builds the copies of this look under `parent`, turned and scaled by ShownOrient.Fit (`yaw` = the slot's facing; the look's
        // longer side along the run; uniform scale so the TURNED bounds fit `box`, never above `maxScale`), standing on the box's floor, centred. Returns renderers made.
        public int Build(Transform parent, Vector3 boxSize, float yaw, float maxScale, int variant)
        {
            // storehouse-r1 Part A: the turn and the scale come from ShownOrient (pure, tests/OrientTests.cs): the facing yaw, plus a
            // quarter turn when the look's longer side would lie across the run; the scale from the TURNED footprint.
            var pose = ShownOrient.Fit(B.size.x, B.size.y, B.size.z, boxSize.x, boxSize.y, boxSize.z, yaw, maxScale);
            float s = pose.Scale;
            // Round 2: an item drawn under half its natural size is logged once per prefab (design-shown-r2.md section 4 names 0.5 as the
            // floor below which a model stops reading as itself), so the author's session lists which kinds the cells are too small for.
            if (s < 0.5f && smallWarned.Add(Prefab)) Plugin.Log.LogInfo($"Shown contents: '{Prefab}' ({B.size.x:F2} x {B.size.y:F2} x {B.size.z:F2} m) is drawn at {s:F2} of its size in a {boxSize.x:F2} x {boxSize.y:F2} x {boxSize.z:F2} m cell.");
            var holder = new GameObject("item_" + Prefab);
            holder.transform.SetParent(parent, false);
            holder.transform.localRotation = Quaternion.Euler(0f, pose.Yaw, 0f);
            holder.transform.localScale = Vector3.one * s;
            // Centre the look's bounds on the holder in x/z, its bottom at the holder's origin (the shelf board).
            holder.transform.localPosition = new Vector3(0f, -boxSize.y / 2f, 0f);
            var offset = new Vector3(-B.center.x, -B.min.y, -B.center.z);
            int made = 0;
            foreach (var p in Parts)
            {
                var go = new GameObject("mesh");
                go.layer = p.Layer;
                go.transform.SetParent(holder.transform, false);
                go.transform.localPosition = offset + (Vector3)p.M.GetColumn(3);
                go.transform.localRotation = p.M.rotation;
                go.transform.localScale = p.M.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = p.Mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = p.Mats;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = true;
                if (variant != 0)
                {
                    // The game paints a variant by the _Style shader value (ItemStyle.Setup); a property block keeps the shared material.
                    var block = new MaterialPropertyBlock();
                    mr.GetPropertyBlock(block);
                    block.SetFloat("_Style", variant);
                    mr.SetPropertyBlock(block);
                }
                made++;
            }
            return made;
        }
    }
}
