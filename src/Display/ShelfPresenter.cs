// CLIENT-ONLY presenter: one per placed building, attached by IndexBinding's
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
using System.Linq;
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
        Transform lampsRoot;                            // real-r1 step 4: the lanterns (made once, with the first plan); their lights follow the camera's distance
        Light[] lamps = System.Array.Empty<Light>();
        bool lit;
        bool cards;                                      // real-r3 step 2: [Display] Crate cards (needs Size cap)
        bool lidOnlyDifferent;                           // real-r4 step 4: [Display] Lid samples only when different (needs Crate cards)
        bool irregular;                                  // [Display] Irregular crates (needs Size cap): small seeded offsets and turns
        bool weapons;                                    // [Display] Weapons stood and hung: the weapon rack poses (WeaponPose)
        bool sheets;                                     // real-r4 step 3: [Display] Sheets in crates (needs Size cap)
        HashSet<string> boxed = new HashSet<string>();   // real-r2 step 2: shelf kinds drawn as a small crate with a sample (SizeCap.Boxed)
        int boxedShown = int.MinValue;
        int extrasShown = int.MinValue;
        UnitPlan shown;
        // Section units: the section plan drawn now, its unit roots by place key, the grid, and the restructure clock.
        SectionPlan shownSections;
        SectionGrid grid;
        Transform unitsRoot;
        readonly Dictionary<string, Transform> unitRoots = new Dictionary<string, Transform>(StringComparer.Ordinal);
        float lastRepack = float.NegativeInfinity;
        int repackRevision = -1;
        bool sectionsOn;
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
        public SectionPlan Sections => shownSections;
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

        // The cap: the building's CURRENT tier's slots x models per slot: a safety bound on copies drawn, not a design limit.
        public static int CapFor(Container c, int modelsPerSlot) => ShownRules.Cap(Plugin.Capacity(Warehouse.Tier(c)), modelsPerSlot);

        void Check()
        {
            if (!root) return;
            bool want = DisplayConfig.Show.Value && Near();
            if (root.activeSelf != want) root.SetActive(want);
            if (!want) return;
            // lag-r3, log only: the index read (the same-stacks compare or a rebuild) and the rest of this pass are reported to the
            // building's reload meter when Log reloads is on (Reload.ReportDisplay does nothing otherwise).
            long tIndex = System.Diagnostics.Stopwatch.GetTimestamp();
            var idx = index.Current();
            double indexMs = Reload.Ms(tIndex);
            long tPass = System.Diagnostics.Stopwatch.GetTimestamp();
            try { Pass(idx); }
            finally { Reload.ReportDisplay(container, indexMs, Reload.Ms(tPass)); }
        }

        void Pass(DisplayIndex idx)
        {
            int mps = DisplayConfig.ModelsPerSlot.Value, tierSlots = Plugin.Capacity(Warehouse.Tier(container));
            bool cabinets = DisplayConfig.Cabinets.Value;
            bool trophies = cabinets && DisplayConfig.Trophies.Value, rafters = cabinets && DisplayConfig.Rafters.Value, hooks = cabinets && DisplayConfig.Hooks.Value;
            // real-r1 step 2: crates and bunches, each its own switch; both false = wow-r2's plan exactly.
            bool crates = cabinets && DisplayConfig.Crates.Value, bunches = hooks && DisplayConfig.Bunches.Value, trays = cabinets && DisplayConfig.Trays.Value;
            bool bunchCrates = crates && DisplayConfig.BunchCrates != null && DisplayConfig.BunchCrates.Value;   // real-r2 step 4
            bool jewels = trays && DisplayConfig.JewelTrays != null && DisplayConfig.JewelTrays.Value;   // real-r4 step 2
            var combined = Combined.None;   // the combined containers, each its own switch (all off = 0.9.9's plan)
            if (cabinets && DisplayConfig.ScrollRacks != null && DisplayConfig.ScrollRacks.Value) combined |= Combined.Scrolls;
            if (cabinets && DisplayConfig.ArmourPegs != null && DisplayConfig.ArmourPegs.Value) combined |= Combined.Armour;
            if (cabinets && DisplayConfig.BarPiles != null && DisplayConfig.BarPiles.Value) combined |= Combined.Bars;
            if (cabinets && DisplayConfig.Tubs != null && DisplayConfig.Tubs.Value) combined |= Combined.Tubs;
            if (cabinets && DisplayConfig.TrinketTrays != null && DisplayConfig.TrinketTrays.Value) combined |= Combined.Trays;
            if (cabinets && DisplayConfig.BottleCrates != null && DisplayConfig.BottleCrates.Value) combined |= Combined.Bottles;
            if (cabinets && DisplayConfig.FoodVessels != null && DisplayConfig.FoodVessels.Value) combined |= Combined.Food;
            if (cabinets && DisplayConfig.ArrowTubs != null && DisplayConfig.ArrowTubs.Value) combined |= Combined.Arrows;
            if (cabinets && DisplayConfig.WeaponsStood != null && DisplayConfig.WeaponsStood.Value) combined |= Combined.Weapons;
            weapons = (combined & Combined.Weapons) != 0;
            bool sizeCap = DisplayConfig.SizeCap != null && DisplayConfig.SizeCap.Value;   // real-r2 step 2: in the key so a flip of the switch redraws (the plan itself never sees it)
            ItemLook.FoldOn = (combined & Combined.Armour) != 0 && DisplayConfig.FoldedGarments != null && DisplayConfig.FoldedGarments.Value;   // drawing only: the plan never sees it
            cards = sizeCap && DisplayConfig.CrateCards != null && DisplayConfig.CrateCards.Value;   // real-r3 step 2: likewise
            lidOnlyDifferent = cards && DisplayConfig.LidSamples != null && DisplayConfig.LidSamples.Value;   // real-r4 step 4 (drawing only)
            sheets = sizeCap && DisplayConfig.SheetCrates != null && DisplayConfig.SheetCrates.Value;   // real-r4 step 3 (drawing only: the plan never sees it)
            irregular = sizeCap && DisplayConfig.IrregularCrates != null && DisplayConfig.IrregularCrates.Value;   // drawing only
            int key = (cabinets ? 1000000 : 0) + (trophies ? 2000000 : 0) + (rafters ? 4000000 : 0) + (hooks ? 8000000 : 0) + (crates ? 16000000 : 0) + (bunches ? 32000000 : 0) + (trays ? 64000000 : 0) + (sizeCap ? 128000000 : 0) + (bunchCrates ? 256000000 : 0) + (cards ? 512000000 : 0) + (jewels ? 1024000000 : 0) + mps * 100000 + tierSlots;
            key = unchecked(key * 31 + (int)combined);
            // Cabinets r1: which cabinet each kind is drawn in (another mod's accept lists when present, else our sections).
            // [Display] Cabinets off: no lookup at all, the plan without cabinets.
            var map = cabinets ? Compat.StorehouseLists.Current() : null;
            int mapVersion = cabinets ? Compat.StorehouseLists.Version : -1;
            // real-r1 step 4: the lights follow the camera's distance on this same pass: no rebuild, nothing allocated.
            Lights();
            if (idx.Revision == shownRevision && key == shownKey && mapVersion == shownMap) return;
            if (rebuiltFrame == Time.frameCount) { next = Time.time; return; }   // another building rebuilt this frame: next frame
            rebuiltFrame = Time.frameCount;
            // wow-r1: the gable mounts and rafter segments this size offers, when their switches are on.
            var extras = ShownRules.ExtrasFor(cabinets, trophies, runs.Mounts.Count, rafters, runs.Segments.Count, hooks, runs.Hooks.Count, bunches, bunchCrates);
            var lookup = ShownRules.CabinetLookup(cabinets, map, crates, trays, bunchCrates, jewels, combined);
            var plan = UnitPlanner.Plan(idx, runs.All, tierSlots, mps, CapFor(container, mps), lookup, extras);
            // Section units: the racks divided into 1 m sections and furnished with modular units (SectionPacker); the bay plan still
            // decides the extra places (gables, rafters, hooks) and is the switch-off path. In section mode the bays draw nothing.
            bool sections = SectionMode.On(DisplayConfig.SectionUnits != null && DisplayConfig.SectionUnits.Value, cabinets);
            key = unchecked(key * 31 + (sections ? 1 : 0));
            key = unchecked(key * 31 + (DisplayConfig.StoreUnits == null || DisplayConfig.StoreUnits.Value ? 1 : 0));   // round 12: a flip of Store units re-plans
            if (sections != sectionsOn)
            {
                // The mode flipped: clear whichever drawing the other mode left (the bays' roots or the units' roots) and plan afresh.
                sectionsOn = sections;
                if (sections) { foreach (var br in bayRoots) for (int i = br.childCount - 1; i >= 0; i--) Destroy(br.GetChild(i).gameObject); shown = null; }
                else { ClearUnits(); shownSections = null; }
            }
            var changed = sections ? new List<int>() : UnitPlanner.ChangedBays(shown, plan);
            // real-r2 step 2: the drawn-size cap and the boxed set follow the switch; the plan is the same either way, so a flip of the
            // switch or of the boxed set (a shared-model kind came or went) redraws every bay once; otherwise only the bays that moved.
            bool capOn = sizeCap;
            ItemLook.Cap = capOn;
            boxed = BoxedKinds(plan, capOn, sheets);
            // The emission cap is drawing only (the plan never sees it); a change of the setting redraws every bay once, like a switch.
            ItemLook.Emission = DisplayConfig.EmissionCap != null ? EmissionCap.Factor(DisplayConfig.EmissionCap.Value) : 1f;
            ItemLook.Bright = DisplayConfig.BrightnessCap != null ? BrightCap.Factor(DisplayConfig.BrightnessCap.Value) : 1f;
            int boxedSig = SizeCap.SignatureOf(boxed) + (capOn ? 1 : 0) + (cards ? 2 : 0) + (sheets ? 4 : 0) + (lidOnlyDifferent ? 8 : 0) + (irregular ? 16 : 0) + (ItemLook.FoldOn ? 32 : 0) + 64 * (int)Math.Round(ItemLook.Emission * 100f) + 6464 * (int)Math.Round(ItemLook.Bright * 100f);
            if (shown != null && boxedSig != boxedShown) { changed = new List<int>(); for (int b = 0; b < plan.Bays.Count; b++) changed.Add(b); }
            boxedShown = boxedSig;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            int made = 0;
            int unitsDrawn = 0;
            if (sections) made += Sections_(idx, plan, lookup, mps, boxedSig, ref changed, out unitsDrawn);
            else foreach (int b in changed) made += RebuildBay(b, plan.Bays[b]);
            ItemLook.SizeTail();   // real-r4 step 6: the size log says how many kinds it left out
            ItemLook.EmissionTail();   // dev only: how many kinds carry an emissive material
            bool roofsMoved = Roofs(plan);
            // wow-r1: the extras are redrawn as one group when what they show moved (a trophy kind in or out, a bundle more or fewer).
            if (plan.ExtrasSignature != extrasShown) { made += RebuildExtras(plan); extrasShown = plan.ExtrasSignature; roofsMoved = true; }
            // wow-r1 step 2: the pick table follows the plan (only on a pass that planned; never on its own schedule).
            if (Picks != null)
            {
                if (sections) PickTableBuild.FromSections(shownSections, plan, idx, Picks, runs.Mounts, runs.Segments, runs.Hooks, def.Size, boxed, irregular);
                else PickTableBuild.From(plan, runs.Bays, runs.Places, idx, Picks, runs.Mounts, runs.Segments, runs.Hooks, runs.All, def.Size, boxed, irregular);
            }
            shown = plan;
            shownRevision = idx.Revision;
            shownKey = key;
            shownMap = mapVersion;
            // perf-r1: nothing rebuilt (a count moved inside a fill step) = the same objects as last time: no recount, no log line.
            if (!ShownRules.Recount(changed.Count, roofsMoved)) return;
            Count();
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            Plugin.Log.LogInfo(sections ? SectionStatLine(container.m_name, idx, shownSections, unitsDrawn, made, ms) : StatLine(container.m_name, idx, plan, changed.Count, made, ms));
        }

        // Section mode, one pass: when a repack is due (RestructureRule.Due: the first plan; then at most every Restructure seconds
        // and only after a change; 0 = every change) the packer runs over the previous plan (units kept where they stand); otherwise
        // the previous plan is PATCHED (a new kind or an overflow shows on a free generic shelf cell at once, no unit moves). Then the
        // units whose place or contents moved are rebuilt and the places that lost their unit are emptied (SectionPlan.ChangedUnits);
        // a flip of a drawing switch (boxedSig) redraws every unit once, as the bays do. Returns renderers made; `changed` gets one
        // entry per unit redrawn so the recount rule (changed bays > 0) runs as before.
        int Sections_(DisplayIndex idx, UnitPlan bayPlan, Func<ModelEntry, string, string> lookup, int mps, int boxedSig, ref List<int> changed, out int unitsDrawn)
        {
            if (grid == null) grid = SectionGrid.Build(runs.All, def.W, def.H);
            if (!unitsRoot) { unitsRoot = new GameObject("units").transform; unitsRoot.SetParent(root.transform, false); }
            int seconds = DisplayConfig.RestructureSeconds != null ? DisplayConfig.RestructureSeconds.Value : RestructureRule.DefaultSeconds;
            bool changedSince = idx.Revision != repackRevision;
            bool storeUnits = DisplayConfig.StoreUnits == null || DisplayConfig.StoreUnits.Value;
            var shMap = DisplayConfig.Cabinets.Value ? Compat.StorehouseLists.Current() : null;
            Func<string, string> storeOf = shMap != null && shMap.Stores > 0 ? (Func<string, string>)shMap.For : null;
            var kinds = SectionPlanBuild.Kinds(idx, lookup, bayPlan, storeUnits, storeOf);
            var kindsPlain = storeUnits ? SectionPlanBuild.Kinds(idx, lookup, bayPlan) : null;   // the guard's comparison (SectionPlanBuild.Guarded)
            SectionPlan next;
            bool repacked = RestructureRule.Due(Time.time, lastRepack, seconds, changedSince, shownSections != null);
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            if (repacked)
            {
                next = SectionPlanBuild.Guarded(grid, kinds, kindsPlain, mps, CapFor(container, mps), shownSections);
                lastRepack = Time.time; repackRevision = idx.Revision;
                int moved = SectionPlan.UnitsMoved(shownSections, next);
                double pms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                if (Plugin.DevCommandsOn && shownSections != null && (moved > 0 || next.Fresh)) Plugin.Log.LogInfo(RestructureRule.Line(moved, pms, next.Fresh));
            }
            else next = RestructureRule.Patch(shownSections, shownSections != null && shownSections.StoreUnitsGuarded ? kindsPlain ?? kinds : kinds, mps, CapFor(container, mps));
            var (draw, clear) = SectionPlan.ChangedUnits(shownSections, next);
            if (shownSections != null && boxedSig != boxedShown) { draw = next.Units.Select(u => u.PlaceKey).ToList(); }
            int made = 0;
            foreach (var k in clear) if (unitRoots.TryGetValue(k, out var r)) { Destroy(r.gameObject); unitRoots.Remove(k); }
            var byKey = next.Units.ToDictionary(u => u.PlaceKey, u => u, StringComparer.Ordinal);
            foreach (var k in draw) if (byKey.TryGetValue(k, out var u)) made += RebuildUnit(u);
            unitsDrawn = draw.Count;
            for (int i = 0; i < draw.Count + clear.Count; i++) changed.Add(i);
            shownSections = next;
            return made;
        }

        void ClearUnits()
        {
            foreach (var kv in unitRoots) if (kv.Value) Destroy(kv.Value.gameObject);
            unitRoots.Clear();
        }

        // One placed unit: its root (made or emptied), then each bay of its unit run drawn by DrawBay with the unit run's own places.
        // A unit with no cell draws nothing (a free generic shelf shows no furniture: the racks' own boards and posts are the building's).
        int RebuildUnit(PlacedUnit u)
        {
            if (!unitRoots.TryGetValue(u.PlaceKey, out var ur) || !ur)
            {
                ur = new GameObject("unit_" + u.PlaceKey).transform;
                ur.SetParent(unitsRoot, false);
                unitRoots[u.PlaceKey] = ur;
            }
            for (int i = ur.childCount - 1; i >= 0; i--) Destroy(ur.GetChild(i).gameObject);
            if (u.Cells.Count == 0) return 0;
            var spec = SectionCatalogue.Get(u.SpecId);
            var type = UnitTypes.Get(spec.Draw);
            var run = u.UnitRun(grid);
            var runs1 = new List<Rack> { run };
            var places = ShelfLayout.Places(runs1); var infos = ShelfLayout.BayInfos(runs1);
            int perBay = run.Levels * type.CellsPerLevel;
            int made = 0;
            for (int bi = 0; bi < infos.Count; bi++)
            {
                var cells = new List<(int Cell, string Key, string Prefab, int Variant, int Models, int Stacks, string Sec)>();
                foreach (var c in u.Cells) if (c.Cell / Math.Max(1, perBay) == bi) cells.Add((c.Cell % Math.Max(1, perBay), c.Key, c.Prefab, c.Variant, c.Models, c.Stacks, c.SectionId));
                if (cells.Count == 0 && bi > 0) continue;
                var br = new GameObject("bay" + bi).transform;
                br.SetParent(ur, false);
                made += DrawBay(br, run, bi, type, cells, places, infos[bi], PickTableBuild.UnitSeed(u, bi));
            }
            return made;
        }

        public string SectionStatLine(string name, DisplayIndex idx, SectionPlan plan, int unitsDrawn, int madeRenderers, double ms)
            => $"Shown contents: {name} rev {idx.Revision}: {idx.Stacks} stacks / {idx.Models} kinds -> {plan.UnitsUsed}/{plan.Units.Count} units over {plan.Grid.Count} sections "
             + $"({plan.Units.Count(u => u.SpecId != SectionCatalogue.Generic)} modular, {plan.Units.Count(u => u.SpecId == SectionCatalogue.Generic && u.Cells.Count > 0)} generic in use, {plan.Patched} patched cells), density {plan.Density}, {plan.CellCount} cells, {plan.ModelCount} models planned, "
             + $"{plan.NotShownKinds} kinds not shown; drawn now: {Models} models, {Renderers} renderers, {FurnitureParts} furniture parts, {Objects} objects; "
             + $"this pass {unitsDrawn} units rebuilt ({madeRenderers} renderers) in {ms:F1} ms.";

        // real-r2 step 2: the kinds on this plan's SHELF cells whose model signature is shared by several kinds and is big (SizeCap.Boxed,
        // pure): drawn as a small closed crate with one capped sample on its lid, so 39 token kinds with one rock model are no longer a
        // wall of identical lumps. The extents come from the cached looks (ItemLook.Get reads each prefab once per session).
        // real-r4 step 3: one entry per shelf CELL (not per kind), so SizeCap.Boxed can count a sheet kind's cells.
        static HashSet<string> BoxedKinds(UnitPlan plan, bool on, bool sheets)
        {
            if (!on || plan == null) return new HashSet<string>();
            var kinds = new List<(string prefab, float bx, float by, float bz)>();
            foreach (var b in plan.Bays)
            {
                if (b.Type != UnitTypes.Shelf) continue;
                foreach (var c in b.Cells)
                {
                    var look = ItemLook.Get(c.Prefab);
                    if (look != null) kinds.Add((c.Prefab, look.B.size.x, look.B.size.y, look.B.size.z));
                }
            }
            return SizeCap.Boxed(kinds, true, sheets);
        }

        // real-r1 step 4: the lanterns are made once per presenter (with the first pass that draws) when the switch is on; the point
        // lights are switched by LightPlan.Lit (on within 20 m, off past 25 m, off with the switch) on the 1 Hz pass. Lantern look: the
        // vanilla Torch item's meshes (ItemLook; no flame, no behaviour) hung from a peg; the light alone when that item is not there.
        void Lights()
        {
            bool on = DisplayConfig.Lights != null && DisplayConfig.Lights.Value;
            if (on && !lampsRoot && runs.Lamps != null && runs.Lamps.Count > 0)
            {
                lampsRoot = new GameObject("lamps").transform;
                lampsRoot.SetParent(root.transform, false);
                var st = Layout.StyleOf(def.Size);
                // real-r3 step 4: the vanilla Lantern item's meshes when the game has it (a lantern reads as a lamp; the torch without
                // its flame did not), else the Torch as before; nothing of either item's behaviour.
                var look = ItemLook.Get(LanternLook) ?? ItemLook.Get(LampLook);
                var made = new List<Light>();
                int i = 0;
                foreach (var p in runs.Lamps)
                {
                    StorageStructures.Models.PlacePart(lampsRoot, i++, LightPlan.Peg(p, st));
                    var at = new GameObject("lamp" + i);
                    at.transform.SetParent(lampsRoot, false);
                    at.transform.localPosition = new Vector3(p.Cx, p.Cy, p.Cz);
                    if (look != null) look.Build(at.transform, new Vector3(p.Sx, p.Sy, p.Sz), 0f, 0, "lantern", true);
                    var l = at.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.range = LightPlan.Range;
                    l.intensity = LightPlan.Intensity;
                    l.color = new Color(LightPlan.ColorR, LightPlan.ColorG, LightPlan.ColorB);
                    l.shadows = LightShadows.None;
                    l.enabled = false;
                    made.Add(l);
                }
                lamps = made.ToArray();
                lit = false;
            }
            if (lamps.Length == 0) return;
            var cam = Utils.GetMainCamera();
            float dist = cam ? Vector3.Distance(cam.transform.position, transform.position) : float.MaxValue;
            bool want = LightPlan.Lit(lit, dist, on);
            if (want == lit) return;
            lit = want;
            foreach (var l in lamps) if (l) l.enabled = want;
        }
        public const string LampLook = "Torch";
        public const string LanternLook = "Lantern";   // real-r3 step 4: the vanilla lantern item (Mistlands); GUESS that the prefab name is exactly this

        // real-r3 step 2: the picture card on a boxed crate's front: the kind's own inventory icon (as ItemData.GetIcon, the sprite the
        // storage grid draws) on a SpriteRenderer, CardBox square, facing the aisle. No collider, no new asset; made with the bay.
        // No icon (a kind without one): no card, the crate and its sample as before. Returns renderers made.
        static readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();
        static int Card(Transform cell, string prefab, int variant, CopyBox q)
        {
            string key = prefab + "#" + variant;
            if (!icons.TryGetValue(key, out var sp))
            {
                sp = null;
                try
                {
                    var go = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(prefab) : null;
                    var drop = go ? go.GetComponent<ItemDrop>() : null;
                    // The icon by variant as ItemData.GetIcon picks it (decomp/ItemDrop.cs 801-812), read without touching the prefab.
                    var ic = drop != null && drop.m_itemData != null && drop.m_itemData.m_shared != null ? drop.m_itemData.m_shared.m_icons : null;
                    if (ic != null && ic.Length > 0) sp = ic[variant >= 0 && variant < ic.Length ? variant : 0];
                }
                catch { sp = null; }
                icons[key] = sp;
            }
            if (!sp || sp.bounds.size.x <= 0f || sp.bounds.size.y <= 0f) return 0;
            var card = new GameObject("card");
            card.transform.SetParent(cell, false);
            card.transform.localPosition = new Vector3(q.Cx, q.Cy, q.Cz);
            card.transform.localRotation = Quaternion.Euler(0f, q.Yaw, 0f) * Quaternion.Euler(0f, 0f, q.Tilt);
            float s = q.Sx / Mathf.Max(sp.bounds.size.x, sp.bounds.size.y);
            card.transform.localScale = new Vector3(s, s, s);
            ItemLook.CardSize(prefab, q.Sx);   // real-r4 step 6: dev size log line for the card, with its place
            var r = card.AddComponent<SpriteRenderer>();
            r.sprite = sp;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return 1;
        }   // the vanilla torch item (an ObjectDB item, read like any shown kind; nothing of its behaviour)

        // A scroll roll: the engine's built-in cylinder mesh (no asset file) in the roll's box (Unity's cylinder is 1 across and 2 tall),
        // drawn with the ONE parchment material (RollMaterial), shared by every roll of every rack. No collider, no property block.
        // Falls back to the log part when the material cannot be made. Returns renderers made.
        static Mesh rollMesh;
        static Material rollMat;
        static bool rollRead;
        int Roll(Transform parent, int index, PartBox b)
        {
            if (!rollRead)
            {
                rollRead = true;
                try
                {
                    var tmp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    rollMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
                    DestroyImmediate(tmp);
                    rollMat = RollMaterial();
                }
                catch (Exception e) { rollMesh = null; rollMat = null; Plugin.Log.LogInfo($"Shown contents: parchment rolls unavailable ({e.GetType().Name}); log rolls used."); }
            }
            if (!rollMesh || !rollMat) { StorageStructures.Models.PlacePart(parent, index, b); return 0; }
            var holder = new GameObject($"roll{index}");
            holder.transform.SetParent(parent, false);
            holder.transform.localPosition = new Vector3(b.Cx, b.Cy, b.Cz);
            holder.transform.localRotation = Quaternion.Euler(b.Pitch, b.Yaw, 0f);
            holder.transform.localScale = new Vector3(b.Sx, b.Sy / 2f, b.Sz);
            holder.AddComponent<MeshFilter>().sharedMesh = rollMesh;
            var mr = holder.AddComponent<MeshRenderer>();
            mr.sharedMaterial = rollMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return 1;
        }

        // The parchment material, made once a session: a copy of the shelf board piece's first material (its shader is what the boards
        // beside the rolls are lit with), every texture slot cleared, the albedo the parchment ramp (ScrollRack.Ramp, a texture made
        // here: RampRows tall, 1 wide, clamped), colour white, emission off and black, gloss and metal 0. Null when the piece is absent.
        static Material RollMaterial()
        {
            var piece = Jotunn.Managers.PrefabManager.Instance.GetPrefab(ScrollRack.RollShaderFrom);
            var r = piece ? piece.GetComponentInChildren<MeshRenderer>(true) : null;
            if (!r || !r.sharedMaterial) return null;
            var m = new Material(r.sharedMaterial) { name = "sstruct_parchment" };
            var sh = m.shader;
            for (int i = 0; i < sh.GetPropertyCount(); i++)
                if (sh.GetPropertyType(i) == UnityEngine.Rendering.ShaderPropertyType.Texture) m.SetTexture(sh.GetPropertyNameId(i), null);
            var ramp = ScrollRack.Ramp();
            var tex = new Texture2D(1, ScrollRack.RampRows, TextureFormat.RGBA32, false) { name = "sstruct_parchment_ramp", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < ramp.Length; y++) tex.SetPixel(0, y, new Color(ramp[y][0], ramp[y][1], ramp[y][2], 1f));
            tex.Apply(false, true);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            m.DisableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            foreach (var g in new[] { "_Glossiness", "_Smoothness", "_Metallic" }) if (m.HasProperty(g)) m.SetFloat(g, 0f);
            Plugin.Log.LogInfo($"Shown contents: parchment rolls drawn with one material ({sh.name}).");
            return m;
        }

        // Kinds whose rack pose the dev line has named this session.
        static readonly HashSet<string> poseSaid = new HashSet<string>();

        // The one measurement log line per rebuild (also what sstruct_shown_stat prints).
        public string StatLine(string name, DisplayIndex idx, UnitPlan plan, int changedBays, int madeRenderers, double ms)
            => $"Shown contents: {name} rev {idx.Revision}: {idx.Stacks} stacks / {idx.Models} kinds -> {plan.BaysUsed}/{plan.BayCount} bays "
             + $"({plan.Bays.FindAll(b => b.Type != null && b.Outside).Count} outside), density {plan.Density}, {plan.CellCount} cells, {plan.ModelCount} models planned, "
             + $"{plan.NotShownKinds} kinds not shown; drawn now: {Models} models, {Renderers} renderers, {FurnitureParts} furniture parts, {Objects} objects; "
             + $"this pass {changedBays} bays rebuilt ({madeRenderers} renderers) in {ms:F1} ms.";

        // A FOLDED GARMENT (GarmentFold, pure): a plank part on the cell floor and two or three flat cloth layers on it (the engine's
        // built-in cube, no asset), a thin darker fold line between each pair of layers, drawn LIT like the boards: the cloth material is
        // cloned from a board piece's material chosen by GarmentFold.PickClothSource (never a snow-cover renderer's: that shader drew its
        // own white and read no tint). The tint is BAKED into a small texture per kind (the kind's own material, at most
        // GarmentFold.KindMaterialsMax a session; past that the shared neutral cloth), since a property-block _Color is not read by every
        // shader. The tint is read once per kind from the armour material's chest or legs texture (its average over a 16x16 readback
        // through a temporary render texture), else the icon's average, else the neutral cloth. No collider, nothing networked.
        // Returns renderers made; -1 when no cloth material could be made (the caller hangs the piece instead).
        static Material clothMat, foldMat;
        static Mesh slabMesh;
        static bool clothRead;
        static readonly Dictionary<string, Material> kindMats = new Dictionary<string, Material>();
        static readonly Dictionary<string, Color> clothTints = new Dictionary<string, Color>();
        public static int FoldedKinds => clothTints.Count;
        public static int KindMaterials => kindMats.Count;

        // A material from the chosen base with the tint baked into its own BakeSize x BakeSize texture, _Color white.
        static Material BakedCloth(Material from, string name, float r, float g, float b)
        {
            var m = new Material(from) { name = name };
            var px = GarmentFold.Bake(r, g, b);
            var tex = new Texture2D(GarmentFold.BakeSize, GarmentFold.BakeSize, TextureFormat.RGBA32, false) { name = name + "_tex", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            for (int i = 0; i < px.Length; i++) tex.SetPixel(i % GarmentFold.BakeSize, i / GarmentFold.BakeSize, new Color(px[i][0], px[i][1], px[i][2], 1f));
            tex.Apply(false, true);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            return m;
        }

        // The cloth base: the chosen board material with every texture slot cleared, emission off, gloss and metal 0; then the neutral
        // cloth and the fold line baked from it. Once a session; null when the piece has no usable material.
        static void ReadCloth()
        {
            clothRead = true;
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slabMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            DestroyImmediate(tmp);
            var piece = Jotunn.Managers.PrefabManager.Instance.GetPrefab(ScrollRack.RollShaderFrom);
            if (!piece) return;
            var rs = piece.GetComponentsInChildren<MeshRenderer>(true);
            var cands = new List<GarmentFold.MatCandidate>();
            foreach (var r in rs)
            {
                var mt = r ? r.sharedMaterial : null;
                cands.Add(new GarmentFold.MatCandidate
                {
                    Renderer = r ? r.name : "", Parent = r && r.transform.parent ? r.transform.parent.name : "",
                    Shader = mt && mt.shader ? mt.shader.name : "", HasMainTex = mt && mt.HasProperty("_MainTex"), HasColor = mt && mt.HasProperty("_Color")
                });
            }
            int pick = GarmentFold.PickClothSource(cands);
            if (pick < 0) { Plugin.Log.LogInfo($"Shown fold shader: none usable under '{ScrollRack.RollShaderFrom}' ({rs.Length} renderers); pegs used."); return; }
            var src = rs[pick].sharedMaterial;
            var m = new Material(src) { name = "sstruct_cloth_base" };
            var sh = m.shader;
            for (int i = 0; i < sh.GetPropertyCount(); i++)
                if (sh.GetPropertyType(i) == UnityEngine.Rendering.ShaderPropertyType.Texture) m.SetTexture(sh.GetPropertyNameId(i), null);
            m.DisableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            foreach (var g in new[] { "_Glossiness", "_Smoothness", "_Metallic" }) if (m.HasProperty(g)) m.SetFloat(g, 0f);
            clothMat = BakedCloth(m, "sstruct_cloth", GarmentFold.ClothR, GarmentFold.ClothG, GarmentFold.ClothB);
            var fc = GarmentFold.FoldColour();
            foldMat = BakedCloth(m, "sstruct_fold", fc.r, fc.g, fc.b);
            if (Plugin.DevCommandsOn) Plugin.Log.LogInfo($"Shown fold shader: {sh.name} from '{ScrollRack.RollShaderFrom}'/{cands[pick].Renderer} (candidate {pick + 1} of {cands.Count}; _Color {(cands[pick].HasColor ? "yes" : "no")}); tint baked per kind.");
        }

        int Fold(Transform cell, ItemLook look, int models, Vector3 box, float yaw, uint seed)
        {
            if (!clothRead)
            {
                try { ReadCloth(); }
                catch (Exception e) { clothMat = null; Plugin.Log.LogInfo($"Shown contents: folded garments unavailable ({e.GetType().Name}); pegs used."); }
            }
            if (!clothMat || !foldMat || !slabMesh) return -1;
            var mat = KindCloth(look);
            look.SayFolded();
            int made = 0;
            StorageStructures.Models.PlacePart(cell, 0, GarmentFold.Plank(box.x, box.y, box.z, yaw, seed));
            var slabs = GarmentFold.Stack(GarmentFold.Slabs(models), box.x, box.y, box.z, yaw, seed);
            var lines = GarmentFold.FoldLines(slabs);
            for (int k = 0; k < slabs.Count + lines.Count; k++)
            {
                bool line = k >= slabs.Count;
                var q = line ? lines[k - slabs.Count] : slabs[k];
                var go = new GameObject((line ? "foldline" : "fold") + k);
                go.transform.SetParent(cell, false);
                go.transform.localPosition = new Vector3(q.Cx, q.Cy, q.Cz);
                go.transform.localRotation = Quaternion.Euler(0f, q.Yaw, 0f);
                go.transform.localScale = new Vector3(q.Sx, q.Sy, q.Sz);
                go.AddComponent<MeshFilter>().sharedMesh = slabMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = line ? foldMat : mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                made++;
            }
            return made;
        }

        // Section units: a garment ROLLED on the dresser's top: two or three cylinders (the engine's built-in cylinder, as the parchment
        // rolls) in the kind's baked cloth material (the same material the folded stack uses: made here if the kind has none yet), lying
        // across the run (the cylinder's long axis is its y: pitched 90 and yawed to the run), with a seeded turn. Returns renderers made;
        // -1 when no cloth material could be made (the caller heaps the piece instead).
        int Rolled(Transform cell, ItemLook look, int models, Vector3 box, float yaw, uint seed)
        {
            if (!clothRead)
            {
                try { ReadCloth(); }
                catch (Exception e) { clothMat = null; Plugin.Log.LogInfo($"Shown contents: rolled garments unavailable ({e.GetType().Name}); the pieces stand."); }
            }
            if (!clothMat || !slabMesh) return -1;
            if (!rollRead)
            {
                rollRead = true;
                try { var tmp = GameObject.CreatePrimitive(PrimitiveType.Cylinder); rollMesh = tmp.GetComponent<MeshFilter>().sharedMesh; DestroyImmediate(tmp); rollMat = RollMaterial(); }
                catch (Exception e) { rollMesh = null; Plugin.Log.LogInfo($"Shown contents: cylinder unavailable ({e.GetType().Name}); the pieces stand."); }
            }
            if (!rollMesh) return -1;
            var mat = KindCloth(look);
            look.SayFolded();
            int made = 0;
            var rolls = SectionPose.RolledCloth(models, box.x, box.y, box.z, yaw, seed);
            bool ax = CabinetArrange.RunAlongX(yaw);
            for (int k = 0; k < rolls.Count; k++)
            {
                var q = rolls[k];
                var go = new GameObject("roll" + k);
                go.transform.SetParent(cell, false);
                go.transform.localPosition = new Vector3(q.Cx, q.Cy, q.Cz);
                // The roll's length lies across the run: on an x run that is footprint z (pitch 90 lays the cylinder's y along z), on a
                // z run footprint x (yaw 90 first). Unity's cylinder is 1 across and 2 tall.
                go.transform.localRotation = Quaternion.Euler(0f, (ax ? 0f : 90f) + q.Yaw, 0f) * Quaternion.Euler(90f, 0f, 0f);
                float girth = q.Sy, len = ax ? q.Sz : q.Sx;
                go.transform.localScale = new Vector3(girth, len / 2f, girth);
                go.AddComponent<MeshFilter>().sharedMesh = rollMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                made++;
            }
            return made;
        }

        // The kind's cloth material (its tint baked), made on first use as Fold does; the shared neutral cloth past the bound.
        Material KindCloth(ItemLook look)
        {
            if (kindMats.TryGetValue(look.Prefab, out var mat)) return mat;
            var (avg, source) = AverageColour(look);
            var t = GarmentFold.Tint(avg?.r, avg?.g, avg?.b);
            var tint = new Color(t.r, t.g, t.b, 1f);
            clothTints[look.Prefab] = tint;
            if (avg == null) source = "neutral";
            mat = GarmentFold.OwnMaterial(kindMats.Count) ? BakedCloth(clothMat, "sstruct_cloth_" + look.Prefab, t.r, t.g, t.b) : clothMat;
            kindMats[look.Prefab] = mat;
            if (Plugin.DevCommandsOn) Plugin.Log.LogInfo(GarmentFold.TintLine(look.Prefab, t.r, t.g, t.b, mat == clothMat ? source + ", shared neutral material (bound reached)" : source, kindMats.Count));
            return mat;
        }

        // The average colour of a kind's armour texture (chest first, then legs), else of its icon; null when none can be read. The
        // texture is drawn into a 16x16 render texture and read back (item textures are not CPU-readable); done once per kind.
        static (Color? colour, string source) AverageColour(ItemLook look)
        {
            string source = "neutral";
            try
            {
                Texture tex = null;
                if (look.ArmorMat)
                {
                    if (look.ArmorMat.HasProperty("_ChestTex")) tex = look.ArmorMat.GetTexture("_ChestTex");
                    if (!tex && look.ArmorMat.HasProperty("_LegsTex")) tex = look.ArmorMat.GetTexture("_LegsTex");
                    if (tex) source = "armour texture";
                }
                if (!tex)
                {
                    source = "icon";
                    var go = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(look.Prefab) : null;
                    var drop = go ? go.GetComponent<ItemDrop>() : null;
                    var ic = drop != null && drop.m_itemData != null && drop.m_itemData.m_shared != null ? drop.m_itemData.m_shared.m_icons : null;
                    if (ic != null && ic.Length > 0 && ic[0]) tex = ic[0].texture;
                }
                if (!tex) return (null, "neutral");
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
                Destroy(small);
                float r = 0, g = 0, b = 0, w = 0;
                foreach (var c in px) { if (c.a < 0.5f) continue; r += c.r; g += c.g; b += c.b; w += 1f; }
                if (w <= 0f) return (null, "neutral");
                return (new Color(r / w, g / w, b / w, 1f), source);
            }
            catch { return (null, "neutral"); }
        }

        void Count()
        {
            Models = 0; Renderers = 0; FurnitureParts = 0;
            if (!root) return;
            Renderers = root.GetComponentsInChildren<MeshRenderer>(true).Length;
            if (sectionsOn && shownSections != null) Models = shownSections.ModelCount;
            else if (shown != null) foreach (var b in shown.Bays) foreach (var c in b.Cells) Models += c.Models;
            foreach (var t in bayRoots) if (t) { var f = t.Find("furniture"); if (f) FurnitureParts += f.childCount; }
            foreach (var kv in unitRoots) if (kv.Value) for (int i = 0; i < kv.Value.childCount; i++) { var f = kv.Value.GetChild(i).Find("furniture"); if (f) FurnitureParts += f.childCount; }
        }

        // True when a roof was put up or taken down this pass.
        bool Roofs(UnitPlan plan)
        {
            bool usedL = sectionsOn && shownSections != null ? shownSections.OutsideUsed(-1) : plan.OutsideUsed(-1);
            bool usedR = sectionsOn && shownSections != null ? shownSections.OutsideUsed(1) : plan.OutsideUsed(1);
            bool left = Roof(ref roofLeft, runs.RoofLeft, usedL, "lean_roof_left");
            bool right = Roof(ref roofRight, runs.RoofRight, usedR, "lean_roof_right");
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
                    made += look.Build(at.transform, new Vector3(box.Sx, box.Sy, box.Sz), m.Yaw, e.Variant, "gable mount");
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
                    if (!plan.BunchesOnly) { made += look.Build(at.transform, new Vector3(k.Sx, k.Sy, k.Sz), 0f, e.Variant, "hook"); continue; }
                    // real-r1 step 2: a BUNCH of several copies hung from the peg, each by its top, close together (BunchArrange).
                    var subs = BunchArrange.Boxes(StoreKinds.BunchCopies(e.Total), k.Sx, k.Sy, k.Sz);
                    for (int j = 0; j < subs.Count; j++)
                    {
                        var q = subs[j];
                        var c = new GameObject("b" + j);
                        c.transform.SetParent(at.transform, false);
                        c.transform.localPosition = new Vector3(q.Cx, q.Cy, q.Cz);
                        made += look.Build(c.transform, new Vector3(q.Sx, q.Sy, q.Sz), q.Yaw, e.Variant, "hook bunch", true);
                    }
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
                    made += look.Build(at.transform, new Vector3(sg.Sx, sg.Sy, sg.Sz), 90f, e.Variant, "rafter segment");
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
            int bayInRun = b - runs.Bays.Find(x => x.RackIndex == info.RackIndex).Bay;
            string sec = bay.SectionId != null ? bay.SectionId.Split('/')[0] : null;
            return DrawBay(br, run, bayInRun, UnitTypes.Get(bay.Type), bay.Cells.ConvertAll(c => (c.Cell, c.Key, c.Prefab, c.Variant, c.Models, c.Stacks, sec)), runs.Places, info, b);
        }

        // One bay's furniture and cells under `br`: the unit type's parts for bay `bayInRun` of `run` (UnitTypes.BayParts), then every
        // cell's copies in the cell's box (ShelfLayout.CellPlace over `places` for `info`), one centred or 2-8 arranged. Shared by the
        // building's bays (RebuildBay) and, in section mode, by each bay of a placed unit's own run (RebuildUnit), so a unit is drawn by
        // exactly the code a bay is. `seedBay` salts the seeded arrangements (the bay number, or a unit's place).
        int DrawBay(Transform br, Rack run, int bayInRun, UnitType type, List<(int Cell, string Key, string Prefab, int Variant, int Models, int Stacks, string Sec)> cellsIn, List<SlotPlace> places, ShelfLayout.BayInfo info, int seedBay)
        {
            int made = 0;
            var furniture = new GameObject("furniture");
            furniture.transform.SetParent(br, false);
            var parts = UnitTypes.BayParts(type, run, bayInRun, Layout.StyleOf(def.Size));
            for (int i = 0; i < parts.Count; i++) StorageStructures.Models.PlacePart(furniture.transform, i, parts[i]);
            int b = seedBay;
            // real-r4 step 4: the model signatures of this bay's boxed cells (SizeCap.LidSample keeps a sample only where it is the only one).
            var boxedSigs = new List<string>();
            if (type.Arrange == null) foreach (var c in cellsIn) if (boxed.Contains(c.Prefab)) { var lk = ItemLook.Get(c.Prefab); if (lk != null) boxedSigs.Add(SizeCap.Signature(lk.B.size.x, lk.B.size.y, lk.B.size.z)); }
            foreach (var c in cellsIn)
            {
                var look = ItemLook.Get(c.Prefab);
                if (look == null) continue;
                var p = ShelfLayout.CellPlace(places, info, type.CellsPerLevel, c.Cell, type.CellFillH);
                var cell = new GameObject("cell" + c.Cell);
                cell.transform.SetParent(br, false);
                cell.transform.localPosition = new Vector3(p.Cx, p.Cy, p.Cz);
                var box = new Vector3(p.Sx, p.Sy, p.Sz) * 0.9f;
                int n = Mathf.Clamp(c.Models, 1, 8);
                // The scroll rack: a pile of rolls (log parts laid across the run, ends to the room) in the kind's pigeonhole, as many
                // as its stacks say (ScrollRack.Rolls), and the kind's picture tag above the hole. No item copy.
                if (type.Arrange == CabinetArrange.Scroll)
                {
                    uint rs = ScrollRack.Seed(c.Prefab, b, c.Cell);
                    var rolls = ScrollRack.RollParts(ScrollRack.RollsVaried(c.Stacks, rs), p.Sx, p.Sy, p.Sz, p.Yaw, rs);
                    for (int i = 0; i < rolls.Count; i++) made += Roll(cell.transform, i, rolls[i]);
                    if (cards)
                    {
                        // The tag on its backing plate, hung from the board above the hole (the lid on the top level).
                        var tp = ScrollRack.TagOnPlate(p.Sx, p.Sy, p.Sz, p.Yaw, rs, ScrollRack.CeilAbove(c.Cell / ScrollRack.Holes == run.Levels - 1));
                        int card = Card(cell.transform, c.Prefab, c.Variant, tp.tag);
                        if (card > 0) StorageStructures.Models.PlacePart(cell.transform, rolls.Count, tp.plate);
                        made += card;
                    }
                    continue;
                }
                // Family shelves: the kind's vessel (a tub, or the bottle crate's dividers) and its copies heaped, laid or standing in it,
                    // each with a seeded nudge and turn (FamilyShelf, pure).
                if (FamilyShelf.IsFamily(type.Arrange))
                {
                    uint seed = ScrollRack.Seed(c.Prefab, b, c.Cell);
                    // The meat rail's copies use the cell's full box (they hang from the rail at the level's top); the rest the 0.9 box.
                    var fb = FamilyShelf.FullCell(type.Arrange) ? new Vector3(p.Sx, p.Sy, p.Sz) : box;
                    var ves = FamilyShelf.Vessel(type.Arrange, fb.x, fb.y, fb.z, p.Yaw, seed);
                    for (int i = 0; i < ves.Count; i++) StorageStructures.Models.PlacePart(cell.transform, i, ves[i]);
                    var fam = FamilyShelf.Copies(type.Arrange, n, fb.x, fb.y, fb.z, p.Yaw, seed);
                    for (int k = 0; k < fam.Count; k++)
                    {
                        var q = fam[k];
                        var at = new GameObject("c" + k);
                        at.transform.SetParent(cell.transform, false);
                        at.transform.localPosition = new Vector3(q.Cx, q.Cy, q.Cz);
                        made += look.Build(at.transform, new Vector3(q.Sx, q.Sy, q.Sz), p.Yaw + q.Yaw, c.Variant, type.Id + " cell", FamilyShelf.Hung(type.Arrange));
                    }
                    continue;
                }
                // The bar pile: bars in alternating courses on the battens (BarStack, pure), in the cell's full box.
                if (type.Id == CabinetFamilies.BarPile)
                {
                    var bars = BarStack.Bars(n, p.Sx, p.Sy, p.Sz, p.Yaw, ScrollRack.Seed(c.Prefab, b, c.Cell));
                    for (int k = 0; k < bars.Count; k++)
                    {
                        var q = bars[k];
                        var at = new GameObject("c" + k);
                        at.transform.SetParent(cell.transform, false);
                        at.transform.localPosition = new Vector3(q.Cx, q.Cy, q.Cz);
                        made += look.Build(at.transform, new Vector3(q.Sx, q.Sy, q.Sz), p.Yaw + q.Yaw, c.Variant, type.Id + " cell");
                    }
                    continue;
                }
                // Armour pegs: the pieces hang at the front of the cell from the front pole, broad face to the room. A body garment whose
                // worn look the game paints on the body (its drop model is a placeholder) lies folded on a plank under the pole instead.
                if (type.Id == CabinetFamilies.ArmourRack)
                {
                    if (look.Folded)
                    {
                        int folded = Fold(cell.transform, look, n, box, p.Yaw, ScrollRack.Seed(c.Prefab, b, c.Cell));
                        if (folded >= 0) { made += folded; continue; }
                    }
                    var hung = CabinetArrange.FrontHang(n, box.x, box.y, box.z, p.Yaw);
                    for (int k = 0; k < hung.Count; k++)
                    {
                        var q = hung[k];
                        var at = new GameObject("c" + k);
                        at.transform.SetParent(cell.transform, false);
                        at.transform.localPosition = new Vector3(q.Cx, q.Cy, q.Cz);
                        made += look.Build(at.transform, new Vector3(q.Sx, q.Sy, q.Sz), p.Yaw + q.Yaw, c.Variant, type.Id + " cell", true, true);
                    }
                    continue;
                }
                // Weapons stood and hung (WeaponPose, pure): on the weapon rack each kind's copies stand leaning in the corner (long), hang
                // from the board by the head (blades) or the limb (bows), or lean on edge overlapping (shields), by section then name.
                if (weapons && type.Id == CabinetFamilies.WeaponRack)
                {
                    string sec = c.Sec;
                    var wk = WeaponPose.Classify(sec, c.Prefab);
                    List<CopyBox> ws;
                    if (wk == WeaponKind.Shield)
                    {
                        // A shield leans toward the level's other cell when that holds a shield too (the pair stands together), the
                        // second cell of the pair a hand nearer the room; alone it leans off-centre.
                        int otherCell = c.Cell ^ 1; int side = 0;
                        var other = cellsIn.Find(x => x.Cell == otherCell);
                        if (other.Prefab != null && WeaponPose.Classify(sec, other.Prefab) == WeaponKind.Shield)
                        {
                            var op = ShelfLayout.CellPlace(places, info, type.CellsPerLevel, otherCell, type.CellFillH);
                            side = WeaponPose.PairSide(p.Cx, p.Cz, op.Cx, op.Cz, p.Yaw);
                        }
                        ws = WeaponPose.ShieldLean(n, box.x, box.y, box.z, p.Yaw, ScrollRack.Seed(c.Prefab, b, c.Cell), side, side != 0 && (c.Cell & 1) == 1);
                    }
                    else ws = WeaponPose.Boxes(wk, n, box.x, box.y, box.z, p.Yaw, ScrollRack.Seed(c.Prefab, b, c.Cell));
                    if (Plugin.DevCommandsOn && poseSaid.Add(c.Prefab)) Plugin.Log.LogInfo(WeaponPose.PoseLine(c.Prefab, wk, ws.Count > 0 ? ws.Count : n, ws.Count > 0 ? ws[0] : WeaponPose.RackBoxes(n, box.x, box.y, box.z, p.Yaw)[0]));
                    if (ws.Count > 0)
                    {
                        bool hangs = WeaponPose.Hangs(wk), faces = WeaponPose.Faces(wk);
                        for (int k = 0; k < ws.Count; k++)
                        {
                            var q = ws[k];
                            var at = new GameObject("c" + k);
                            at.transform.SetParent(cell.transform, false);
                            at.transform.localPosition = new Vector3(q.Cx, q.Cy, q.Cz);
                            // The tilt: a standing kind turns about the run's axis at its foot (a lean back toward the board); a hung kind
                            // turns about the across axis at its peg (a swing along the board). WeaponPose.SwingsAlong says which.
                            var lean = new GameObject("lean");
                            lean.transform.SetParent(at.transform, false);
                            lean.transform.localPosition = new Vector3(0f, hangs ? q.Sy / 2f : -q.Sy / 2f, 0f);
                            bool ax0 = CabinetArrange.RunAlongX(p.Yaw);
                            if (WeaponPose.SwingsAlong(wk)) lean.transform.localRotation = ax0 ? Quaternion.Euler(0f, 0f, q.Tilt) : Quaternion.Euler(q.Tilt, 0f, 0f);
                            else lean.transform.localRotation = ax0 ? Quaternion.Euler(-q.Tilt, 0f, 0f) : Quaternion.Euler(0f, 0f, q.Tilt);
                            var inner = new GameObject("w");
                            inner.transform.SetParent(lean.transform, false);
                            inner.transform.localPosition = new Vector3(0f, hangs ? -q.Sy / 2f : q.Sy / 2f, 0f);
                            if (wk == WeaponKind.Shield) made += look.Build(inner.transform, new Vector3(q.Sx, q.Sy, q.Sz), p.Yaw + q.Yaw, c.Variant, type.Id + " cell", false, false, true);
                            else made += look.Build(inner.transform, new Vector3(q.Sx, q.Sy, q.Sz), p.Yaw + q.Yaw, c.Variant, type.Id + " cell", true, faces);
                        }
                        continue;
                    }
                }
                // Round 12, the storehouse-store units (StoreUnits, pure): the kind's vessel (a cubby's open door, a drawer pulled out, a
                // barrel, jar, crock, basket or hook, a bay wall, a plaque) and its copies heaped, standing, lying, hung or mounted in it.
                if (StoreUnits.IsArrange(type.Arrange))
                {
                    uint seed = ScrollRack.Seed(c.Prefab, b, c.Cell);
                    var fb = new Vector3(p.Sx, p.Sy, p.Sz);
                    var ves = StoreUnits.Vessel(type.Id, c.Prefab, fb.x, fb.y, fb.z, p.Yaw, seed);
                    for (int i = 0; i < ves.Count; i++) StorageStructures.Models.PlacePart(cell.transform, i, ves[i]);
                    var sc = StoreUnits.Copies(type.Id, c.Prefab, n, fb.x, fb.y, fb.z, p.Yaw, seed);
                    bool hangs = StoreUnits.Hangs(type.Id, c.Prefab), faces = StoreUnits.Faces(type.Id);
                    for (int k = 0; k < sc.Count; k++)
                    {
                        var q = sc[k];
                        var at = new GameObject("c" + k);
                        at.transform.SetParent(cell.transform, false);
                        at.transform.localPosition = new Vector3(q.Cx, q.Cy, q.Cz);
                        // A copy tipped a little (a heap settles, a bolt sits askew): about the run's axis.
                        if (q.Tilt != 0f) at.transform.localRotation = CabinetArrange.RunAlongX(p.Yaw) ? Quaternion.Euler(q.Tilt, 0f, 0f) : Quaternion.Euler(0f, 0f, q.Tilt);
                        made += look.Build(at.transform, new Vector3(q.Sx, q.Sy, q.Sz), p.Yaw + q.Yaw, c.Variant, type.Id + " cell", hangs, faces);
                    }
                    continue;
                }
                // Section units: the dresser's top. A body garment lies ROLLED (two or three cloth cylinders of unequal girth across the run,
                // SectionPose.RolledCloth) in the kind's baked cloth material; a piece with its own model (a helmet) stands on the top as a
                // heap of its copies. No cloth material: the piece stands.
                if (type.Arrange == SectionArrange.Rolled)
                {
                    uint rs = ScrollRack.Seed(c.Prefab, b, c.Cell);
                    if (look.Folded)
                    {
                        int rolled = Rolled(cell.transform, look, n, box, p.Yaw, rs);
                        if (rolled >= 0) { made += rolled; continue; }
                    }
                    var heap = CabinetArrange.Boxes(CabinetArrange.Heap, n, box.x, box.y, box.z, CabinetArrange.RunAlongX(p.Yaw));
                    for (int k = 0; k < heap.Count; k++)
                    {
                        var q = heap[k];
                        var at = new GameObject("c" + k);
                        at.transform.SetParent(cell.transform, false);
                        at.transform.localPosition = new Vector3(q.Cx, q.Cy, q.Cz);
                        made += look.Build(at.transform, new Vector3(q.Sx, q.Sy, q.Sz), p.Yaw + q.Yaw, c.Variant, type.Id + " cell");
                    }
                    continue;
                }
                // Section units: the shield and weapon stand. Shields stand on edge SIDE-ON in the foot rail leaning on each other
                // (SectionPose.ShieldRail: the box's thin side along the run, turned a quarter so the rim faces the room); long weapons
                // stand upright leaning back and blades and bows hang from the pegs (WeaponPose, as on the weapon rack); any other kind
                // leans as a long weapon does.
                if (type.Arrange == SectionArrange.Stand)
                {
                    var wk = WeaponPose.Classify(c.Sec, c.Prefab);
                    uint rs = ScrollRack.Seed(c.Prefab, b, c.Cell);
                    var fb = new Vector3(p.Sx, p.Sy, p.Sz);   // the full cell: the stand is one tall level, the weapons use its height
                    List<CopyBox> ws = wk == WeaponKind.Shield ? SectionPose.ShieldRail(n, fb.x, fb.y, fb.z, p.Yaw, rs)
                                     : WeaponPose.Boxes(wk == WeaponKind.None ? WeaponKind.Long : wk, n, fb.x, fb.y, fb.z, p.Yaw, rs);
                    if (Plugin.DevCommandsOn && poseSaid.Add(c.Prefab) && ws.Count > 0) Plugin.Log.LogInfo(WeaponPose.PoseLine(c.Prefab, wk, ws.Count, ws[0]));
                    bool hangs = WeaponPose.Hangs(wk), faces = WeaponPose.Faces(wk);
                    bool ax0 = CabinetArrange.RunAlongX(p.Yaw);
                    for (int k = 0; k < ws.Count; k++)
                    {
                        var q = ws[k];
                        var at = new GameObject("c" + k);
                        at.transform.SetParent(cell.transform, false);
                        at.transform.localPosition = new Vector3(q.Cx, q.Cy, q.Cz);
                        var lean = new GameObject("lean");
                        lean.transform.SetParent(at.transform, false);
                        lean.transform.localPosition = new Vector3(0f, hangs ? q.Sy / 2f : -q.Sy / 2f, 0f);
                        if (wk == WeaponKind.Shield)
                        {
                            // A side-on shield leans ALONG the run about its foot (toward its neighbour): the turn is about the across axis.
                            lean.transform.localRotation = ax0 ? Quaternion.Euler(0f, 0f, -q.Tilt) : Quaternion.Euler(q.Tilt, 0f, 0f);
                        }
                        else if (WeaponPose.SwingsAlong(wk)) lean.transform.localRotation = ax0 ? Quaternion.Euler(0f, 0f, q.Tilt) : Quaternion.Euler(q.Tilt, 0f, 0f);
                        else lean.transform.localRotation = ax0 ? Quaternion.Euler(-q.Tilt, 0f, 0f) : Quaternion.Euler(0f, 0f, q.Tilt);
                        var inner = new GameObject("w");
                        inner.transform.SetParent(lean.transform, false);
                        inner.transform.localPosition = new Vector3(0f, hangs ? -q.Sy / 2f : q.Sy / 2f, 0f);
                        // A shield's box is (thin, dia, dia) with its broad face along the run: fit on edge with the facing turned a quarter.
                        if (wk == WeaponKind.Shield) made += look.Build(inner.transform, new Vector3(q.Sx, q.Sy, q.Sz), p.Yaw + q.Yaw, c.Variant, type.Id + " cell", false, false, true);
                        else made += look.Build(inner.transform, new Vector3(q.Sx, q.Sy, q.Sz), p.Yaw + q.Yaw, c.Variant, type.Id + " cell", hangs, faces);
                    }
                    continue;
                }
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
                        made += look.Build(at.transform, new Vector3(q.Sx, q.Sy, q.Sz), p.Yaw + q.Yaw, c.Variant, type.Id + " cell", type.Hang);
                    }
                    continue;
                }
                // real-r2 step 2: a boxed kind (a shared big model): the small crate's five panels inside the cell and one sample on the lid.
                if (type.Arrange == null && boxed.Contains(c.Prefab))
                {
                    bool alongX0 = CabinetArrange.RunAlongX(p.Yaw);
                    // Irregular crates: the crate, its sample and its card under one holder, offset and turned a little from a fixed
                    // hash of the kind and place (SizeCap.Jitter; zero with the switch off).
                    var jp = SizeCap.Jitter(c.Prefab, b, c.Cell, box.x, box.y, box.z, alongX0, irregular);
                    var jit = new GameObject("jit");
                    jit.transform.SetParent(cell.transform, false);
                    jit.transform.localPosition = new Vector3(jp.Dx, 0f, jp.Dz);
                    jit.transform.localRotation = Quaternion.Euler(0f, jp.Yaw, 0f);
                    var crate = new GameObject("box");
                    crate.transform.SetParent(jit.transform, false);
                    var cparts = SizeCap.BoxParts(box.x, box.y, box.z, alongX0);
                    for (int i = 0; i < cparts.Count; i++) StorageStructures.Models.PlacePart(crate.transform, i, cparts[i]);
                    if (SizeCap.LidSample(boxedSigs, SizeCap.Signature(look.B.size.x, look.B.size.y, look.B.size.z), lidOnlyDifferent))
                    {
                        var sb = SizeCap.SampleBox(box.x, box.y, box.z);
                        var smp = new GameObject("sample");
                        smp.transform.SetParent(jit.transform, false);
                        smp.transform.localPosition = new Vector3(sb.Cx, sb.Cy, sb.Cz);
                        made += look.Build(smp.transform, new Vector3(sb.Sx, sb.Sy, sb.Sz), p.Yaw, c.Variant, SizeCap.SamplePlace);
                    }
                    if (cards) made += Card(jit.transform, c.Prefab, c.Variant, SizeCap.CardBox(box.x, box.y, box.z, alongX0, p.Yaw));
                    continue;
                }
                if (n == 1) { made += look.Build(cell.transform, box, p.Yaw, c.Variant, type.Id + " cell"); continue; }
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
                    made += look.Build(at.transform, sub, p.Yaw, c.Variant, type.Id + " cell");
                }
            }
            return made;
        }
    }
}
