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
// - PLACE: floor-only specs first (largest area first, then by id), then the tallest, then the rest by id; each unit takes the first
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
        public string Key, Prefab, SectionId, Cabinet;   // Cabinet: the id the routes gave (may carry "+alt"), null = none
        public int Variant, Stacks; public float Fullness;
        public bool HasModel = true;
    }

    public static class SectionPacker
    {
        public static readonly int[] Ladder = { 1, 2, 3, 4, 6, 8, 12, 16 };
        public const string GenericGroup = "generic";

        sealed class Group { public string Id, SpecId; public UnitSpec Spec; public List<PackKind> Kinds = new List<PackKind>(); public int Stacks, UnitsNeeded, Allocated, Density; public List<PlacedUnit> Units = new List<PlacedUnit>(); }

        public static SectionPlan Pack(SectionGrid grid, List<PackKind> kinds, int modelsPerSlot, int cap, SectionPlan previous = null)
        {
            modelsPerSlot = Math.Max(1, Math.Min(4, modelsPerSlot));
            var plan = new SectionPlan { Grid = grid, ModelsPerSlot = modelsPerSlot, Cap = Math.Max(0, cap), Density = 1 };
            if (grid == null) return plan;
            var all = (kinds ?? new List<PackKind>()).Where(k => k != null && k.Key != null).ToList();   // FillCells orders the kinds; no order of the input matters
            var groups = Groups(all, previous, plan);
            var generic = groups.FirstOrDefault(g => g.Id == GenericGroup);
            var gs = SectionCatalogue.Get(SectionCatalogue.Generic);

            // Density: the first rung at which every group's units fit the grid together; at the top rung whatever does not fit is counted.
            int density = Ladder[Ladder.Length - 1];
            foreach (int d in Ladder)
            {
                int need = 0; foreach (var g in groups) need += Units(g, d) * g.Spec.Area;
                if (need <= grid.Count) { density = d; break; }
            }
            plan.Density = density;
            foreach (var g in groups) { g.Density = density; g.UnitsNeeded = Units(g, density); }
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
            Allocate(groups, grid.Count, had);

            // Place: keep the previous plan's units where the spec still has that ordinal, then add the missing ones.
            var taken = new bool[grid.Count];
            bool fresh = previous == null || previous.Grid == null || previous.Grid.Count != grid.Count;
            if (!fresh)
            {
                foreach (var g in groups)
                {
                    var keep = previous.Units.Where(u => !u.Strip && u.SpecId == g.SpecId && u.GroupId == g.Id && u.Ordinal < g.Allocated).OrderBy(u => u.Ordinal).ToList();
                    foreach (var u in keep)
                    {
                        if (!Free(grid, taken, u.Run, u.Col, u.Row, u.Wide, u.Tall)) { fresh = true; break; }
                        g.Units.Add(Clone(u, g)); Mark(grid, taken, u.Run, u.Col, u.Row, u.Wide, u.Tall, true);
                    }
                    if (fresh) break;
                }
                if (!fresh && !PlaceMissing(grid, taken, groups)) fresh = true;
            }
            if (fresh)
            {
                Array.Clear(taken, 0, taken.Length);
                foreach (var g in groups) g.Units.Clear();
                PlaceMissing(grid, taken, groups);   // a unit that finds no room even now is not drawn: its group's kinds past its cells are counted
            }
            plan.Fresh = fresh;
            foreach (var g in groups) foreach (var u in g.Units) plan.Units.Add(u);

            // Generic shelves on every section still free (beyond the generic group's own units), and a board on every usable top strip.
            if (generic == null) { generic = new Group { Id = GenericGroup, SpecId = SectionCatalogue.Generic, Spec = gs }; groups.Add(generic); }
            for (int i = 0; i < grid.Count; i++)
            {
                if (taken[i]) continue;
                var s = grid.Sections[i];
                var u = NewUnit(gs, generic.Units.Count, s.RunIndex, s.Col, s.Row, grid, GenericGroup);
                generic.Units.Add(u); plan.Units.Add(u); taken[i] = true;
            }
            foreach (var st in grid.Strips)
                if (st.Usable)
                    for (int c = 0; c < grid.Cols(st.RunIndex); c++)
                    {
                        var u = NewUnit(gs, generic.Units.Count, st.RunIndex, c, grid.Rows(st.RunIndex), grid, GenericGroup);
                        u.Strip = true; u.Tall = 0; u.Levels = 1; u.Pitch = st.H; u.SlotH = Math.Max(0.1f, st.H - ShelfLayout.BoardT); u.Base = st.Y0; u.Lift = 0f;
                        generic.Units.Add(u); plan.Units.Add(u);
                    }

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

        // Place the units each group still lacks (ordinals from its count up to its need): floor-only specs first, largest area
        // first, then the tallest, then by id; outside-preferring specs try the lean-to runs first. False when one found no room.
        static bool PlaceMissing(SectionGrid grid, bool[] taken, List<Group> groups)
        {
            bool all = true;
            foreach (var g in Order(groups))
                for (int o = 0; o < g.Allocated; o++)
                {
                    if (g.Units.Any(u => u.Ordinal == o)) continue;
                    var at = FirstFree(grid, taken, g.Spec);
                    if (at == null) { all = false; continue; }
                    var (run, col, row) = at.Value;
                    g.Units.Add(NewUnit(g.Spec, o, run, col, row, grid, g.Id));
                    Mark(grid, taken, run, col, row, g.Spec.Wide, g.Spec.Tall, true);
                }
            return all;
        }

        static (int run, int col, int row)? FirstFree(SectionGrid grid, bool[] taken, UnitSpec spec)
        {
            foreach (bool outside in spec.Outside ? new[] { true, false } : new[] { false, true })
                for (int run = 0; run < grid.Runs.Count; run++)
                {
                    if (grid.Runs[run].Outside != outside) continue;
                    for (int col = 0; col < grid.Cols(run); col++)
                        for (int row = 0; row < (spec.FloorOnly ? Math.Min(1, grid.Rows(run)) : grid.Rows(run)); row++)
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
            int modelsFull = t.Id == UnitTypes.Shelf ? modelsPerSlot : Math.Min(8, t.ModelsFull * modelsPerSlot);
            int ci = 0; var placed = new HashSet<string>(StringComparer.Ordinal);
            foreach (var k in ordered)
            {
                int n = per[k.Key];
                for (int c = 0; c < n && ci < cells.Count; c++, ci++)
                {
                    int stacks = k.Stacks / n + (c < k.Stacks % n ? 1 : 0);
                    if (stacks <= 0) continue;
                    int models = UnitTypes.Models(stacks, t.StacksPerCell, density, modelsFull, k.Fullness);
                    if (t.MinModels > 0) models = Math.Min(modelsFull, Math.Max(models, t.MinModels));
                    if (models > modelsLeft) models = modelsLeft;
                    if (models <= 0) break;
                    modelsLeft -= models;
                    var (u, cell) = cells[ci];
                    u.Cells.Add(new SectionCell { Cell = cell, Key = k.Key, Prefab = k.Prefab, SectionId = k.SectionId, Variant = k.Variant, Models = models, Stacks = stacks });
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
