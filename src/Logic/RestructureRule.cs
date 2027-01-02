// Section units, step 4: DEPOSITS TO GENERIC SHELVING, PERIODIC RESTRUCTURING. A change of the stored items arrives on every
// deposit, take or move (the index's revision). Re-packing the units on each one would move furniture under a player's eyes and
// cost a full plan each time, so:
// - Between repacks the plan is PATCHED (Patch): every unit stays where it is with what it shows; a kind that has no cell (newly
//   deposited), or more stacks than its cells stand for, is shown AT ONCE in the first free GENERIC shelf cell in grid order,
//   marked Patched (the pick table names it there); a kind taken away empties its cells. Nothing is repacked, no unit moves.
// - A REPACK (SectionPacker.Pack over the previous plan) runs for the first plan and then when the re-sort timer says so (ResortClock: the server's
//   "Re-sort minutes"; 0 = never), only when something waits or the plan is scattered. Only then are units added, removed or moved and the patched kinds go to their proper units.
// What a player standing inside sees when a repack lands: on that one pass the units whose place or contents moved are rebuilt
// (SectionPlan.ChangedUnits: a new dresser appears where generic shelves were, the loose pieces leave the generic shelf in the same
// frame; a unit whose signature is unchanged is not touched), as the per-bay rule redraws only changed bays today.
// Pure, no Unity; tests/R11Tests.cs.
using System;
using System.Collections.Generic;
using System.Linq;

namespace StorageStructures.Logic
{
    public static class RestructureRule
    {
        // Whether a pass has anything to do: the contents or the settings moved since the drawn plan, or a repack is owed (contents changed
        // since the last one and its interval is over). Otherwise nothing is planned, patched or allocated.
        public static bool PassNeeded(bool sameContents, bool sameSettings, bool noRepackOwed) => !(sameContents && sameSettings && noRepackOwed);

        // The patched plan: `prev` with its units and places kept, cells re-derived from `kinds`: a kind in a cell of its unit keeps
        // that cell (its model count re-read from its stacks); a kind with no cell, or with stacks past its cells' room, takes free
        // ONE free generic cell (the first in grid order, the same one on every later patch), marked Patched; a kind gone from the stock leaves its cells empty. Units never move.
        // Returns a NEW plan (prev is not written); its Fresh is false.
        public static SectionPlan Patch(SectionPlan prev, List<PackKind> kinds, int modelsPerSlot, int cap)
        {
            var plan = new SectionPlan { Grid = prev.Grid, ModelsPerSlot = prev.ModelsPerSlot, Cap = prev.Cap, Density = prev.Density, Fresh = false, Variant = prev.Variant, Middle = prev.Middle, StoreUnitsGuarded = prev.StoreUnitsGuarded, Tight = prev.Tight };
            // Copies: the stacks left over after the housed cells are counted down below, and the caller's kinds are not written.
            var byKey = (kinds ?? new List<PackKind>()).Where(k => k != null && k.Key != null).GroupBy(k => k.Key, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => { var k = g.First(); return new PackKind { Key = k.Key, Prefab = k.Prefab, SectionId = k.SectionId, Cabinet = k.Cabinet, Variant = k.Variant, Stacks = k.Stacks, Fullness = k.Fullness, HasModel = k.HasModel, Worn = k.Worn, Units = k.Units }; }, StringComparer.Ordinal);
            var housed = new Dictionary<string, List<(PlacedUnit u, SectionCell c)>>(StringComparer.Ordinal);
            var waited = new Dictionary<string, (PlacedUnit unit, int cell)>(StringComparer.Ordinal);
            // Units and their cells, as they were, kinds still present only.
            foreach (var pu in prev.Units)
            {
                var u = new PlacedUnit { SpecId = pu.SpecId, Ordinal = pu.Ordinal, Run = pu.Run, Col = pu.Col, Row = pu.Row, Wide = pu.Wide, Tall = pu.Tall, Strip = pu.Strip, Levels = pu.Levels, Pitch = pu.Pitch, SlotH = pu.SlotH, Base = pu.Base, Lift = pu.Lift, GroupId = pu.GroupId };
                foreach (var pc in pu.Cells)
                {
                    if (!byKey.ContainsKey(pc.Key)) continue;
                    // A waiting cell of an earlier patch is worked out again below (it is offered its old place first).
                    if (pc.Patched) { if (!waited.ContainsKey(pc.Key)) { waited[pc.Key] = (u, pc.Cell); u.Promised = true; } continue; }
                    var c = new SectionCell { Room = pc.Room, Cell = pc.Cell, Key = pc.Key, Prefab = pc.Prefab, SectionId = pc.SectionId, Variant = pc.Variant, Models = pc.Models, Stacks = pc.Stacks, Patched = pc.Patched };
                    u.Cells.Add(c);
                    if (!housed.TryGetValue(pc.Key, out var L)) housed[pc.Key] = L = new List<(PlacedUnit, SectionCell)>();
                    L.Add((u, c));
                }
                plan.Units.Add(u);
            }
            // Re-read the housed kinds' stacks over their cells (model counts follow the stock; the cells stay).
            int modelsLeft = plan.Cap;
            foreach (var kv in housed)
            {
                var k = byKey[kv.Key]; var cells = kv.Value; int n = cells.Count;
                var t = UnitTypes.Get(SectionCatalogue.Get(cells[0].u.SpecId).Draw);
                int modelsFull = UnitTypes.FullOf(t, plan.ModelsPerSlot);
                // A cell has room for its nominal stacks, or for all the repack gave it when that was more: what the repack placed is
                // placed; only what ARRIVED since then can be over.
                int per = Math.Max(1, t.StacksPerCell * (t.Id == UnitTypes.Shelf ? 1 : plan.Density));
                int room = cells.Sum(x => Math.Max(per, x.c.Room));
                int inUnits = Math.Min(k.Stacks, room), all = k.Stacks;
                for (int i = 0; i < n; i++)
                {
                    int stacks = inUnits / n + (i < inUnits % n ? 1 : 0);
                    int models = UnitTypes.CopiesOf(t, Math.Max(1, stacks), plan.Density, modelsFull, k.Fullness, k.Prefab, SectionPacker.UnitsIn(k.Units, stacks, all), k.Worn);
                    if (prev.Tight) models = Math.Min(models, cells[i].c.Models);   // the sort shared out the cap: a building loaded again does not show more copies than it did
                    cells[i].c.Stacks = Math.Max(1, stacks); cells[i].c.Models = Math.Max(1, models);
                    modelsLeft -= cells[i].c.Models;
                }
                k.Units = SectionPacker.UnitsIn(k.Units, all - inUnits, all); k.Stacks -= inUnits;   // what is left over goes to a generic cell below
            }
            // A worn or wielded thing is shown at its own size or not at all, and a plain shelf place holds few of them. So a new one goes straight to a free
            // place on a rack of its kind; without one a rack is set up on plain shelves that hold nothing. No unit with goods is moved or changed.
            foreach (var k in byKey.Values.Where(k => k.Worn && k.HasModel && k.Stacks > 0 && k.Cabinet != null && !waited.ContainsKey(k.Key) && !housed.ContainsKey(k.Key)).OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                if (modelsLeft <= 0) break;
                var spec = SectionCatalogue.Get(SectionCatalogue.SpecFor(k.Cabinet, 1, k.Stacks)); if (spec.Id == SectionCatalogue.Generic) continue;
                var at = plan.Units.Where(u => u.SpecId == spec.Id && u.Cells.Count < u.CellCount(spec)).OrderBy(u => u.Ordinal).FirstOrDefault() ?? SetUp(plan, spec);
                if (at == null) continue;
                int cell = Enumerable.Range(0, at.CellCount(spec)).First(c => at.Cells.All(x => x.Cell != c)); var t = UnitTypes.Get(spec.Draw);
                int models = Math.Min(modelsLeft, Math.Max(1, UnitTypes.CopiesOf(t, k.Stacks, plan.Density, UnitTypes.FullOf(t, plan.ModelsPerSlot), k.Fullness))); modelsLeft -= models;
                at.Cells.Add(new SectionCell { Cell = cell, Key = k.Key, Prefab = k.Prefab, SectionId = k.SectionId, Variant = k.Variant, Models = models, Stacks = k.Stacks, Room = k.Stacks });
                k.Stacks = 0;
            }
            // New kinds and the overflow: the first free generic cells in grid order (units in plan order are grid order).
            var free = new List<(PlacedUnit u, int cell)>();
            foreach (var u in plan.Units.Where(u => u.SpecId == SectionCatalogue.Generic || u.SpecId == SectionCatalogue.Pigeonholes))
            {
                var used = new HashSet<int>(u.Cells.Select(c => c.Cell));
                for (int c = 0; c < u.CellCount(SectionCatalogue.Get(u.SpecId)); c++) if (!used.Contains(c)) free.Add((u, c));
            }
            var spoken = new HashSet<(PlacedUnit, int)>();
            foreach (var k in byKey.Values) if (k.HasModel && k.Stacks > 0 && waited.TryGetValue(k.Key, out var w)) spoken.Add((w.unit, w.cell));
            free.RemoveAll(f => spoken.Contains(f));
            int fi = 0;
            foreach (var k in byKey.Values.Where(k => k.HasModel && k.Stacks > 0).OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                bool same = waited.TryGetValue(k.Key, out var at);   // it already waits somewhere: it stays there
                if ((!same && fi >= free.Count) || modelsLeft <= 0) { if (housed.ContainsKey(k.Key)) { plan.Crowded = true; continue; } plan.SectionNotShown.TryGetValue(k.SectionId ?? "", out int v); plan.SectionNotShown[k.SectionId ?? ""] = v + 1; continue; }
                var (u, cell) = same ? (at.unit, at.cell) : free[fi++];
                int models = Math.Min(modelsLeft, Math.Max(1, UnitTypes.CopiesOf(UnitTypes.Get(UnitTypes.Shelf), k.Stacks, 1, plan.ModelsPerSlot, k.Fullness, k.Prefab, k.Units, k.Worn)));
                modelsLeft -= models;
                u.Cells.Add(new SectionCell { Cell = cell, Key = k.Key, Prefab = k.Prefab, SectionId = k.SectionId, Variant = k.Variant, Models = models, Stacks = k.Stacks, Patched = true });
            }
            // A kind the game cannot draw is not shown either, after a sort as after this; it waits for nothing (SectionPlan.Waiting).
            foreach (var k in byKey.Values) if (!k.HasModel) { plan.NoModel++; plan.SectionNotShown.TryGetValue(k.SectionId ?? "", out int v); plan.SectionNotShown[k.SectionId ?? ""] = v + 1; }
            foreach (var u in plan.Units) { u.Cells.Sort((a, b) => a.Cell.CompareTo(b.Cell)); u.Signature = SectionPlan.Signature(u); }
            foreach (var g in prev.Groups) plan.Groups.Add(new SectionGroup { Id = g.Id, SpecId = g.SpecId, Kinds = g.Kinds, Stacks = g.Stacks, Units = g.Units, Cells = g.Cells });
            return plan;
        }

        // A new unit of `spec` on plain shelves that hold nothing (and that no waiting kind is promised): those shelves leave the plan. Null = no such place.
        static PlacedUnit SetUp(SectionPlan plan, UnitSpec spec)
        {
            var g = plan.Grid; if (g == null) return null;
            var empty = new Dictionary<(int, int, int), PlacedUnit>();
            foreach (var u in plan.Units) if (u.SpecId == SectionCatalogue.Generic && !u.Strip && u.Cells.Count == 0 && !u.Promised) empty[(u.Run, u.Col, u.Row)] = u;
            // Of the places on the first racks that have one: in a metre its own family stands in, else beside the family, else the first.
            string family = UnitFamilies.Of(spec.Id); var mine = new HashSet<(int, int)>();
            foreach (var u in plan.Units) if (!u.Strip && family != null && UnitFamilies.Of(u.SpecId) == family) for (int c = 0; c < u.Wide; c++) mine.Add((u.Run, u.Col + c));
            foreach (int pass in new[] { 0, 1, 2 })   // inside, the lean-tos, the middle when it comes last
            {
                (int run, int col, int row)? at = null; int best = -1;
                for (int run = 0; run < g.Runs.Count; run++)
                {
                    if ((g.Runs[run].Outside ? 1 : plan.Middle != MiddleUse.Any && SectionPacker.InMiddle(g, run) ? 2 : 0) != pass) continue;
                    for (int col = 0; col + spec.Wide <= g.Cols(run); col++) for (int row = 0; row + spec.Tall <= g.Rows(run) && spec.MayStandOn(g.Runs[run], row); row++)
                    {
                        bool free = true;
                        for (int c = col; c < col + spec.Wide && free; c++) for (int r = row; r < row + spec.Tall; r++) if (!empty.ContainsKey((run, c, r))) { free = false; break; }
                        if (!free) continue;
                        int near = Enumerable.Range(col, spec.Wide).All(c => mine.Contains((run, c))) ? 2 : Enumerable.Range(col - 1, spec.Wide + 2).Any(c => mine.Contains((run, c))) ? 1 : 0;
                        if (near > best) { best = near; at = (run, col, row); }
                    }
                }
                if (at == null) continue;
                var (R, C, W) = at.Value; var s = g.At(R, C, W);
                var n = new PlacedUnit { SpecId = spec.Id, GroupId = spec.Id, Ordinal = plan.Units.Where(u => u.SpecId == spec.Id).Select(u => u.Ordinal + 1).DefaultIfEmpty(0).Max(), Run = R, Col = C, Row = W, Wide = spec.Wide, Tall = spec.Tall, Levels = spec.Levels, Pitch = spec.Pitch, SlotH = spec.SlotH, Base = s.Cy - s.Sy / 2f + spec.Lift, Lift = spec.Lift };
                for (int c = C; c < C + spec.Wide; c++) for (int r = W; r < W + spec.Tall; r++) plan.Units.Remove(empty[(R, c, r)]);
                plan.Units.Add(n);
                return n;
            }
            return null;
        }

        // The dev line on a repack that changed a place: units that stand elsewhere now (each once), units that are new, units gone, and the time it took.
        public static string Counts((int moved, int added, int gone) n) => $"{n.moved} units moved, {n.added} new, {n.gone} gone";
        public static string Line((int moved, int added, int gone) n, double ms, bool fresh)
            => string.Format(System.Globalization.CultureInfo.InvariantCulture, "Shown restructure: {0}, {1:F1} ms{2}.", Counts(n), ms, fresh ? " (packed afresh: a unit found no room in its old place)" : "");
    }
}
