// wow-r1 step 2. From a unit plan to the pick table (pure, no Unity; tests/PickTests.cs): one PickBox per drawn cell, at the cell's
// place (ShelfLayout.CellPlace, the same call the presenter draws by) with the building's total of the kind from the index. The
// presenter calls this once per rebuilt plan and keeps the table; the hover glue only reads it.
using System.Collections.Generic;
using StorageStructures.Logic;

namespace StorageStructures.Display
{
    public static class PickTableBuild
    {
        public static PickTable From(UnitPlan plan, List<ShelfLayout.BayInfo> infos, List<SlotPlace> places, DisplayIndex idx, PickTable into = null, List<Mount> mounts = null, List<Segment> segments = null, List<Hook> hooks = null)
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
                foreach (var c in bu.Cells)
                {
                    var p = ShelfLayout.CellPlace(places, infos[bu.Bay], type.CellsPerLevel, c.Cell, type.CellFillH);
                    totals.TryGetValue(c.Key, out var tt);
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
    }
}
