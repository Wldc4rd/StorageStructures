// Section units, step 3: the PACKER. From what is stored (kinds with their cabinet route, as the bay planner groups them) and the
// section grid to a SectionPlan: how many units of each spec the goods need, where each stands, and what every cell shows.
//
// The rules:
// - GROUPS: kinds are grouped by the catalogue spec their cabinet id maps to (SectionCatalogue.SpecFor over the id the existing
//   routes give: another mod's accept lists or our sections, the combined containers first); a kind with no cabinet, and every kind
//   whose cabinet has no spec, is a GENERIC kind. Kinds within a group stand in prefab-name order (the same contents in any order
//   give the same plan).
// - NEED: a group needs units for its kinds (one cell each) and its stacks (StacksPerCell x Density stacks a cell): units =
//   ceil(max(kinds, ceil(stacks / (StacksPerCell x density))) / cells per unit). Density climbs the Ladder until the units of every
//   group fit the grid together; at the top rung what still does not fit is counted (NotShown), never dropped.
// - ALLOCATE (counts, before geometry): every group ONE unit first in placement order, then rounds of one more each up to its need
//   while the grid's area lasts, so no family is left without a place while room lasts and a crowded building shares fairly.
// - PLACE: family by family (UnitFamilies, PlaceFamilies), each unit beside its own kind. Where that leaves a unit out, the older order is tried:
//   floor-only specs first (largest area first, then by id), then the tallest, then the rest by id; each unit takes the first
//   free rectangle in grid order (run, column from the door end, row from the floor) where its WHOLE rectangle is free and a floor
//   unit is on the floor row; an outside-preferring spec (crib, bin) tries the lean-to runs first. Everything left is generic shelves,
//   one per free section, and a generic board on every usable top strip.
// - STABLE: with a previous plan, every unit of it whose spec still needs that ordinal keeps its place (its rectangle is still legal:
//   the grid is the same building); surplus units are removed (highest ordinal first) and only missing ones are added in the free
//   room. So a change that adds or removes k units moves at most k non-generic units and no kept unit moves (tested bound). When a
//   missing unit finds no free rectangle, the plan is packed afresh (Fresh = true), which may move units; this is said in the dev line.
// - CELLS: a group's kinds take its units' cells in unit order (lowest ordinal first), the most plentiful kinds first when there are
//   more kinds than cells, each at least one cell, then the rest by stacks (as the bay planner shares cells); the models per cell as
//   UnitTypes.Models, never under MinModels. Generic kinds take the generic cells in grid order. The cap bounds the models drawn.
// Pure, no Unity; tests/R11Tests.cs.
using System;
using System.Collections.Generic;
using System.Linq;

namespace StorageStructures.Logic
{
    // One kind as the packer sees it: the index's model entry reduced to what placement needs.
    public sealed class PackKind
    {
        public bool Worn;   // a thing drawn at worn size or not at all (a crate with its picture where no unit holds it)
        public string Key, Prefab, SectionId, Cabinet;   // Cabinet: the id the routes gave (may carry "+alt"), null = none
        public int Variant, Stacks; public float Fullness; public long Units;   // Units: the things in those stacks (0 = not known)
        public bool HasModel = true;
    }

    // How a packing uses the racks in the middle of the room: like any other, only for what the walls and lean-tos leave over, or not at all.
    public enum MiddleUse { Any, Last, None }

    public static class SectionPacker
    {
        public static readonly int[] Ladder = { 1, 2, 3, 4, 6, 8, 12, 16 };
        public const string GenericGroup = "generic";

        sealed class Group { public string Id, SpecId; public UnitSpec Spec; public List<PackKind> Kinds = new List<PackKind>(); public int Stacks, UnitsNeeded, Allocated, Density; public List<PlacedUnit> Units = new List<PlacedUnit>(); }

        public static SectionPlan Pack(SectionGrid grid, List<PackKind> kinds, int modelsPerSlot, int cap, SectionPlan previous = null) => Pack(grid, kinds, modelsPerSlot, cap, previous, MiddleUse.Any, 1);

        // THE MIDDLE RACKS ONLY WHEN NEEDED. The walls and the lean-tos are planned first, as if there were no middle racks: when every family's units find room
        // there, at the usual density or with a place standing for up to WallDensity times as many stacks, the middle of the room stays empty floor. Only what
        // finds no room there goes to the middle racks. The units that stand are kept where that leaves the middle empty; else the walls are packed anew; else
        // the units that stand are kept and the rest goes to the middle. A building whose middle is in use is cleared only when the walls would hold one unit
        // more of every family that stands there, and CloseSpare sections beside, so a stock at the edge does not swing to and fro; and when a kept plan uses
        // clearly more of the middle than a new one would, it is packed anew.
        public const int WallDensity = 2, CloseSpare = 4, MiddleOver = 6;
        public static bool InMiddle(SectionGrid g, int run) => g.Runs[run].Name != null && g.Runs[run].Name.StartsWith("island", StringComparison.Ordinal);
        public static SectionPlan PackWallsFirst(SectionGrid grid, List<PackKind> kinds, int modelsPerSlot, int cap, SectionPlan previous = null)
        {
            if (grid == null || !Enumerable.Range(0, grid.Runs.Count).Any(r => InMiddle(grid, r))) return Pack(grid, kinds, modelsPerSlot, cap, previous);
            bool open = previous != null && previous.Middle != MiddleUse.None;
            var inMiddle = open ? new HashSet<string>(previous.Units.Where(u => u.Cells.Count > 0 && InMiddle(grid, u.Run)).Select(u => u.GroupId ?? ""), StringComparer.Ordinal) : null;
            foreach (int d in Ladder)
            {
                if (d > WallDensity) break;
                bool Holds(SectionPlan x) => !x.Short && x.Density <= WallDensity && x.NotShownKinds <= x.NoModel;
                if (inMiddle != null) { var room = Pack(grid, kinds, modelsPerSlot, cap, null, MiddleUse.None, d, inMiddle); if (!Holds(room) || room.WallFree < CloseSpare) continue; }
                var p = Pack(grid, kinds, modelsPerSlot, cap, previous, MiddleUse.None, d);
                if (Holds(p)) return p;
            }
            var q = Pack(grid, kinds, modelsPerSlot, cap, previous, MiddleUse.Last, WallDensity);
            if (open && !q.Fresh)
            {
                var anew = Pack(grid, kinds, modelsPerSlot, cap, null, MiddleUse.Last, WallDensity);
                if (q.SectionsUsed(true) > anew.SectionsUsed(true) + MiddleOver && anew.NotShownKinds <= q.NotShownKinds) q = anew;
            }
            if (q.NotShownKinds <= q.NoModel) return q;
            // So full that a kind has no place: every rack alike, when that shows more kinds.
            var all = Pack(grid, kinds, modelsPerSlot, cap, previous, MiddleUse.Any, 1);
            return all.NotShownKinds < q.NotShownKinds ? all : q;
        }

        static SectionPlan Pack(SectionGrid grid, List<PackKind> kinds, int modelsPerSlot, int cap, SectionPlan previous, MiddleUse middle, int fromDensity, HashSet<string> oneMore = null)
        {
            modelsPerSlot = Math.Max(1, Math.Min(4, modelsPerSlot));
            var plan = new SectionPlan { Grid = grid, ModelsPerSlot = modelsPerSlot, Cap = Math.Max(0, cap), Density = 1, Middle = middle };
            if (grid == null) return plan;
            var all = (kinds ?? new List<PackKind>()).Where(k => k != null && k.Key != null).ToList();   // FillCells orders the kinds; no order of the input matters
            var groups = Groups(all, previous, plan);
            var generic = groups.FirstOrDefault(g => g.Id == GenericGroup);
            var gs = SectionCatalogue.Get(SectionCatalogue.Generic);

            // Density: the first rung at which every group's units fit the grid together; at the top rung whatever does not fit is counted.
            int room = middle == MiddleUse.None ? grid.Sections.Count(s => !InMiddle(grid, s.RunIndex)) : grid.Count;
            int density = Ladder[Ladder.Length - 1];
            foreach (int d in Ladder)
            {
                if (d < fromDensity) continue;
                int need = 0; foreach (var g in groups) need += Units(g, d) * g.Spec.Area;
                if (need <= room) { density = d; break; }
            }
            plan.Density = density;
            foreach (var g in groups) { g.Density = density; g.UnitsNeeded = Units(g, density); if (oneMore != null && g.Id != GenericGroup && oneMore.Contains(g.Id)) g.UnitsNeeded++; }
            // Allocation (counts, before any geometry): every group ONE unit first (so no family is without a place while room
            // lasts), then round by round one more each up to its need, while the grid's area lasts; in the placement order.
            // With a previous plan, every group first keeps the units it had (up to its need), so a deposit never takes a placed unit
            // away from a family to make room for a new one: the new family takes what area is left, else shows on generic shelves.
            Dictionary<string, int> had = null;
            if (previous != null && previous.Grid != null && previous.Grid.Count == grid.Count)
            {
                had = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var u in previous.Units) if (!u.Strip && u.SpecId != SectionCatalogue.Generic) { had.TryGetValue(u.GroupId ?? "", out int n); had[u.GroupId ?? ""] = n + 1; }
            }
            Allocate(groups, room, had);

            // Place: keep the previous plan's units where the spec still has that ordinal, then add the missing ones.
            var shut = new bool[grid.Count]; if (middle == MiddleUse.None) for (int i = 0; i < shut.Length; i++) shut[i] = InMiddle(grid, grid.Sections[i].RunIndex);
            var taken = (bool[])shut.Clone();
            bool fresh = previous == null || previous.Grid == null || previous.Grid.Count != grid.Count;
            if (!fresh)
            {
                foreach (var g in groups)
                {
                    var keep = previous.Units.Where(u => !u.Strip && u.SpecId == g.SpecId && u.GroupId == g.Id && u.Ordinal < g.Allocated && !(middle == MiddleUse.None && InMiddle(grid, u.Run))).OrderBy(u => u.Ordinal).ToList();
                    foreach (var u in keep)
                    {
                        if (!Free(grid, taken, u.Run, u.Col, u.Row, u.Wide, u.Tall)) { fresh = true; break; }
                        g.Units.Add(Clone(u, g)); Mark(grid, taken, u.Run, u.Col, u.Row, u.Wide, u.Tall, true);
                    }
                    if (fresh) break;
                }
                if (!fresh && !PlaceAll(grid, taken, groups, middle)) fresh = true;
                // REGROUP: a plan kept unit by unit slowly scatters (each new unit takes what is free). When its families stand in clearly more
                // separate groups than a plan packed afresh would, this repack packs afresh: that moves units, once, on a repack that was due anyway.
                if (!fresh)
                {
                    int kept = Groups_(groups, grid), families = groups.Where(g => g.Units.Count > 0).Select(g => UnitFamilies.Of(g.SpecId)).Where(f => f != null).Distinct().Count();
                    if (kept > families + RegroupOver)
                    {
                        var was = groups.Select(g => g.Units.ToList()).ToList();
                        var t2 = (bool[])shut.Clone(); foreach (var g in groups) g.Units.Clear();
                        bool everyUnit = PlaceAll(grid, t2, groups, middle);
                        if (everyUnit && Groups_(groups, grid) + RegroupOver < kept) { taken = t2; fresh = true; plan.Fresh = true; }
                        else for (int i = 0; i < groups.Count; i++) { groups[i].Units.Clear(); groups[i].Units.AddRange(was[i]); }
                    }
                }
            }
            if (fresh && !plan.Fresh)
            {
                Array.Copy(shut, taken, taken.Length);
                foreach (var g in groups) g.Units.Clear();
                PlaceAll(grid, taken, groups, middle);   // a unit that finds no room even now is not drawn: its group's kinds past its cells are counted
            }
            plan.Fresh = fresh; plan.Short = groups.Any(g => g.Units.Count < g.UnitsNeeded); plan.NoModel = all.Count(k => !k.HasModel);
            for (int i = 0; i < grid.Count; i++) if (!taken[i] && !InMiddle(grid, grid.Sections[i].RunIndex)) plan.WallFree++;
            foreach (var g in groups) foreach (var u in g.Units) plan.Units.Add(u);

            // Generic shelves on every section still free (beyond the generic group's own units), and a board on every usable top strip.
            if (generic == null) { generic = new Group { Id = GenericGroup, SpecId = SectionCatalogue.Generic, Spec = gs }; groups.Add(generic); }
            for (int i = 0; i < grid.Count; i++)
            {
                if (taken[i] || (middle != MiddleUse.Any && InMiddle(grid, grid.Sections[i].RunIndex))) continue;
                var s = grid.Sections[i];
                var u = NewUnit(gs, generic.Units.Count, s.RunIndex, s.Col, s.Row, grid, GenericGroup);
                generic.Units.Add(u); plan.Units.Add(u); taken[i] = true;
            }
            foreach (var st in grid.Strips)
                if (st.Usable && (middle == MiddleUse.Any || !InMiddle(grid, st.RunIndex)))
                    for (int c = 0; c < grid.Cols(st.RunIndex); c++)
                    {
                        var u = NewUnit(gs, generic.Units.Count, st.RunIndex, c, grid.Rows(st.RunIndex), grid, GenericGroup);
                        u.Strip = true; u.Tall = 0; u.Levels = 1; u.Pitch = st.H; u.SlotH = Math.Max(0.1f, st.H - ShelfLayout.BoardT); u.Base = st.Y0; u.Lift = 0f;
                        generic.Units.Add(u); plan.Units.Add(u);
                    }

            // The middle's free sections stay in the plan as empty plain shelves, after all others: nothing is drawn there, but what comes in while the walls are
            // full is shown there at once until the next sort (RestructureRule.Patch takes them last).
            if (middle != MiddleUse.Any)
                for (int i = 0, o = generic.Units.Count; i < grid.Count; i++)
                    if (InMiddle(grid, grid.Sections[i].RunIndex) && (!taken[i] || shut[i])) { var s = grid.Sections[i]; plan.Units.Add(NewUnit(gs, o++, s.RunIndex, s.Col, s.Row, grid, GenericGroup)); }

            // Cells, group by group; the generic group last, over every generic shelf and strip board, taking also the OVERFLOW: the
            // kinds a group's units could not house (more kinds than cells), which show on a generic shelf rather than being counted.
            int modelsLeft = plan.Cap;
            var overflow = new List<PackKind>();
            foreach (var g in groups.OrderBy(g => g.Id == GenericGroup ? 1 : 0).ThenBy(g => g.Id, StringComparer.Ordinal))
            {
                var sg = new SectionGroup { Id = g.Id, SpecId = g.SpecId, Kinds = g.Kinds.Count, Stacks = g.Stacks, Units = g.Units.Count };
                var cells = new List<(PlacedUnit u, int cell)>();
                foreach (var u in g.Units.OrderBy(u => u.Ordinal)) for (int c = 0; c < u.CellCount(g.Spec); c++) cells.Add((u, c));
                sg.Cells = cells.Count;
                var kindsHere = g.Id == GenericGroup ? g.Kinds.Concat(overflow).OrderBy(k => k.Key, StringComparer.Ordinal).ToList() : g.Kinds;
                if (g.Id == GenericGroup) { sg.Kinds = kindsHere.Count; sg.Stacks = kindsHere.Sum(k => k.Stacks); }
                var left = FillCells(kindsHere, g.Spec, cells, density, modelsPerSlot, ref modelsLeft, sg, plan, g.Id != GenericGroup);
                if (g.Id != GenericGroup) { overflow.AddRange(left); sg.Overflow = left.Count; sg.Kinds -= left.Count; sg.NotShown = 0; }
                plan.Groups.Add(sg);
            }
            foreach (var u in plan.Units) u.Signature = SectionPlan.Signature(u);
            return plan;
        }

        // The unit counts each group may place, pure arithmetic over counts. Every group one unit first (placement order) while the
        // area lasts; then rounds of one more each up to its need. A SPARSE spec (fewer cells a section than the generic shelf: the
        // weapon stand, the ore bin) is granted a further unit only while the area left after it still holds, as generic shelving,
        // every kind not yet housed by any group's units: a display unit that shows one kind a section never costs another kind its
        // place. Kinds a group cannot house in its units take generic cells (FillCells' overflow), as a deposit does.
        static void Allocate(List<Group> groups, int area) => Allocate(groups, area, null);
        // `had` (a previous plan's unit count per group, or null): each group is first granted min(had, need) units while the area lasts,
        // before any group's first unit; then the usual passes. Null = exactly the rule above.
        static void Allocate(List<Group> groups, int area, Dictionary<string, int> had)
        {
            var order = Order(groups);
            foreach (var g in order) g.Allocated = 0;
            int left = area;
            if (had != null)
                foreach (var g in order)
                {
                    if (!had.TryGetValue(g.Id, out int n)) continue;
                    int keep = Math.Min(n, g.UnitsNeeded);
                    while (g.Allocated < keep && g.Spec.Area <= left) { g.Allocated++; left -= g.Spec.Area; }
                }
            float genericDensity = GenericCellsPerSection;
            int Unhoused() { int n = 0; foreach (var g in order) n += Math.Max(0, g.Kinds.Count(k => k.HasModel) - g.Allocated * g.Spec.Cells); return n; }
            foreach (var g in order) if (g.UnitsNeeded > 0 && g.Allocated == 0 && g.Spec.Area <= left) { g.Allocated = 1; left -= g.Spec.Area; }
            bool any = true;
            while (any)
            {
                any = false;
                foreach (var g in order)
                {
                    if (g.Allocated >= g.UnitsNeeded || g.Spec.Area > left) continue;
                    bool sparse = g.Spec.Cells / (float)g.Spec.Area < genericDensity - 1e-4f;
                    if (sparse)
                    {
                        int housedByIt = Math.Min(g.Spec.Cells, Math.Max(0, g.Kinds.Count(k => k.HasModel) - g.Allocated * g.Spec.Cells));
                        int needGeneric = (int)Math.Ceiling((Unhoused() - housedByIt) / genericDensity);
                        if (left - g.Spec.Area < needGeneric) continue;
                    }
                    g.Allocated++; left -= g.Spec.Area; any = true;
                }
            }
        }
        public static float GenericCellsPerSection => SectionCatalogue.Get(SectionCatalogue.Generic).Cells;

        // The placement order: floor-only specs first (largest area first), then the tallest, then by id.
        static List<Group> Order(List<Group> groups)
            => groups.OrderByDescending(g => g.Spec.FloorOnly).ThenByDescending(g => g.Spec.FloorOnly ? g.Spec.Area : 0).ThenByDescending(g => g.Spec.Tall).ThenByDescending(g => g.Spec.Area).ThenBy(g => g.Id, StringComparer.Ordinal).ToList();

        // The groups: by spec id; kinds without a model are counted in their group but never take a cell.
        static List<Group> Groups(List<PackKind> kinds) => Groups(kinds, null, null);
        // HYSTERESIS for a cabinet id with a second choice: with a previous plan, the spec it took then is kept unless the other choice
        // would need fewer than half the units (AltKeep), so one deposit that tips a family over the small-family line does not swap its
        // food boards for larder shelves (every one of its units moved). The choice is recorded in `into`.
        public const int AltKeep = 2;
        static List<Group> Groups(List<PackKind> kinds, SectionPlan previous, SectionPlan into)
        {
            var by = new SortedDictionary<string, Group>(StringComparer.Ordinal);
            foreach (var k in kinds)
            {
                // The spec needs the group's size to resolve a second choice, so group by the cabinet id first, then map.
                string cab = k.Cabinet ?? "";
                if (!by.TryGetValue(cab, out var g)) by[cab] = g = new Group { Id = cab };
                g.Kinds.Add(k); g.Stacks += k.Stacks;
            }
            var merged = new SortedDictionary<string, Group>(StringComparer.Ordinal);
            foreach (var g in by.Values)
            {
                string spec = SectionCatalogue.SpecFor(g.Id, g.Kinds.Count, g.Stacks);
                if (g.Id.IndexOf(CabinetFamilies.AltMark) >= 0)
                {
                    if (previous != null && previous.AltChoice.TryGetValue(g.Id, out var was) && was != spec)
                    {
                        int k = g.Kinds.Count(x => x.HasModel), st = g.Kinds.Where(x => x.HasModel).Sum(x => x.Stacks);
                        int keepN = Units(SectionCatalogue.Get(was), k, st, 1), newN = Units(SectionCatalogue.Get(spec), k, st, 1);
                        if (newN * AltKeep > keepN) spec = was;
                    }
                    if (into != null) into.AltChoice[g.Id] = spec;
                }
                string id = spec == SectionCatalogue.Generic ? GenericGroup : spec;
                if (!merged.TryGetValue(id, out var m)) merged[id] = m = new Group { Id = id, SpecId = spec, Spec = SectionCatalogue.Get(spec) };
                m.Kinds.AddRange(g.Kinds); m.Stacks += g.Stacks;
            }
            // No sort here: FillCells orders the kinds itself (most plentiful first for the choice, by name for the places).
            return merged.Values.ToList();
        }

        // Units a group needs at a density: cells for its kinds (one each) and for its stacks, over the spec's cells per unit.
        public static int Units(UnitSpec spec, int kindsWithModel, int stacks, int density)
        {
            if (kindsWithModel <= 0) return 0;
            int per = Math.Max(1, spec.StacksPerCell * density);
            int cells = Math.Max(kindsWithModel, (stacks + per - 1) / per);
            return (cells + spec.Cells - 1) / spec.Cells;
        }
        static int Units(Group g, int density) => Units(g.Spec, g.Kinds.Count(k => k.HasModel), g.Kinds.Where(k => k.HasModel).Sum(k => k.Stacks), density);

        // How many more separate groups than a fresh pack a kept plan may have before a repack brings the families together again.
        public const int RegroupOver = 6;
        static int Groups_(List<Group> groups, SectionGrid grid) { var p = new SectionPlan { Grid = grid }; foreach (var g in groups) p.Units.AddRange(g.Units); return UnitFamilies.Total(p); }

        // Family by family (PlaceFamilies); when that leaves a unit without a place, the spec-by-spec order below is tried too and the one that
        // places more is used, so grouping never costs a unit its place. False when a unit found no room.
        static bool PlaceAll(SectionGrid grid, bool[] taken, List<Group> groups, MiddleUse middle)
        {
            var t0 = (bool[])taken.Clone(); var had = groups.Select(g => g.Units.ToList()).ToList();
            if (PlaceFamilies(grid, taken, groups, middle)) return true;
            int placed = groups.Sum(g => g.Units.Count); var t1 = (bool[])taken.Clone(); var one = groups.Select(g => g.Units.ToList()).ToList();
            void Put(List<List<PlacedUnit>> u, bool[] t) { Array.Copy(t, taken, t.Length); for (int i = 0; i < groups.Count; i++) { groups[i].Units.Clear(); groups[i].Units.AddRange(u[i]); } }
            Put(had, t0);
            if (PlaceMissing(grid, taken, groups, middle)) return true;
            if (groups.Sum(g => g.Units.Count) <= placed) Put(one, t1);
            return false;
        }

        // GROUPED BY FAMILY: the largest family first; within it the floor units, then the largest. A unit goes where it touches most of its own family's
        // units (then most of what is taken or the rack's edge, so no holes are left); the family's first unit goes to the start of the smallest free
        // stretch of rack that holds the whole family, or of the largest there is. Cribs and bins keep to the lean-tos while there is room.
        static bool PlaceFamilies(SectionGrid grid, bool[] taken, List<Group> groups, MiddleUse middle)
        {
            bool all = true;
            var own = new string[grid.Count];
            void Own(PlacedUnit u, string f) { for (int c = u.Col; c < u.Col + u.Wide; c++) for (int r = u.Row; r < u.Row + u.Tall; r++) own[grid.At(u.Run, c, r).Index] = f; }
            foreach (var g in groups) foreach (var u in g.Units) Own(u, UnitFamilies.Of(g.SpecId));
            var fams = groups.Where(g => g.Allocated > 0 || g.Units.Count > 0).GroupBy(g => UnitFamilies.Of(g.SpecId) ?? "", StringComparer.Ordinal)
                .Select(f => (id: f.Key, groups: f.ToList(), area: f.Sum(g => g.Allocated * g.Spec.Area))).OrderBy(f => f.id == "" ? 1 : 0).ThenByDescending(f => f.area).ThenBy(f => f.id, StringComparer.Ordinal).ToList();
            foreach (var f in fams)
            {
                var todo = new List<(Group g, int o)>();
                foreach (var g in f.groups) for (int o = 0; o < g.Allocated; o++) if (!g.Units.Any(u => u.Ordinal == o)) todo.Add((g, o));
                int left = todo.Sum(t => t.g.Spec.Area);
                foreach (var (g, o) in todo.OrderByDescending(t => t.g.Spec.FloorOnly).ThenByDescending(t => t.g.Spec.Outside).ThenByDescending(t => t.g.Spec.Area).ThenByDescending(t => t.g.Spec.Tall).ThenBy(t => t.g.Id, StringComparer.Ordinal).ThenBy(t => t.o))
                {
                    var at = Best(grid, taken, own, f.id, g.Spec, left, middle);
                    left -= g.Spec.Area;
                    if (at == null) { all = false; continue; }
                    var u = NewUnit(g.Spec, o, at.Value.run, at.Value.col, at.Value.row, grid, g.Id);
                    g.Units.Add(u); Mark(grid, taken, u.Run, u.Col, u.Row, u.Wide, u.Tall, true); Own(u, f.id);
                }
            }
            return all;
        }

        // The racks to look on, in turn: 0 inside, 1 the lean-tos, 2 the middle when it comes last.
        static int[] Passes(UnitSpec spec, MiddleUse middle) => middle == MiddleUse.Last ? spec.Outside ? new[] { 1, 0, 2 } : new[] { 0, 1, 2 } : spec.Outside ? new[] { 1, 0 } : new[] { 0, 1 };
        static int PassOf(SectionGrid grid, int run, MiddleUse middle) => grid.Runs[run].Outside ? 1 : middle == MiddleUse.Last && InMiddle(grid, run) ? 2 : 0;

        static (int run, int col, int row)? Best(SectionGrid grid, bool[] taken, string[] own, string family, UnitSpec spec, int need, MiddleUse middle)
        {
            foreach (int pass in Passes(spec, middle))
            {
                (int run, int col, int row)? best = null; long bestScore = long.MinValue; int[] room = null;
                for (int run = 0; run < grid.Runs.Count; run++)
                {
                    if (PassOf(grid, run, middle) != pass) continue;
                    for (int col = 0; col + spec.Wide <= grid.Cols(run); col++)
                        for (int row = 0; row < grid.Rows(run) && spec.MayStandOn(grid.Runs[run], row); row++)
                        {
                            if (!Free(grid, taken, run, col, row, spec.Wide, spec.Tall)) continue;
                            int mine = 0, snug = 0;
                            void Look(int c, int r) { if (!grid.Has(run, c, r)) { snug++; return; } int i = grid.At(run, c, r).Index; if (!taken[i]) return; snug++; if (family != "" && own[i] == family) mine++; }
                            for (int c = col; c < col + spec.Wide; c++) { Look(c, row - 1); Look(c, row + spec.Tall); }
                            for (int r = row; r < row + spec.Tall; r++) { Look(col - 1, r); Look(col + spec.Wide, r); }
                            long score;
                            if (mine > 0) score = 1000000000L + mine * 100000L + snug * 1000L;
                            else
                            {
                                room = room ?? Room(grid, taken);
                                int free = room[grid.At(run, col, row).Index];
                                score = (free >= need ? 500000L - free * 100L : free * 100L) + snug;
                            }
                            score = score * 1000L - (col * 10 + row);
                            if (score > bestScore) { bestScore = score; best = (run, col, row); }
                        }
                }
                if (best != null) return best;
            }
            return null;
        }
        // For every free section, how many free sections its stretch of rack has (touching by an edge on the same face).
        static int[] Room(SectionGrid grid, bool[] taken)
        {
            var n = new int[grid.Count]; var seen = new bool[grid.Count];
            for (int s = 0; s < grid.Count; s++)
            {
                if (taken[s] || seen[s]) continue;
                var part = new List<int> { s }; seen[s] = true;
                for (int k = 0; k < part.Count; k++)
                {
                    var q = grid.Sections[part[k]];
                    foreach (var (c, r) in new[] { (q.Col + 1, q.Row), (q.Col - 1, q.Row), (q.Col, q.Row + 1), (q.Col, q.Row - 1) })
                        if (grid.Has(q.RunIndex, c, r)) { int i = grid.At(q.RunIndex, c, r).Index; if (!taken[i] && !seen[i]) { seen[i] = true; part.Add(i); } }
                }
                foreach (int i in part) n[i] = part.Count;
            }
            return n;
        }

        // Place the units each group still lacks (ordinals from its count up to its need): floor-only specs first, largest area
        // first, then the tallest, then by id; outside-preferring specs try the lean-to runs first. False when one found no room.
        static bool PlaceMissing(SectionGrid grid, bool[] taken, List<Group> groups, MiddleUse middle)
        {
            bool all = true;
            foreach (var g in Order(groups))
                for (int o = 0; o < g.Allocated; o++)
                {
                    if (g.Units.Any(u => u.Ordinal == o)) continue;
                    var at = FirstFree(grid, taken, g.Spec, middle);
                    if (at == null) { all = false; continue; }
                    var (run, col, row) = at.Value;
                    g.Units.Add(NewUnit(g.Spec, o, run, col, row, grid, g.Id));
                    Mark(grid, taken, run, col, row, g.Spec.Wide, g.Spec.Tall, true);
                }
            return all;
        }

        static (int run, int col, int row)? FirstFree(SectionGrid grid, bool[] taken, UnitSpec spec, MiddleUse middle)
        {
            foreach (int pass in Passes(spec, middle))
                for (int run = 0; run < grid.Runs.Count; run++)
                {
                    if (PassOf(grid, run, middle) != pass) continue;
                    for (int col = 0; col < grid.Cols(run); col++)
                        for (int row = 0; row < grid.Rows(run) && spec.MayStandOn(grid.Runs[run], row); row++)
                            if (grid.Fits(run, col, row, spec.Wide, spec.Tall) && Free(grid, taken, run, col, row, spec.Wide, spec.Tall)) return (run, col, row);
                }
            return null;
        }

        static bool Free(SectionGrid grid, bool[] taken, int run, int col, int row, int wide, int tall)
        {
            if (!grid.Fits(run, col, row, wide, tall)) return false;
            for (int c = col; c < col + wide; c++) for (int r = row; r < row + tall; r++) if (taken[grid.At(run, c, r).Index]) return false;
            return true;
        }
        static void Mark(SectionGrid grid, bool[] taken, int run, int col, int row, int wide, int tall, bool v)
        { for (int c = col; c < col + wide; c++) for (int r = row; r < row + tall; r++) taken[grid.At(run, c, r).Index] = v; }

        static PlacedUnit NewUnit(UnitSpec spec, int ordinal, int run, int col, int row, SectionGrid grid, string group)
        {
            var s = grid.At(run, col, Math.Min(row, grid.Rows(run) - 1));
            float bottom = row >= grid.Rows(run) ? grid.Strips[run].Y0 : s.Cy - s.Sy / 2f;
            return new PlacedUnit { SpecId = spec.Id, Ordinal = ordinal, Run = run, Col = col, Row = row, Wide = spec.Wide, Tall = spec.Tall, Levels = spec.Levels, Pitch = spec.Pitch, SlotH = spec.SlotH, Base = bottom + spec.Lift, Lift = spec.Lift, GroupId = group };
        }
        static PlacedUnit Clone(PlacedUnit u, Group g)
            => new PlacedUnit { SpecId = u.SpecId, Ordinal = u.Ordinal, Run = u.Run, Col = u.Col, Row = u.Row, Wide = u.Wide, Tall = u.Tall, Levels = u.Levels, Pitch = u.Pitch, SlotH = u.SlotH, Base = u.Base, Lift = u.Lift, GroupId = g.Id };

        // Kinds over cells: the most plentiful first when kinds outnumber cells (each at least one cell), the rest of the cells by
        // stacks (largest remainders first, ties by name); the kinds in name order over the cells in unit order. A kind that gets no
        // cell, or no model under the cap, is counted NotShown in its group and its display section.
        static List<PackKind> FillCells(List<PackKind> kinds, UnitSpec spec, List<(PlacedUnit u, int cell)> cells, int density, int modelsPerSlot, ref int modelsLeft, SectionGroup sg, SectionPlan plan, bool overflowToGeneric)
        {
            var t = UnitTypes.Get(spec.Draw);
            var withModel = kinds.Where(k => k.HasModel).ToList();
            int showN = Math.Min(withModel.Count, cells.Count);
            var shown = withModel.OrderByDescending(k => k.Stacks).ThenBy(k => k.Key, StringComparer.Ordinal).Take(showN).ToList();
            var per = Share(shown, cells.Count);
            var ordered = shown.OrderBy(k => k.Key, StringComparer.Ordinal).ToList();
            int modelsFull = UnitTypes.FullOf(t, modelsPerSlot);
            int ci = 0; var placed = new HashSet<string>(StringComparer.Ordinal);
            foreach (var k in ordered)
            {
                int n = per[k.Key];
                for (int c = 0; c < n && ci < cells.Count; c++, ci++)
                {
                    int stacks = k.Stacks / n + (c < k.Stacks % n ? 1 : 0);
                    if (stacks <= 0) continue;
                    int models = UnitTypes.CopiesOf(t, stacks, density, modelsFull, k.Fullness, k.Prefab, UnitsIn(k.Units, stacks, k.Stacks), k.Worn);
                    if (models > modelsLeft) models = modelsLeft;
                    if (models <= 0) break;
                    modelsLeft -= models;
                    var (u, cell) = cells[ci];
                    u.Cells.Add(new SectionCell { Cell = cell, Key = k.Key, Prefab = k.Prefab, SectionId = k.SectionId, Variant = k.Variant, Models = models, Stacks = stacks, Room = stacks });
                    sg.Models += models; placed.Add(k.Key);
                }
            }
            sg.Shown = placed.Count;
            var unplaced = kinds.Where(k => !placed.Contains(k.Key)).ToList();
            // A kind with a model that found no cell here goes to the generic shelves (returned); one without a model is counted here.
            var toGeneric = overflowToGeneric ? unplaced.Where(k => k.HasModel).ToList() : new List<PackKind>();
            foreach (var k in unplaced) if (!toGeneric.Contains(k)) { sg.NotShown++; plan.SectionNotShown.TryGetValue(k.SectionId ?? "", out int v); plan.SectionNotShown[k.SectionId ?? ""] = v + 1; }
            return toGeneric;
        }

        // The units of `part` of a kind's `all` stacks (rounded up: a place that shows something never stands for nothing).
        public static long UnitsIn(long units, int part, int all) => units <= 0 || all <= 0 ? 0 : (units * Math.Min(part, all) + all - 1) / all;

        public static Dictionary<string, int> Share(List<PackKind> shown, int cells)
        {
            var per = shown.ToDictionary(k => k.Key, k => 1, StringComparer.Ordinal);
            int left = cells - shown.Count;
            long stacks = shown.Sum(k => (long)k.Stacks);
            if (left <= 0 || stacks <= 0) return per;
            var rem = new List<(string key, double frac)>(); int given = 0;
            foreach (var k in shown) { double exact = left * (double)k.Stacks / stacks; int whole = (int)Math.Floor(exact); per[k.Key] += whole; given += whole; rem.Add((k.Key, exact - whole)); }
            foreach (var r in rem.OrderByDescending(r => r.frac).ThenBy(r => r.key, StringComparer.Ordinal)) { if (given >= left) break; per[r.key]++; given++; }
            return per;
        }
    }
}
