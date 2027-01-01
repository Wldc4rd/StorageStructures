// wow-r1 step 2. From a unit plan to the pick table (pure, no Unity; tests/PickTests.cs): one PickBox per drawn cell, at the cell's
// place (ShelfLayout.CellPlace, the same call the presenter draws by) with the building's total of the kind from the index. The
// presenter calls this once per rebuilt plan and keeps the table; the hover glue only reads it.
using System;
using System.Collections.Generic;
using StorageStructures.Logic;

namespace StorageStructures.Display
{
    public static class PickTableBuild
    {
        public static PickTable From(UnitPlan plan, List<ShelfLayout.BayInfo> infos, List<SlotPlace> places, DisplayIndex idx, PickTable into = null, List<Mount> mounts = null, List<Segment> segments = null, List<Hook> hooks = null, List<Rack> runs = null, Size size = Size.Warehouse)
            => From(plan, infos, places, idx, into, mounts, segments, hooks, runs, size, null, false);

        // `boxed` = the kinds the presenter draws as a small crate on a shelf cell (the boxed set; empty with Size cap off): their pick
        // box is the drawn crate plus a margin (the label box rule, with the same seeded pose as drawn when `irregular`), not the whole cell.
        public static PickTable From(UnitPlan plan, List<ShelfLayout.BayInfo> infos, List<SlotPlace> places, DisplayIndex idx, PickTable into, List<Mount> mounts, List<Segment> segments, List<Hook> hooks, List<Rack> runs, Size size, HashSet<string> boxed, bool irregular)
        {
            var t = into ?? new PickTable();
            t.Clear();
            if (plan == null || infos == null || places == null) return t;
            var totals = new Dictionary<string, (long total, string token)>(System.StringComparer.Ordinal);
            if (idx != null) foreach (var se in idx.Sections) foreach (var m in se.Models) totals[m.Key] = (m.Total, m.Token);
            foreach (var bu in plan.Bays)
            {
                if (bu.Type == null || bu.Bay < 0 || bu.Bay >= infos.Count) continue;
                var type = UnitTypes.Get(bu.Type);
                // real-r5 step D: the bay's posts (the furniture parts drawn as posts) block the label (CellPick.Blocked).
                if (runs != null && bu.Cells.Count > 0 && infos[bu.Bay].RackIndex >= 0 && infos[bu.Bay].RackIndex < runs.Count)
                {
                    var info = infos[bu.Bay];
                    int first = infos.FindIndex(x => x.RackIndex == info.RackIndex);
                    var st = Layout.StyleOf(size);
                    foreach (var part in UnitTypes.BayParts(type, runs[info.RackIndex], bu.Bay - first, st))
                        if (part.Fit == Fit.Post) t.Blocks.Add(new PickBox { Cx = part.Cx, Cy = part.Cy, Cz = part.Cz, Sx = part.Sx, Sy = part.Sy, Sz = part.Sz, Prefab = part.Name });
                }
                foreach (var c in bu.Cells)
                {
                    var p = ShelfLayout.CellPlace(places, infos[bu.Bay], type.CellsPerLevel, c.Cell, type.CellFillH);
                    totals.TryGetValue(c.Key, out var tt);
                    if (type.Arrange == null && boxed != null && c.Prefab != null && boxed.Contains(c.Prefab))
                    {
                        float bx = p.Sx * ShelfLayout.FillBox, by = p.Sy * ShelfLayout.FillBox, bz = p.Sz * ShelfLayout.FillBox;   // the box the presenter draws in
                        bool ax = CabinetArrange.RunAlongX(p.Yaw);
                        var lb = SizeCap.LabelBox(bx, by, bz, ax, SizeCap.Jitter(c.Prefab, bu.Bay, c.Cell, bx, by, bz, ax, irregular));
                        t.Add(new PickBox { Cx = p.Cx + lb.Cx, Cy = p.Cy - ShelfLayout.RestDrop(true, false, p.Sy) + lb.Cy, Cz = p.Cz + lb.Cz, Sx = lb.Sx, Sy = lb.Sy, Sz = lb.Sz, Key = c.Key, Prefab = c.Prefab, Token = tt.token, Total = tt.total });
                        continue;
                    }
                    t.Add(new PickBox { Cx = p.Cx, Cy = p.Cy, Cz = p.Cz, Sx = p.Sx, Sy = p.Sy, Sz = p.Sz, Key = c.Key, Prefab = c.Prefab, Token = tt.token, Total = tt.total });
                }
            }
            // wow-r1 steps 3-4: the gable mounts and the rafter bundles are named too.
            if (mounts != null) foreach (var e in plan.Mounts)
                if (e.Slot >= 0 && e.Slot < mounts.Count) { var m = mounts[e.Slot]; totals.TryGetValue(e.Key, out var tt); t.Add(new PickBox { Cx = m.Cx, Cy = m.Cy, Cz = m.Cz, Sx = m.Sx, Sy = m.Sy, Sz = m.Sz, Key = e.Key, Prefab = e.Prefab, Token = tt.token, Total = tt.total }); }
            if (segments != null) foreach (var e in plan.Rafters)
                if (e.Slot >= 0 && e.Slot < segments.Count) { var g = segments[e.Slot]; totals.TryGetValue(e.Key, out var tt); t.Add(new PickBox { Cx = g.Cx, Cy = g.Cy, Cz = g.Cz, Sx = g.Sx, Sy = g.Sy, Sz = g.Sz, Key = e.Key, Prefab = e.Prefab, Token = tt.token, Total = tt.total }); }
            if (hooks != null) foreach (var e in plan.Hooks)
                if (e.Slot >= 0 && e.Slot < hooks.Count) { var k = hooks[e.Slot]; totals.TryGetValue(e.Key, out var tt); t.Add(new PickBox { Cx = k.Cx, Cy = k.Cy, Cz = k.Cz, Sx = k.Sx, Sy = k.Sy, Sz = k.Sz, Key = e.Key, Prefab = e.Prefab, Token = tt.token, Total = tt.total }); }
            t.Revision = idx?.Revision ?? 0;
            return t;
        }

        // Section units: the pick table from a SECTION PLAN. Each placed unit is a unit run (PlacedUnit.UnitRun) with its own slot
        // places; every cell's box is the cell's place in that run (the same CellPlace the presenter draws by, bay-in-unit first),
        // the unit's posts block the label as a bay's do. The extra places (mounts, rafters, hooks) come from the bay plan as today.
        public static PickTable FromSections(SectionPlan plan, UnitPlan bayPlan, DisplayIndex idx, PickTable into, List<Mount> mounts, List<Segment> segments, List<Hook> hooks, Size size, HashSet<string> boxed, bool irregular)
        {
            var t = into ?? new PickTable();
            t.Clear();
            if (plan == null || plan.Grid == null) return t;
            var totals = new Dictionary<string, (long total, string token)>(System.StringComparer.Ordinal);
            if (idx != null) foreach (var se in idx.Sections) foreach (var m in se.Models) totals[m.Key] = (m.Total, m.Token);
            var st = Layout.StyleOf(size);
            foreach (var u in plan.Units)
            {
                if (u.Cells.Count == 0) continue;
                var spec = SectionCatalogue.Get(u.SpecId);
                var type = UnitTypes.Get(spec.Draw);
                var run = u.UnitRun(plan.Grid);
                var runs1 = new List<Rack> { run };
                var places = ShelfLayout.Places(runs1); var infos = ShelfLayout.BayInfos(runs1);
                int perBay = run.Levels * type.CellsPerLevel;
                for (int bi = 0; bi < infos.Count; bi++)
                    foreach (var part in UnitTypes.BayParts(type, run, bi, st))
                    {
                        bool closed = Closed(part, run); float thin = closed ? 0.004f : 0f;   // a hair thinner than drawn, so a lip in the plane of its own goods never comes first
                        if (part.Fit == Fit.Post || closed) t.Blocks.Add(new PickBox { Cx = part.Cx, Cy = part.Cy, Cz = part.Cz, Sx = part.Sx - thin, Sy = part.Sy, Sz = part.Sz - thin, Prefab = part.Name });
                    }
                foreach (var c in u.Cells)
                {
                    int bay = c.Cell / Math.Max(1, perBay), inBay = c.Cell % Math.Max(1, perBay);
                    if (bay >= infos.Count) continue;
                    var p = ShelfLayout.CellPlaceIn(run, places, infos[bay], type, inBay);
                    totals.TryGetValue(c.Key, out var tt);
                    if (type.Arrange == null && boxed != null && c.Prefab != null && boxed.Contains(c.Prefab))
                    {
                        float bx = p.Sx * ShelfLayout.FillBox, by = p.Sy * ShelfLayout.FillBox, bz = p.Sz * ShelfLayout.FillBox;
                        bool ax = CabinetArrange.RunAlongX(p.Yaw);
                        var lb = SizeCap.LabelBox(bx, by, bz, ax, SizeCap.Jitter(c.Prefab, UnitSeed(u, bay), inBay, bx, by, bz, ax, irregular));
                        t.Add(new PickBox { Cx = p.Cx + lb.Cx, Cy = p.Cy - ShelfLayout.RestDrop(true, false, p.Sy) + lb.Cy, Cz = p.Cz + lb.Cz, Sx = lb.Sx, Sy = lb.Sy, Sz = lb.Sz, Key = c.Key, Prefab = c.Prefab, Token = tt.token, Total = tt.total });
                        continue;
                    }
                    t.Add(new PickBox { Cx = p.Cx, Cy = p.Cy, Cz = p.Cz, Sx = p.Sx, Sy = p.Sy, Sz = p.Sz, Key = c.Key, Prefab = c.Prefab, Token = tt.token, Total = tt.total });
                }
            }
            // The boards round the cabinets: a name is not read through a closed door or a back.
            foreach (var c in CabinetRuns.Of(plan)) foreach (var part in CabinetRuns.Parts(c, plan.Grid, st))
                if (Closed(part, plan.Grid.Runs[c.Run])) t.Blocks.Add(new PickBox { Cx = part.Cx, Cy = part.Cy, Cz = part.Cz, Sx = part.Sx, Sy = part.Sy, Sz = part.Sz, Prefab = part.Name });
            if (bayPlan != null)
            {
                if (mounts != null) foreach (var e in bayPlan.Mounts)
                    if (e.Slot >= 0 && e.Slot < mounts.Count) { var m = mounts[e.Slot]; totals.TryGetValue(e.Key, out var tt); t.Add(new PickBox { Cx = m.Cx, Cy = m.Cy, Cz = m.Cz, Sx = m.Sx, Sy = m.Sy, Sz = m.Sz, Key = e.Key, Prefab = e.Prefab, Token = tt.token, Total = tt.total }); }
                if (segments != null) foreach (var e in bayPlan.Rafters)
                    if (e.Slot >= 0 && e.Slot < segments.Count) { var g = segments[e.Slot]; totals.TryGetValue(e.Key, out var tt); t.Add(new PickBox { Cx = g.Cx, Cy = g.Cy, Cz = g.Cz, Sx = g.Sx, Sy = g.Sy, Sz = g.Sz, Key = e.Key, Prefab = e.Prefab, Token = tt.token, Total = tt.total }); }
                if (hooks != null) foreach (var e in bayPlan.Hooks)
                    if (e.Slot >= 0 && e.Slot < hooks.Count) { var k = hooks[e.Slot]; totals.TryGetValue(e.Key, out var tt); t.Add(new PickBox { Cx = k.Cx, Cy = k.Cy, Cz = k.Cz, Sx = k.Sx, Sy = k.Sy, Sz = k.Sz, Key = e.Key, Prefab = e.Prefab, Token = tt.token, Total = tt.total }); }
            }
            t.Revision = idx?.Revision ?? 0;
            return t;
        }

        // An upright board that closes a unit toward the aisle or the wall (a chest of drawers' front, a back board): what is behind it is not named. A
        // unit's own goods start at the same front plane as a low lip, so the lip never hides them.
        public static bool Closed(PartBox b, Rack r) => b.Fit == Fit.Panel && b.Sy >= 0.2f && (r.AlongZ ? b.Sz : b.Sx) >= 0.4f && (r.AlongZ ? b.Sx : b.Sz) <= 0.1f;

        // The seed salt for a unit's bay: its place on the grid (run, column, row and the bay within it), stable across repacks that keep it.
        public static int UnitSeed(PlacedUnit u, int bayInUnit) => (u.Run * 101 + u.Col + bayInUnit) * 7 + u.Row * 1000 + (u.Strip ? 500 : 0);
    }
}
