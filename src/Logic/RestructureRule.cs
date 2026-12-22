// Section units, step 4: DEPOSITS TO GENERIC SHELVING, PERIODIC RESTRUCTURING. A change of the stored items arrives on every
// deposit, take or move (the index's revision). Re-packing the units on each one would move furniture under a player's eyes and
// cost a full plan each time, so:
// - Between repacks the plan is PATCHED (Patch): every unit stays where it is with what it shows; a kind that has no cell (newly
//   deposited), or more stacks than its cells stand for, is shown AT ONCE in the first free GENERIC shelf cell in grid order,
//   marked Patched (the pick table names it there); a kind taken away empties its cells. Nothing is repacked, no unit moves.
// - A REPACK (SectionPacker.Pack over the previous plan) runs when one is due: at most every `seconds` (the [Display] Restructure
//   seconds setting; 0 = on every change, as the bay planner behaves today), measured from the last repack, and only when something
//   changed since it. Only then are units added, removed or moved and the patched kinds go to their proper units.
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
        public const int DefaultSeconds = 60;

        // Whether a repack runs now. `lastRepack` = the time of the last repack (float.NegativeInfinity = never); `changed` = the
        // contents moved since it. Seconds 0 = every change repacks; never without a change; the first plan always packs.
        public static bool Due(float now, float lastRepack, int seconds, bool changed, bool hasPlan)
        {
            if (!hasPlan) return true;
            if (!changed) return false;
            if (seconds <= 0) return true;
            return now - lastRepack >= seconds;
        }

        // The patched plan: `prev` with its units and places kept, cells re-derived from `kinds`: a kind in a cell of its unit keeps
        // that cell (its model count re-read from its stacks); a kind with no cell, or with stacks past its cells' room, takes free
        // generic cells (first free in grid order), marked Patched; a kind gone from the stock leaves its cells empty. Units never move.
        // Returns a NEW plan (prev is not written); its Fresh is false.
        public static SectionPlan Patch(SectionPlan prev, List<PackKind> kinds, int modelsPerSlot, int cap)
        {
            var plan = new SectionPlan { Grid = prev.Grid, ModelsPerSlot = prev.ModelsPerSlot, Cap = prev.Cap, Density = prev.Density, Fresh = false };
            // Copies: the stacks left over after the housed cells are counted down below, and the caller's kinds are not written.
            var byKey = (kinds ?? new List<PackKind>()).Where(k => k != null && k.Key != null).GroupBy(k => k.Key, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => { var k = g.First(); return new PackKind { Key = k.Key, Prefab = k.Prefab, SectionId = k.SectionId, Cabinet = k.Cabinet, Variant = k.Variant, Stacks = k.Stacks, Fullness = k.Fullness, HasModel = k.HasModel }; }, StringComparer.Ordinal);
            var housed = new Dictionary<string, List<(PlacedUnit u, SectionCell c)>>(StringComparer.Ordinal);
            // Units and their cells, as they were, kinds still present only.
            foreach (var pu in prev.Units)
            {
                var u = new PlacedUnit { SpecId = pu.SpecId, Ordinal = pu.Ordinal, Run = pu.Run, Col = pu.Col, Row = pu.Row, Wide = pu.Wide, Tall = pu.Tall, Strip = pu.Strip, Levels = pu.Levels, Pitch = pu.Pitch, SlotH = pu.SlotH, Base = pu.Base, Lift = pu.Lift, GroupId = pu.GroupId };
                foreach (var pc in pu.Cells)
                {
                    if (!byKey.ContainsKey(pc.Key)) continue;
                    var c = new SectionCell { Cell = pc.Cell, Key = pc.Key, Prefab = pc.Prefab, SectionId = pc.SectionId, Variant = pc.Variant, Models = pc.Models, Stacks = pc.Stacks, Patched = pc.Patched };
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
                int modelsFull = t.Id == UnitTypes.Shelf ? plan.ModelsPerSlot : Math.Min(8, t.ModelsFull * plan.ModelsPerSlot);
                int room = Math.Max(1, t.StacksPerCell * (t.Id == UnitTypes.Shelf ? 1 : plan.Density)) * n;
                int inUnits = Math.Min(k.Stacks, room);
                for (int i = 0; i < n; i++)
                {
                    int stacks = inUnits / n + (i < inUnits % n ? 1 : 0);
                    int models = UnitTypes.Models(Math.Max(1, stacks), t.StacksPerCell, plan.Density, modelsFull, k.Fullness);
                    if (t.MinModels > 0) models = Math.Min(modelsFull, Math.Max(models, t.MinModels));
                    cells[i].c.Stacks = Math.Max(1, stacks); cells[i].c.Models = Math.Max(1, models);
                    modelsLeft -= cells[i].c.Models;
                }
                k.Stacks -= inUnits;   // what is left over goes to a generic cell below
            }
            // New kinds and the overflow: the first free generic cells in grid order (units in plan order are grid order).
            var free = new List<(PlacedUnit u, int cell)>();
            var gs = SectionCatalogue.Get(SectionCatalogue.Generic);
            foreach (var u in plan.Units.Where(u => u.SpecId == SectionCatalogue.Generic))
            {
                var used = new HashSet<int>(u.Cells.Select(c => c.Cell));
                for (int c = 0; c < u.CellCount(gs); c++) if (!used.Contains(c)) free.Add((u, c));
            }
            int fi = 0;
            foreach (var k in byKey.Values.Where(k => k.HasModel && k.Stacks > 0).OrderBy(k => k.Key, StringComparer.Ordinal))
            {
                if (fi >= free.Count || modelsLeft <= 0) { plan.SectionNotShown.TryGetValue(k.SectionId ?? "", out int v); plan.SectionNotShown[k.SectionId ?? ""] = v + 1; continue; }
                var (u, cell) = free[fi++];
                int models = Math.Min(modelsLeft, Math.Max(1, UnitTypes.Models(k.Stacks, 1, 1, plan.ModelsPerSlot, k.Fullness)));
                modelsLeft -= models;
                u.Cells.Add(new SectionCell { Cell = cell, Key = k.Key, Prefab = k.Prefab, SectionId = k.SectionId, Variant = k.Variant, Models = models, Stacks = k.Stacks, Patched = true });
            }
            foreach (var u in plan.Units) { u.Cells.Sort((a, b) => a.Cell.CompareTo(b.Cell)); u.Signature = SectionPlan.Signature(u); }
            foreach (var g in prev.Groups) plan.Groups.Add(new SectionGroup { Id = g.Id, SpecId = g.SpecId, Kinds = g.Kinds, Stacks = g.Stacks, Units = g.Units, Cells = g.Cells });
            return plan;
        }

        // The dev line on a repack that moved a unit: units moved and the time it took.
        public static string Line(int unitsMoved, double ms, bool fresh)
            => string.Format(System.Globalization.CultureInfo.InvariantCulture, "Shown restructure: {0} units moved, {1:F1} ms{2}.", unitsMoved, ms, fresh ? " (packed afresh: a unit found no room in its old place)" : "");
    }
}
