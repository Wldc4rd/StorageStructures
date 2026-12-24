// 0.4.0 task B: the run-time composer. Builds each building's shell ONCE, into our prefab, when vanilla prefabs are
// available (Pieces.Add), from Layout.Build (pure data). Game code read (CLIENT assembly): WearNTear.SetHealthVisual returns early
// only when m_new, m_worn AND m_broken are all null and otherwise toggles them, so all three point at our one visual root; m_wet,
// m_snow*, m_fragmentRoots are cleared and fragments switched off (no physics debris from ~180 meshes). Container.UpdateUseVisual
// toggles m_open/m_closed only when set: cleared. Hover/E: Player.FindHoverObject raycasts m_interactMask (includes "piece") and
// takes GetComponentInParent<Hoverable>, so collider children of the root reach the root's Container. Piece.GetSnapPoints reads
// direct children tagged "snappoint": the chest's are removed with its children; ours has none (it stands alone).
// Copies carry ONLY new GameObjects with MeshFilter + MeshRenderer (shared mesh and materials): no ZNetView, Piece, WearNTear,
// Door or any other behaviour of the source part is ever copied. Colliders come from Layout.Colliders, never from meshes, so a
// headless server (which builds no visuals) has exactly the client's colliders.
// 0.7.0: the door leaf is not a layout part any more; BuildingDoor.Attach (src/Door.cs) hangs it on a hinge child with its own
// collider (Layout.LeafLocal) and, on a client, the door part's meshes placed by PlaceOn; the floor is wood_floor slabs in the layout.
using System.Collections.Generic;
using System.Linq;
using Jotunn.Managers;
using StorageStructures.Logic;
using UnityEngine;

namespace StorageStructures
{
    public static class Models
    {
        sealed class MeshPart { public Mesh Mesh; public Material[] Mats; public Matrix4x4 M; public int Layer; }

        sealed class Source
        {
            public List<MeshPart> Meshes = new List<MeshPart>();
            public Bounds B;                 // in the vanilla part's root space
            public int RiseTurn = -1;        // roofs: yaw turning its rise direction onto +z; -1 = unread
            public bool HasBounds;
            public Bounds Cell;              // 0.8.2 roofs: the snap-point cell (Layout.SnapCell); used to fit slopes when HasCell
            public bool HasCell;
        }

        static readonly Dictionary<string, Source> sources = new Dictionary<string, Source>();
        static readonly HashSet<string> warned = new HashSet<string>();

        // true = composed; false = fell back (caller keeps the scaled chest).
        public static bool Compose(SizeDef d, GameObject root)
        {
            var boxes = Layout.Build(d.Size, d.W, d.H, d.D);
            var names = boxes.Select(b => b.Name).Distinct().ToList();
            var found = new Dictionary<string, GameObject>();
            int missing = 0;
            foreach (var n in names)
            {
                var p = PrefabManager.Instance.GetPrefab(n);
                if (p) { found[n] = p; continue; }
                missing++;
                if (warned.Add(n)) Plugin.Log.LogWarning($"Building part '{n}' not found in the game; its pieces are skipped.");
            }
            if (Layout.ShouldFallback(names.Count, missing))
            {
                Plugin.Log.LogError($"{d.Prefab}: {missing} of {names.Count} part names missing (more than a third); using the scaled chest instead.");
                return false;
            }
            Strip(root);
            int cols = BuildColliders(d, root);
            var visual = new GameObject("sstruct_visual");
            visual.transform.SetParent(root.transform, false);
            int placed = 0, skipped = 0;
            // 0.9.0 round 2: NO racks and NO rack colliders in the prefab. The storage units (shelves, cribs, bins, baskets, rails) are
            // made per placed building from its contents by the client-only ShelfPresenter (Display/), with no collider, so the
            // prefab and what blocks a player are exactly 0.8.3's (round 1's fixed racks and their server-side boxes are gone).
            if (!GUIManager.IsHeadless())
            {
                for (int i = 0; i < boxes.Count; i++)
                {
                    var b = boxes[i];
                    if (!found.TryGetValue(b.Name, out var p)) { skipped++; continue; }
                    if (Place(visual.transform, i, b, p)) placed++; else skipped++;
                }
                AddLod(visual);
            }
            // 0.7.0: the door on its hinge (collider on every side; meshes on a client when the door part exists).
            string doorName = Layout.StyleOf(d.Size).Door;
            var doorPrefab = GUIManager.IsHeadless() ? null : PrefabManager.Instance.GetPrefab(doorName);
            if (!GUIManager.IsHeadless() && !doorPrefab && warned.Add(doorName)) Plugin.Log.LogWarning($"Door part '{doorName}' not found in the game; the door has a collider but no look.");
            BuildingDoor.Attach(d, root, doorPrefab);
            Wire(root, visual);
            Plugin.Log.LogInfo($"{d.Prefab}: shell composed, {boxes.Count} parts in layout, {placed} placed, {skipped} skipped "
                + $"({(GUIManager.IsHeadless() ? "headless: no visuals" : "client")}), {cols} collider boxes + 1 door leaf ({doorName}), no rack boxes (units are client visuals), "
                + $"parts {string.Join(",", names)}.");
            return true;
        }

        // The visible meshes of a vanilla part, in its root's space: its WearNTear.m_new subtree when set (not worn/broken), else the
        // whole part; of a LODGroup only LOD 0. Bounds measured from the mesh bounds; roof rise direction from its snap points.
        // 0.8.2 `whole` (door parts only): the author's client 12/18 drew the shed's wood_door as its frame with no leaf. The log shows
        // 3 meshes read, so some of the part is found; which mesh is missing is NOT known from that log. The two ways this reader can
        // drop a mesh are closed for doors: the whole part is read instead of only WearNTear.m_new (minus its worn / broken / wet
        // variants), and a mesh is kept when it is in the top level of ANY LOD group or in no LOD group at all (before: only the
        // first LOD group found counted, and everything outside it was dropped). Each mesh kept or dropped is logged once.
        static Source Read(string name, GameObject prefab, bool whole = false)
        {
            string key = whole ? name + "|whole" : name;
            if (sources.TryGetValue(key, out var s)) return s;
            s = new Source();
            var w = prefab.GetComponent<WearNTear>();
            var from = !whole && w && w.m_new ? w.m_new : prefab;
            var lod0 = new HashSet<Renderer>();
            var lodAny = new HashSet<Renderer>();
            var groups = whole ? from.GetComponentsInChildren<LODGroup>(true) : new[] { from.GetComponentInChildren<LODGroup>(true) };
            foreach (var lod in groups)
            {
                if (!lod) continue;
                var lods = lod.GetLODs();
                for (int li = 0; li < lods.Length; li++) foreach (var r in lods[li].renderers) if (r) { lodAny.Add(r); if (li == 0) lod0.Add(r); }
            }
            var variants = new List<Transform>();
            if (whole && w) foreach (var g in new[] { w.m_worn, w.m_broken, w.m_wet }) if (g && g != w.m_new && g != prefab) variants.Add(g.transform);
            var toRoot = prefab.transform.worldToLocalMatrix;
            var seen = new List<(MeshFilter mf, string why)>();
            foreach (var mf in from.GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = mf.GetComponent<MeshRenderer>();
                string why = null;
                if (!mf.sharedMesh || !mr) why = "no mesh or renderer";
                else if (Layout.IsSnowMesh(mf.name, mf.transform.parent ? mf.transform.parent.name : "")) why = "snow cap";
                else if (variants.Exists(v => mf.transform.IsChildOf(v))) why = "worn/broken/wet variant";
                else if (whole ? (lodAny.Contains(mr) && !lod0.Contains(mr)) : (lod0.Count > 0 && !lod0.Contains(mr))) why = "not in a top LOD level";
                else if ((whole ? !lod0.Contains(mr) : lod0.Count == 0) && !mf.gameObject.activeSelf) why = "switched off in the part";
                seen.Add((mf, why));
            }
            // What the LOD groups leave, cut to one level by the meshes' own names (Layout.OneLevel). Doors are read whole, as ever.
            if (!whole)
            {
                var left = seen.Where(x => x.why == null).ToList(); var one = Layout.OneLevel(left.Select(x => (x.mf.name, x.mf.transform.parent ? x.mf.transform.parent.name : "")).ToList());
                for (int i = 0; i < left.Count; i++) if (!one[i]) seen[seen.IndexOf(left[i])] = (left[i].mf, "another level of the same look");
            }
            foreach (var (mf, why) in seen)
            {
                var mr = mf.GetComponent<MeshRenderer>();
                Plugin.Log.LogInfo($"Part {key}: mesh '{mf.name}' under '{(mf.transform.parent ? mf.transform.parent.name : "")}' {(why == null ? "kept" : "dropped (" + why + ")")}"
                    + (mf.sharedMesh ? $", mesh bounds {mf.sharedMesh.bounds.size.x:F2} x {mf.sharedMesh.bounds.size.y:F2} x {mf.sharedMesh.bounds.size.z:F2}" : "") + ".");
                if (why != null) continue;
                var m = toRoot * mf.transform.localToWorldMatrix;
                s.Meshes.Add(new MeshPart { Mesh = mf.sharedMesh, Mats = mr.sharedMaterials, M = m, Layer = mf.gameObject.layer });
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (!s.HasBounds) { s.B = new Bounds(p, Vector3.zero); s.HasBounds = true; } else s.B.Encapsulate(p);
                }
            }
            var snaps = new List<Vector3>();
            for (int i = 0; i < prefab.transform.childCount; i++)
            {
                var ch = prefab.transform.GetChild(i);
                if (ch.CompareTag("snappoint")) snaps.Add(toRoot.MultiplyPoint3x4(ch.position));
            }
            if (snaps.Count >= 2)
            {
                float y0 = snaps.Min(v => v.y), y1 = snaps.Max(v => v.y), mid = (y0 + y1) / 2f;
                if (y1 - y0 > 0.1f)
                {
                    var up = snaps.Where(v => v.y > mid).ToList(); var lo = snaps.Where(v => v.y < mid).ToList();
                    var dir = up.Aggregate(Vector3.zero, (a, v) => a + v) / up.Count - lo.Aggregate(Vector3.zero, (a, v) => a + v) / lo.Count;
                    s.RiseTurn = Layout.RiseTurn(dir.x, dir.z);
                }
            }
            var pts = snaps.Select(v => (v.x, v.y, v.z)).ToList();
            if (Layout.SnapCell(pts, out var c0, out var c1))
            {
                s.Cell = new Bounds(); s.Cell.SetMinMax(new Vector3(c0.x, c0.y, c0.z), new Vector3(c1.x, c1.y, c1.z)); s.HasCell = true;
            }
            if (!s.HasBounds || s.B.size.x < 0.01f || s.B.size.y < 0.01f || s.B.size.z < 0.01f) s.Meshes.Clear();
            Plugin.Log.LogInfo($"Part {name}: {s.Meshes.Count} meshes, measured bounds {s.B.size.x:F2} x {s.B.size.y:F2} x {s.B.size.z:F2} m, "
                + $"snap points {snaps.Count}, rise turn {(s.RiseTurn < 0 ? "unread" : s.RiseTurn.ToString())}"
                + (s.HasCell ? $", snap cell {s.Cell.size.x:F2} x {s.Cell.size.y:F2} x {s.Cell.size.z:F2} m." : ", no snap cell."));
            // Dev only, once a part: how far the material may move its points while drawing (Layout.StoneOut rests on a picture, this is the game's own number).
            if (Plugin.DevCommandsOn && s.Meshes.Count > 0 && s.Meshes[0].Mats != null && s.Meshes[0].Mats.Length > 0 && s.Meshes[0].Mats[0] is Material mt && mt.HasProperty("_RippleDistance"))
                Plugin.Log.LogInfo($"Part {name}: material '{mt.name}' ripple distance {mt.GetFloat("_RippleDistance"):F3}, frequency {(mt.HasProperty("_RippleFreq") ? mt.GetFloat("_RippleFreq") : 0f):F3}.");
            sources[key] = s;
            return s;
        }

        // One box: holder (box centre, yaw/pitch) -> scaler (per-axis fit) -> turner (0/90 or the roof's rise turn, centred on the
        // part's measured bounds) -> copies of the part's meshes. Slopes: the holder takes yaw only and the part's bounds fill the
        // wedge (Layout.Wedge), so its sloped plate lies on the wedge diagonal; unreadable rise direction -> flat FallbackRoof slab.
        // 0.7.0: a box placed under any parent (the door leaf under its hinge). Same as Place; public for src/Door.cs.
        public static bool PlaceOn(Transform parent, int index, PartBox b, GameObject prefab) => Place(parent, index, b, prefab, whole: true);

        static bool Place(Transform parent, int index, PartBox b, GameObject prefab, bool whole = false)
        {
            var src = Read(b.Name, prefab, whole);
            Vector3 pos, size; Quaternion rot; int turn;
            var fit = src.B;      // what is scaled onto the box: the measured mesh bounds, or for a roof its snap cell (0.8.2)
            if (b.Fit == Fit.Slope && src.Meshes.Count > 0 && src.RiseTurn >= 0)
            {
                if (src.HasCell) fit = src.Cell;
                var w = Layout.Wedge(b);
                pos = new Vector3(w.cx, w.cy, w.cz); rot = Quaternion.Euler(0f, b.Yaw, 0f); size = new Vector3(w.along, w.rise, w.run); turn = src.RiseTurn;
            }
            else
            {
                if (b.Fit == Fit.Slope)
                {
                    var fb = PrefabManager.Instance.GetPrefab(Layout.FallbackRoof);
                    if (!fb) return false;
                    if (warned.Add("rise:" + b.Name)) Plugin.Log.LogWarning($"Roof part {b.Name}: slope direction unread; laid as flat {Layout.FallbackRoof} slabs.");
                    src = Read(Layout.FallbackRoof, fb);
                    fit = src.B;
                }
                pos = new Vector3(b.Cx, b.Cy, b.Cz); rot = Quaternion.Euler(b.Pitch, b.Yaw, 0f); size = new Vector3(b.Sx, b.Sy, b.Sz);
                // 0.8.3: every part with a snap cell is fitted on it, not only roofs. the author's 0.8.2 log: stone_wall_4x2 is drawn
                // 4.22 x 2.22 x 1.34 on a 4 x 2 x 1 cell and stone_wall_2x1 2.18 x 1.18 x 1.20 on 2 x 1 x 1, so fitting the drawn
                // size shrank each block and left the gaps he saw in the warehouse walls.
                // Only along the wall's face (its longer horizontal side and its height): the thin side keeps the drawn-size fit, so
                // walls stay as thick as they were. Doors keep the drawn-size fit whole.
                if (src.HasCell && b.Fit != Fit.Door)
                {
                    Vector3 mn = src.Cell.min, mx = src.Cell.max;
                    if (src.Cell.size.x >= src.Cell.size.z) { mn.z = src.B.min.z; mx.z = src.B.max.z; } else { mn.x = src.B.min.x; mx.x = src.B.max.x; }
                    fit = new Bounds(); fit.SetMinMax(mn, mx);
                }
                turn = Layout.TurnFor(fit.size.x, fit.size.z, b.Sx, b.Sz);
                if (b.Fit == Fit.Door) turn = (turn + Layout.DoorFlip(b.Name)) % 360;
            }
            if (src.Meshes.Count == 0) return false;
            var bs = fit.size;
            var turned = turn % 180 == 0 ? bs : new Vector3(bs.z, bs.y, bs.x);
            var holder = new GameObject($"p{index:D3}_{b.Name}");
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = pos;
            holder.transform.localRotation = rot;
            var scaler = new GameObject("fit");
            scaler.transform.SetParent(holder.transform, false);
            scaler.transform.localScale = new Vector3(size.x / turned.x, size.y / turned.y, size.z / turned.z);
            var turner = new GameObject("turn");
            turner.transform.SetParent(scaler.transform, false);
            var q = Quaternion.Euler(0f, turn, 0f);
            turner.transform.localRotation = q;
            turner.transform.localPosition = -(q * fit.center);
            foreach (var m in src.Meshes)
            {
                var go = new GameObject("mesh");
                go.layer = m.Layer;
                go.transform.SetParent(turner.transform, false);
                go.transform.localPosition = m.M.GetColumn(3);
                go.transform.localRotation = m.M.rotation;
                go.transform.localScale = m.M.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = m.Mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = m.Mats;
            }
            return true;
        }

        // One LOD level over every copied renderer: the whole shell culls together when it is under 1.5% of the screen height.
        static void AddLod(GameObject visual)
        {
            var rs = visual.GetComponentsInChildren<MeshRenderer>(true);
            if (rs.Length == 0) return;
            var lod = visual.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.015f, rs) });
            lod.RecalculateBounds();
        }

        // Remove the chest's own look: every child (meshes, colliders, snap points, open/closed lids) and the root's own colliders,
        // renderers and LOD group. A child carrying a game behaviour we depend on is kept and logged (not expected).
        static void Strip(GameObject root)
        {
            root.transform.localScale = Vector3.one;
            for (int i = root.transform.childCount - 1; i >= 0; i--)
            {
                var ch = root.transform.GetChild(i).gameObject;
                if (ch.GetComponentInChildren<Container>(true) || ch.GetComponentInChildren<ZNetView>(true) || ch.GetComponentInChildren<WearNTear>(true))
                {
                    Plugin.Log.LogWarning($"{root.name}: chest child '{ch.name}' holds a game behaviour; kept.");
                    continue;
                }
                Object.DestroyImmediate(ch);
            }
            foreach (var c in root.GetComponents<Collider>()) Object.DestroyImmediate(c);
            var lod = root.GetComponent<LODGroup>(); if (lod) Object.DestroyImmediate(lod);
            var mr = root.GetComponent<MeshRenderer>(); if (mr) Object.DestroyImmediate(mr);
            var mf = root.GetComponent<MeshFilter>(); if (mf) Object.DestroyImmediate(mf);
        }

        static int BuildColliders(SizeDef d, GameObject root)
        {
            int layer = LayerMask.NameToLayer("piece");
            var boxes = Layout.Colliders(d.Size, d.W, d.H, d.D);
            for (int i = 0; i < boxes.Count; i++)
            {
                var b = boxes[i];
                var go = new GameObject("sstruct_col" + i);
                go.layer = layer >= 0 ? layer : root.layer;
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3(b.Cx, b.Cy, b.Cz);
                go.transform.localRotation = Quaternion.Euler(b.Pitch, b.Yaw, 0f);
                go.AddComponent<BoxCollider>().size = new Vector3(b.Sx, b.Sy, b.Sz);
            }
            return boxes.Count;
        }

        // 0.9.0 round 2: a vanilla part's meshes placed on a box under any parent, for the client-only unit furniture (ShelfPresenter).
        // Same reader and fit as the shell's parts; returns false when the part is unknown to the game.
        public static bool PlacePart(Transform parent, int index, PartBox b)
        {
            var p = PrefabManager.Instance.GetPrefab(b.Name);
            if (!p) { if (warned.Add(b.Name)) Plugin.Log.LogWarning($"Unit part '{b.Name}' not found in the game; skipped."); return false; }
            return Place(parent, index, b, p);
        }

        // Point every game reference at what exists now. All three health looks = our one visual (SetHealthVisual then keeps it
        // on); lids, wet/snow overlays and fragment roots cleared, fragments off. Then a generic pass nulls any Unity reference
        // field on the root's behaviours that still points at a destroyed child, and logs it, so nothing touches a dead object.
        static void Wire(GameObject root, GameObject visual)
        {
            var w = root.GetComponent<WearNTear>();
            if (w)
            {
                w.m_new = w.m_worn = w.m_broken = visual;
                w.m_wet = null;
                w.m_snow = w.m_snowWorn = w.m_snowBroken = null;
                w.m_fragmentRoots = null;
                w.m_autoCreateFragments = false;
            }
            var c = root.GetComponentInChildren<Container>(true);
            if (c) { c.m_open = null; c.m_closed = null; }
            var p = root.GetComponent<Piece>();
            if (p) p.m_comfortObject = null;
            // ZNetView.Awake applies a scale stored in the ZDO when m_syncInitialScale is set; a pre-0.4.0 building must never come
            // back with the old scaled-chest factors on the new shell. (The chest prefab's own value is unread on this box.)
            var nv = root.GetComponent<ZNetView>();
            if (nv) nv.m_syncInitialScale = false;
            foreach (var mb in root.GetComponents<MonoBehaviour>())
            {
                if (!mb) continue;
                foreach (var f in mb.GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
                {
                    if (!typeof(Object).IsAssignableFrom(f.FieldType)) continue;
                    var v = f.GetValue(mb) as Object;
                    if (!ReferenceEquals(v, null) && !v)
                    {
                        f.SetValue(mb, null);
                        Plugin.Log.LogWarning($"{root.name}: {mb.GetType().Name}.{f.Name} pointed at a removed chest part; cleared.");
                    }
                }
            }
        }
    }
}
