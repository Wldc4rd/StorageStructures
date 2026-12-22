// 0.9.0 round 2 (design-shown-r2.md sections 2-3). From the display index (sections -> kinds -> stacks) and the building's
// runs (inside racks, then the outside lean-tos; ShelfLayout.Runs) to a UNIT PLAN: which bay becomes which unit type for which
// section, and what each of its cells shows. Plain C#, no Unity, checked in tests/UnitTests.cs. The presenter draws exactly this.
//
// The rules (the author 12/18 14:50Z: "the mod should dynamically figure out the optimal way to generate the right units in the right
// places so that everything has a place ... It just needs to look reasonable"):
// - Every section with contents takes its preferred unit type (UnitTypes.TypesFor; unlisted = shelf). Sections whose type lives
//   outside (crib, bin) take the OUTSIDE bays first; the rest take the INSIDE bays first; what a pool cannot hold spills into the
//   other pool. Within a pool sections stand in table order, each in a contiguous run of bays.
// - DENSITY (the overflow rule): a cell stands for StacksPerCell x Density stacks of ONE kind (shelf 1, basket 6, crib and bin 8 at
//   density 1). Density climbs the Ladder (1, 2, 3, 4, 6, 8, 12, 16) until every kind has at least one cell and every stack a cell;
//   so a fuller building packs tighter rather than dropping goods. Only when kinds outnumber cells at the top of the ladder are the
//   least plentiful kinds of a section counted as NotShown (never silent, never dropped from storage).
// - SPREAD: bays left over at that density are handed to the sections of the pool by their share of the building's stacks, in
//   steps of ShareStep (one twentieth of the tier's slots) so that a stack or two moves nothing; each section's stacks are then
//   spread evenly over its cells. One kind filling a building fills the room with that kind's units (tests: 2,400 Wood -> cribs).
// - Models per cell: one at [Display] Models per slot = 1; above 1, between 1 and that many by how full the cell is (a shelf cell:
//   the stack's count / max stack size; a bulk cell: its stacks / its capacity). Never a number a player could count.
// - Cap: at most `cap` models in the building (tier slots x models per slot; a safety bound). Past it, cells are counted, not drawn.
// - Stable: kinds in prefab-name order within a section, cells bottom level first; the same contents in any order give the same
//   plan; a stack that moves no cell's model count changes no bay; a section's bays change only when its own cells moved; sections
//   after it in the same pool shift only when its bay need grew.
using System;
using System.Collections.Generic;
using System.Linq;
using StorageStructures.Logic;

namespace StorageStructures.Display
{
    public sealed class CellShow
    {
        public int Cell;            // 0.. within the bay: level * cellsPerLevel + column
        public string Key, Prefab;
        public int Variant, Models, Stacks;
    }

    public sealed class BayUnit
    {
        public int Bay;
        public string Type;         // UnitTypes id; null = bay not in use (no furniture)
        public string SectionId;
        public bool Outside;
        public int Signature;
        public readonly List<CellShow> Cells = new List<CellShow>();
    }

    public sealed class SectionUnits
    {
        public string Id, Type;
        public readonly List<int> Bays = new List<int>();
        public int Kinds, Shown, NotShown, Stacks, Cells, Models;
    }

    // wow-r1: one kind shown OUTSIDE the bays, on a numbered extra place (a gable mount; a rafter segment). Slot = the place's index in
    // the size's list (GableMounts.For / RafterPlan.Segments). Such a kind is counted as SHOWN in its section and takes no cell.
    public sealed class ExtraShow
    {
        public int Slot;
        public string Key, Prefab;
        public int Variant;
        public long Total;
    }

    // wow-r1: what the building offers beyond its bays, as counts: gable mounts for the trophies section (one kind per mount) and
    // rafter segments for the wood section (RafterPlan.UnitsPerSegment units per segment, each kind at least one while they last).
    // Null, or both counts 0, = the plan exactly as before (tests pin it).
    public sealed class Extras
    {
        public int Mounts, RafterSegments, Hooks;   // wow-r1 step 5: hooks under the ties for produce and seeds, one kind per hook
        public string TrophySection = "trophies", WoodSection = "wood";
        public string[] HookSections = HookPlan.Sections;
        public bool BunchesOnly;   // real-r1 step 2: only Bunch-class kinds (StoreKinds) take a hook; false = wow-r2's rule (any produce or seed kind)
        public bool BunchBulk;     // real-r2 step 4: a hooked bunch kind with StoreKinds.BulkMin units or more keeps its cells too (its bulk, in crates); false = the hook shows the whole kind
        public bool Any => Mounts > 0 || RafterSegments > 0 || Hooks > 0;
    }

    public sealed class UnitPlan
    {
        public int Density, ModelsPerSlot, Cap, BayCount;
        public readonly List<BayUnit> Bays = new List<BayUnit>();
        public readonly List<SectionUnits> Sections = new List<SectionUnits>();
        public readonly List<ExtraShow> Mounts = new List<ExtraShow>();     // wow-r1 step 3: trophies on the gables
        public readonly List<ExtraShow> Rafters = new List<ExtraShow>();    // wow-r1 step 4: lumber in the rafters
        public readonly List<ExtraShow> Hooks = new List<ExtraShow>();      // wow-r1 step 5: produce and seeds on hooks under the ties
        public int ExtrasSignature;                                         // what the mounts and rafters show, as one number
        public bool BunchesOnly;                                            // real-r1 step 2: the hooks draw bunches (several copies), not one copy
        public int ModelCount => Bays.Sum(b => b.Cells.Sum(c => c.Models));
        public int CellCount => Bays.Sum(b => b.Cells.Count);
        public int BaysUsed => Bays.Count(b => b.Type != null);
        public int NotShownKinds => Sections.Sum(s => s.NotShown);
        // Whether any bay of the outside run on `side` (-1 left, +1 right) is in use: the presenter draws that run's roof then.
        public bool OutsideUsed(int side) => Bays.Any(b => b.Type != null && b.Outside && OutsideSide(b) == side);
        internal Func<BayUnit, int> OutsideSide = b => 0;
        public SectionUnits Section(string id) => Sections.FirstOrDefault(s => s.Id == id);
    }

    // Round 2 guard rules, pure so tests and mutants reach them (used by IndexBinding and ShelfPresenter).
    public static class ShownRules
    {
        // A presenter may be attached only on a client (never headless), only when the Shown part loaded, only to a placed building
        // with a valid ZNetView (a placement ghost has none and never loads items).
        public static bool MayAttach(bool headless, bool shownOk, bool nviewValid) => !headless && shownOk && nviewValid;

        // The cap on drawn models for one building (the author 3.5): its CURRENT tier's slots x models per slot (clamped 1..4).
        public static int Cap(int tierSlots, int modelsPerSlot) => Math.Max(0, tierSlots) * Math.Max(1, Math.Min(4, modelsPerSlot));

        // perf-r1: the presenter's recount (every renderer and transform of the shown tree) and its log line run only on a pass that
        // rebuilt a bay or put up / took down a roof; otherwise the drawn objects are exactly the ones counted last time.
        public static bool Recount(int changedBays, bool roofsMoved) => changedBays > 0 || roofsMoved;

        // [Display] Cabinets (client only): the cabinet lookup the presenter passes to UnitPlanner.Plan. Off = no lookup at all (null),
        // which is the plan without cabinets, field for field. On = the other mod's accept lists when `map` has a store, else our
        // own sections (CabinetFamilies.For).
        // wow-r1: the extra places the planner may use. Both need [Display] Cabinets on; each has its own switch. Off = 0 of that kind;
        // both 0 = null = the plan exactly as racks-r1 planned it (tests pin the 24 fixtures' digests).
        public static Extras ExtrasFor(bool cabinetsOn, bool trophiesOn, int mounts, bool raftersOn, int segments) => ExtrasFor(cabinetsOn, trophiesOn, mounts, raftersOn, segments, false, 0);
        public static Extras ExtrasFor(bool cabinetsOn, bool trophiesOn, int mounts, bool raftersOn, int segments, bool hooksOn, int hooks) => ExtrasFor(cabinetsOn, trophiesOn, mounts, raftersOn, segments, hooksOn, hooks, false);
        // real-r1 step 2: `bunchesOnly` = [Display] Bunches on hooks: only Bunch-class kinds hang; off = wow-r2's hooks exactly.
        public static Extras ExtrasFor(bool cabinetsOn, bool trophiesOn, int mounts, bool raftersOn, int segments, bool hooksOn, int hooks, bool bunchesOnly) => ExtrasFor(cabinetsOn, trophiesOn, mounts, raftersOn, segments, hooksOn, hooks, bunchesOnly, false);
        // real-r2 step 4: `bunchBulk` = [Display] Produce bulk in crates: a hooked bunch kind with a bulk keeps its cells (crates); off = round 1.
        public static Extras ExtrasFor(bool cabinetsOn, bool trophiesOn, int mounts, bool raftersOn, int segments, bool hooksOn, int hooks, bool bunchesOnly, bool bunchBulk)
        {
            if (!cabinetsOn) return null;
            var e = new Extras { Mounts = trophiesOn ? Math.Max(0, mounts) : 0, RafterSegments = raftersOn ? Math.Max(0, segments) : 0, Hooks = hooksOn ? Math.Max(0, hooks) : 0, BunchesOnly = bunchesOnly, BunchBulk = bunchesOnly && bunchBulk };
            return e.Any ? e : null;
        }

        public static Func<ModelEntry, string, string> CabinetLookup(bool cabinetsOn, CabinetMap map) => CabinetLookup(cabinetsOn, map, false);
        // real-r1 step 2: `crates` = [Display] Produce crates: Crate-class kinds take the produce crate first; off = wow-r2's lookup exactly.
        public static Func<ModelEntry, string, string> CabinetLookup(bool cabinetsOn, CabinetMap map, bool crates) => CabinetLookup(cabinetsOn, map, crates, false);
        // real-r1: `trays` = [Display] Gem trays: valuables in a low tray; off = as before.
        public static Func<ModelEntry, string, string> CabinetLookup(bool cabinetsOn, CabinetMap map, bool crates, bool trays) => CabinetLookup(cabinetsOn, map, crates, trays, false);
        // real-r2 step 4: `bunchCrates` = [Display] Produce bulk in crates: bunch kinds' bulk heaped in crates instead of larder rows; off = as before.
        public static Func<ModelEntry, string, string> CabinetLookup(bool cabinetsOn, CabinetMap map, bool crates, bool trays, bool bunchCrates)
            => CabinetLookup(cabinetsOn, map, crates, trays, bunchCrates, false);
        // real-r4 step 2: `jewels` = [Display] Jewels in trays: gem-like kinds of any section in the tray; off = as before.
        public static Func<ModelEntry, string, string> CabinetLookup(bool cabinetsOn, CabinetMap map, bool crates, bool trays, bool bunchCrates, bool jewels)
            => CabinetLookup(cabinetsOn, map, crates, trays, bunchCrates, jewels, Combined.None);
        // `combined` = the combined-container switches ([Display] Scroll racks ...): a kind of such a family takes its container first.
        public static Func<ModelEntry, string, string> CabinetLookup(bool cabinetsOn, CabinetMap map, bool crates, bool trays, bool bunchCrates, bool jewels, Combined combined)
        {
            if (!cabinetsOn) return null;
            bool lists = map != null && map.Stores > 0;
            Func<string, string> storeOf = map == null ? (Func<string, string>)null : map.For;
            if (combined == Combined.None) return (m, sid) => CabinetFamilies.For(m.Prefab, sid, storeOf, lists, true, crates, trays, bunchCrates, jewels);
            return (m, sid) => CabinetFamilies.ForCombined(m.Prefab, sid, combined) ?? CabinetFamilies.WithAlt(CabinetFamilies.For(m.Prefab, sid, storeOf, lists, true, crates, trays, bunchCrates, jewels), combined, sid, m.Prefab);
        }
    }

    public static class UnitPlanner
    {
        public static readonly int[] Ladder = { 1, 2, 3, 4, 6, 8, 12, 16 };
        public const int ShareSteps = 20;

        sealed class Need { public SectionEntry Sec; public string Id; public int KindCount; public UnitType Type; public string[] Types; public List<ModelEntry> Kinds; public int Stacks; public List<int> Bays = new List<int>(); public int Cells; public int ExtraShown; }

        public static UnitPlan Plan(DisplayIndex idx, List<Rack> runs, int tierSlots, int modelsPerSlot, int cap) => Build(idx, runs, tierSlots, modelsPerSlot, cap, null, null);

        // Cabinets r1: `cabinetOf(kind, sectionId)` names the cabinet unit (UnitTypes, Cabinet = true) a kind is drawn in, or null for
        // the section's own unit. A section whose kinds map to cabinets splits into groups: its own group first (the kinds with no
        // cabinet, and the kinds without a model, which are only counted), then one group per cabinet id in ordinal order, each with
        // the id "<section>/<cabinet>" and the type list { cabinet, shelf } (the shelf is the fallback when it needs fewer bays). Every
        // group is planned exactly as a section is. A null `cabinetOf`, or one that names no cabinet for any kind, gives one group per
        // section with the section's id: the plan is the plan without cabinets, field for field (tests/CabinetPlanTests.cs).
        // Guard: cabinets never mean more kinds not shown in total. When the plan with cabinets would count more kinds as not shown
        // than the plan without them (a small, crowded building), the plan without them is used. The rule is on the TOTAL, not per
        // kind: in a crowded building a kind shown without cabinets may be not shown with them while another kind is shown in its
        // place (tests/CabinetPlanTests.cs prints how often). The comparison is skipped only when every group is a whole section
        // (no kind took a cabinet group, so no bay is drawn as a cabinet), which is the plan without cabinets. "No bay drawn as a
        // cabinet" alone is not enough: cabinet groups that all fell back to the shelf still re-shape the plan.
        public static UnitPlan Plan(DisplayIndex idx, List<Rack> runs, int tierSlots, int modelsPerSlot, int cap, Func<ModelEntry, string, string> cabinetOf)
            => Plan(idx, runs, tierSlots, modelsPerSlot, cap, cabinetOf, (Extras)null);

        // wow-r1: `extras` (gable mounts, rafter segments) apply to both the plan with cabinets and the plain plan it is guarded
        // against, so the guard still compares like with like; null or empty extras = the plan exactly as before.
        public static UnitPlan Plan(DisplayIndex idx, List<Rack> runs, int tierSlots, int modelsPerSlot, int cap, Func<ModelEntry, string, string> cabinetOf, Extras extras, bool keepCabinets = false)
        {
            if (cabinetOf == null) return Build(idx, runs, tierSlots, modelsPerSlot, cap, null, extras);
            var with = Build(idx, runs, tierSlots, modelsPerSlot, cap, cabinetOf, extras);
            if (keepCabinets) return with;   // tests only: the unguarded plan with cabinets
            // No kind took a cabinet (every group is a whole section, in order; then no bay is a cabinet either): the plain plan.
            if (idx == null || with.Sections.Select(s => s.Id).SequenceEqual(idx.Sections.Select(s => s.Section.Id))) return with;
            var plain = Build(idx, runs, tierSlots, modelsPerSlot, cap, null, extras);
            return with.NotShownKinds > plain.NotShownKinds ? plain : with;
        }

        static UnitPlan Build(DisplayIndex idx, List<Rack> runs, int tierSlots, int modelsPerSlot, int cap, Func<ModelEntry, string, string> cabinetOf, Extras extras)
        {
            modelsPerSlot = Math.Max(1, Math.Min(4, modelsPerSlot));
            var infos = ShelfLayout.BayInfos(runs ?? new List<Rack>());
            var plan = new UnitPlan { ModelsPerSlot = modelsPerSlot, Cap = Math.Max(0, cap), BayCount = infos.Count, Density = 1 };
            plan.OutsideSide = b => b.Bay < infos.Count && infos[b.Bay].Outside ? (runs[infos[b.Bay].RackIndex].FaceX < 0 ? -1 : 1) : 0;
            for (int b = 0; b < infos.Count; b++) plan.Bays.Add(new BayUnit { Bay = b, Outside = infos[b].Outside });
            if (idx == null || idx.Sections.Count == 0) return plan;
            int levelsOf(int bay) => runs[infos[bay].RackIndex].Levels;

            // wow-r1: kinds shown on the gables or in the rafters leave their section's cells (they stay counted and shown).
            plan.BunchesOnly = extras != null && extras.BunchesOnly;
            var taken = TakeExtras(idx, extras, plan);
            var needs = Groups(idx, cabinetOf, taken);
            if (infos.Count == 0) { foreach (var n in needs) plan.Sections.Add(new SectionUnits { Id = n.Id, Type = n.Type.Id, Kinds = n.KindCount, Stacks = n.Stacks, Shown = n.ExtraShown, NotShown = n.KindCount - n.ExtraShown }); return plan; }

            // Density: the first rung at which every section's cells fit the bays it is given (its unit type chosen per rung:
            // the type of its list that needs the fewest bays, ties to the preferred one, so twenty food kinds take a shelf, not
            // twenty basket compartments). At the top rung whatever still does not fit is counted.
            int density = Ladder[Ladder.Length - 1];
            foreach (int d in Ladder)
            {
                Allocate(needs, infos, levelsOf, d);
                if (needs.All(n => CellsOf(n, infos, levelsOf) >= n.Cells)) { density = d; break; }
            }
            Allocate(needs, infos, levelsOf, density);
            Spread(needs, infos, levelsOf, tierSlots);
            foreach (var n in needs) n.Bays.Sort();
            plan.Density = density;
            foreach (var n in needs) plan.Sections.Add(new SectionUnits { Id = n.Id, Type = n.Type.Id, Kinds = n.KindCount, Stacks = n.Stacks });

            // Fill the cells, section by section.
            int modelsLeft = plan.Cap;
            for (int i = 0; i < needs.Count; i++)
            {
                var n = needs[i];
                var ss = plan.Sections[i];
                ss.Bays.AddRange(n.Bays);
                int cells = CellsOf(n, infos, levelsOf);
                // A bar pile grows UP with stock: its kinds take only the cells their stacks need (StacksPerCell a cell at this density),
                // not every cell of the bay, so a few stacks make one pile of courses instead of many piles of two bars.
                if (n.Type.Id == CabinetFamilies.BarPile) cells = Math.Min(cells, Math.Max(n.Kinds.Count, CellsNeeded(n, density)));
                ss.Cells = cells;
                // Which kinds get a cell: the most plentiful first (index order), each at least one cell; then the rest of the cells
                // are spread over the kinds by stacks (largest remainders first, ties by name).
                int showN = Math.Min(n.Kinds.Count, cells);
                var shown = n.Kinds.Take(showN).ToList();
                var cellsPer = ShareCells(shown, cells);
                var ordered = shown.OrderBy(m => m.Key, StringComparer.Ordinal).ToList();
                int cell = 0;
                // A shelf cell draws up to `modelsPerSlot` copies; a bulk cell draws its type's ModelsFull x that (a heap of two at the
                // default), by how full the cell is.
                int modelsFull = n.Type.Id == UnitTypes.Shelf ? modelsPerSlot : Math.Min(8, n.Type.ModelsFull * modelsPerSlot);
                foreach (var m in ordered)
                {
                    int k = cellsPer[m.Key];
                    for (int c = 0; c < k; c++, cell++)
                    {
                        // The kind's stacks over its cells: even shares, the first cells one more when it does not divide.
                        int stacks = m.Stacks / k + (c < m.Stacks % k ? 1 : 0);
                        if (stacks <= 0) continue;
                        int models = UnitTypes.Models(stacks, n.Type.StacksPerCell, density, modelsFull, m.Fullness);
                        if (n.Type.MinModels > 0) models = Math.Min(modelsFull, Math.Max(models, n.Type.MinModels));
                        if (models > modelsLeft) models = modelsLeft;
                        if (models <= 0) { ss.NotShown++; break; }
                        modelsLeft -= models;
                        var (bay, inBay) = Locate(n, infos, levelsOf, cell);
                        var bu = plan.Bays[bay];
                        bu.Type = n.Type.Id; bu.SectionId = ss.Id;
                        bu.Cells.Add(new CellShow { Cell = inBay, Key = m.Key, Prefab = m.Prefab, Variant = m.ShownVariant, Models = models, Stacks = stacks });
                        ss.Models += models;
                    }
                }
                ss.Shown = shown.Count(m => plan.Bays.Any(b => b.SectionId == ss.Id && b.Cells.Any(c => c.Key == m.Key))) + n.ExtraShown;
                ss.NotShown = ss.Kinds - ss.Shown;
                foreach (int b in n.Bays) { plan.Bays[b].Type = n.Type.Id; plan.Bays[b].SectionId = ss.Id; }
            }
            foreach (var b in plan.Bays) b.Signature = Signature(b);
            plan.ExtrasSignature = Signature(plan.Mounts, plan.Rafters, plan.Hooks);
            // real-r1: the hooks' look depends on the bunch switch and on each hung kind's units (BunchCopies), so both are in the signature.
            if (plan.BunchesOnly) unchecked { plan.ExtrasSignature = plan.ExtrasSignature * 31 + 1; foreach (var e in plan.Hooks) plan.ExtrasSignature = plan.ExtrasSignature * 31 + StoreKinds.BunchCopies(e.Total); }
            return plan;
        }

        // wow-r1: the kinds that go to the extra places, most plentiful first (the index's order). Gables: one mount per trophy kind
        // while mounts last. Rafters: every wood kind one segment while segments last, then each kind in order up to
        // ceil(units / UnitsPerSegment) segments while they last (RafterPlan.SegmentsFor). A kind with a model only; a kind that gets
        // no place stays in its section's cells as before. Returns the keys taken, by section id.
        static Dictionary<string, HashSet<string>> TakeExtras(DisplayIndex idx, Extras ex, UnitPlan plan)
        {
            var taken = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            if (ex == null || !ex.Any) return taken;
            if (ex.Mounts > 0)
            {
                var se = idx.Get(ex.TrophySection);
                if (se != null)
                {
                    var set = new HashSet<string>(StringComparer.Ordinal);
                    int slot = 0;
                    foreach (var m in se.Models)
                    {
                        if (slot >= ex.Mounts) break;
                        if (!m.HasModel) continue;
                        plan.Mounts.Add(new ExtraShow { Slot = slot++, Key = m.Key, Prefab = m.Prefab, Variant = m.ShownVariant, Total = m.Total });
                        set.Add(m.Key);
                    }
                    if (set.Count > 0) taken[se.Section.Id] = set;
                }
            }
            if (ex.Hooks > 0 && ex.HookSections != null)
            {
                // One hook per kind over the hook sections together, most plentiful kind first across them, while hooks last.
                var all = new List<(SectionEntry se, ModelEntry m)>();
                // real-r1 step 2: with BunchesOnly, a kind hangs only when it is a bunch (onions, carrots, flax...); berries and seeds never.
                foreach (var sid in ex.HookSections) { var se = idx.Get(sid); if (se != null) foreach (var m in se.Models) if (m.HasModel && (!ex.BunchesOnly || StoreKinds.Classify(sid, m.Prefab) == StoreClass.Bunch)) all.Add((se, m)); }
                all.Sort((a, b) => b.m.Total != a.m.Total ? b.m.Total.CompareTo(a.m.Total) : string.CompareOrdinal(a.m.Key, b.m.Key));
                int slot = 0;
                foreach (var (se, m) in all)
                {
                    if (slot >= ex.Hooks) break;
                    plan.Hooks.Add(new ExtraShow { Slot = slot++, Key = m.Key, Prefab = m.Prefab, Variant = m.ShownVariant, Total = m.Total });
                    // real-r2 step 4: a bunch kind with a real bulk (BulkMin units or more) keeps its cells as well: one bunch hangs, the
                    // rest is heaped in crates (StoreKinds.HasBulk); otherwise the hook shows the whole kind, as round 1.
                    if (ex.BunchBulk && StoreKinds.HasBulk(m.Total)) continue;
                    if (!taken.TryGetValue(se.Section.Id, out var set)) taken[se.Section.Id] = set = new HashSet<string>(StringComparer.Ordinal);
                    set.Add(m.Key);
                }
            }
            if (ex.RafterSegments > 0)
            {
                var se = idx.Get(ex.WoodSection);
                if (se != null)
                {
                    var kinds = se.Models.Where(m => m.HasModel).ToList();
                    var per = RafterPlan.SegmentsFor(kinds.Select(m => m.Total).ToList(), ex.RafterSegments);
                    var set = new HashSet<string>(StringComparer.Ordinal);
                    int slot = 0;
                    for (int i = 0; i < kinds.Count; i++)
                    {
                        if (per[i] <= 0) continue;
                        for (int k = 0; k < per[i]; k++) plan.Rafters.Add(new ExtraShow { Slot = slot++, Key = kinds[i].Key, Prefab = kinds[i].Prefab, Variant = kinds[i].ShownVariant, Total = kinds[i].Total });
                        set.Add(kinds[i].Key);
                    }
                    if (set.Count > 0) taken[se.Section.Id] = set;
                }
            }
            return taken;
        }

        public static int Signature(List<ExtraShow> mounts, List<ExtraShow> rafters, List<ExtraShow> hooks = null)
        {
            unchecked
            {
                int h = 23;
                foreach (var L in new[] { mounts, rafters, hooks })
                {
                    h = h * 31 + (L?.Count ?? 0);
                    if (L != null) foreach (var e in L) { h = h * 31 + e.Slot; h = h * 31 + StableHash(e.Key); h = h * 31 + e.Variant; }
                }
                return h;
            }
        }

        // The planning groups: one per section, or (cabinets) the section's own group plus one per cabinet id. A cabinet id that is
        // not a cabinet unit type, or a throwing lookup, leaves the kind in its section's own group.
        static List<Need> Groups(DisplayIndex idx, Func<ModelEntry, string, string> cabinetOf, Dictionary<string, HashSet<string>> taken = null)
        {
            var needs = new List<Need>();
            foreach (var se in idx.Sections)
            {
                string sid = se.Section.Id;
                var own = new List<ModelEntry>();
                int ownKinds = 0, extraShown = 0;
                HashSet<string> tk = null; if (taken != null) taken.TryGetValue(sid, out tk);
                var byCab = new SortedDictionary<string, List<ModelEntry>>(StringComparer.Ordinal);
                foreach (var m in se.Models)
                {
                    // wow-r1: a kind on a gable mount or in the rafters is counted in its section's own group as shown, and takes no cell.
                    if (tk != null && tk.Contains(m.Key)) { ownKinds++; extraShown++; continue; }
                    string cab = null;
                    if (m.HasModel && cabinetOf != null)
                    {
                        try { cab = cabinetOf(m, sid); } catch { cab = null; }
                        if (cab != null && !UnitTypes.IsCabinet(cab.Split(CabinetFamilies.AltMark)[0])) cab = null;
                    }
                    if (cab == null) { ownKinds++; if (m.HasModel) own.Add(m); continue; }
                    if (!byCab.TryGetValue(cab, out var L)) byCab[cab] = L = new List<ModelEntry>();
                    L.Add(m);
                }
                if (ownKinds > 0 || byCab.Count == 0)
                    needs.Add(new Need { Sec = se, Id = sid, KindCount = ownKinds, Types = UnitTypes.TypesFor(sid), Type = UnitTypes.Preferred(sid), Kinds = own, Stacks = own.Sum(m => m.Stacks), ExtraShown = extraShown });
                foreach (var kv in byCab)
                {
                    // "first+second": both cabinet types, then the shelf (ChooseType takes the one needing fewest bays, ties to the first).
                    var ids = kv.Key.Split(CabinetFamilies.AltMark).Where(UnitTypes.IsCabinet).ToList();
                    if (ids.Count > 1 && !FamilyShelf.Small(kv.Value.Count, kv.Value.Sum(m => m.Stacks))) ids.RemoveRange(1, ids.Count - 1);   // bulk keeps its crate
                    else if (ids.Count > 1 && CabinetFamilies.AltFirst(ids[0])) { var first = ids[0]; ids.RemoveAt(0); ids.Insert(1, first); }   // small food and meads: the vessel wins a tie
                    ids.Add(UnitTypes.Shelf);
                    needs.Add(new Need { Sec = se, Id = sid + "/" + kv.Key, KindCount = kv.Value.Count, Types = ids.ToArray(), Type = UnitTypes.Get(ids[0]), Kinds = kv.Value, Stacks = kv.Value.Sum(m => m.Stacks) });
                }
            }
            return needs;
        }

        static int CellsNeeded(Need n, int density) => CellsNeeded(n.Kinds, n.Type, density);
        static int CellsNeeded(List<ModelEntry> kinds, UnitType t, int density)
        {
            int per = Math.Max(1, t.StacksPerCell * density), cells = 0;
            foreach (var m in kinds) cells += Math.Max(1, (m.Stacks + per - 1) / per);
            return cells;
        }
        static int CellsOf(Need n, List<ShelfLayout.BayInfo> infos, Func<int, int> levelsOf) => n.Bays.Sum(b => UnitTypes.CellsPerBay(n.Type, levelsOf(b)));
        static int BayCells(Need n, int bay, Func<int, int> levelsOf) => UnitTypes.CellsPerBay(n.Type, levelsOf(bay));

        // The unit type for a section at this density: of its list, the one needing the fewest bays (inside levels); ties to the
        // first (preferred). Deterministic for the same kinds and stacks.
        static void ChooseType(Need n, int density, int levels)
        {
            UnitType best = null; int bestBays = int.MaxValue;
            foreach (var id in n.Types)
            {
                var t = UnitTypes.Get(id);
                int per = Math.Max(1, UnitTypes.CellsPerBay(t, levels));
                int bays = (CellsNeeded(n.Kinds, t, density) + per - 1) / per;
                if (bays < bestBays) { best = t; bestBays = bays; }
            }
            n.Type = best ?? UnitTypes.Get(UnitTypes.Shelf);
            n.Cells = CellsNeeded(n.Kinds, n.Type, density);
        }

        // Three passes over the bays, in table order within each: (1) every section ONE bay (its own pool first, then any), so no
        // section is without a place while bays last; (2) each grows to its need within its pool; (3) any shortfall from whatever
        // is free. Pools: outside-preferring types (crib, bin) take the outside lean-to bays, the others the inside bays.
        static void Allocate(List<Need> needs, List<ShelfLayout.BayInfo> infos, Func<int, int> levelsOf, int density)
        {
            int inLevels = infos.Where(i => !i.Outside).Select(i => levelsOf(i.Bay)).DefaultIfEmpty(1).Max();
            foreach (var n in needs) { n.Bays.Clear(); ChooseType(n, density, inLevels); }
            var free = new bool[infos.Count];
            for (int b = 0; b < free.Length; b++) free[b] = true;
            foreach (var n in needs) { Take(n, infos, levelsOf, free, b => infos[b].Outside == n.Type.PreferOutside, 1); if (n.Bays.Count == 0) Take(n, infos, levelsOf, free, b => true, 1); }
            foreach (var n in needs) Take(n, infos, levelsOf, free, b => infos[b].Outside == n.Type.PreferOutside);
            foreach (var n in needs) Take(n, infos, levelsOf, free, b => true);
        }

        // Give `n` free bays of the pool, in bay order, until it has its cells (or `maxBays` bays).
        static void Take(Need n, List<ShelfLayout.BayInfo> infos, Func<int, int> levelsOf, bool[] free, Func<int, bool> inPool, int maxBays = int.MaxValue)
        {
            int have = CellsOf(n, infos, levelsOf), took = 0;
            for (int b = 0; b < infos.Count && have < n.Cells && took < maxBays; b++)
            {
                if (!free[b] || !inPool(b)) continue;
                free[b] = false; n.Bays.Add(b); have += BayCells(n, b, levelsOf); took++;
            }
        }

        // The bays still free after Allocate go to the sections by their share of the tier's slots, in steps of tierSlots /
        // ShareSteps (so a stack or two moves no bay): section i gets floor(free x steps_i / sum steps) more bays, its own pool first.
        // Bays nobody earns stay empty (no furniture). A building holding one kind earns every bay for that kind.
        static void Spread(List<Need> needs, List<ShelfLayout.BayInfo> infos, Func<int, int> levelsOf, int tierSlots)
        {
            var free = new bool[infos.Count];
            for (int b = 0; b < free.Length; b++) free[b] = true;
            foreach (var n in needs) foreach (int b in n.Bays) free[b] = false;
            int freeN = free.Count(f => f);
            if (freeN == 0) return;
            int step = Math.Max(1, Math.Max(1, tierSlots) / ShareSteps);
            // A scroll rack is FILLED, not spread: its kinds share as few racks as hold them (several kinds to one container); the
            // spare bays go to the other groups.
            var steps = needs.Select(n => n.Type.Fill ? 0 : n.Stacks / step).ToList();
            int sum = steps.Sum();
            if (sum == 0) return;
            for (int i = 0; i < needs.Count; i++)
            {
                int extra = (int)((long)freeN * steps[i] / sum);
                var n = needs[i];
                foreach (bool pool in new[] { n.Type.PreferOutside, !n.Type.PreferOutside })
                    for (int b = 0; b < infos.Count && extra > 0; b++)
                        if (free[b] && infos[b].Outside == pool) { free[b] = false; n.Bays.Add(b); extra--; }
            }
        }

        // Cells for the shown kinds: one each, then the rest by stacks (largest remainders first, ties by name). Deterministic.
        static Dictionary<string, int> ShareCells(List<ModelEntry> shown, int cells)
        {
            var per = shown.ToDictionary(m => m.Key, m => 1, StringComparer.Ordinal);
            int left = cells - shown.Count;
            long stacks = shown.Sum(m => (long)m.Stacks);
            if (left <= 0 || stacks <= 0) return per;
            var rem = new List<(string key, double frac)>();
            int given = 0;
            foreach (var m in shown)
            {
                double exact = left * (double)m.Stacks / stacks;
                int whole = (int)Math.Floor(exact);
                per[m.Key] += whole; given += whole;
                rem.Add((m.Key, exact - whole));
            }
            foreach (var r in rem.OrderByDescending(r => r.frac).ThenBy(r => r.key, StringComparer.Ordinal))
            {
                if (given >= left) break;
                per[r.key]++; given++;
            }
            return per;
        }

        // The bay and the cell within it for the section's cell number `cell`, over its bays in order (bottom level first within a bay).
        static (int bay, int inBay) Locate(Need n, List<ShelfLayout.BayInfo> infos, Func<int, int> levelsOf, int cell)
        {
            foreach (int b in n.Bays)
            {
                int c = BayCells(n, b, levelsOf);
                if (cell < c) return (b, cell);
                cell -= c;
            }
            throw new InvalidOperationException("cell past the section's bays");
        }

        // What a bay shows, as one number: its type, section, and every cell's place, kind, variant and model count.
        public static int Signature(BayUnit b)
        {
            unchecked
            {
                int h = 17;
                h = h * 31 + StableHash(b.Type ?? "");
                h = h * 31 + StableHash(b.SectionId ?? "");
                foreach (var c in b.Cells)
                {
                    h = h * 31 + c.Cell;
                    h = h * 31 + StableHash(c.Key);
                    h = h * 31 + c.Variant;
                    h = h * 31 + c.Models;
                }
                return h;
            }
        }

        public static List<int> ChangedBays(UnitPlan from, UnitPlan to)
        {
            var L = new List<int>();
            int n = Math.Max(from?.Bays.Count ?? 0, to?.Bays.Count ?? 0);
            for (int b = 0; b < n; b++)
            {
                int a = from != null && b < from.Bays.Count ? from.Bays[b].Signature : 0;
                int c = to != null && b < to.Bays.Count ? to.Bays[b].Signature : 0;
                if (a != c) L.Add(b);
            }
            return L;
        }

        static int StableHash(string s)
        {
            unchecked
            {
                int h = 5381;
                if (s != null) foreach (char c in s) h = h * 33 ^ c;
                return h;
            }
        }
    }
}
