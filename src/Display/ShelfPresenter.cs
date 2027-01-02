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
        ResortClock clock = new ResortClock();
        // Round 23: what every building was last drawn with, while this player is in this world (PlanMemory: this process's memory only). Keyed by the building's own
        // id in the world (ZDO.m_uid), read at Start: the game keeps it as long as the building stands, whoever owns it and however often it unloads.
        public static readonly PlanMemory<ZDOID> Kept = new PlanMemory<ZDOID>();
        ZDOID id;
        bool drew;                                       // this presenter has drawn goods: from then on its own plan is the plan before
        // The holding place (HoldingSite, HoldingPile; pure): what came in since the last sort, the heap being worked out, and the one drawn.
        UnsortedStock stock = new UnsortedStock();
        UnsortedMode shownMode;
        Transform holdRoot;
        HoldingSite holdSite;
        int holdSig;
        List<(ModelEntry m, int stacks)> heapOf = new List<(ModelEntry, int)>();
        List<HeapPiece> heap = new List<HeapPiece>();
        System.Threading.Tasks.Task<List<HeapPiece>> settling;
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

        // The kinds inside that are not drawn: ONE number, of the plan drawn last, for the log line and for the line under the building's name (SmallRules.NotShownLine).
        public int NotShown { get; private set; }
        public static int NotShownIn(Container c) { var p = Of(c); return p && p.Drawn ? p.NotShown : 0; }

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
                id = Warehouse.Zdo(container)?.m_uid ?? ZDOID.None;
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
            if (!id.IsNone()) Kept.Forget(id);   // whatever failed is not handed to the next drawing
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
            bool sections = SectionMode.On(DisplayConfig.SectionUnits != null && DisplayConfig.SectionUnits.Value, cabinets);
            key = unchecked(key * 31 + (sections ? 1 : 0));
            key = unchecked(key * 31 + (DisplayConfig.StoreUnits == null || DisplayConfig.StoreUnits.Value ? 1 : 0));   // a flip of Store units re-plans
            key = unchecked(key * 31 + DrawKey());
            // The key is whole here: nothing is mixed into it after the comparison. An owed look by the re-sort timer (a new slot of world time
            // has begun and the contents moved) is a pass of its own, since the drawn revision is already the current one.
            bool sameSettings = key == shownKey && mapVersion == shownMap;
            bool owed = sections && (shownSections == null || clock.Look(WorldTime, ResortMinutes, idx.Revision));
            // Where unsorted goods are shown: the server's choice; on the plain shelves when nothing is ever re-sorted or the building has no free floor for it.
            var mode = sections && ResortMinutes > 0 && DisplayConfig.Unsorted != null ? DisplayConfig.Unsorted.Value : UnsortedMode.Shelves;
            HeapDone();
            if (!RestructureRule.PassNeeded(idx.Revision == shownRevision && mode == shownMode, sameSettings, !owed)) return;
            if (rebuiltFrame == Time.frameCount) { next = Time.time; return; }   // another building rebuilt this frame: next frame
            rebuiltFrame = Time.frameCount;
            // What waits in the holding place is left out of the racks' index until the next sort; the pick table and the counts see everything (whole).
            var whole = idx; var site = HoldingSites.For(mode, def.Size, def.W, def.H, def.D);
            var lookup = ShownRules.CabinetLookup(cabinets, map, crates, trays, bunchCrates, jewels, combined);
            // The scale each kind lies at in the holding place: the shelves' own size rule (RealSize.LooseScale), by the unit the kind is sorted into.
            bool store = DisplayConfig.StoreUnits == null || DisplayConfig.StoreUnits.Value; var storeOf = map != null && map.Stores > 0 ? (Func<string, string>)map.For : null;
            looseAt.Clear();
            if (sections && site != null) foreach (var se in idx.Sections) foreach (var m in se.Models) looseAt[m.Key] = (se.Section.Id, SectionPlanBuild.PlaceOf(m, se.Section.Id, lookup, store, storeOf));
            var waiting = new List<(ModelEntry m, int stacks)>();
            // The first drawing of goods after the building loaded: the plan it was left with is the plan before this one (KeptPlan.TakeOver).
            var left = sections && !drew && whole.Stacks > 0 && !id.IsNone() ? Kept.Of(ZNet.instance, id) : null;
            bool goesOn = left != null && left.TakeOver(key, mapVersion, Goods.Of(whole), whole.Revision, ref stock, ref clock);
            bool sortNow = shownSections == null || !sameSettings || stock.None;
            if (goesOn) sortNow = stock.None;
            if (sections && !sortNow)
            {
                stock.Lower(idx);
                if (site != null) foreach (var se in idx.Sections) foreach (var m in se.Models) { var u = stock.Of(m); if (u.units > 0 && Lies(site, m)) waiting.Add((m, u.stacks)); }
                if (waiting.Count > 0 && clock.Look(WorldTime, ResortMinutes, idx.Revision)) { sortNow = true; waiting.Clear(); }
                if (waiting.Count > 0) idx = stock.SortedPart(idx, m => Lies(site, m));
            }
            // wow-r1: the gable mounts and rafter segments this size offers, when their switches are on.
            var extras = ShownRules.ExtrasFor(cabinets, trophies, runs.Mounts.Count, rafters, runs.Segments.Count, hooks, runs.Hooks.Count, bunches, bunchCrates);
            var plan = UnitPlanner.Plan(idx, runs.All, tierSlots, mps, CapFor(container, mps), lookup, extras);
            // Section units: the racks divided into 1 m sections and furnished with modular units (SectionPacker); the bay plan still
            // decides the extra places (gables, rafters, hooks) and is the switch-off path. In section mode the bays draw nothing.
            ItemLook.Life = sections;
            if (sections != sectionsOn)
            {
                // The mode flipped: clear whichever drawing the other mode left (the bays' roots or the units' roots) and plan afresh.
                shown = SectionMode.ShownBefore(sections, sectionsOn, shown);
                sectionsOn = sections;
                if (sections) { foreach (var br in bayRoots) for (int i = br.childCount - 1; i >= 0; i--) Destroy(br.GetChild(i).gameObject); }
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
            if (sections) made += Sections_(idx, plan, left?.Plan ?? shownSections, lookup, mps, boxedSig, sortNow, ref changed, out unitsDrawn);
            else foreach (int b in changed) made += RebuildBay(b, plan.Bays[b]);
            ItemLook.SizeTail();   // real-r4 step 6: the size log says how many kinds it left out
            ItemLook.EmissionTail();   // dev only: how many kinds carry an emissive material
            idx = whole;
            Hold(site, waiting);
            shownMode = mode;
            bool roofsMoved = Roofs(plan);
            // wow-r1: the extras are redrawn as one group when what they show moved (a trophy kind in or out, a bundle more or fewer).
            if (plan.ExtrasSignature != extrasShown) { made += RebuildExtras(plan); extrasShown = plan.ExtrasSignature; roofsMoved = true; }
            // wow-r1 step 2: the pick table follows the plan (only on a pass that planned; never on its own schedule).
            if (Picks != null)
            {
                if (sections) PickTableBuild.FromSections(shownSections, plan, idx, Picks, runs.Mounts, runs.Segments, runs.Hooks, def.Size, boxed, irregular);
                else PickTableBuild.From(plan, runs.Bays, runs.Places, idx, Picks, runs.Mounts, runs.Segments, runs.Hooks, runs.All, def.Size, boxed, irregular);
                HeapPicks();
            }
            shown = plan;
            NotShown = sections ? shownSections.NotShownKinds : plan.NotShownKinds;
            shownRevision = idx.Revision;
            shownKey = key;
            shownMap = mapVersion;
            var movedSince = left != null && Plugin.DevCommandsOn ? SectionPlan.Moves(left.Plan, shownSections) : default;   // before the kept plan is written over
            // Remembered as drawn now. An empty first drawing (contents not read yet) does not take the place of what is remembered; the older display forgets it.
            if (whole.Stacks > 0) drew = true;
            if (!id.IsNone()) { if (!sections) Kept.Forget(id); else if (drew) Kept.Keep(ZNet.instance, id, shownSections, stock, clock, key, mapVersion, Goods.Of(whole), whole.Revision); }
            if (Plugin.DevCommandsOn && left != null) Plugin.Log.LogInfo($"Shown contents: {container.m_name} drawn over the layout it was left with, {RestructureRule.Counts(movedSince)}.");
            // perf-r1: nothing rebuilt (a count moved inside a fill step) = the same objects as last time: no recount, no log line.
            if (!ShownRules.Recount(changed.Count, roofsMoved)) return;
            Count();
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            Plugin.Log.LogInfo(sections ? SectionStatLine(container.m_name, idx, shownSections, unitsDrawn, made, ms) : StatLine(container.m_name, idx, plan, changed.Count, made, ms));
        }

        // The settings that change only the drawing, as one number: part of the pass's key, so a flip of one redraws at once.
        int DrawKey() => unchecked((((sheets ? 1 : 0) + (lidOnlyDifferent ? 2 : 0) + (irregular ? 4 : 0) + (ItemLook.FoldOn ? 8 : 0)) * 1009
            + (DisplayConfig.EmissionCap != null ? (int)Math.Round(EmissionCap.Factor(DisplayConfig.EmissionCap.Value) * 100f) : 100)) * 1009
            + (DisplayConfig.BrightnessCap != null ? (int)Math.Round(BrightCap.Factor(DisplayConfig.BrightnessCap.Value) * 100f) : 100));

        // Section mode, one pass: for the first plan, after a flip of a setting, and when the re-sort timer says so (ResortClock) the packer runs over the previous plan (units kept where they stand); otherwise
        // the previous plan is PATCHED (a new kind or an overflow shows on a free generic shelf cell at once, no unit moves). Then the
        // units whose place or contents moved are rebuilt and the places that lost their unit are emptied (SectionPlan.ChangedUnits);
        // a flip of a drawing switch (boxedSig) redraws every unit once, as the bays do. Returns renderers made; `changed` gets one
        // entry per unit redrawn so the recount rule (changed bays > 0) runs as before. `before` = the plan built on: the one drawn now, or on a first drawing the
        // one remembered (Kept). What is redrawn is told by what IS drawn (shownSections), so a first drawing draws every unit.
        int Sections_(DisplayIndex idx, UnitPlan bayPlan, SectionPlan before, Func<ModelEntry, string, string> lookup, int mps, int boxedSig, bool sortNow, ref List<int> changed, out int unitsDrawn)
        {
            if (grid == null) grid = SectionGrid.Build(runs.All, def.W, def.H);
            if (!unitsRoot) { unitsRoot = new GameObject("units").transform; unitsRoot.SetParent(root.transform, false); }
            bool storeUnits = DisplayConfig.StoreUnits == null || DisplayConfig.StoreUnits.Value;
            var shMap = DisplayConfig.Cabinets.Value ? Compat.StorehouseLists.Current() : null;
            Func<string, string> storeOf = shMap != null && shMap.Stores > 0 ? (Func<string, string>)shMap.For : null;
            var kinds = SectionPlanBuild.Kinds(idx, lookup, bayPlan, storeUnits, storeOf);
            var kindsPlain = storeUnits ? SectionPlanBuild.WornRoutes(SectionPlanBuild.Kinds(idx, lookup, bayPlan), idx, ItemLook.WornSize, false) : null;   // the guard's comparison (SectionPlanBuild.Guarded)
            // Worn things at worn size: first with their own units, then (a building too crowded for them) as crates with their picture.
            var kindsWorn = SectionPlanBuild.WornRoutes(SectionPlanBuild.Kinds(idx, lookup, bayPlan, storeUnits, storeOf), idx, ItemLook.WornSize, true);
            SectionPlanBuild.WornRoutes(kinds, idx, ItemLook.WornSize, false);
            foreach (var ks in new[] { kinds, kindsPlain, kindsWorn }) SectionPlanBuild.BrokenRoutes(ks, ItemLook.IsBroken);
            // The plan as it stands with the new goods put to wait; the timer looks at it and may ask for a packing over it.
            SectionPlan next = before == null || sortNow ? null : RestructureRule.Patch(before, before.Variant == 0 ? kindsWorn : before.Variant == 2 ? kindsPlain ?? kinds : kinds, mps, CapFor(container, mps));
            if (shownSections == null && next != null) before = next;   // over a remembered plan: a due sort builds on it with the goods put to wait, as a player on the spot would have had it
            bool looked = next != null && clock.Look(WorldTime, ResortMinutes, idx.Revision);
            bool repacked = next == null || clock.Sort(WorldTime, ResortMinutes, idx.Revision, next);
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            if (repacked)
            {
                next = SectionPlanBuild.Guarded(grid, kindsWorn, kinds, kindsPlain, mps, CapFor(container, mps), before);
                clock.Done(WorldTime, idx.Revision); stock.Sorted(idx);
                var moved = SectionPlan.Moves(shownSections, next);
                double pms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                if (Plugin.DevCommandsOn && shownSections != null && (moved != (0, 0, 0) || next.Fresh)) Plugin.Log.LogInfo(RestructureRule.Line(moved, pms, next.Fresh));
            }
            if (looked && !repacked) stock.Sorted(idx);   // nothing waited: what came in found its own place
            var (draw, clear) = SectionPlan.ChangedUnits(shownSections, next);
            if (shownSections != null && boxedSig != boxedShown) { draw = next.Units.Select(u => u.PlaceKey).ToList(); }
            int made = 0;
            foreach (var k in clear) if (unitRoots.TryGetValue(k, out var r)) { Destroy(r.gameObject); unitRoots.Remove(k); }
            var byKey = next.Units.ToDictionary(u => u.PlaceKey, u => u, StringComparer.Ordinal);
            foreach (var k in draw) if (byKey.TryGetValue(k, out var u)) made += RebuildUnit(u);
            Carcasses(next);
            unitsDrawn = draw.Count;
            for (int i = 0; i < draw.Count + clear.Count; i++) changed.Add(i);
            shownSections = next;
            return made;
        }

        // The carcass round the units of each cabinet (CabinetRuns, pure): drawn again only where a unit came, went or fell empty; goods alone change nothing.
        readonly Dictionary<string, Transform> cabRoots = new Dictionary<string, Transform>(StringComparer.Ordinal);
        readonly Dictionary<string, int> cabDrawn = new Dictionary<string, int>(StringComparer.Ordinal);
        void Carcasses(SectionPlan plan)
        {
            var (draw, clear) = CabinetRuns.Changed(cabDrawn, CabinetRuns.Of(plan));
            foreach (var k in clear.Concat(draw.Select(c => c.Key)).ToList()) { if (cabRoots.TryGetValue(k, out var r) && r) Destroy(r.gameObject); cabRoots.Remove(k); cabDrawn.Remove(k); }
            foreach (var c in draw)
            {
                var r = new GameObject("cabinet_" + c.Key).transform; r.SetParent(unitsRoot, false);
                var parts = CabinetRuns.Parts(c, plan.Grid, Layout.StyleOf(def.Size));
                for (int i = 0; i < parts.Count; i++) if (parts[i].Name != RingBed.Felt) { int had = r.childCount; StorageStructures.Models.PlacePart(r, i, parts[i]); if (CabinetRuns.IsFront(parts[i])) for (int k = had; k < r.childCount; k++) Still(r.GetChild(k)); }
                FeltBed(r, parts.FindAll(p => p.Name == RingBed.Felt));   // the doors' lines and handles: one plain cube each, one shared near-black material
                cabRoots[c.Key] = r; cabDrawn[c.Key] = c.Signature;
            }
        }

        // A cupboard's front stands still: the building shader moves a surface by its _RippleDistance, over the doors' lines. One copy of each material, shared by all fronts.
        static readonly Dictionary<Material, Material> still = new Dictionary<Material, Material>();
        static void Still(Transform part)
        {
            foreach (var mr in part.GetComponentsInChildren<MeshRenderer>(true))
            {
                var ms = mr.sharedMaterials;
                for (int i = 0; i < ms.Length; i++)
                {
                    if (!ms[i] || !ms[i].HasProperty("_RippleDistance")) continue;
                    if (!still.TryGetValue(ms[i], out var s) || !s) { still[ms[i]] = s = new Material(ms[i]) { name = ms[i].name + "_still" }; s.SetFloat("_RippleDistance", 0f); }
                    ms[i] = s;
                }
                mr.sharedMaterials = ms;
            }
        }

        // What each kind's place is once sorted (its section, its unit's place), for the size it lies at while it waits.
        readonly Dictionary<string, (string section, string place)> looseAt = new Dictionary<string, (string, string)>(StringComparer.Ordinal);
        float LooseScale(ItemLook look, string key)
        {
            looseAt.TryGetValue(key, out var at); var b = look.B.size; float worn = 0f;
            if (WornUnits.ClassOf(look.ItemType, at.section, look.Prefab) != WornClass.None && ItemLook.GetWorn(look.Prefab) is ItemLook w) worn = Mathf.Max(w.B.size.x, Mathf.Max(w.B.size.y, w.B.size.z)) * w.MostScale(null);   // as long as it is drawn on its rack or board
            return RealSize.LooseScale(look.Prefab, look.ItemType, at.section, at.place, b.x, b.y, b.z, worn, ItemLook.Cap, look.Meal);
        }

        // Whether a kind can lie in the holding place (it has a model, and room for it there); else it waits on the shelves.
        bool Lies(HoldingSite site, ModelEntry m)
        {
            var look = m.HasModel ? ItemLook.Get(m.Prefab) : null;
            if (look == null) return false; var b = look.B.size * LooseScale(look, m.Key);
            return HoldingPile.Fits(site, b.x, b.y, b.z);
        }

        // The holding place for what waits now. Nothing moved = nothing done. Else the heap is worked out ONCE, on another thread (pure numbers, no game object
        // is touched there), and drawn when it is ready (HeapDone); until then the old one stays.
        void Hold(HoldingSite site, List<(ModelEntry m, int stacks)> waiting)
        {
            waiting.Sort((a, b) => string.CompareOrdinal(a.m.Key, b.m.Key));
            int sig = 17; unchecked { if (waiting.Count > 0) sig = sig * 31 + (int)site.Mode; foreach (var w in waiting) sig = (sig * 31 + SectionPlan.StableHash(w.m.Key)) * 31 + w.stacks; }
            if (sig == holdSig) { heapOf = waiting; return; }   // the same kinds and stacks in the same order: only their totals may have moved
            holdSig = sig; heapOf = waiting; settling = null;
            if (waiting.Count == 0) { heap = new List<HeapPiece>(); holdSite = null; if (holdRoot) Destroy(holdRoot.gameObject); holdRoot = null; return; }
            holdSite = site;
            var pieces = new List<(int item, float x, float y, float z, uint seed)>(); var nth = new int[waiting.Count];
            foreach (int i in HoldingPile.Pick(waiting.ConvertAll(w => w.stacks)))
            {
                var bl = ItemLook.Get(waiting[i].m.Prefab); var b = bl.B.size * LooseScale(bl, waiting[i].m.Key);
                pieces.Add((i, b.x, b.y, b.z, ScrollRack.Seed(waiting[i].m.Prefab, nth[i]++, 14)));
            }
            settling = System.Threading.Tasks.Task.Run(() => HoldingPile.Settle(site, pieces));
        }

        void HeapDone()
        {
            if (settling == null) return;
            if (!settling.IsCompleted) { next = Time.time + 0.1f; return; }
            heap = settling.GetAwaiter().GetResult(); settling = null;
            if (holdRoot) Destroy(holdRoot.gameObject);
            holdRoot = new GameObject("holding").transform;
            holdRoot.SetParent(root.transform, false);
            var parts = HoldingSites.Parts(holdSite, Layout.StyleOf(def.Size));
            for (int i = 0; i < parts.Count; i++) StorageStructures.Models.PlacePart(holdRoot, i, parts[i]);
            foreach (var p in heap)
            {
                var q = HoldingPile.At(holdSite, p); var m = heapOf[p.Item].m;
                var at = new GameObject("lies");
                at.transform.SetParent(holdRoot, false);
                at.transform.localPosition = new Vector3(q.x, q.y, q.z);
                at.transform.localRotation = Quaternion.Euler(0f, q.yaw, 0f) * Quaternion.Euler(0f, 0f, q.lean);
                var lk = ItemLook.Get(m.Prefab); lk.BuildLaid(at.transform, m.ShownVariant, p.L / Mathf.Max(1e-4f, Mathf.Max(lk.B.size.x, Mathf.Max(lk.B.size.y, lk.B.size.z))));
            }
            HoldSign(heapOf.Sum(w => w.stacks) - heap.Count);
            // Dev only, once a heap: a table with three gems on it looks empty from a few metres; the log says it stands and what lies there.
            if (Plugin.DevCommandsOn) Plugin.Log.LogInfo(HoldingPile.Line(holdSite.Mode, heap, i => heapOf[i].m.Prefab));
            HeapPicks();
        }

        // The pieces of the heap under the crosshair name, after the racks' own boxes.
        void HeapPicks()
        {
            if (Picks == null || holdSite == null || settling != null) return;
            foreach (var p in heap)
            {
                var m = heapOf[p.Item].m;
                foreach (var b in HoldingPile.Boxes(holdSite, p)) Picks.Add(new PickBox { Cx = b.Cx, Cy = b.Cy, Cz = b.Cz, Sx = b.Sx, Sy = b.Sy, Sz = b.Sz, Key = m.Key, Prefab = m.Prefab, Token = m.Token, Total = m.Total });
            }
        }

        // The sign: a line of text in the game's own font on the board toward the door. No font: the bare board.
        void HoldSign(int more)
        {
            try
            {
                var font = Jotunn.Managers.GUIManager.Instance?.TMP_AveriaSansLibre;
                if (!font) return;
                var s = HoldingSites.Sign(holdSite);
                var go = new GameObject("sign");
                go.transform.SetParent(holdRoot, false);
                go.transform.localPosition = new Vector3(s.Cx, s.Cy, s.Cz);
                go.transform.localRotation = Quaternion.Euler(0f, s.Yaw, 0f);
                var t = go.AddComponent<TMPro.TextMeshPro>();
                t.font = font; t.rectTransform.sizeDelta = new Vector2(s.Sx * 0.92f, s.Sy * 0.92f);
                t.enableAutoSizing = true; t.fontSizeMin = 0.1f; t.fontSizeMax = 1.2f;
                t.alignment = TMPro.TextAlignmentOptions.Center; t.color = new Color(0.13f, 0.09f, 0.05f);
                t.text = HoldingPile.SignText(more);
            }
            catch (Exception e) { Plugin.Log.LogInfo($"Shown contents: the holding place has no sign text ({e.GetType().Name})."); }
        }

        static int ResortMinutes => DisplayConfig.ResortMinutes != null ? DisplayConfig.ResortMinutes.Value : ResortClock.DefaultMinutes;
        static double WorldTime => ZNet.instance ? ZNet.instance.GetTimeSeconds() : Time.timeAsDouble;   // the same number on every player's game

        void ClearUnits()
        {
            Hold(null, new List<(ModelEntry m, int stacks)>());
            foreach (var kv in unitRoots) if (kv.Value) Destroy(kv.Value.gameObject);
            unitRoots.Clear();
            foreach (var kv in cabRoots) if (kv.Value) Destroy(kv.Value.gameObject);
            cabRoots.Clear(); cabDrawn.Clear();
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
                if (cells.Count == 0 && bi > 0 && type.Span == 0) continue;   // a unit whose cells span it draws all its metres
                var br = new GameObject("bay" + bi).transform;
                br.SetParent(ur, false);
                made += DrawBay(br, run, bi, type, cells, places, infos[bi], PickTableBuild.UnitSeed(u, bi));
            }
            return made;
        }

        public string SectionStatLine(string name, DisplayIndex idx, SectionPlan plan, int unitsDrawn, int madeRenderers, double ms)
            => $"Shown contents: {name} rev {idx.Revision}: {idx.Stacks} stacks / {idx.Models} kinds -> {plan.UnitsUsed}/{plan.Units.Count} units over {plan.Grid.Count} sections "
             + $"({plan.Units.Count(u => u.SpecId != SectionCatalogue.Generic)} modular, {plan.Units.Count(u => u.SpecId == SectionCatalogue.Generic && u.Cells.Count > 0)} generic in use, {plan.Units.Count(u => u.SpecId == SectionCatalogue.Pigeonholes)} pigeonholes, {plan.Patched} patched cells), density {plan.Density}, {plan.CellCount} cells, {plan.ModelCount} models planned, "
             + $"{NotShown} kinds not shown; drawn now: {Models} models, {Renderers} renderers, {FurnitureParts} furniture parts, {Objects} objects; "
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
             + $"{NotShown} kinds not shown; drawn now: {Models} models, {Renderers} renderers, {FurnitureParts} furniture parts, {Objects} objects; "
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

        // The ring tray's felt: the built-in cube in one dark, dull cloth material shared by every tray (the folded garments' cloth base with every texture
        // cleared, baked near black). No game part could be judged as felt without a look in a game. No cloth base: the tray's boxes are plain planks.
        static Material feltMat;
        static int FeltBed(Transform parent, List<PartBox> boxes)
        {
            if (!clothRead) { try { ReadCloth(); } catch (Exception e) { clothMat = null; Plugin.Log.LogInfo($"Shown contents: felt unavailable ({e.GetType().Name}); planks used."); } }
            if (!feltMat && clothMat)
            {
                feltMat = BakedCloth(clothMat, "sstruct_felt", RingBed.FeltR, RingBed.FeltG, RingBed.FeltB);
                // It stands still, as a door's front does (Still): it is a copy of the building material and kept that one's _RippleDistance, which may move a line's ends by more than the 8 mm it stands proud.
                if (feltMat.HasProperty("_RippleDistance")) feltMat.SetFloat("_RippleDistance", 0f);
            }
            int i = 1000;
            foreach (var q in boxes)
            {
                if (!feltMat || !slabMesh) { var w = q; w.Name = Layout.FallbackRoof; StorageStructures.Models.PlacePart(parent, i++, w); continue; }
                var go = new GameObject("felt" + i++);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = new Vector3(q.Cx, q.Cy, q.Cz);
                go.transform.localRotation = Quaternion.Euler(q.Pitch, q.Yaw, 0f);
                go.transform.localScale = new Vector3(q.Sx, q.Sy, q.Sz);
                go.AddComponent<MeshFilter>().sharedMesh = slabMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = feltMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return boxes.Count;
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
            foreach (var kv in cabRoots) if (kv.Value) FurnitureParts += kv.Value.childCount;
        }

        // True when a roof was put up or taken down this pass.
        bool Roofs(UnitPlan plan)
        {
            bool sec = sectionsOn && shownSections != null;
            var l = sec ? CabinetRuns.Roof(runs.RoofLeft, shownSections, -1) : plan.OutsideUsed(-1) ? runs.RoofLeft : (PartBox?)null;
            var r = sec ? CabinetRuns.Roof(runs.RoofRight, shownSections, 1) : plan.OutsideUsed(1) ? runs.RoofRight : (PartBox?)null;
            bool left = Roof(ref roofLeft, ref roofLeftAt, l, "lean_roof_left");
            bool right = Roof(ref roofRight, ref roofRightAt, r, "lean_roof_right");
            return left || right;
        }

        (float at, float len) roofLeftAt, roofRightAt;   // where each roof stands and how long it is: another length is another roof
        bool Roof(ref GameObject go, ref (float at, float len) drawn, PartBox? want, string name)
        {
            if (want == null ? go == null : go != null && drawn == (want.Value.Cz, want.Value.Sx)) return false;
            if (go) Destroy(go); go = null; if (want == null) return true;
            var box = want.Value; drawn = (box.Cz, box.Sx);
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
                    if (GableMounts.Cleat(def.Size, m) is PartBox cleat) StorageStructures.Models.PlacePart(mountsRoot, i++, cleat);
                    var look = ItemLook.GetHung(e.Prefab);
                    if (look == null) continue;
                    var box = GableMounts.ItemBox(m);
                    var at = new GameObject("mount" + e.Slot);
                    at.transform.SetParent(mountsRoot, false);
                    at.transform.localPosition = new Vector3(box.Cx, box.Cy, box.Cz);
                    made += look.BuildHung(at.transform, box.Sx, box.Sy, box.Sz, m.Yaw, e.Variant, "gable mount");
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

        // A settled pile of a kind's copies in a tray, a drawer or a bin (Settle, pure): each piece where it came to rest, turned and leaning as it lies. Worked
        // out here, once, when the unit is drawn; plain meshes afterwards (no body, no script). Returns renderers made.
        static int Pile(Transform cell, ItemLook look, int n, float faceYaw, int variant, string place, StoreUnits.PileRoom r, uint seed)
        {
            bool ax = CabinetArrange.RunAlongX(faceYaw);
            var one = new Vector3(r.Piece, r.Piece, r.Piece);
            var d = look.Drawn(one, 0f, place);
            if (look.MostScale(place) < 1f) { r.W = RealSize.Spread(n, d.x, d.z, r.W); r.D = RealSize.Spread(n, d.x, d.z, r.D); }
            var pile = Settle.Shared(n, d.x, d.y, d.z, ax ? r.W : r.D, ax ? r.D : r.W, r.High, seed);
            int made = 0;
            for (int k = 0; k < pile.Count; k++)
            {
                var q = pile[k];
                var at = new GameObject("c" + k);
                at.transform.SetParent(cell, false);
                at.transform.localPosition = new Vector3((ax ? r.A : r.C) + q.X, r.Floor + q.Y, (ax ? r.C : r.A) + q.Z);
                at.transform.localRotation = Quaternion.Euler(0f, q.Yaw, 0f) * Quaternion.Euler(q.LeanX, 0f, q.LeanZ);
                var inner = new GameObject("i");
                inner.transform.SetParent(at.transform, false);
                inner.transform.localPosition = new Vector3(0f, (one.y - d.y) / 2f, 0f);
                made += look.Build(inner.transform, one, 0f, variant, place);
            }
            return made;
        }

        // The copies of an arrangement that STANDS, each set down on what is under it (Rest.Down, pure): the arrangement says where and how large,
        // the drawn size of each copy says how high it lies. `surface` = what the lowest ones stand on, from the cell's centre. Returns renderers made.
        static int SetDown(Transform cell, ItemLook look, List<CopyBox> boxes, float faceYaw, int variant, string place, float surface)
        {
            bool ax = CabinetArrange.RunAlongX(faceYaw);
            var items = new List<RestItem>(boxes.Count); var drawn = new List<Vector3>(boxes.Count);
            foreach (var q in boxes)
            {
                var d = look.Drawn(new Vector3(q.Sx, q.Sy, q.Sz), faceYaw + q.Yaw, place);
                var t = Rest.Tipped(d.x, d.y, d.z, q.Tilt, ax);
                drawn.Add(d);
                items.Add(new RestItem { Cx = q.Cx, Cz = q.Cz, Bottom = q.Cy - q.Sy / 2f, Sx = t.x, Sy = t.y, Sz = t.z });
            }
            var y = Rest.Down(items, surface);
            int made = 0;
            for (int k = 0; k < boxes.Count; k++)
            {
                // "c" stands at the middle of the copy as drawn (tipped about it); the box below it is shifted so the copy's middle is there.
                var q = boxes[k];
                var at = new GameObject("c" + k);
                at.transform.SetParent(cell, false);
                at.transform.localPosition = new Vector3(q.Cx, y[k] + items[k].Sy / 2f, q.Cz);
                at.transform.localRotation = ax ? Quaternion.Euler(q.Tilt, 0f, 0f) : Quaternion.Euler(0f, 0f, q.Tilt);
                var inner = new GameObject("i");
                inner.transform.SetParent(at.transform, false);
                inner.transform.localPosition = new Vector3(0f, (q.Sy - drawn[k].y) / 2f, 0f) + look.Off(new Vector3(q.Sx, q.Sy, q.Sz), faceYaw + q.Yaw, place);
                made += look.Build(inner.transform, new Vector3(q.Sx, q.Sy, q.Sz), faceYaw + q.Yaw, variant, place);
            }
            return made;
        }

        // The two arms a thing on a long wall lies on (WornUnits.Arms, pure), in the thing's own frame: `at` stands at the middle of its box.
        static void LongArms(Transform at, ItemLook look, CopyBox q, float sy, float faceYaw, string place)
        {
            bool ax = CabinetArrange.RunAlongX(faceYaw); var box = new Vector3(ax ? q.Sx : q.Sz, q.Sy, ax ? q.Sz : q.Sx); var g = look.GripOnWall(box, place);
            var frame = new GameObject("arms").transform; frame.SetParent(at, false); frame.localRotation = Quaternion.Euler(0f, faceYaw, 0f);
            var arms = WornUnits.Arms(box.x, box.y, box.z, g?.x, g?.y, look.Skill == "Bows" ? WornUnits.BowHold : look.Level ? WornUnits.StockHold : 0f, -sy / 2f - q.Cy);
            for (int i = 0; i < arms.Count; i++) StorageStructures.Models.PlacePart(frame, i, arms[i]);
        }

        // The copies of a kind on its ROUND STAND (StandTop, pure): side by side on its top, about its middle; `boxes` = the arrangement's own, for each copy's size and turn. A long thing
        // (an arrow) is stuck into it, longest axis up, as the arrangement has it, lower where its foot would not reach the stand. `sy` = the cell's height. Returns renderers made.
        static int OnStand(Transform cell, ItemLook look, List<CopyBox> boxes, bool sticks, StandAt st, float sy, float faceYaw, int variant, string place, uint seed)
        {
            if (boxes.Count == 0) return 0;
            bool ax = CabinetArrange.RunAlongX(faceYaw); float crown = -sy / 2f + st.H; int made = 0;
            foreach (Transform part in cell) Still(part);   // the log (all that is in the cell yet): the building shader moves its surface by up to 5 cm, and not what stands on it
            if (sticks && StandTop.IsLong(look.B.size.x, look.B.size.y, look.B.size.z))
            {
                for (int k = 0; k < boxes.Count; k++)
                {
                    var q = boxes[k]; var size = new Vector3(q.Sx, q.Sy, q.Sz); var at = new GameObject("c" + k);
                    at.transform.SetParent(cell, false);
                    at.transform.localPosition = new Vector3(q.Cx, q.Cy + StandTop.Lower(q.Cy + q.Sy / 2f, look.DrawnHung(size, faceYaw + q.Yaw, place), crown), q.Cz);
                    if (q.Tilt != 0f) at.transform.localRotation = ax ? Quaternion.Euler(q.Tilt, 0f, 0f) : Quaternion.Euler(0f, 0f, q.Tilt);
                    made += look.Build(at.transform, size, faceYaw + q.Yaw, variant, place, true);
                }
                return made;
            }
            float round = 0f; foreach (var q in boxes) round = Mathf.Max(round, look.Round(new Vector3(q.Sx, q.Sy, q.Sz), faceYaw + q.Yaw, place));
            var on = StandTop.On(boxes.Count, round, st, seed);
            for (int k = 0; k < on.Count; k++)
            {
                var q = boxes[k]; var size = new Vector3(q.Sx, q.Sy, q.Sz); float a = st.A + on[k].a, c = st.C + on[k].c, top = crown - StandTop.Fall(st, on[k].a, on[k].c);
                var at = new GameObject("c" + k);
                at.transform.SetParent(cell, false);
                at.transform.localPosition = new Vector3(ax ? a : c, top - StandTop.Sunk + q.Sy / 2f, ax ? c : a) + look.Off(size, faceYaw + q.Yaw, place);
                made += look.Build(at.transform, size, faceYaw + q.Yaw, variant, place);
            }
            return made;
        }

        // A small closed crate on the place's floor with the kind's inventory picture on its front.
        static int PictureCrate(Transform cell, string prefab, int variant, Vector3 box, float yaw)
        {
            bool ax = CabinetArrange.RunAlongX(yaw);
            var cp = SizeCap.BoxParts(box.x, box.y, box.z, ax);
            for (int i = 0; i < cp.Count; i++) StorageStructures.Models.PlacePart(cell, i, cp[i]);
            return Card(cell, prefab, variant, SizeCap.CardBox(box.x, box.y, box.z, ax, yaw));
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
            if (type.Id == WornUnits.RingTray) for (int lv = 0; lv < run.Levels; lv++) made += FeltBed(furniture.transform, RingBed.FeltParts(run, bayInRun, lv, WornUnits.RingSize));
            int b = seedBay;
            // real-r4 step 4: the model signatures of this bay's boxed cells (SizeCap.LidSample keeps a sample only where it is the only one).
            var boxedSigs = new List<string>();
            if (type.Arrange == null) foreach (var c in cellsIn) if (boxed.Contains(c.Prefab)) { var lk = ItemLook.Get(c.Prefab); if (lk != null) boxedSigs.Add(SizeCap.Signature(lk.B.size.x, lk.B.size.y, lk.B.size.z)); }
            foreach (var c in cellsIn)
            {
                var look = ItemLook.Get(c.Prefab);
                if (look == null) continue;
                var p = ShelfLayout.CellPlaceIn(run, places, info, type, c.Cell);
                var cell = new GameObject("cell" + c.Cell);
                cell.transform.SetParent(br, false);
                // The goods' box is the cell's shrunk to FillBox, standing on the cell's floor (ShelfLayout.RestDrop); an arrangement that uses the
                // whole cell, or hangs its goods, keeps the cell's centre.
                bool whole = type.Arrange == CabinetArrange.Scroll || type.Id == CabinetFamilies.BarPile || StoreUnits.IsArrange(type.Arrange) || type.Arrange == SectionArrange.Stand || type.Arrange == WornUnits.AWorn || FamilyShelf.FullCell(type.Arrange);
                bool stands = type.Upright || (type.Id == CabinetFamilies.ArmourRack && look.Folded);
                cell.transform.localPosition = new Vector3(p.Cx, p.Cy - ShelfLayout.RestDrop(stands, whole, p.Sy), p.Cz);
                var box = new Vector3(p.Sx, p.Sy, p.Sz) * ShelfLayout.FillBox;
                int n = Mathf.Clamp(c.Models, 1, UnitTypes.MostCopies(type, c.Prefab));
                // A scroll or a map waiting on a plain shelf for the next repack lies there rolled, as in the rack; never as flat sheets.
                if (sectionsOn && type.Arrange == null && CombinedKinds.IsScroll(c.Sec, c.Prefab))
                {
                    uint ps = ScrollRack.Seed(c.Prefab, b, c.Cell);
                    var rolled = ScrollRack.RollParts(ScrollRack.RollsVaried(c.Stacks, ps), box.x, box.y, box.z, p.Yaw, ps);
                    for (int i = 0; i < rolled.Count; i++) made += Roll(cell.transform, i, rolled[i]);
                    continue;
                }
                // A kind that would be drawn magenta: a small closed crate with its picture, whatever unit the place belongs to.
                if (type.Arrange != CabinetArrange.Scroll && ItemLook.IsBroken(c.Prefab)) { made += PictureCrate(cell.transform, c.Prefab, c.Variant, box, p.Yaw); continue; }
                // Worn things at worn size (WornUnits, pure): every copy in a box of its own full size, so it is drawn at scale 1.
                if (type.Arrange == WornUnits.AWorn)
                {
                    var wl = ItemLook.GetWorn(c.Prefab) ?? look; var ws0 = wl.B.size * wl.MostScale(type.Id + " cell");
                    var worn = WornUnits.Copies(type.Id, n, ws0.x, ws0.y, ws0.z, p.Sx, p.Sy, p.Sz, p.Yaw, ScrollRack.Seed(c.Prefab, b, c.Cell), wl.Level);
                    int stand = 0;
                    for (int k = 0; k < worn.Count; k++)
                    {
                        var q = worn[k].Box;
                        if (worn[k].Felt)
                        {
                            // A ring in its slit: turned to the room, then leaning with the felt.
                            var slit = new GameObject("c" + k);
                            slit.transform.SetParent(cell.transform, false);
                            slit.transform.localPosition = new Vector3(q.Cx, q.Cy, q.Cz);
                            slit.transform.localRotation = Quaternion.Euler(0f, p.Yaw, 0f) * Quaternion.Euler(q.Tilt, 0f, 0f) * Quaternion.Euler(0f, q.Yaw, 0f);
                            made += wl.Build(slit.transform, new Vector3(q.Sx, q.Sy, q.Sz), 0f, c.Variant, type.Id + " cell");
                            continue;
                        }
                        if (worn[k].Helm) foreach (var sp in WornUnits.Stand(q, p.Sy, p.Yaw))
                        {
                            if (sp.Name == RingBed.Felt) made += FeltBed(cell.transform, new List<PartBox> { sp });
                            else StorageStructures.Models.PlacePart(cell.transform, stand++, sp);
                        }
                        var at = new GameObject("c" + k);
                        at.transform.SetParent(cell.transform, false);
                        at.transform.localPosition = new Vector3(q.Cx, q.Cy, q.Cz);
                        made += wl.Build(at.transform, new Vector3(q.Sx, q.Sy, q.Sz), p.Yaw + q.Yaw, c.Variant, type.Id + " cell", worn[k].Hang, worn[k].Face, worn[k].Edge);
                        if (WornUnits.IsLongWall(type.Id)) LongArms(at.transform, wl, q, p.Sy, p.Yaw, type.Id + " cell");
                    }
                    continue;
                }
                // A worn thing on a plain shelf (waiting for the next repack, or no unit holds it): at worn size when the place holds it, else a small
                // crate with its picture; never shrunk.
                if (sectionsOn && type.Arrange == null && WornUnits.ClassOf(look.ItemType, c.Sec, c.Prefab) != WornClass.None)
                {
                    var wl = (look.ItemType == "Helmet" ? ItemLook.GetSet(c.Prefab) : null) ?? ItemLook.GetWorn(c.Prefab) ?? look; var lb = wl.B.size * wl.MostScale(null); var st0 = WornUnits.StoodSize(lb.x, lb.y, lb.z);
                    bool ax1 = CabinetArrange.RunAlongX(p.Yaw);
                    if (WornUnits.IsRing(c.Prefab))
                    {
                        float rs = WornUnits.RingScale(wl.B.size.x, wl.B.size.y, wl.B.size.z) * 1.0005f; var rb = wl.B.size * rs;
                        var ring = new GameObject("ring"); ring.transform.SetParent(cell.transform, false); ring.transform.localPosition = new Vector3(0f, (rb.y - box.y) / 2f, 0f);
                        made += wl.Build(ring.transform, ax1 ? rb : new Vector3(rb.z, rb.y, rb.x), p.Yaw, c.Variant, WornUnits.TrinketBoard + " cell");
                    }
                    else if (st0.a <= (ax1 ? box.x : box.z) && st0.c <= (ax1 ? box.z : box.x) && st0.u <= box.y) made += wl.Build(cell.transform, box, p.Yaw, c.Variant, WornUnits.TrinketBoard + " cell");
                    else made += PictureCrate(cell.transform, c.Prefab, c.Variant, box, p.Yaw);
                    continue;
                }
                // Gems in a tray, or waiting on a plain shelf: a small heap of them at their own size, as in the jeweller's casket.
                if (sectionsOn && UnitTypes.CountsUnits(type, c.Prefab) && type.GemsOnly && !StoreUnits.IsArrange(type.Arrange) && WornUnits.ClassOf(look.ItemType, c.Sec, c.Prefab) == WornClass.None)
                {
                    uint gs = ScrollRack.Seed(c.Prefab, b, c.Cell); bool axg = CabinetArrange.RunAlongX(p.Yaw);
                    var tray = new StoreUnits.PileRoom { W = Mathf.Min(0.26f, (axg ? box.x : box.z) * 0.8f), D = Mathf.Min(0.24f, (axg ? box.z : box.x) * 0.6f), Floor = -box.y / 2f, High = box.y, Piece = 0.12f };
                    made += Pile(cell.transform, look, n, p.Yaw, c.Variant, type.Id + " cell", tray, gs);
                    continue;
                }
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
                    if (FamilyShelf.StandIn(type.Arrange, fb.x, fb.y, fb.z, p.Yaw, seed, out var tub)) { made += OnStand(cell.transform, look, fam, type.Arrange == FamilyShelf.Quiver, tub, fb.y, p.Yaw, c.Variant, type.Id + " cell", seed); continue; }
                    if (!FamilyShelf.Hung(type.Arrange)) { made += SetDown(cell.transform, look, fam, p.Yaw, c.Variant, type.Id + " cell", FamilyShelf.SurfaceOf(type.Arrange, fb.x, fb.y, fb.z, p.Yaw, seed)); continue; }
                    for (int k = 0; k < fam.Count; k++)
                    {
                        var q = fam[k];
                        var at = new GameObject("c" + k);
                        at.transform.SetParent(cell.transform, false);
                        at.transform.localPosition = new Vector3(q.Cx, q.Cy, q.Cz);
                        made += look.Build(at.transform, new Vector3(q.Sx, q.Sy, q.Sz), p.Yaw + q.Yaw, c.Variant, type.Id + " cell", true);
                    }
                    continue;
                }
                // The bar pile: bars in alternating courses on the battens (BarStack, pure), in the cell's full box.
                if (type.Id == CabinetFamilies.BarPile)
                {
                    var bars = BarStack.Bars(n, p.Sx, p.Sy, p.Sz, p.Yaw, ScrollRack.Seed(c.Prefab, b, c.Cell));
                    made += SetDown(cell.transform, look, bars, p.Yaw, c.Variant, type.Id + " cell", -p.Sy / 2f + BarStack.BattenH);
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
                    if (StoreUnits.PileIn(type.Id, fb.x, fb.y, fb.z, p.Yaw, seed, out var pr, n)) { made += Pile(cell.transform, look, n, p.Yaw, c.Variant, type.Id + " cell", pr, seed); continue; }
                    var sc = StoreUnits.Copies(type.Id, c.Prefab, n, fb.x, fb.y, fb.z, p.Yaw, seed);
                    if (StoreUnits.StandIn(type.Id, c.Prefab, fb.x, fb.y, fb.z, p.Yaw, seed, out var log)) { made += OnStand(cell.transform, look, sc, type.Id == StoreUnits.Fletcher, log, fb.y, p.Yaw, c.Variant, type.Id + " cell", seed); continue; }
                    bool hangs = StoreUnits.Hangs(type.Id, c.Prefab), faces = StoreUnits.Faces(type.Id);
                    // A trophy on its plaque: as it hangs on a wall, face to the room (the box's long sides are the wall's, whichever way the wall runs).
                    var hung = faces ? ItemLook.GetHung(c.Prefab) : null;
                    if (!hangs && !faces && type.Arrange != StoreUnits.ASteps) { made += SetDown(cell.transform, look, sc, p.Yaw, c.Variant, type.Id + " cell", StoreUnits.SurfaceOf(type.Id, c.Prefab, fb.x, fb.y, fb.z, p.Yaw, seed)); continue; }
                    for (int k = 0; k < sc.Count; k++)
                    {
                        var q = sc[k];
                        var at = new GameObject("c" + k);
                        at.transform.SetParent(cell.transform, false);
                        at.transform.localPosition = new Vector3(q.Cx, q.Cy, q.Cz);
                        if (hung != null) { bool axh = CabinetArrange.RunAlongX(p.Yaw); made += hung.BuildHung(at.transform, axh ? q.Sx : q.Sz, q.Sy, axh ? q.Sz : q.Sx, p.Yaw + q.Yaw, c.Variant, type.Id + " cell"); continue; }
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
                    made += SetDown(cell.transform, look, heap, p.Yaw, c.Variant, type.Id + " cell", -box.y / 2f);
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
                    if (!type.Hang && type.Upright) { made += SetDown(cell.transform, look, subs, p.Yaw, c.Variant, type.Id + " cell", -box.y / 2f); continue; }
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
                // A trophy on a plain shelf (it waits for its board) looks into the room as well; several side by side.
                if (type.Arrange == null && look.ItemType == "Trophy" && ItemLook.GetHung(c.Prefab) is ItemLook head)
                {
                    bool axt = CabinetArrange.RunAlongX(p.Yaw); float wide = (axt ? box.x : box.z) / n;
                    for (int k = 0; k < n; k++)
                    {
                        var at = new GameObject("c" + k); at.transform.SetParent(cell.transform, false); float u = (k + 0.5f - n / 2f) * wide;
                        at.transform.localPosition = axt ? new Vector3(u, 0f, 0f) : new Vector3(0f, 0f, u);
                        made += head.BuildHung(at.transform, wide, box.y, axt ? box.z : box.x, p.Yaw, c.Variant, type.Id + " cell", true);
                    }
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
