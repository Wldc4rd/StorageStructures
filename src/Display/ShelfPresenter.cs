// 0.9.0 round 2 (design-shown-r2.md). CLIENT-ONLY presenter: one per placed building, attached by IndexBinding's
// Container.Awake postfix when the game is not headless. It reads the building's WarehouseIndex (dirty on Inventory.m_onChanged,
// which fires for every local add/remove/move AND for Container.Load when another player's change arrives: decomp/Container.cs
// 479-498 -> Inventory.Load -> Changed() at Inventory.cs 868-889 / 1107-1125), makes a UnitPlan (UnitPlanner, pure) and builds, for
// every bay whose signature moved, that bay's FURNITURE (the unit type's vanilla parts, Models.PlacePart) and its CELL MODELS (item
// copies, ItemLook). The two lean-to roof strips are drawn while any bay under them is in use. Checks once a second, staggered; one
// rebuild per frame over every building; nothing while [Display] Show contents is off or the camera is past [Display] Contents
// distance (the root is then switched off, not destroyed).
// VISUAL ONLY, CLIENT ONLY: no ZDO, no ZNetView, no collider, no ItemDrop on anything made here (a player walks through a unit);
// nothing is written to the world; the stored items are only read (GetAllItems through the index). A failure here logs ONE error
// line and disables this presenter; the building keeps working as storage (RESILIENCE.md rule). Not seen running.
// Shaped for a later merge/instancing step: a bay root holds exactly its furniture and cells, so Mesh.CombineMeshes per bay (or
// Graphics.RenderMeshInstanced per look) can replace the per-cell GameObjects without touching the plan or the index.
using System;
using System.Collections.Generic;
using StorageStructures.Logic;
using UnityEngine;

namespace StorageStructures.Display
{
    public sealed class ShelfPresenter : MonoBehaviour
    {
        public const string RootName = "sstruct_shown";

        Container container;
        WarehouseIndex index;
        SizeDef def;
        ShownPart.Runs runs;
        GameObject root;
        Transform[] bayRoots;
        GameObject roofLeft, roofRight;
        Transform mountsRoot, raftersRoot, hooksRoot;   // wow-r1: the gable trophies, the rafter bundles and the hooks (rebuilt only when their signature moves)
        int extrasShown = int.MinValue;
        UnitPlan shown;
        int shownRevision = -1, shownKey = -1, shownMap = -1;
        float next;
        bool failed;
        static int rebuiltFrame = -1;
        public static int Live { get; private set; }
        // Counts over this building's current display, for the measurement log line (sstruct_shown_stat and the rebuild line).
        public int Models { get; private set; }
        public int Renderers { get; private set; }
        public int FurnitureParts { get; private set; }
        public int Objects => root ? root.GetComponentsInChildren<Transform>(true).Length : 0;

        public UnitPlan Plan => shown;
        // wow-r1 step 2: the drawn cells' boxes (building space) for the crosshair name (ItemNameHover reads; rebuilt with the plan only).
        public PickTable Picks { get; private set; }
        public bool Drawn => root && root.activeSelf && shown != null;
        public float Reach => def == null ? 0f : Mathf.Sqrt(def.W * def.W + def.H * def.H + def.D * def.D) / 2f + ShelfLayout.LeanDepth;

        public static void Attach(Container c)
        {
            if (!c || c.GetComponent<ShelfPresenter>()) return;
            var p = c.gameObject.AddComponent<ShelfPresenter>();
            p.container = c;
        }

        public static ShelfPresenter Of(Container c) => c ? c.GetComponent<ShelfPresenter>() : null;

        void Start()
        {
            try
            {
                index = IndexBinding.For(container);
                def = Settings.Def(Warehouse.SizeOf(container));
                if (index == null || def == null || !ShownPart.TryGet(def.Size, out runs)) { enabled = false; return; }
                root = new GameObject(RootName);
                root.transform.SetParent(transform, false);
                bayRoots = new Transform[runs.Bays.Count];
                for (int b = 0; b < bayRoots.Length; b++)
                {
                    var g = new GameObject("bay" + b);
                    g.transform.SetParent(root.transform, false);
                    bayRoots[b] = g.transform;
                }
                next = Time.time + UnityEngine.Random.value;   // spread many buildings' checks over the second
                Live++;
                Picks = new PickTable();
                ItemNameHover.Register(this);
            }
            catch (Exception e) { Fail(e); }
        }

        void OnDestroy() { if (root) Live--; ItemNameHover.Unregister(this); }

        void Update()
        {
            if (failed || Time.time < next) return;
            next = Time.time + 1f;
            try { Check(); }
            catch (Exception e) { Fail(e); }
        }

        void Fail(Exception e)
        {
            failed = true;
            enabled = false;
            if (root) root.SetActive(false);
            Plugin.Log.LogError($"Shown contents: presenter on {container?.m_name} failed and is off for this building ({e.GetType().Name}: {e.Message}); storage is unaffected.");
        }

        bool Near()
        {
            var cam = Utils.GetMainCamera();
            if (!cam) return false;
            float d = DisplayConfig.Distance.Value + Mathf.Max(def.W, def.D);
            return (cam.transform.position - transform.position).sqrMagnitude <= d * d;
        }

        // The cap: the building's CURRENT tier's slots x models per slot (the author 3.5): a safety bound, not a design limit.
        public static int CapFor(Container c, int modelsPerSlot) => ShownRules.Cap(Plugin.Capacity(Warehouse.Tier(c)), modelsPerSlot);

        void Check()
        {
            if (!root) return;
            bool want = DisplayConfig.Show.Value && Near();
            if (root.activeSelf != want) root.SetActive(want);
            if (!want) return;
            var idx = index.Current();
            int mps = DisplayConfig.ModelsPerSlot.Value, tierSlots = Plugin.Capacity(Warehouse.Tier(container));
            bool cabinets = DisplayConfig.Cabinets.Value;
            bool trophies = cabinets && DisplayConfig.Trophies.Value, rafters = cabinets && DisplayConfig.Rafters.Value, hooks = cabinets && DisplayConfig.Hooks.Value;
            int key = (cabinets ? 1000000 : 0) + (trophies ? 2000000 : 0) + (rafters ? 4000000 : 0) + (hooks ? 8000000 : 0) + mps * 100000 + tierSlots;
            // Cabinets r1: which cabinet each kind is drawn in (another mod's accept lists when present, else our sections).
            // [Display] Cabinets off: no lookup at all, the plan without cabinets.
            var map = cabinets ? Compat.StorehouseLists.Current() : null;
            int mapVersion = cabinets ? Compat.StorehouseLists.Version : -1;
            if (idx.Revision == shownRevision && key == shownKey && mapVersion == shownMap) return;
            if (rebuiltFrame == Time.frameCount) { next = Time.time; return; }   // another building rebuilt this frame: next frame
            rebuiltFrame = Time.frameCount;
            // wow-r1: the gable mounts and rafter segments this size offers, when their switches are on.
            var extras = ShownRules.ExtrasFor(cabinets, trophies, runs.Mounts.Count, rafters, runs.Segments.Count, hooks, runs.Hooks.Count);
            var plan = UnitPlanner.Plan(idx, runs.All, tierSlots, mps, CapFor(container, mps), ShownRules.CabinetLookup(cabinets, map), extras);
            var changed = UnitPlanner.ChangedBays(shown, plan);
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            int made = 0;
            foreach (int b in changed) made += RebuildBay(b, plan.Bays[b]);
            bool roofsMoved = Roofs(plan);
            // wow-r1: the extras are redrawn as one group when what they show moved (a trophy kind in or out, a bundle more or fewer).
            if (plan.ExtrasSignature != extrasShown) { made += RebuildExtras(plan); extrasShown = plan.ExtrasSignature; roofsMoved = true; }
            // wow-r1 step 2: the pick table follows the plan (only on a pass that planned; never on its own schedule).
            if (Picks != null) PickTableBuild.From(plan, runs.Bays, runs.Places, idx, Picks, runs.Mounts, runs.Segments, runs.Hooks);
            shown = plan;
            shownRevision = idx.Revision;
            shownKey = key;
            shownMap = mapVersion;
            // perf-r1: nothing rebuilt (a count moved inside a fill step) = the same objects as last time: no recount, no log line.
            if (!ShownRules.Recount(changed.Count, roofsMoved)) return;
            Count();
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            Plugin.Log.LogInfo(StatLine(container.m_name, idx, plan, changed.Count, made, ms));
        }

        // The one log line for the author's measurement (also what sstruct_shown_stat prints).
        public string StatLine(string name, DisplayIndex idx, UnitPlan plan, int changedBays, int madeRenderers, double ms)
            => $"Shown contents: {name} rev {idx.Revision}: {idx.Stacks} stacks / {idx.Models} kinds -> {plan.BaysUsed}/{plan.BayCount} bays "
             + $"({plan.Bays.FindAll(b => b.Type != null && b.Outside).Count} outside), density {plan.Density}, {plan.CellCount} cells, {plan.ModelCount} models planned, "
             + $"{plan.NotShownKinds} kinds not shown; drawn now: {Models} models, {Renderers} renderers, {FurnitureParts} furniture parts, {Objects} objects; "
             + $"this pass {changedBays} bays rebuilt ({madeRenderers} renderers) in {ms:F1} ms.";

        void Count()
        {
            Models = 0; Renderers = 0; FurnitureParts = 0;
            if (!root) return;
            Renderers = root.GetComponentsInChildren<MeshRenderer>(true).Length;
            if (shown != null) foreach (var b in shown.Bays) foreach (var c in b.Cells) Models += c.Models;
            foreach (var t in bayRoots) if (t) { var f = t.Find("furniture"); if (f) FurnitureParts += f.childCount; }
        }

        // True when a roof was put up or taken down this pass.
        bool Roofs(UnitPlan plan)
        {
            bool left = Roof(ref roofLeft, runs.RoofLeft, plan.OutsideUsed(-1), "lean_roof_left");
            bool right = Roof(ref roofRight, runs.RoofRight, plan.OutsideUsed(1), "lean_roof_right");
            return left || right;
        }

        bool Roof(ref GameObject go, PartBox box, bool want, string name)
        {
            if (want == (go != null)) return false;
            if (!want) { Destroy(go); go = null; return true; }
            go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            StorageStructures.Models.PlacePart(go.transform, 0, box);
            return true;
        }

        // wow-r1: the gable mounts (a board and one trophy copy each) and the rafters (the tie beams while any bundle lies on them, then
        // one copy of the wood kind per segment, lying along z). Vanilla parts only, no collider, client only.
        int RebuildExtras(UnitPlan plan)
        {
            int made = 0;
            if (mountsRoot) Destroy(mountsRoot.gameObject);
            if (raftersRoot) Destroy(raftersRoot.gameObject);
            if (hooksRoot) Destroy(hooksRoot.gameObject);
            mountsRoot = null; raftersRoot = null; hooksRoot = null;
            if (plan.Mounts.Count > 0)
            {
                mountsRoot = new GameObject("mounts").transform;
                mountsRoot.SetParent(root.transform, false);
                int i = 0;
                foreach (var e in plan.Mounts)
                {
                    if (e.Slot < 0 || e.Slot >= runs.Mounts.Count) continue;
                    var m = runs.Mounts[e.Slot];
                    StorageStructures.Models.PlacePart(mountsRoot, i++, GableMounts.Board(m));
                    var look = ItemLook.Get(e.Prefab);
                    if (look == null) continue;
                    var box = GableMounts.ItemBox(m);
                    var at = new GameObject("mount" + e.Slot);
                    at.transform.SetParent(mountsRoot, false);
                    at.transform.localPosition = new Vector3(box.Cx, box.Cy, box.Cz);
                    made += look.Build(at.transform, new Vector3(box.Sx, box.Sy, box.Sz), m.Yaw, 1f, e.Variant);
                }
            }
            if (plan.Hooks.Count > 0)
            {
                // wow-r1 step 5: a peg under the tie and one copy of the kind hanging below it (the ties are drawn with the rafters group,
                // or here when no bundle lies on them).
                hooksRoot = new GameObject("hooks").transform;
                hooksRoot.SetParent(root.transform, false);
                int i = 0;
                var st = Layout.StyleOf(def.Size);
                if (plan.Rafters.Count == 0) foreach (var tie in runs.Ties) StorageStructures.Models.PlacePart(hooksRoot, i++, tie);
                foreach (var e in plan.Hooks)
                {
                    if (e.Slot < 0 || e.Slot >= runs.Hooks.Count) continue;
                    var k = runs.Hooks[e.Slot];
                    StorageStructures.Models.PlacePart(hooksRoot, i++, HookPlan.Peg(k, st));
                    var look = ItemLook.Get(e.Prefab);
                    if (look == null) continue;
                    var at = new GameObject("hook" + e.Slot);
                    at.transform.SetParent(hooksRoot, false);
                    at.transform.localPosition = new Vector3(k.Cx, k.Cy, k.Cz);
                    made += look.Build(at.transform, new Vector3(k.Sx, k.Sy, k.Sz), 0f, 1f, e.Variant);
                }
            }
            if (plan.Rafters.Count > 0)
            {
                raftersRoot = new GameObject("rafters").transform;
                raftersRoot.SetParent(root.transform, false);
                int i = 0;
                foreach (var tie in runs.Ties) StorageStructures.Models.PlacePart(raftersRoot, i++, tie);
                foreach (var e in plan.Rafters)
                {
                    if (e.Slot < 0 || e.Slot >= runs.Segments.Count) continue;
                    var sg = runs.Segments[e.Slot];
                    var look = ItemLook.Get(e.Prefab);
                    if (look == null) continue;
                    var at = new GameObject("bundle" + e.Slot);
                    at.transform.SetParent(raftersRoot, false);
                    at.transform.localPosition = new Vector3(sg.Cx, sg.Cy, sg.Cz);
                    // Yaw 90: the look's long side is laid along z (ShownOrient lays the longer side along the facing's run).
                    made += look.Build(at.transform, new Vector3(sg.Sx, sg.Sy, sg.Sz), 90f, 1f, e.Variant);
                }
            }
            return made;
        }

        // Empty the bay's root and build its furniture and cells. Furniture: the unit type's parts for this bay (UnitTypes.BayParts);
        // cells: `Models` copies of the kind's look in the cell's box (ShelfLayout.CellPlace), one centred or 2-8 in a grid.
        int RebuildBay(int b, BayUnit bay)
        {
            var br = bayRoots[b];
            for (int i = br.childCount - 1; i >= 0; i--) Destroy(br.GetChild(i).gameObject);
            if (bay.Type == null) return 0;
            var info = runs.Bays[b];
            var run = runs.All[info.RackIndex];
            var type = UnitTypes.Get(bay.Type);
            int made = 0;
            var furniture = new GameObject("furniture");
            furniture.transform.SetParent(br, false);
            int bayInRun = b - runs.Bays.Find(x => x.RackIndex == info.RackIndex).Bay;
            var parts = UnitTypes.BayParts(type, run, bayInRun, Layout.StyleOf(def.Size));
            for (int i = 0; i < parts.Count; i++) StorageStructures.Models.PlacePart(furniture.transform, i, parts[i]);
            foreach (var c in bay.Cells)
            {
                var look = ItemLook.Get(c.Prefab);
                if (look == null) continue;
                var p = ShelfLayout.CellPlace(runs.Places, info, type.CellsPerLevel, c.Cell, type.CellFillH);
                var cell = new GameObject("cell" + c.Cell);
                cell.transform.SetParent(br, false);
                cell.transform.localPosition = new Vector3(p.Cx, p.Cy, p.Cz);
                var box = new Vector3(p.Sx, p.Sy, p.Sz) * 0.9f;
                int n = Mathf.Clamp(c.Models, 1, 8);
                if (type.Arrange != null)
                {
                    // Cabinets r1: the type's arrangement (CabinetArrange, pure): lying along the run, heaped, standing in rows or hung.
                    var subs = CabinetArrange.Boxes(type.Arrange, n, box.x, box.y, box.z, CabinetArrange.RunAlongX(p.Yaw));
                    for (int k = 0; k < subs.Count; k++)
                    {
                        var q = subs[k];
                        var at = new GameObject("c" + k);
                        at.transform.SetParent(cell.transform, false);
                        at.transform.localPosition = new Vector3(q.Cx, q.Cy, q.Cz);
                        made += look.Build(at.transform, new Vector3(q.Sx, q.Sy, q.Sz), p.Yaw, 1f, c.Variant);
                    }
                    continue;
                }
                if (n == 1) { made += look.Build(cell.transform, box, p.Yaw, 1f, c.Variant); continue; }
                // A grid of n copies across the cell's floor: cols x rows, each copy in its own sub-box.
                int cols = n <= 2 ? 2 : n <= 4 ? 2 : n <= 6 ? 3 : 4, rows = (n + cols - 1) / cols;
                // storehouse-r1 Part A: copies of a long look lie side by side across its length (ShownOrient.GridAlongX).
                bool alongX = ShownOrient.GridAlongX(box.x, box.z, ShownOrient.Fit(look.B.size.x, look.B.size.y, look.B.size.z, box.x, box.y, box.z, p.Yaw, 1f));
                var sub = alongX ? new Vector3(box.x / cols, box.y, box.z / rows) : new Vector3(box.x / rows, box.y, box.z / cols);
                for (int k = 0; k < n; k++)
                {
                    int ci = k % cols, ri = k / cols;
                    float u = (ci + 0.5f) / cols - 0.5f, v = (ri + 0.5f) / rows - 0.5f;
                    var at = new GameObject("c" + k);
                    at.transform.SetParent(cell.transform, false);
                    at.transform.localPosition = alongX ? new Vector3(u * box.x, 0f, v * box.z) : new Vector3(v * box.x, 0f, u * box.z);
                    made += look.Build(at.transform, sub, p.Yaw, 1f, c.Variant);
                }
            }
            return made;
        }
    }
}
