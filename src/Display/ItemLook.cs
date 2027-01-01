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
        public sealed class Part { public Mesh Mesh; public Material[] Mats; public int Layer; public PartPose Pose; }

        public string Prefab;
        public readonly List<Part> Parts = new List<Part>();
        public bool HeadDown;            // the model stands on its tip with a broad flat top: turned over on a shelf (ShownOrient.HeadDown)
        public bool Paired;              // a twin weapon whose model holds one: held twice here (TwinWeapons)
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
        public bool Meal;                // eaten, and made by a recipe or on the fire (GameFacts.IsMeal): a served dish (RealSize.IsDish)
        public string Skill;             // the skill the thing is used with (Skills.SkillType), for which end hangs up
        float[] grip, forward, ground; List<float> points; List<float[]> partHeads;   // for HungEnds (pure) until UpEnd is worked out: the hand's place and the joint's direction in this look's frame (null: never put on a joint), the model's points, each part's own head
        public bool Level;               // a crossbow: stock along z, bow at +z; it hangs level (ShownOrient.FitLevel)
        public float[] RealLo, RealHi;   // the box round the model's own points, where a script may read them (null: not known); B can be larger (a part askew in its box)
        public float RealRound;          // the farthest of those points from their middle, seen from above (0: not known)
        public int UpEnd;                // the end of the long axis that hangs up (HungEnds, pure; 0 = not known or no rule: as it is)
        public string Broken;            // why this look would be drawn magenta (DrawableMaterial, pure); null = it is fine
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

        public static void Forget() { cache.Clear(); wornCache.Clear(); hungCache.Clear(); setCache.Clear(); }

        public static ItemLook Get(string prefabName)
        {
            if (string.IsNullOrEmpty(prefabName)) return null;
            if (cache.TryGetValue(prefabName, out var l)) return l;
            GameObject prefab = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(prefabName) : null;
            l = prefab ? Read(prefab, prefab.transform, null, Pair(prefab)) : null;
            if (l != null) ReadWorn(prefab, l);
            if (l == null || !l.Drawable)
            {
                if (warned.Add(prefabName)) Plugin.Log.LogInfo($"Shown contents: item '{prefabName}' has no drawable mesh; it is counted on the sign only.");
                l = null;
            }
            cache[prefabName] = l;
            return l;
        }
        // A kind that would be drawn magenta, on the ground or in the hand: shown as a small crate with its picture. A folded garment and a scroll never use the item's own material.
        public static bool IsBroken(string prefabName)
        {
            var l = Get(prefabName); if (l == null || l.Folded) return false;
            if (WornUnits.ClassOf(l.ItemType, null, prefabName) != WornClass.None) l = GetWorn(prefabName) ?? l;   // the model its rack shows
            return l.SayBroken();
        }
        // One line in the log a kind, the first time it is asked for.
        bool SayBroken() { if (Broken != null && warned.Add("magenta:" + Prefab)) Plugin.Log.LogWarning(Broken); return Broken != null; }

        // THE WORN MODEL: what the game puts on the character (decompiled VisEquipment). In the hand, on the back and on the head it instantiates the
        // item prefab's "attach" child (even an inactive one: the copy is switched on) and parents it to the joint with its world scale kept; a belt or
        // trinket the same with its "attach_<joint>" child. So the worn size is that child's own scale under the prefab, whatever the joint or the
        // quality. A kind with only a skinned worn mesh ("attach_skin", bound to the body's bones) has no free model: its ground model is used.
        static readonly Dictionary<string, ItemLook> wornCache = new Dictionary<string, ItemLook>();
        public static ItemLook GetWorn(string prefabName)
        {
            if (string.IsNullOrEmpty(prefabName)) return null;
            if (wornCache.TryGetValue(prefabName, out var l)) return l;
            var ground = Get(prefabName);
            GameObject prefab = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(prefabName) : null;
            if (prefab)
            {
                bool ring = ground != null && WornUnits.ClassOf(ground.ItemType, null, prefabName) == WornClass.Ring;   // measured head up, face to the front
                Transform child = prefab.transform.Find("attach");
                for (int i = 0; !child && i < prefab.transform.childCount; i++) { var c = prefab.transform.GetChild(i); if (c.name.StartsWith("attach_") && c.name != "attach_skin" && c.name != "attach_back" && c.name != "attach_cook") child = c; }
                if (child) { l = Read(prefab, child, ground != null && ground.ItemType == "Helmet" ? HeadTurn(prefab) : null, Pair(prefab), ring); ReadWorn(prefab, l); if (!l.Drawable) l = null; }
                else if (ring) { l = Read(prefab, prefab.transform, null, false, true); ReadWorn(prefab, l); if (!l.Drawable) l = null; }
            }
            wornCache[prefabName] = l = l ?? ground;
            return l;
        }
        // A piece of headgear SET DOWN on a board (no stand): the same model as worn, tipped until it lies (StandTop.Level, pure). A mesh a script may not read stays as it is.
        static readonly Dictionary<string, ItemLook> setCache = new Dictionary<string, ItemLook>();
        public static ItemLook GetSet(string prefabName)
        {
            if (string.IsNullOrEmpty(prefabName)) return null;
            if (setCache.TryGetValue(prefabName, out var l)) return l;
            GameObject prefab = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(prefabName) : null;
            if (prefab) { var child = prefab.transform.Find("attach"); l = Read(prefab, child ? child : prefab.transform, child ? HeadTurn(prefab) : null, false, false, null, true); ReadWorn(prefab, l); if (!l.Drawable) l = null; }
            return setCache[prefabName] = l;
        }
        public static (float x, float y, float z)? WornSize(string prefabName) { var l = GetWorn(prefabName); if (l == null) return null; var b = l.B.size * l.MostScale(null); return (b.x, b.y, b.z); }   // as it is drawn

        // How the game turns a worn helmet: the helmet joint of the player's own prefab, then the item's "equipoffset" (VisEquipment.AttachItem parents the child
        // to the joint with no turn of its own). In this frame y is up and z is the wearer's front. Null when there is no player prefab to read.
        static Quaternion? HeadTurn(GameObject item)
        {
            var player = Game.instance ? Game.instance.m_playerPrefab : null;
            var vis = player ? player.GetComponent<VisEquipment>() : null;
            if (!vis || !vis.m_helmet) return null;
            var off = item.transform.Find("equipoffset");
            return Quaternion.Inverse(player.transform.rotation) * vis.m_helmet.rotation * (off ? off.rotation : Quaternion.identity);
        }

        // THE LOOK AS IT HANGS ON A WALL (TrophyPose, pure): the item's "attach" child (its "attachobj" when it has one) where the game's own upright item stand
        // puts it, by the stand's attach point, the child's turn and the kind's offset for an upright stand (decompiled ItemStand.SetVisualItem). The turn
        // of every kind comes from the game's data. No attach child, or no stand to read: the drop model tipped forward, face to the room.
        static readonly Dictionary<string, ItemLook> hungCache = new Dictionary<string, ItemLook>();
        public bool AsOnStand;   // hung by the game's own data (false: the tipped drop model)
        public static ItemLook GetHung(string prefabName)
        {
            if (string.IsNullOrEmpty(prefabName)) return null;
            if (hungCache.TryGetValue(prefabName, out var l)) return l;
            GameObject prefab = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(prefabName) : null;
            if (prefab)
            {
                Transform attach = prefab.transform.Find("attach"); var wall = StandTurn();
                if (attach && wall != null)
                {
                    var sh = prefab.GetComponent<ItemDrop>()?.m_itemData?.m_shared;
                    var off = sh?.m_itemStandOffsets?.Find(o => o != null && (o.m_orientations & ItemStand.Orientation.Vertical) != 0) ?? new ItemStand.OrientationSettings();
                    var obj = attach.Find("attachobj"); if (!obj) obj = attach;
                    l = Read(prefab, obj, null, false, false, TrophyPose.Hung(wall, V(attach.localPosition), Q(attach.localRotation), V(attach.localScale), V(off.m_position), V(off.m_rotation), V(off.m_scale)));
                    l.AsOnStand = true;
                }
                if (l == null || !l.Drawable) l = Read(prefab, prefab.transform, null, false, false, TrophyPose.Lying());
                if (!l.Drawable) l = null;
            }
            if (Plugin.DevCommandsOn && l != null) Plugin.Log.LogInfo($"Shown hung on a wall: '{prefabName}' {(l.AsOnStand ? "as on the game's item stand" : "by the drop model tipped forward (no attach child or no stand)")}, {l.B.size.x:F2} x {l.B.size.y:F2} x {l.B.size.z:F2} m (along the wall, up, out).");
            hungCache[prefabName] = l;
            return l;
        }
        static float[] V(Vector3 v) => new[] { v.x, v.y, v.z };
        static float[] Q(Quaternion q) => new[] { q.x, q.y, q.z, q.w };
        // The turn of the upright item stand's attach point in the stand's own frame (+z out of the wall); null when the game has no such stand.
        static float[] standTurn;
        static float[] StandTurn()
        {
            if (standTurn != null) return standTurn;
            var go = ZNetScene.instance ? ZNetScene.instance.GetPrefab("itemstand") : null; var st = go ? go.GetComponent<ItemStand>() : null;
            if (!st || !st.m_attachOther) return null;
            return standTurn = Q(Quaternion.Inverse(st.transform.rotation) * st.m_attachOther.rotation);
        }

        // Whether the game shows the kind in both hands (TwinWeapons.IsPair, pure), from the item's shared data and its worn children.
        static bool Pair(GameObject prefab)
        {
            var drop = prefab.GetComponent<ItemDrop>();
            var sh = drop && drop.m_itemData != null ? drop.m_itemData.m_shared : null;
            if (sh == null) return false;
            return TwinWeapons.IsPair(sh.m_itemType.ToString(), sh.m_animationState.ToString(), sh.m_attack?.m_attackAnimation, sh.m_secondaryAttack?.m_attackAnimation, SkinFirst(prefab));   // the first of the two in child order is the one the game takes
        }

        // LOD 0 of every LOD group (a renderer listed in LOD 0 and a lower level counts as LOD 0), renderers outside any group as they
        // are; disabled renderers and inactive chains skipped; snow caps (Layout.IsSnowMesh) skipped.
        // `top` = the prefab itself (the ground model) or its worn child: only what is under it is read, and only the chain below it must be active.
        // `worn` = the turn the wearer's joint gives `top` (its own turn is dropped, as the game does); null = the root's frame. `pair` = shown in both hands.
        static ItemLook Read(GameObject prefab, Transform top, Quaternion? worn = null, bool pair = false, bool ring = false, float[] hung = null, bool level = false)
        {
            var look = new ItemLook { Prefab = prefab.name };
            var skip = new HashSet<Renderer>();
            foreach (var g in (hung != null ? prefab.transform : top).GetComponentsInChildren<LODGroup>(true))   // a hung child's detail levels may be listed on the prefab itself
            {
                var lods = g.GetLODs();
                if (lods.Length == 0) continue;
                var lod0 = new HashSet<Renderer>();
                foreach (var r in lods[0].renderers) if (r) lod0.Add(r);
                for (int i = 1; i < lods.Length; i++) foreach (var r in lods[i].renderers) if (r && !lod0.Contains(r)) skip.Add(r);
            }
            var toRoot = prefab.transform.worldToLocalMatrix;
            if (top != prefab.transform) toRoot = Matrix4x4.Scale(prefab.transform.localScale) * toRoot;   // world scale is what the game keeps
            if (worn != null) toRoot = Matrix4x4.Rotate(worn.Value * Quaternion.Inverse(top.rotation)) * Matrix4x4.Translate(-top.position);
            // `hung` = what turns `top`'s own frame into the wall's (TrophyPose): the look is kept exactly so, never squared up or turned over.
            if (hung != null)
            {
                var h = Matrix4x4.identity; for (int i = 0; i < 12; i++) h[i / 4, i % 4] = hung[i];
                toRoot = h * top.worldToLocalMatrix;
            }
            if (worn == null && hung == null && !ring) Hand(prefab, top, toRoot, look);
            float[] stock = null;   // a crossbow: the way its bow end points (the worn child's own +z), held in the hand or bound to the body
            if (worn == null && hung == null && !ring && IsCrossbow(prefab)) { var at = prefab.transform.Find("attach"); stock = V(toRoot.MultiplyVector((at ? at : top).forward).normalized); }
            bool first = true;
            // real-r4 step 5: the candidate mesh parts first, then LookParts.Keep drops the ones named as effects (a glow shell, a flare
            // quad, a shadow plane), keeping all when nothing would be left. Only meshes are ever copied (no particle system, light,
            // animator or any other component of the prefab), as before.
            var cands = new List<(Renderer r, Mesh mesh)>();
            var chains = new List<IReadOnlyList<string>>();
            foreach (var r in top.GetComponentsInChildren<Renderer>(true))
            {
                if (skip.Contains(r) || !r.enabled || !ActiveChain(r.transform, top)) continue;
                if (Layout.IsSnowMesh(r.name, r.transform.parent ? r.transform.parent.name : "")) continue;
                Mesh mesh = null;
                if (r is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;
                else if (r is MeshRenderer) { var mf = r.GetComponent<MeshFilter>(); if (mf) mesh = mf.sharedMesh; }
                if (!mesh || r.sharedMaterials.Length == 0) continue;   // a renderer without any material slot is no part of the look
                var chain = new List<string>();
                for (var t = r.transform; t && t != top; t = t.parent) chain.Add(t.name);
                cands.Add((r, mesh)); chains.Add(chain);
            }
            var keep = LookParts.Keep(chains, true);
            // Then by what the parts ARE: a material that would be drawn magenta, a flat effect sheet (LookParts.Drop).
            var seen = cands.ConvertAll(c => SeenOf(c.r, c.mesh, toRoot)); string cannot = LookParts.Drop(seen, keep, out int faulty);
            if (cannot != null) { look.Broken = DrawableMaterial.Line(prefab.name, cands[faulty].r.name, cannot); for (int i = 0; i < keep.Length; i++) keep[i] = true; }   // a crate of the whole thing's size
            var ms = new List<float[]>(); var idx = new List<int>();
            for (int ci = 0; ci < cands.Count; ci++)
            {
                if (!keep[ci]) { look.Stripped.Add(cands[ci].r.name); continue; }
                var m = toRoot * cands[ci].r.transform.localToWorldMatrix;
                ms.Add(new[] { m.m00, m.m01, m.m02, m.m03, m.m10, m.m11, m.m12, m.m13, m.m20, m.m21, m.m22, m.m23 }); idx.Add(ci);
            }
            // The frame the look is measured and drawn in: the prefab root's, or that of its largest part squared up to the root's axes when the
            // look's box is clearly smaller there (PartPose.Square / Tighter, pure).
            var plain = BoxOf(ms, idx, cands);
            int big = -1; float vol = -1f;
            for (int k = 0; k < ms.Count; k++) { var e = cands[idx[k]].mesh.bounds.size; var ps = PartPose.From(ms[k]); float v = Mathf.Abs(e.x * ps.Sx * e.y * ps.Sy * e.z * ps.Sz); if (v > vol) { vol = v; big = k; } }
            if (big >= 0 && worn == null && hung == null && !(pair && PartPose.Crossed(ms, idx.ConvertAll(i => V(cands[i].mesh.bounds.size)))))
            {
                var turn = PartPose.From(ms[big]).Square();
                var sq = ms.ConvertAll(m => PartPose.Turned(turn, m));
                var b = BoxOf(sq, idx, cands);
                if (PartPose.Tighter(plain.size.x, plain.size.y, plain.size.z, b.size.x, b.size.y, b.size.z))
                {
                    // Not when the model's own points are tighter still as it is: a mesh lying askew in its OWN axes that its maker has turned straight.
                    var own = ring ? null : TrueBox(ms, idx, cands);
                    if (own != null && PartPose.Tighter(b.size.x, b.size.y, b.size.z, own.Value.size.x, own.Value.size.y, own.Value.size.z)) look.trueBox = own;
                    else { ms = sq; look.grip = Turn3(turn, look.grip); look.forward = Turn3(turn, look.forward); look.ground = Turn3(turn, look.ground); stock = Turn3(turn, stock); }
                }
            }
            if (stock != null && ms.Count > 0)
            {
                var turn = PartPose.ToFront(stock); ms = ms.ConvertAll(m => PartPose.Turned(turn, m)); look.Level = true; look.trueBox = null;
                look.grip = Turn3(turn, look.grip); look.forward = Turn3(turn, look.forward); look.ground = Turn3(turn, look.ground);
            }
            // A look standing on its tip with a broad flat top is turned over (ShownOrient.HeadDown, pure), from the points of the meshes a
            // script may read: half a turn about x, for every part.
            if (hung == null) look.points = PointsOf(ms, idx, cands);
            look.HeadDown = hung == null && ShownOrient.HeadDown(look.points);
            if (ring && ms.Count > 0)
            {
                var rb = BoxOf(ms, idx, cands).size; var turn = RingBed.HeadUp(PointsOf(ms, idx, cands), rb.x, rb.y, rb.z);
                ms = ms.ConvertAll(m => PartPose.Turned(turn, m)); look.HeadDown = false;
            }
            if (level && ms.Count > 0 && StandTop.Level(PointsOf(ms, idx, cands)) is float[] down) { ms = ms.ConvertAll(m => PartPose.Turned(down, m)); look.HeadDown = false; look.trueBox = null; look.points = PointsOf(ms, idx, cands); }
            if (pair && ms.Count > 0)
            {
                // A pair whose model holds one weapon is held twice, side by side (TwinWeapons, pure): the size, the rack and the drawing all follow.
                var pb = BoxOf(ms, idx, cands); float[] mid = { pb.center.x, pb.center.y, pb.center.z }, size = { pb.size.x, pb.size.y, pb.size.z };
                var ax = TwinWeapons.Axes(size[0], size[1], size[2]);
                if (TwinWeapons.Holds(PartSpans(ms, idx, cands, ax.broad, ax.len), TriSpans(ms, idx, cands, ax.broad, ax.len), size[ax.broad], size[ax.len]) == 1)
                {
                    int one = ms.Count; var two = new List<float[]>();
                    for (int w = 0; w < 2; w++) for (int k = 0; k < one; k++) two.Add(TwinWeapons.Placed(ms[k], mid, size, w));
                    ms = two; idx.AddRange(idx.GetRange(0, one)); look.Paired = true;
                }
            }
            if (look.Paired) look.points = PointsOf(ms, idx, cands);   // held twice: the pair's own points
            if (worn == null && hung == null && !ring && look.points != null && look.points.Count > 0 && Hafted(prefab))
            {
                look.partHeads = new List<float[]>();
                for (int k = 0; k < ms.Count; k++)
                {
                    var ps = PartPose.From(ms[k]); var v = cands[idx[k]].mesh.vertices; int step = Mathf.Max(1, v.Length / PointsMax); var L = new List<float>();
                    for (int i = 0; i < v.Length; i += step) { L.Add(v[i].x * ps.Sx); L.Add(v[i].y * ps.Sy); L.Add(v[i].z * ps.Sz); }
                    look.partHeads.Add(HungEnds.PartHead(L, new[] { ps.R00, ps.R01, ps.R02, ps.R10, ps.R11, ps.R12, ps.R20, ps.R21, ps.R22 }));
                }
            }
            for (int k = 0; k < ms.Count; k++)
            {
                var r = cands[idx[k]].r; var mesh = cands[idx[k]].mesh; var m = ms[k];
                // real-r5 step C: ONE pose per part (PartPose, pure): the copy is drawn from it (Build) and B is measured through it
                // here, so a part with a skew or a mirror in its matrix is drawn exactly as large as it was measured.
                var pose = PartPose.From(m);
                look.Parts.Add(new Part { Mesh = mesh, Mats = r.sharedMaterials, Layer = r.gameObject.layer, Pose = pose });
                look.PartNames.Add(r.name);
                look.Skinned.Add(r is SkinnedMeshRenderer);
                var mb = mesh.bounds;
                var pb = pose.Bounds(mb.center.x, mb.center.y, mb.center.z, mb.extents.x, mb.extents.y, mb.extents.z);
                var lo = new Vector3(pb.x0, pb.y0, pb.z0); var hi = new Vector3(pb.x1, pb.y1, pb.z1);
                if (first) { look.B = new Bounds(lo, Vector3.zero); first = false; } else look.B.Encapsulate(lo);
                look.B.Encapsulate(hi);
                for (int s = 0; s < mesh.subMeshCount; s++) look.Triangles += (int)(mesh.GetIndexCount(s) / 3);
            }
            if (look.trueBox != null && !look.Paired) look.B = look.trueBox.Value;
            Real(look);
            return look;
        }

        static void Real(ItemLook look)
        {
            var p = look.points; if (p == null || p.Count < 3) return;
            look.RealLo = new[] { p[0], p[1], p[2] }; look.RealHi = new[] { p[0], p[1], p[2] };
            for (int i = 3; i + 2 < p.Count; i += 3) for (int a = 0; a < 3; a++) { look.RealLo[a] = Mathf.Min(look.RealLo[a], p[i + a]); look.RealHi[a] = Mathf.Max(look.RealHi[a], p[i + a]); }
            float mx = (look.RealLo[0] + look.RealHi[0]) / 2f, mz = (look.RealLo[2] + look.RealHi[2]) / 2f;
            for (int i = 0; i + 2 < p.Count; i += 3) look.RealRound = Mathf.Max(look.RealRound, Mathf.Sqrt((p[i] - mx) * (p[i] - mx) + (p[i + 2] - mz) * (p[i + 2] - mz)));
        }
        // The radius of the round a copy built standing in this box takes up, however it is turned: round the model's own points; not known: round its whole box.
        public float Round(Vector3 boxSize, float yaw, string place)
            => (RealRound > 0f ? RealRound : Mathf.Sqrt(B.size.x * B.size.x + B.size.z * B.size.z) / 2f) * PoseIn(boxSize, yaw, place, false, false, false, out _).Scale;
        // How far a copy built standing in this box is moved so that the model itself, not its box, rests and is in the middle (StandTop.Off, pure).
        public Vector3 Off(Vector3 boxSize, float yaw, string place)
        {
            var p = PoseIn(boxSize, yaw, place, false, false, false, out _); if (p.Pitch != 0f || p.Roll != 0f) return Vector3.zero;
            var o = StandTop.Off(V(B.min), V(B.max), RealLo, RealHi, p.Yaw, p.Scale); return new Vector3(o.x, o.y, o.z);
        }
        // Where the hand holds a copy flat on a wall, from the middle of its box: along the wall, up. Null = not known (no free worn model, or a pair).
        public (float x, float y)? GripOnWall(Vector3 boxSize, string place)
        {
            if (grip == null || Paired) return null;
            var p = PoseIn(boxSize, 0f, place, true, false, false, out _); var g = ShownOrient.Posed(p, (grip[0] - B.center.x) * p.Scale, (grip[1] - B.center.y) * p.Scale, (grip[2] - B.center.z) * p.Scale); return (g.x, g.y);
        }
        // How high a copy hung in this box is drawn (longest axis upright).
        public float DrawnHung(Vector3 boxSize, float yaw, string place) { var p = PoseIn(boxSize, yaw, place, true, false, false, out _); return p.Height * p.Scale; }

        // Where the hand is and which way the joint's +z points, in the look's frame: the game sets the origin of the worn child on the joint, moved and turned
        // by the item's "equipoffset" (decompiled VisEquipment.AttachItem). For the ground model only when that child is part of it. The game takes the first
        // of "attach" and "attach_skin": with the second first the thing is bound to the body and "attach" is only how it lies on the ground: nothing known.
        static void Hand(GameObject prefab, Transform top, Matrix4x4 toRoot, ItemLook look)
        {
            var at = top != prefab.transform ? top : prefab.transform.Find("attach");
            if (!at || (at != top && !at.gameObject.activeSelf) || SkinFirst(prefab)) { if (SkinFirst(prefab)) look.ground = V(toRoot.MultiplyVector(prefab.transform.forward).normalized); return; }
            var off = prefab.transform.Find("equipoffset"); var back = off ? Quaternion.Inverse(off.rotation) : Quaternion.identity;
            var p = at.position; if (off) p += at.rotation * (back * -off.position);
            var q = toRoot.MultiplyPoint3x4(p); var f = toRoot.MultiplyVector(at.rotation * (back * Vector3.forward)).normalized;
            look.grip = V(q); look.forward = V(f);
        }
        static bool Hafted(GameObject prefab)
        {
            var sh = prefab.GetComponent<ItemDrop>()?.m_itemData?.m_shared; if (sh == null) return false;
            var rule = HungEnds.RuleFor(sh.m_itemType.ToString(), sh.m_skillType.ToString(), prefab.name); return rule == EndRule.HeadUp || rule == EndRule.GripUp;
        }
        static bool IsCrossbow(GameObject prefab)
        {
            var sh = prefab.GetComponent<ItemDrop>()?.m_itemData?.m_shared; return sh != null && WornUnits.IsCrossbow(sh.m_itemType.ToString(), sh.m_skillType.ToString());
        }
        static bool SkinFirst(GameObject prefab)
        {
            for (int i = 0; i < prefab.transform.childCount; i++) { string n = prefab.transform.GetChild(i).name; if (n == "attach") return false; if (n == "attach_skin") return true; }
            return false;
        }
        static float[] Turn3(float[] a, float[] v) => v == null ? null : new[] { a[0] * v[0] + a[1] * v[1] + a[2] * v[2], a[3] * v[0] + a[4] * v[1] + a[5] * v[2], a[6] * v[0] + a[7] * v[1] + a[8] * v[2] };
        // The box round every point of the look itself (not round its meshes' boxes); null when a mesh may not be read.
        Bounds? trueBox;
        static Bounds? TrueBox(List<float[]> ms, List<int> idx, List<(Renderer r, Mesh mesh)> cands)
        {
            Bounds? b = null;
            for (int k = 0; k < ms.Count; k++)
            {
                var mesh = cands[idx[k]].mesh; if (!mesh.isReadable) return null;
                var ps = PartPose.From(ms[k]);
                foreach (var v in mesh.vertices) { var q = ps.Apply(v.x, v.y, v.z); var p = new Vector3(q.x, q.y, q.z); if (b == null) b = new Bounds(p, Vector3.zero); else { var c = b.Value; c.Encapsulate(p); b = c; } }
            }
            return b;
        }

        static LookParts.Seen SeenOf(Renderer r, Mesh mesh, Matrix4x4 toRoot)
        {
            var m = toRoot * r.transform.localToWorldMatrix; var ps = PartPose.From(new[] { m.m00, m.m01, m.m02, m.m03, m.m10, m.m11, m.m12, m.m13, m.m20, m.m21, m.m22, m.m23 });
            var c = mesh.bounds.center; var e = mesh.bounds.extents; var q = ps.Bounds(c.x, c.y, c.z, e.x, e.y, e.z); var mats = r.sharedMaterials; string shader = null; bool blended = false, glows = false;
            foreach (var mt in mats)
            {
                var sh = mt ? mt.shader : null; if (!sh) continue;
                if (shader == null || LookParts.EffectShader(sh.name)) shader = sh.name;
                if (mt.renderQueue >= 3000) blended = true;
                for (int i = 0; i < sh.GetPropertyCount(); i++) if (sh.GetPropertyType(i) == UnityEngine.Rendering.ShaderPropertyType.Color && EmissionCap.IsGlowProp(sh.GetPropertyName(i))) { var g = mt.GetColor(sh.GetPropertyName(i)); if (g.r > 1e-4f || g.g > 1e-4f || g.b > 1e-4f) glows = true; }
            }
            return new LookParts.Seen { Own = new[] { Mathf.Abs(2f * e.x * ps.Sx), Mathf.Abs(2f * e.y * ps.Sy), Mathf.Abs(2f * e.z * ps.Sz) }, Lo = new[] { q.x0, q.y0, q.z0 }, Hi = new[] { q.x1, q.y1, q.z1 }, Shader = shader, Fault = FaultOf(mats), Blended = blended, Glows = glows };
        }

        // The first of a renderer's materials the game would draw magenta (DrawableMaterial, pure); null = all fine.
        static string FaultOf(Material[] mats)
        {
            if (mats == null) return null;
            foreach (var m in mats) { var sh = m ? m.shader : null; var f = DrawableMaterial.Fault(m, sh ? sh.name : null, sh && sh.isSupported); if (f != null) return f; }
            return null;
        }

        static List<TwinWeapons.Span> PartSpans(List<float[]> ms, List<int> idx, List<(Renderer r, Mesh mesh)> cands, int broad, int len)
        {
            var L = new List<TwinWeapons.Span>();
            for (int k = 0; k < ms.Count; k++)
            {
                var b = BoxOf(new List<float[]> { ms[k] }, new List<int> { idx[k] }, cands);
                L.Add(new TwinWeapons.Span { A0 = b.min[broad], A1 = b.max[broad], L0 = b.min[len], L1 = b.max[len] });
            }
            return L;
        }
        // Every triangle of the look; null when one mesh may not be read or there are too many to look at once.
        static List<TwinWeapons.Span> TriSpans(List<float[]> ms, List<int> idx, List<(Renderer r, Mesh mesh)> cands, int broad, int len)
        {
            var L = new List<TwinWeapons.Span>();
            for (int k = 0; k < ms.Count; k++)
            {
                var mesh = cands[idx[k]].mesh;
                if (!mesh.isReadable) return null;
                var v = mesh.vertices; var t = mesh.triangles; var ps = PartPose.From(ms[k]);
                if (L.Count + t.Length / 3 > 60000) return null;
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    var s = new TwinWeapons.Span { A0 = float.MaxValue, L0 = float.MaxValue, A1 = float.MinValue, L1 = float.MinValue };
                    for (int j = 0; j < 3; j++)
                    {
                        var p = v[t[i + j]]; var q = ps.Apply(p.x, p.y, p.z);
                        float a = broad == 0 ? q.x : broad == 1 ? q.y : q.z, l = len == 0 ? q.x : len == 1 ? q.y : q.z;
                        s.A0 = Mathf.Min(s.A0, a); s.A1 = Mathf.Max(s.A1, a); s.L0 = Mathf.Min(s.L0, l); s.L1 = Mathf.Max(s.L1, l);
                    }
                    L.Add(s);
                }
            }
            return L;
        }

        static Bounds BoxOf(List<float[]> ms, List<int> idx, List<(Renderer r, Mesh mesh)> cands)
        {
            var b = new Bounds(); bool first = true;
            for (int k = 0; k < ms.Count; k++)
            {
                var mb = cands[idx[k]].mesh.bounds;
                var q = PartPose.From(ms[k]).Bounds(mb.center.x, mb.center.y, mb.center.z, mb.extents.x, mb.extents.y, mb.extents.z);
                var lo = new Vector3(q.x0, q.y0, q.z0);
                if (first) { b = new Bounds(lo, Vector3.zero); first = false; } else b.Encapsulate(lo);
                b.Encapsulate(new Vector3(q.x1, q.y1, q.z1));
            }
            return b;
        }
        // At most PointsMax points a mesh, of the meshes a script may read (x, y, z triples in the look's frame); empty when one part is not readable
        // (half a model's points would say nothing about its foot).
        const int PointsMax = 1500;
        static List<float> PointsOf(List<float[]> ms, List<int> idx, List<(Renderer r, Mesh mesh)> cands)
        {
            var L = new List<float>();
            for (int k = 0; k < ms.Count; k++)
            {
                var mesh = cands[idx[k]].mesh;
                if (!mesh.isReadable) return new List<float>();
                var v = mesh.vertices; var ps = PartPose.From(ms[k]);
                int step = Mathf.Max(1, v.Length / PointsMax);
                for (int i = 0; i < v.Length; i += step) { var q = ps.Apply(v[i].x, v[i].y, v[i].z); L.Add(q.x); L.Add(q.y); L.Add(q.z); }
            }
            return L;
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
                    l.ItemType = shared.m_itemType.ToString(); l.Skill = shared.m_skillType.ToString();
                    l.UpEnd = HungEnds.UpEnd(HungEnds.RuleFor(l.ItemType, l.Skill, l.Prefab), new HungEnds.Model { Lo = V(l.B.min), Hi = V(l.B.max), Grip = l.grip, Forward = l.forward, Ground = l.ground, Reversed = HungEnds.Reversed(l.Skill, shared.m_attack?.m_attackAnimation, l.ItemType), Points = l.points, PartHeads = l.partHeads });
                    l.Meal = GameFacts.IsMeal(shared);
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
            finally { l.points = null; l.partHeads = null; }
        }

        static bool ActiveChain(Transform t, Transform root)
        {
            for (; t && t != root; t = t.parent) if (!t.gameObject.activeSelf) return false;
            return true;
        }

        // The turn and scale of a copy in a box at a place: the box cut by the place's size cap, then the place's rule (hung, on edge, standing).
        ShownPose PoseIn(Vector3 boxSize, float yaw, string place, bool hang, bool face, bool onEdge, out Vector3 capped)
        {
            var cap = SizeCap.Apply(boxSize.x, boxSize.y, boxSize.z, place, Cap); var uncut = boxSize;
            boxSize = capped = new Vector3(cap.x, cap.y, cap.z);
            // storehouse-r1 Part A: the turn and the scale come from ShownOrient (pure, tests/OrientTests.cs): the facing yaw, plus a
            // quarter turn when the look's longer side would lie across the run; the scale from the TURNED footprint.
            // real-r1 step 3: a hung copy is turned so its longest axis is vertical (ShownOrient.FitHung: pitch / roll), then hung by its top.
            // real-r3 step 3: a flat look on a shelf cell stands on edge (ShownOrient.FlatOnEdge; with Size cap on only).
            var pose = place == WornUnits.HelmShelf + " cell" || place == WornUnits.HelmWide + " cell" || place == WornUnits.RingTray + " cell" ? ShownOrient.FitFacing(B.size.x, B.size.y, B.size.z, boxSize.x, boxSize.y, boxSize.z, yaw)
                     : hang && Level ? ShownOrient.FitLevel(B.size.x, B.size.y, B.size.z, boxSize.x, boxSize.y, boxSize.z, yaw)
                     : place != null && place.EndsWith(" cell", System.StringComparison.Ordinal) && WornUnits.IsLongWall(place.Substring(0, place.Length - 5)) ? ShownOrient.FitAlongWall(B.size.x, B.size.y, B.size.z, boxSize.x, boxSize.y, boxSize.z, yaw)
                     : hang && face ? ShownOrient.EndUp(ShownOrient.FitHungFace(B.size.x, B.size.y, B.size.z, boxSize.x, boxSize.y, boxSize.z, yaw), UpEnd)   // one end up per kind (HungEnds)
                     : hang ? ShownOrient.EndUp(ShownOrient.FitHung(B.size.x, B.size.y, B.size.z, boxSize.x, boxSize.y, boxSize.z, yaw), UpEnd)
                     : ShownOrient.AtPlace(B.size.x, B.size.y, B.size.z, uncut.x, uncut.y, uncut.z, yaw, place, Cap, onEdge);
            if (HeadDown && !hang && !onEdge && pose.Pitch == 0f && ShownOrient.MayTurnOver(place)) pose.Pitch = 180f;
            pose.Scale = Mathf.Min(pose.Scale, MostScale(place));
            return pose;
        }

        // The most this kind is scaled at a place (RealSize, pure): a loose gem at a gem's size; everything else up to its model. Section units only (Life
        // off: the older drawing, whose trays hold a few large ones), but a served dish is a portion in both.
        public static bool Life = true;
        public float MostScale(string place) => Life ? RealSize.Scale(Prefab, ItemType, place, B.size.x, B.size.y, B.size.z, Meal) : RealSize.DishScale(Prefab, ItemType, Meal, B.size.x, B.size.y, B.size.z);

        // The size of the copy Build would draw (along x, up, along z): what the resting rule needs to set it down on something.
        public Vector3 Drawn(Vector3 boxSize, float yaw, string place)
        {
            var p = PoseIn(boxSize, yaw, place, false, false, false, out _);
            return new Vector3(p.FootX * p.Scale, p.Height * p.Scale, p.FootZ * p.Scale);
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
            var pose = PoseIn(boxSize, yaw, place, hang, face, onEdge, out var capped);
            float dropY = boxSize.y - capped.y;   // the capped box keeps the original floor (standing) or top (hung)
            boxSize = capped;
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
            // real-r5 step B: with dev commands on, the built meshes are kept for the built-size check after the loop (nothing otherwise).
            var built = Plugin.DevCommandsOn ? new List<(Transform t, Mesh m, string n)>() : null;
            int made = Meshes(under, offset, variant, built);
            if (Plugin.DevCommandsOn) BuiltCheck(parent, boxSize, place, built);
            return made;
        }

        // The copy HUNG on the board at the back of its place (a look from GetHung): w along the wall, h high, d out into the room, `parent` at the place's middle;
        // `yaw` = the way the wall faces. The look already has its face to the room: it is only fitted, never turned (TrophyPose.Fit, pure).
        public int BuildHung(Transform parent, float w, float h, float d, float yaw, int variant, string place, bool stands = false)
        {
            var cap = SizeCap.Apply(w, h, d, place, Cap); float back = stands ? 0f : (d - cap.z) / 2f, low = stands ? (h - cap.y) / 2f : 0f;   // the cut place keeps its back (its floor)
            var f = TrophyPose.Fit(B.min.x, B.min.y, B.min.z, B.max.x, B.max.y, B.max.z, cap.x, cap.y, cap.z, stands);
            if (Plugin.DevCommandsOn && SizeLog.Take(sized, NotLogged, Prefab)) Plugin.Log.LogInfo(SizeLog.Line(Prefab, B.size.x, B.size.y, B.size.z, cap.x, cap.y, cap.z, f.Scale, place, Stripped));
            var holder = new GameObject("item_" + Prefab);
            holder.transform.SetParent(parent, false);
            var turn = Quaternion.Euler(0f, yaw, 0f);
            holder.transform.localRotation = turn;
            holder.transform.localPosition = turn * new Vector3(f.X, f.Y - low, f.Z - back);
            holder.transform.localScale = Vector3.one * f.Scale;
            return Meshes(holder.transform, Vector3.zero, variant, null);
        }

        // The copy LAID DOWN at `scale` (the size its piece was settled at) about `parent`: its longest axis along x, its thinnest up, its middle at the parent's (HoldingPile.Lay, pure).
        public int BuildLaid(Transform parent, int variant, float scale)
        {
            var m = HoldingPile.Lay(B.size.x, B.size.y, B.size.z);
            var turn = new GameObject("item_" + Prefab);
            turn.transform.SetParent(parent, false);
            turn.transform.localScale = Vector3.one * Mathf.Min(1f, scale);
            turn.transform.localRotation = Quaternion.LookRotation(new Vector3(m[2], m[5], m[8]), new Vector3(m[1], m[4], m[7]));
            return Meshes(turn.transform, -B.center, variant, null);
        }

        // Every part of the look as a plain mesh under `under`, moved by `offset`.
        int Meshes(Transform under, Vector3 offset, int variant, List<(Transform t, Mesh m, string n)> built)
        {
            int made = 0;
            if (SayBroken())
            {
                // Never magenta: where a crate with its picture has no place (a hook, a rafter, the unsorted heap) a small closed crate of the thing's own size.
                var c = B.center + offset; var crate = SizeCap.BoxParts(Mathf.Max(0.1f, B.size.x), Mathf.Max(0.1f, B.size.y), Mathf.Max(0.1f, B.size.z), true);
                for (int i = 0; i < crate.Count; i++) { var q = crate[i]; q.Cx += c.x; q.Cy += c.y; q.Cz += c.z; StorageStructures.Models.PlacePart(under, i, q); }
                return 0;
            }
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
                if (built == null || built.Count == 0 || !parent || trueBox != null || builtSaid.Contains(Prefab + "|" + (place ?? ""))) return;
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
